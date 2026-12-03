#if TRAINZLAB_SURVEYOR_90S1
using System.Collections.ObjectModel;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using RawCompound = TrainzLab.Assets.ClassicSourceGroundTextures98.RawFixedTrack98;

namespace TrainzLab.Engine;

public sealed partial class NativeObsSceneProjection93
{
    private sealed record CompoundSpan98(uint PackedUser, uint Content, uint Flags, bool Rail);
    private sealed record CompoundSpec98(string Kind, string Name, CompoundSpan98[] Spans, bool SilentCrossing = false,
        RawCompound.HeightLimits? HeightLimits = null, LocalRotaryTurntable98? Rotary = null);
    private sealed record CompoundOwner98(NativeObsProjected93 Projection, CompoundSpec98 Spec,
        IReadOnlyList<AuthoredRouteLink> Links, JsonArray CrossingAttachments, JsonArray KnotReferences,
        IReadOnlyList<int> SpinnerPlacements, DriverCompoundModels98.Entry? Model);

    internal IReadOnlyDictionary<int, NativeDomainKey93> DriverCompoundSpinners98 { get; private set; } =
        new Dictionary<int, NativeDomainKey93>();
    internal IReadOnlyList<NativeRouteResourceAcquisition.SceneOwner> DriverOtherCompoundOwners98 { get; private set; } =
        System.Array.Empty<NativeRouteResourceAcquisition.SceneOwner>();
    internal sealed record CrossingPart98(NativeDomainKey93 Owner, string Kuid, string Name, string? Bone,
        DriverCompoundModels98.CrossingAnimation Animation);
    internal IReadOnlyDictionary<int, CrossingPart98> DriverCrossingParts98 { get; private set; } =
        new Dictionary<int, CrossingPart98>();

    private static IReadOnlyDictionary<int, CrossingPart98> DriverCrossingParts(IEnumerable<CompoundOwner98> owners)
    {
        var result = new Dictionary<int, CrossingPart98>();
        foreach (var owner in owners)
        {
            if (owner.Model?.Animation is not { } animation) continue;
            var projection = owner.Projection;
            for (int part = 0; part < owner.Model.Parts.Count; part++)
                result.Add(projection.PlacementIndices[part], new(projection.Actor.Key,
                    NativeDomainBytes93.Kuid(projection.Actor.Resource), owner.Model.Name,
                    owner.Model.Parts[part].Bone, animation));
        }
        return result;
    }

    internal static IReadOnlyList<NativeRouteResourceAcquisition.SceneOwner> FreshCompoundShapeOwners98(
        NativeDomainBundle93 bundle, SceneAssets assets, string mapDirectory)
    {
        var result = new List<NativeRouteResourceAcquisition.SceneOwner>();
        IReadOnlyDictionary<string, DriverCompoundModels98.Entry>? models = null;
        Dictionary<string, CompoundSpec98>? crossingSpecs = null, industrySpecs = null;
        foreach (var actor in bundle.Obs.Actors.Values)
        {
            if (!NativeObsPopulation93.OwnsCompositeTracks98(actor.Tag) ||
                bundle.Obs.TryOriginalLayerMergeActor98(actor, out _)) continue;
            bool industry = actor.Tag == 0x6d494e44;
            bool fixedTrack = actor.Tag == RawCompound.ActorTag;
            models ??= DriverCompoundModels98.Read(assets);
            string key = actor.Resource.ToString();
            var spec = IsLocalRigidCompound98(assets, actor)
                ? LocalRigidCompoundSpec98(assets, actor.Resource) : industry
                ? (industrySpecs ??= LoadDriverCompoundSpecs98(mapDirectory, true)).GetValueOrDefault(key)
                : (crossingSpecs ??= LoadDriverCompoundSpecs98(mapDirectory)).GetValueOrDefault(key);
            if (spec is null || !models.TryGetValue(key, out var model) || model.Kind != spec.Kind)
                throw new InvalidDataException("Fresh compound actor has no installed source shape: " + key);
            var handles = NativeObsPopulation93.CompositeMergeTrackIds98(actor);
            if (handles.Count != spec.Spans.Length || handles.Distinct().Count() != handles.Count ||
                handles.Any(handle => !bundle.TrackLayers.TryGetValue(handle, out byte layer) || layer != actor.Layer))
                throw new InvalidDataException("Fresh compound shape does not own its native tracks: " + actor.Key);
            string tag = fixedTrack ? "TXFm" : actor.Tag == 0x74744f62 ? "bOtt" : industry ? "DNIm" : "rCbo";
            result.Add(new(tag, actor.IdOffset + 4, NativeDomainBytes93.Kuid(actor.Resource), handles, System.Array.Empty<int>())
            {
                Bank98 = Bank(actor.Key),
                ModelMeshIds98 = model.MeshIds98.ToArray()
            });
        }
        return result;
    }

