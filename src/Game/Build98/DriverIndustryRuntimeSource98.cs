#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.ManagedS1;

namespace TrainzLab.Engine;

internal sealed partial class NativeIndustrySource83
{
    internal static NativeIndustrySource83 Edited98(NativeIndustrySource83 original, List<Industry> rows,
        IReadOnlyList<string> changedOwners, string? originalCatalogue)
    {
        if (changedOwners.Count == 0) return original;
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        writer.Write(original.SourceSha256);
        writer.Write(originalCatalogue ?? "");
        writer.Write(changedOwners.Count);
        foreach (var owner in changedOwners) writer.Write(owner);
        writer.Flush();
        return new(Sha(bytes.ToArray()), rows);
    }
}

internal static class DriverIndustryRuntimeSource98
{
    internal const uint Tag = 0x6d494e44;
    internal const string CatalogueName = "driver-industry-runtime98.json.gz";
    private const string CatalogueSha = "fc46e6f3952b5375951ffe3f3130cbd2a1836a06dd47a2fe60c4df36d2cd11c9";
    private static readonly JsonDocument EmptyPlacedProperties = JsonDocument.Parse("{}");

    // Keep the legacy positive OBS byte-offset namespace for installed owners.
    // Fresh keys use their actual bank and Actor ID, independent of record order and name length.
    internal static int ActorOffset(NativeDomainKey93 key)
    {
        if (key.Id >= 0x40000000u) throw new InvalidDataException("Compound industry Actor ID cannot be represented in the runtime owner key.");
        return key.Member switch
        {
            "route/mapfile.obs" => -1 - checked((int)(key.Id << 1)),
            "session/profile.obs" => -2 - checked((int)(key.Id << 1)),
            _ => throw new InvalidDataException("Unknown compound industry OBS bank.")
        };
    }

    internal static string MapKey(NativeDomainKey93 key) => "route:" + ActorOffset(key).ToString(CultureInfo.InvariantCulture);

    internal static (NativeIndustrySource83 Industries, NativeIndustrySource83 Portals) ForScene(
        SceneAssets assets, AuthoredRouteData? track = null)
    {
        string map = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
        var industries = NativeIndustrySource83.Load(map);
        var portals = NativeIndustrySource83.LoadPortals(map);
        if (assets.NativeRemainingPlan93 is not { } plan ||
            !plan.Source.Obs.Actors.Values.Concat(plan.Source.Obs.OriginalActors.Values).Any(actor => actor.Tag == Tag))
            return (industries, portals);
        return Merge(industries, portals, plan.Source, track ?? assets.AuthoredRoute ??
            throw new InvalidDataException("Edited industry restore has no composed native track."), assets.AssetsDir);
    }

    internal static (NativeIndustrySource83 Industries, NativeIndustrySource83 Portals) Merge(
        NativeIndustrySource83 industries, NativeIndustrySource83 portals, NativeDomainBundle93 bundle,
        AuthoredRouteData track, string assetsDirectory)
    {
        return Merge(industries, portals, bundle.Obs, bundle.TrackLayers, track, assetsDirectory);
    }

