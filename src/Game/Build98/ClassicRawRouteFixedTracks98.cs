using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Native;
using RawFixedTrack = TrainzLab.Assets.ClassicSourceGroundTextures98.RawFixedTrack98;
using Package = TrainzLab.Assets.ClassicSourceGroundTextures98.Package;

namespace TrainzLab.Assets;

internal static partial class ClassicRawRouteNative98
{
    private const string FixedTrackCatalogue = "catalogues/classic-fixed-track-shapes.json";
    private const string FixedTrackSchema = "trainzlab-classic-fixed-track-shapes/1";
    private const string FixedTrackTag = "TXFm";

    private sealed record RawFixedTrackModel(int Parts, SurveyorCompositeShape98 Shape);
    private sealed record RawFixedTrackScene(object[][] Names, IReadOnlyDictionary<string, byte[]> Members);

    private static RawFixedTrackScene ProjectFixedTracks(NativePair pair,
        IReadOnlyDictionary<SurveyorNativeKuid, Package> companions, CancellationToken cancellation)
    {
        byte[] obs = pair.Route.Files["mapfile.obs"];
        var actors = NativeObsPopulation93.ReadBank93("route/mapfile.obs", obs)
            .Where(actor => actor.Tag == RawFixedTrack.ActorTag).ToArray();
        var owners = actors.Select(actor => actor.Resource).ToHashSet();
        if (!owners.SetEquals(companions.Keys))
        {
            string missing = string.Join(", ", owners.Except(companions.Keys).OrderBy(key => key.ToString(), StringComparer.Ordinal));
            string unrelated = string.Join(", ", companions.Keys.Except(owners).OrderBy(key => key.ToString(), StringComparer.Ordinal));
            throw new InvalidDataException($"Exact Classic fixed-track providers differ from the saved route actors (missing: {missing}; unrelated: {unrelated}).");
        }

        var members = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var models = new Dictionary<SurveyorNativeKuid, RawFixedTrackModel>();
        var modelRows = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var (key, package) in companions.OrderBy(row => row.Key.ToString(), StringComparer.Ordinal))
        {
            cancellation.ThrowIfCancellationRequested();
            var row = package.Rows.Single();
            if (row.Kind != RawFixedTrack.Kind || row.User != key.User || row.Content != key.Content || row.Version != key.Version)
                throw new InvalidDataException("Classic fixed-track companion has a different original owner: " + key);
            string configName = package.Members.ContainsKey(row.Folder + "/config.chump") ? "config.chump" : "config.txt";
            byte[] config = package.Members[row.Folder + "/" + configName];
            var source = ClassicSourceGroundTextures98.RawScenery.ReadOwner(configName, config, key);
            using var description = JsonDocument.Parse(package.Members[row.Converted + "/asset.json"]);
            var definition = description.RootElement.GetProperty("fixedTrack");
            byte[] meshes = package.Members[row.Converted + "/meshes.bin"];
            string configSha = NativeBytes.Hash(config);
            if (source.SourceKind != RawFixedTrack.Kind || source.FixedTrack98.Length == 0 ||
                definition.GetProperty("schema").GetString() != RawFixedTrack.Schema ||
                definition.GetProperty("configSha256").GetString() != configSha ||
                !meshes.AsSpan().StartsWith("TLCM"u8) || NativeBytes.U32(meshes, 4) != 1 ||
                NativeBytes.U32(meshes, 8) is 0 or > int.MaxValue ||
                description.RootElement.TryGetProperty("missingTextures", out _))
                throw new InvalidDataException("Classic fixed-track companion lacks its supported complete model: " + key);
            int parts = (int)NativeBytes.U32(meshes, 8);
            int slot = models.Count;
            var shape = SurveyorCompositeShapes98.ReadShape(definition.GetProperty("shape"));
            if (shape.Kind != RawFixedTrack.Kind || shape.PlacementArchive != configSha ||
                !shape.Spans98.Select(span => span.Resource).SequenceEqual(source.FixedTrack98.Select(track => track.Resource)))
                throw new InvalidDataException("Classic fixed-track attachment slots differ from the original declaration: " + key);
            models.Add(key, new(parts, shape));
            var modelMembers = new Dictionary<string, byte[]>(StringComparer.Ordinal)
            {
                ["meshes.bin"] = meshes,
                ["materials.json"] = Compact(description.RootElement.GetProperty("materials")),
            };
            foreach (var (path, bytes) in package.Members.Where(member => member.Key.StartsWith("textures/", StringComparison.Ordinal)))
            {
                if (path != "textures/" + NativeBytes.Hash(bytes) + ".png")
                    throw new InvalidDataException("Classic fixed-track texture identity differs: " + path);
                modelMembers.Add(path, bytes);
            }
            foreach (var (path, bytes) in modelMembers)
                members.Add(FormattableString.Invariant($"catalogues/classic-fixed-track-shapes/{slot}/{path}"), bytes);
            modelRows.Add(key.ToString(), new
            {
                slot, parts, name = row.Name, configSha256 = configSha,
                attachedTrack = source.FixedTrack98.Select(track => new { kuid = track.Resource.ToString(), vertices = track.Vertices }),
                files = modelMembers.ToDictionary(member => member.Key, member => NativeBytes.Hash(member.Value), StringComparer.Ordinal),
            });
        }