    internal static IReadOnlyList<uint> FreshDriverTurntableDecks98(NativeDomainBundle93 bundle,
        SceneAssets assets, string mapDirectory)
    {
        var result = new List<uint>();
        Dictionary<string, CompoundSpec98>? specs = null;
        foreach (var actor in bundle.Obs.Actors.Values)
        {
            if (actor.Tag != 0x74744f62 || bundle.Obs.TryOriginalLayerMergeActor98(actor, out _)) continue;
            var spec = IsLocalRigidCompound98(assets, actor)
                ? LocalRigidCompoundSpec98(assets, actor.Resource)
                : (specs ??= LoadDriverCompoundSpecs98(mapDirectory)).GetValueOrDefault(actor.Resource.ToString());
            if (spec?.Kind != "turntable")
                throw new NotSupportedException("Unverified saved turntable deck owner: " + actor.Resource);
            var handles = NativeObsPopulation93.CompositeMergeTrackIds98(actor);
            if (handles.Count != spec.Spans.Length || handles.Distinct().Count() != handles.Count)
                throw new InvalidDataException("Saved turntable has a different outlet layout.");
            result.Add(handles[spec.Rotary?.DeckSpan ?? handles.Count - 1]);
        }
        if (result.Count != result.Distinct().Count())
            throw new InvalidDataException("Multiple saved turntables claim the same deck.");
        return result.AsReadOnly();
    }

    private static Dictionary<string, CompoundSpec98> LoadDriverCompoundSpecs98(string mapDirectory,
        bool industry = false)
    {
        string filename = industry ? "surveyor-industry-shapes98.json.gz" : "surveyor-composite-shapes98.json.gz";
        for (DirectoryInfo? directory = new(mapDirectory); directory is not null; directory = directory.Parent)
        {
            string path = Path.Combine(directory.FullName, "catalog", filename);
            if (!File.Exists(path)) continue;
            using var input = File.OpenRead(path);
            using var decoded = new GZipStream(input, CompressionMode.Decompress);
            using var document = JsonDocument.Parse(decoded);
            var root = document.RootElement;
            if (root.GetProperty("schema").GetString() != "surveyor-composite-shapes/1")
                throw new InvalidDataException("Unknown original compound asset table.");
            var result = new Dictionary<string, CompoundSpec98>(StringComparer.Ordinal);
            foreach (var entry in root.GetProperty("assets").EnumerateObject())
            {
                var row = entry.Value;
                string kind = row.GetProperty("kind").GetString()!;
                if (industry ? kind != "industry" : kind is not ("mocrossing" or "turntable"))
                    throw new InvalidDataException("Unknown original compound asset kind.");
                var names = row.GetProperty("orderedNodes").EnumerateArray()
                    .Select(n => n.GetProperty("name").GetString()!).ToArray();
                var spans = row.GetProperty("sessionSpans").EnumerateArray().Select(span =>
                {
                    var resource = span.GetProperty("resource");
                    bool rail = kind != "mocrossing" || span.GetProperty("liveNodeAliases").EnumerateArray()
                        .All(end => end.EnumerateArray().Any(index => names[index.GetInt32()].StartsWith("a.track", StringComparison.Ordinal)));
                    return new CompoundSpan98(resource[0].GetUInt32(), resource[1].GetUInt32(),
                        span.GetProperty("flags").GetUInt32(), rail);
                }).ToArray();
                if (spans.Length == 0) throw new InvalidDataException("Empty original compound shape.");
                result.Add(entry.Name, new(kind, row.GetProperty("name").GetString()!, spans));
            }
            return result;
        }
        throw new FileNotFoundException("Original compound asset table is unavailable.");
    }

    private static bool IsLocalRigidCompound98(SceneAssets? assets, NativeObsActor93 actor) =>
        actor.Tag == RawCompound.ActorTag || (actor.Tag is RawCompound.CrossingTag or 0x74744f62) &&
            assets?.LocalAddons98.RigidCompounds98.TryGetValue(actor.Resource, out var entry) == true &&
            actor.Tag == RawCompound.PlacementTag(entry.Shape.Kind);