    internal static (NativeIndustrySource83 Industries, NativeIndustrySource83 Portals) Merge(
        NativeIndustrySource83 industries, NativeIndustrySource83 portals, NativeObsPopulation93 source,
        IReadOnlyDictionary<uint, byte> trackLayers, AuthoredRouteData track, string assetsDirectory)
    {
        var installed = new Dictionary<NativeDomainKey93, NativeObsActor93>();
        var fresh = new List<NativeObsActor93>();
        foreach (var actor in source.Actors.Values.Where(a => a.Tag == Tag)
                     .OrderBy(a => a.Key.Member, StringComparer.Ordinal).ThenBy(a => a.Key.Id))
        {
            if (source.TryOriginalLayerMergeActor98(actor, out var prior)) installed.Add(prior.Key, actor);
            else fresh.Add(actor);
        }
        var industrialRows = new List<NativeIndustrySource83.Industry>();
        var portalRows = new List<NativeIndustrySource83.Industry>();
        var industrialChanges = new List<string>();
        var portalChanges = new List<string>();
        var handles = new HashSet<uint>();
        AddInstalled(industries, industrialRows, industrialChanges);
        AddInstalled(portals, portalRows, portalChanges);

        if (fresh.Count != 0)
        {
            byte[] payload = ReadCatalogue(assetsDirectory);
            if (!Convert.ToHexString(SHA256.HashData(payload)).Equals(CatalogueSha, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Original placed industry runtime config changed.");
            using var decoded = new GZipStream(new MemoryStream(payload, writable: false), CompressionMode.Decompress);
            using var doc = JsonDocument.Parse(decoded);
            if (doc.RootElement.GetProperty("schema").GetString() != "driver-industry-runtime/1")
                throw new InvalidDataException("Unknown original industry runtime catalogue.");
            var catalogue = doc.RootElement.GetProperty("assets");
            foreach (var actor in fresh)
            {
                if (!catalogue.TryGetProperty(actor.Resource.ToString(), out var asset))
                    throw new InvalidDataException("Fresh industry has no original runtime source: " + actor.Resource);
                var row = ReadFresh(actor, asset, trackLayers, track, handles);
                bool portal = row.ClassName == "PortalTunnel";
                (portal ? portalRows : industrialRows).Add(row);
                (portal ? portalChanges : industrialChanges).Add(Identity(actor, row));
            }
        }

        return (NativeIndustrySource83.Edited98(industries, industrialRows, industrialChanges, fresh.Count == 0 ? null : CatalogueSha),
            NativeIndustrySource83.Edited98(portals, portalRows, portalChanges, fresh.Count == 0 ? null : CatalogueSha));

        void AddInstalled(NativeIndustrySource83 original, List<NativeIndustrySource83.Industry> rows, List<string> changes)
        {
            foreach (var row in original.Industries)
            {
                var key = new NativeDomainKey93("route/mapfile.obs", checked((uint)row.RecordId));
                var originalTracks = row.AllTracks922.ToArray();
                var originalHandles = originalTracks.SelectMany(t => t.Handles).ToArray();
                if (!source.OriginalActors.TryGetValue(key, out var prior) || prior.Tag != Tag ||
                    NativeDomainBytes93.Kuid(prior.Resource) != row.Kuid ||
                    GlobalPose(prior) != row.Position || Yaw(prior) != row.Rotation ||
                    !originalHandles.SequenceEqual(NativeObsPopulation93.CompositeMergeTrackIds98(prior)))
                    throw new InvalidDataException("Installed industry source has a foreign original actor: " + row.RecordId);
                if (!installed.TryGetValue(key, out var live))
                {
                    changes.Add("retired:" + row.RecordOffset.ToString(CultureInfo.InvariantCulture));
                    continue;
                }
                var trackIds = NativeObsPopulation93.CompositeMergeTrackIds98(live);
                if (!originalHandles.SequenceEqual(trackIds))
                    throw new InvalidDataException("Installed industry carried span membership changed: " + live.Key);
                foreach (uint handle in trackIds)
                {
                    if (!track.SerializedLinks98.ContainsKey(handle) || !handles.Add(handle))
                        throw new InvalidDataException("Installed industry carries a missing or shared span: " + live.Key);
                }
                var currentTracks = originalTracks.Select(t => RebindInstalledTrack(t, track)).ToArray();
                if (live.Position == prior.Position && live.YawBits == prior.YawBits && live.Name == prior.Name &&
                    currentTracks.SequenceEqual(originalTracks))
                {
                    rows.Add(row);
                    continue;
                }
                var updated = row with { Name = live.Name != prior.Name ? live.Name : row.Name,
                    Position = live.Position == prior.Position ? row.Position : GlobalPose(live),
                    Rotation = live.YawBits == prior.YawBits ? row.Rotation : Yaw(live),
                    Knots = currentTracks[0].Knots, Tracks922 = Array.AsReadOnly(currentTracks) };
                rows.Add(updated);
                changes.Add(Identity(live, updated));
            }
        }
    }

    private static NativeIndustrySource83.Track922 RebindInstalledTrack(NativeIndustrySource83.Track922 before,
        AuthoredRouteData track)
    {
        var links = before.Handles.Select(handle => track.SerializedLinks98[handle]).ToArray();
        if (links.Select((link, index) => link.IsDetached98 ||
            (link.Start == before.Knots[index] && link.End == before.Knots[index + 1]) ||
            (link.End == before.Knots[index] && link.Start == before.Knots[index + 1])).All(matches => matches))
            return before;
        var knots = new uint[links.Length + 1];
        var first = links[0];
        if (first.IsDetached98 || links.Any(link => link.IsDetached98))
            throw new InvalidDataException("Edited industry track cannot infer a live chain across a detached stretch.");
        if (links.Length > 1)
        {
            var next = links[1];
            bool sharesStart = next.Start == first.Start || next.End == first.Start;
            bool sharesEnd = next.Start == first.End || next.End == first.End;
            if (sharesStart == sharesEnd) throw new InvalidDataException("Edited industry track lost its original ordered chain.");
            knots[0] = sharesStart ? first.End : first.Start;
        }
        else if (first.Start == before.Knots[0] || first.End == before.Knots[1]) knots[0] = first.Start;
        else if (first.End == before.Knots[0] || first.Start == before.Knots[1]) knots[0] = first.End;
        else throw new InvalidDataException("Edited single-span industry track lost both original endpoints.");
        for (int index = 0; index < links.Length; index++)
        {
            var edge = links[index];
            if (edge.Start == knots[index]) knots[index + 1] = edge.End;
            else if (edge.End == knots[index]) knots[index + 1] = edge.Start;
            else throw new InvalidDataException("Edited industry track lost adjacent carried endpoints.");
        }
        return before with { Knots = knots };
    }

    private static byte[] ReadCatalogue(string assetsDirectory)
    {
        // The separately authenticated builtin scene can be nested under the
        // same resource root as its portable catalogue.
        for (DirectoryInfo? directory = new(assetsDirectory); directory is not null; directory = directory.Parent)
        {
            string path = Path.Combine(directory.FullName, "catalog", CatalogueName);
            if (File.Exists(path)) return File.ReadAllBytes(path);
        }
        throw new FileNotFoundException("Original placed industry runtime catalogue is unavailable.", CatalogueName);
    }

    private static NativeSpatialPosition Pose(NativeObsActor93 actor) => new(actor.Position.SectorX, actor.Position.SectorY,
        actor.Position.X, actor.Position.Y, actor.Position.Z);
    private static NativeSpatialPosition GlobalPose(NativeObsActor93 actor) => new(0, 0,
        actor.Position.SectorX * 720f + actor.Position.X, actor.Position.SectorY * 720f + actor.Position.Y, actor.Position.Z);
    private static float Yaw(NativeObsActor93 actor) => BitConverter.UInt32BitsToSingle(actor.YawBits);

    private static string Identity(NativeObsActor93 actor, NativeIndustrySource83.Industry row)
    {
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        writer.Write(actor.Key.Member);
        writer.Write(actor.Key.Id);
        writer.Write(row.RecordOffset);
        writer.Write(row.Kuid);
        writer.Write(row.Name);
        writer.Write(row.Position.SectorX);
        writer.Write(row.Position.SectorY);
        writer.Write(row.Position.X);
        writer.Write(row.Position.Y);
        writer.Write(row.Position.Z);
        writer.Write(row.Rotation);
        var tracks = row.AllTracks922.ToArray();
        writer.Write(tracks.Length);
        foreach (var track in tracks)
        {
            writer.Write(track.Index);
            writer.Write(track.Name);
            writer.Write(track.Handles.Length);
            foreach (uint handle in track.Handles) writer.Write(handle);
            writer.Write(track.Knots.Length);
            foreach (uint knot in track.Knots) writer.Write(knot);
        }
        writer.Flush();
        return NativeDomainBytes93.Hash(bytes.ToArray());
    }

    internal static NativeIndustrySource83.Industry ReadFresh(NativeObsActor93 actor, JsonElement asset,
        IReadOnlyDictionary<uint, byte> layers, AuthoredRouteData track, HashSet<uint> claimed)
    {
        var config = asset.GetProperty("config");
        string cls = config.GetProperty("class").GetString()!;
        if (cls != "PortalTunnel" && !IndustryPolicies922.HasSourcePolicy(cls))
            throw new InvalidDataException("Fresh industry has no original script policy: " + cls);
        var meshAttachments = asset.GetProperty("attachments").EnumerateObject().ToDictionary(a => a.Name,
            a => new NativeIndustrySource83.Attachment(a.Name, ReadFloats(a.Value, "localPosition", 3),
                ReadFloats(a.Value, "localOrientation", 9)), StringComparer.Ordinal);
        var definitions = config.GetProperty("attached-track").EnumerateObject().ToArray();
        if (definitions.Length != 1) throw new InvalidDataException("Fresh industry has a different track layout.");
        var definition = definitions[0];
        var vertices = definition.Value.GetProperty("vertices");
        int count = vertices.EnumerateObject().Count();
        for (int index = 0; index < count; index++)
            if (!meshAttachments.ContainsKey(vertices.GetProperty(index.ToString(CultureInfo.InvariantCulture)).GetString()!))
                throw new InvalidDataException("Fresh industry's actual mesh has no declared rail attachment.");

        var authored = asset.GetProperty("spans");
        var (spans, obsKnots) = SurveyorCompositeObs98.ReadOwners(actor.Record.Capture(), actor.Resource, allowIndustryIncidence98: true);
        if (actor.Tag != Tag || actor.Name.Length == 0 || obsKnots.Count != count || spans.Length != authored.GetArrayLength() ||
            spans.Length + 1 != count || !float.IsFinite(Yaw(actor)))
            throw new InvalidDataException("Fresh industry OBS owner disagrees with its original shape: " + actor.Key);
        var knots = Enumerable.Repeat(uint.MaxValue, count).ToArray();
        for (int i = 0; i < spans.Length; i++)
        {
            uint handle = spans[i];
            var span = authored[i];
            var resource = span.GetProperty("resource");
            string wire = $"{unchecked((int)resource[0].GetUInt32())}:{resource[1].GetUInt32()}";
            if (!layers.TryGetValue(handle, out byte layer) || layer != actor.Layer ||
                !track.Links.TryGetValue(handle, out var link) || link.Kind != "tSkt" || link.IsDetached98 ||
                link.Kuid != wire || link.Flags != span.GetProperty("flags").GetUInt32() || !claimed.Add(handle))
                throw new InvalidDataException("Fresh industry has a mismatched or shared carried span: " + actor.Key);
            SetNode(span.GetProperty("start").GetInt32(), link.Start);
            SetNode(span.GetProperty("end").GetInt32(), link.End);
        }
        if (knots.Any(id => id == uint.MaxValue) || knots.Distinct().Count() != count)
            throw new InvalidDataException("Fresh industry track has missing or aliased vertices: " + actor.Key);

        var ownTrack = new NativeIndustrySource83.Track922(0, definition.Name, spans, knots);
        var triggers = config.GetProperty("attached-trigger").EnumerateObject().Select(trigger =>
        {
            string attachment = trigger.Value.GetProperty("att").GetString()!;
            var radiusValue = trigger.Value.GetProperty("radius");
            float radius = (radiusValue.ValueKind == JsonValueKind.Array ? radiusValue[0] : radiusValue).GetSingle();
            if (!meshAttachments.ContainsKey(attachment) || !float.IsFinite(radius) || radius < 0)
                throw new InvalidDataException("Fresh industry trigger has no original mesh attachment or radius.");
            return new NativeIndustrySource83.Trigger(trigger.Name, attachment, radius);
        }).ToArray();
        // ReadOwners authenticated the original empty placed DNIm property trailer.
        return new(checked((int)actor.Key.Id), ActorOffset(actor.Key), NativeDomainBytes93.Kuid(actor.Resource), cls,
            actor.Name, Pose(actor), Yaw(actor), ownTrack.Name, spans, knots, meshAttachments, triggers,
            EmptyPlacedProperties.RootElement, config.Clone()) { Tracks922 = Array.AsReadOnly(new[] { ownTrack }) };

        void SetNode(int slot, uint id)
        {
            if (slot < 0 || slot >= knots.Length || !track.Knots.ContainsKey(id) ||
                (knots[slot] != uint.MaxValue && knots[slot] != id))
                throw new InvalidDataException("Fresh industry's TRK endpoints disagree with the ordered mesh chain: " + actor.Key);
            knots[slot] = id;
        }
    }

    private static float[] ReadFloats(JsonElement element, string field, int count)
    {
        var values = element.GetProperty(field).EnumerateArray().Select(v => v.GetSingle()).ToArray();
        if (values.Length != count || values.Any(v => !float.IsFinite(v)))
            throw new InvalidDataException("Original fresh industry attachment transform is malformed.");
        return values;
    }
}

public sealed partial class TrainSim
{
    internal void BindEditedIndustrySources98(SceneAssets assets, AuthoredRouteData track, string mapDirectory)
    {
        if (assets.NativeRemainingPlan93 is not { } plan ||
            !plan.Source.Obs.Actors.Values.Concat(plan.Source.Obs.OriginalActors.Values).Any(a => a.Tag == DriverIndustryRuntimeSource98.Tag))
            return;
        if (SourceTrackGraph is not null)
            throw new InvalidOperationException("Bind edited industry owners before the track-line graph.");
        var installed = IndustrySource83 ?? NativeIndustrySource83.Load(mapDirectory);
        var portals = PortalSource83 ?? NativeIndustrySource83.LoadPortals(mapDirectory);
        (IndustrySource83, PortalSource83) = DriverIndustryRuntimeSource98.Merge(installed, portals, plan.Source, track, assets.AssetsDir);
    }
}
#endif