        string trackSha = NativeBytes.Hash(pair.MapGraph.Data);
        var links = AuthoredRouteData.Read(pair.MapGraph.Data, trackSha).Links;
        var scenery = new List<object>();
        var special = new List<object>();
        var names = new List<object[]>();
        var carried = new HashSet<uint>();
        int placement = 0;
        foreach (var actor in actors)
        {
            cancellation.ThrowIfCancellationRequested();
            var model = models[actor.Resource];
            var (outlets, knotStates) = NativeRouteResourceAcquisition.ReadFixedTrackOwner98(actor, links);
            var pose = actor.Position;
            var payload = actor.Record.Capture();
            float yaw = BitConverter.UInt32BitsToSingle(actor.YawBits);
            var plan = model.Shape.Place(model.Shape.PlacementArchive, pose, actor.YawBits);
            if (payload[28] != 0 ||
                BitConverter.UInt32BitsToSingle(actor.Rotation1Bits) != 0 ||
                BitConverter.UInt32BitsToSingle(actor.Rotation2Bits) != 0 ||
                actor.Name.Length > 4096 || outlets.Length != plan.Spans.Count)
                throw new InvalidDataException("Saved Classic fixed track differs from its rigid authored model: " + actor.Key);
            for (int i = 0; i < outlets.Length; i++)
            {
                var outlet = outlets[i];
                var slot = plan.Spans[i];
                var saved = pair.MapGraph.Track.ReadLink(outlet.Handle);
                if (!carried.Add(outlet.Handle) || saved.Asset.User != slot.Resource.User ||
                    saved.Asset.Content != slot.Resource.Content || saved.Asset.Version < slot.Resource.Version ||
                    !SameSite(plan.Knots[slot.Start.Knot], pair.MapGraph.Track.ReadKnot(outlet.Knots[0]).Position) ||
                    !SameSite(plan.Knots[slot.End.Knot], pair.MapGraph.Track.ReadKnot(outlet.Knots[1]).Position))
                    throw new InvalidDataException("Saved Classic fixed track differs from its authored attachment site: " + actor.Key);
            }

            var sourcePoseWords = Enumerable.Range(0, 7)
                .Select(index => NativeBytes.U32(payload, actor.LayerRecordOffset93 - 28 + 4 * index)).ToArray();
            uint recordId = actor.Key.Id;
            int offset = actor.IdOffset + 4;
            string sourceKuid = actor.Resource.ToString(), kuid = NativeDomainBytes93.Kuid(actor.Resource);
            scenery.Add(new
            {
                recordId, recordOffset = offset, tag = FixedTrackTag, name = actor.Name, sourcePoseWords,
                sourceBodySha256 = NativeBytes.Hash(payload[20..]), kuid, sourceKuid,
                placementIndices = Enumerable.Range(placement, model.Parts).ToArray(), runtimeSupported = true,
            });
            special.Add(new
            {
                recordId, offset, tag = FixedTrackTag, sourceKuid, kuid, classification = RawFixedTrack.Kind,
                name = actor.Name, position = new[] { pose.SectorX * 720f + pose.X, pose.Z, -(pose.SectorY * 720f + pose.Y) },
                rotationRad = yaw, yawDeg = OpenTK.Mathematics.MathHelper.RadiansToDegrees(yaw),
                chump = new Dictionary<string, object>(),
                outlets = outlets.Select(outlet => new { handle = outlet.Handle, knots = outlet.Knots }), knotStates,
            });
            names.Add([recordId, FixedTrackTag, actor.Resource.Content, actor.Resource.PackedUser, actor.Name]);
            placement = checked(placement + model.Parts);
        }
        byte[] scene = SceneMember(new { schema = "source-scenery/1", extractionSkipped = Array.Empty<object>(), records = scenery });
        byte[] specialRows = SceneMember(special);
        members.Add("source_scenery.json", scene);
        members.Add("special_records.json", specialRows);
        members.Add(FixedTrackCatalogue, SceneMember(new
        {
            schema = FixedTrackSchema, map = pair.Map, routeKuid = pair.Route.Key.ToString(),
            obsSha256 = NativeBytes.Hash(obs), trackSha256 = trackSha, sceneSha256 = NativeBytes.Hash(scene),
            sourceSpecialSha256 = NativeBytes.Hash(specialRows), first = 0, parts = placement,
            actors = actors.Select(actor => actor.Key.Id), models = modelRows,
        }));
        return new(names.ToArray(), members);

        static byte[] SceneMember(object value) => [.. Compact(value), (byte)'\n'];
        static bool SameSite(SurveyorNativeCoordinate expected, SurveyorNativeCoordinate actual)
        {
            float x = (expected.SectorX - actual.SectorX) * 720f + (expected.X - actual.X);
            float y = (expected.SectorY - actual.SectorY) * 720f + (expected.Y - actual.Y);
            float z = expected.Z - actual.Z;
            return x * x + y * y + z * z < RawFixedTrack.WeldDistanceSquared;
        }
    }
}