    private static CompoundSpec98? LocalRigidCompoundSpec98(SceneAssets? assets, SurveyorNativeKuid key)
    {
        if (assets is null || !assets.LocalAddons98.RigidCompounds98.TryGetValue(key, out var entry) ||
            entry.ResolveTrack(assets) is not { } installed)
            return null;
        return new(installed.Shape.Kind, installed.Shape.Name, installed.Shape.Spans98.Select((span, index) => new CompoundSpan98(
            span.Resource.PackedUser, span.Resource.Content, span.Flags, installed.Rail[index])).ToArray(), entry.Crossing, entry.HeightLimits, entry.Rotary);
    }

    private static bool MatchesCarriedStyle98(AuthoredRouteLink link, CompoundSpan98 span, SceneAssets? assets)
    {
        if (link.Kuid == $"{unchecked((int)span.PackedUser)}:{span.Content}" && link.Flags == span.Flags) return true;
        return (span.Flags & 0xc0) == 0x40 && (link.Flags & ~0x100u) == (span.Flags & ~0x100u) &&
            assets?.SplineAssets.TryGetValue(link.Kuid, out var style) == true && style.Kuid == link.Kuid &&
            style.Spline && style.Class == (span.Rail ? "rail" : "road") && assets.HasSplineGeometry98(style);
    }

    private static CompoundOwner98 ProjectDriverCompound98(NativeObsActor93 actor, CompoundSpec98 spec,
        NativeDomainBundle93 bundle, NativeAuthoredRouteBinding binding, IReadOnlyList<SceneryPlacementData> originalPlacements,
        IReadOnlyDictionary<NativeDomainKey93, JsonObject> sourceRecords, List<SceneryPlacementData> placements,
        Dictionary<int, int> placementPrototypes, HashSet<int> hidden, JsonArray rows, DriverCompoundModels98.Entry? model,
        SceneAssets? assets, Dictionary<int, SurveyorSceneryPart97f11> installedParts)
    {
        var (tag, nativeTag) = spec.Kind switch
        {
            "turntable" => ("bOtt", 0x74744f62u),
            "mocrossing" => ("rCbo", 0x6f624372u),
            "industry" => ("DNIm", 0x6d494e44u),
            "fixedtrack" => ("TXFm", RawCompound.ActorTag),
            _ => throw new InvalidDataException("Unknown original compound owner class.")
        };
        if (actor.Tag != nativeTag)
            throw new InvalidDataException("Saved compound actor class differs from its original exact resource.");
        string kuid = NativeDomainBytes93.Kuid(actor.Resource);
        var handles = NativeObsPopulation93.CompositeMergeTrackIds98(actor);
        if (handles.Count != spec.Spans.Length || handles.Distinct().Count() != handles.Count)
            throw new InvalidDataException("Saved compound actor has a different carried-span count.");
        var references = spec.Kind == "industry" ? new JsonArray() :
            CompoundKnotReferences98(actor, handles.Count, spec.Kind == "mocrossing");
        var links = new List<AuthoredRouteLink>(handles.Count);
        var attachments = new JsonArray();
        for (int index = 0; index < handles.Count; index++)
        {
            uint handle = handles[index];
            var span = spec.Spans[index];
            if (!binding.Source.Links.TryGetValue(handle, out var link) || link.Kind != "tSkt" ||
                !bundle.TrackLayers.TryGetValue(handle, out byte layer) || layer != actor.Layer ||
                !MatchesCarriedStyle98(link, span, assets) ||
                !binding.Route.TryLength(checked((int)handle), out float length) || length <= 0)
                throw new InvalidDataException("Saved compound actor has a foreign, detached or mislayered carried span: " + actor.Key);
            links.Add(link);
            if (spec.Kind != "mocrossing") continue;
            int id = checked((int)handle);
            attachments.Add(new JsonObject
            {
                ["handle"] = handle, ["kind"] = link.Kind, ["kuid"] = link.Kuid,
                ["knotA"] = link.Start, ["knotB"] = link.End, ["rail"] = span.Rail,
                ["a"] = Vector(binding.Route.Position(new(id, 0, true))),
                ["b"] = Vector(binding.Route.Position(new(id, length, true))),
                ["mid"] = Vector(binding.Route.Position(new(id, length * .5f, true)))
            });
        }

        // Reuse only exact class and revision instances in this scene's loaded asset bank.
        // Their model-local part rotations and renderer chunk IDs stay intact.
        var donor = sourceRecords.OrderBy(pair => pair.Key.Member, StringComparer.Ordinal).ThenBy(pair => pair.Key.Id)
            .FirstOrDefault(pair => bundle.Obs.OriginalActors.TryGetValue(pair.Key, out var original) &&
                original.Tag == actor.Tag && original.Resource == actor.Resource &&
                original.Rotation1Bits == actor.Rotation1Bits && original.Rotation2Bits == actor.Rotation2Bits &&
                pair.Value["placementIndices"]!.AsArray().Count > 0);
        var position = World(actor.Position);
        float yaw = Degrees(actor.YawBits);
        var indices = new List<int>();
        var spinnerPlacements = new List<int>();
        bool isHidden = bundle.Layers.Hidden(actor.Layer);
        DriverCompoundModels98.Entry? installedModel = null;
        float offset = BitConverter.UInt32BitsToSingle(actor.Rotation2Bits);
        if (spec.HeightLimits is { } limits && !limits.AllowsSaved(offset))
            throw new InvalidDataException("The saved crossing exceeds its authored height range: " + actor.Key);
        if (model is not null && model.Kind == spec.Kind &&
            BitConverter.UInt32BitsToSingle(actor.Rotation1Bits) == 0 &&
            (offset == 0 || spec.HeightLimits is not null) &&
            (model.Animation is not null || model.Parts.All(part => part.Bone is null or "b.r.levelcrossing")))
        {
            installedModel = model;
            foreach (var part in model.Parts)
            {
                if (part.Spinner) spinnerPlacements.Add(placements.Count);
                AddPart(part.MeshId, position, yaw, 1f, model.Name, false);
            }
            if (model.AttachmentParts98.Count != 0)
            {
                var actorPose = Matrix4.CreateRotationY(MathHelper.DegreesToRadians(yaw)) * Matrix4.CreateTranslation(position);
                foreach (var part in model.AttachmentParts98)
                {
                    var placed = part.Local * actorPose;
                    installedParts.Add(placements.Count, part.Animation);
                    AddPart(part.MeshId, placed.Row3.Xyz, yaw, 1f, model.Name, true, placed.ExtractRotation());
                }
            }
        }
        else if (donor.Value is not null)
        {
            var prototype = bundle.Obs.OriginalActors[donor.Key];
            float previousYaw = Degrees(prototype.YawBits);
            var previous = Matrix4.CreateRotationY(MathHelper.DegreesToRadians(previousYaw)) * Matrix4.CreateTranslation(World(prototype.Position));
            var current = Matrix4.CreateRotationY(MathHelper.DegreesToRadians(yaw)) * Matrix4.CreateTranslation(position);
            var delta = Matrix4.Invert(previous) * current;
            foreach (var slot in donor.Value["placementIndices"]!.AsArray())
            {
                int sourceIndex = slot!.GetValue<int>();
                var part = originalPlacements[sourceIndex];
                placementPrototypes.Add(placements.Count, sourceIndex);
                AddPart(part.MeshId, Vector3.TransformPosition(part.Position, delta),
                    part.YawDeg + yaw - previousYaw, part.Scale, part.Name, part.SourceAttached);
            }
        }
        else
        {
            throw new NotSupportedException("Saved compound actor has no exact loaded model-part template: " + actor.Resource);
        }
        void AddPart(int mesh, Vector3 partPosition, float partYaw, float scale, string name, bool attached,
            Quaternion? orientation = null)
        {
            int placement = placements.Count;
            placements.Add(new()
            {
                MeshId = mesh, Position = partPosition, YawDeg = partYaw, Scale = scale, Name = name,
                SourceAttached = attached, NativeSceneryOrientation98 = orientation
            });
            indices.Add(placement);
            if (isHidden) hidden.Add(placement);
        }
        var projection = new NativeObsProjected93(actor, position, yaw, null, indices.AsReadOnly(), isHidden);
        var row = new JsonObject
        {
            ["bank"] = Bank(actor.Key), ["recordOffset"] = actor.IdOffset + 4, ["recordId"] = actor.Key.Id,
            ["tag"] = tag, ["kuid"] = kuid, ["placementIndices"] = Array(indices)
        };
        if (actor.Tag == RawCompound.ActorTag) row["native_fixed_track_fresh98"] = true;
        rows.Add(row);
        return new(projection, spec, links.AsReadOnly(), attachments, references, spinnerPlacements.AsReadOnly(), installedModel);
    }

    private static JsonArray CompoundKnotReferences98(NativeObsActor93 actor, int handleCount, bool crossing)
    {
        byte[] bytes = actor.Record.Capture();
        int nameLength = NativeDomainBytes93.Extent(bytes, actor.LayerRecordOffset93 + 1, 1024 * 1024);
        int suffix = checked(actor.LayerRecordOffset93 + 5 + nameLength);
        int vertexCount = NativeDomainBytes93.Extent(bytes, suffix + 4, (bytes.Length - suffix - 12) / 4);
        int countAt = checked(suffix + 12 + (vertexCount + handleCount) * 4);
        int pairsAt = checked(countAt + 4);
        int pairCount = NativeDomainBytes93.Extent(bytes, countAt, (bytes.Length - pairsAt) / 8);
        int end = checked(pairsAt + pairCount * 8);
        if (end + (crossing ? 4 : 0) != bytes.Length ||
            crossing && NativeDomainBytes93.U(bytes, end) != uint.MaxValue)
            throw new InvalidDataException("Saved compound actor has a different original knot-ref boundary.");
        var seen = new HashSet<uint>();
        var result = new JsonArray();
        for (int index = 0; index < pairCount; index++)
        {
            int start = pairsAt + index * 8;
            uint knot = NativeDomainBytes93.U(bytes, start);
            uint referenceCount = NativeDomainBytes93.U(bytes, start + 4);
            if (knot == uint.MaxValue || !seen.Add(knot) || referenceCount is not (1 or 2) ||
                crossing && referenceCount != 1)
                throw new InvalidDataException("Saved compound actor has invalid knot references.");
            result.Add(new JsonArray(JsonValue.Create(knot), JsonValue.Create(referenceCount)));
        }
        return result;
    }

    private static JsonObject CompoundSource98(CompoundOwner98 owner) => new()
    {
        ["native_source_member"] = owner.Projection.Actor.Key.Member,
        ["native_source_id"] = owner.Projection.Actor.Key.Id,
        ["native_compound_fresh98"] = true,
        ["recordOffset"] = owner.Projection.Actor.IdOffset + 4,
        ["kuid"] = NativeDomainBytes93.Kuid(owner.Projection.Actor.Resource),
        ["username"] = owner.Spec.Name
    };

    private static void AppendDriverCrossing98(CompoundOwner98 owner, JsonArray instances, JsonArray attachments)
    {
        var row = CompoundSource98(owner);
        var projection = owner.Projection;
        row["pos_gl"] = Vector(projection.RenderPosition);
        row["rot_deg"] = projection.RenderYawDegrees;
        row["attached"] = owner.CrossingAttachments;
        row["trigger_pairs"] = owner.KnotReferences;
        row["native_automatic_crossing98"] = owner.Spec.Spans.Any(span => !span.Rail) ||
            owner.Model?.Animation?.NativeDuration98 is not null;
        if (owner.Spec.SilentCrossing) row["native_silent_crossing98"] = true;
        instances.Add(row);
        attachments.Add(new JsonObject
        {
            ["bank"] = Bank(projection.Actor.Key), ["recordOffset"] = projection.Actor.IdOffset + 4,
            ["tag"] = "rCbo", ["kuid"] = NativeDomainBytes93.Kuid(projection.Actor.Resource),
            ["position"] = Position(projection.Actor.Position), ["name"] = projection.Actor.Name,
            ["resolvedPosition"] = Vector(projection.RenderPosition),
            ["placementIndices"] = Array(projection.PlacementIndices)
        });
    }

    private static void AppendDriverTurntable98(CompoundOwner98 owner, JsonArray rows)
    {
        var row = CompoundSource98(owner);
        var actor = owner.Projection.Actor;
        row["classification"] = "turntable";
        row["name"] = actor.Name.Length == 0 ? owner.Spec.Name : actor.Name;
        row["tag"] = "bOtt";
        row["offset"] = actor.IdOffset + 4;
        row["recordId"] = actor.Key.Id;
        row["position"] = Position(actor.Position);
        row["rotationRad"] = BitConverter.UInt32BitsToSingle(actor.YawBits);
        row["deck_handle98"] = owner.Links[owner.Spec.Rotary?.DeckSpan ?? owner.Links.Count - 1].Id;
        row["knotStates"] = owner.KnotReferences;
        row["outlets"] = new JsonArray(owner.Links.Select(link => (JsonNode?)new JsonObject
        {
            ["handle"] = link.Id,
            ["knots"] = new JsonArray(JsonValue.Create(link.Start), JsonValue.Create(link.End))
        }).ToArray());
        rows.Add(row);
    }
}
#endif


