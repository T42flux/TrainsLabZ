using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>A real retained shape reference over a scene's loaded spline asset.
///
/// Readiness is the actual condition, not a flag someone set: the reference is Loaded
/// only when every mesh the asset config names is present in the scene's loaded mesh
/// table. A spline asset whose meshes are missing is not ready, and saying otherwise is
/// exactly the "guessed ready resource" the rules forbid.</summary>
public sealed class SceneSplineShapeReference : INativeRouteShapeReference
{
    private readonly IReadOnlyList<MeshData> meshes;
    public SceneSplineShapeReference(string kuid,SplineAssetInfo asset,IReadOnlyList<MeshData> sceneMeshes)
    {
        Kuid=kuid;Asset=asset;
        var found=new List<MeshData>();
        // A spline asset names its meshes by index into the scene's mesh table.
        foreach(var mesh in asset.Meshes)
            if(mesh.MeshId>=0&&mesh.MeshId<sceneMeshes.Count)found.Add(sceneMeshes[mesh.MeshId]);
        meshes=found;
    }
    public string Kuid { get; }
    public SplineAssetInfo Asset { get; }
    public IReadOnlyList<MeshData> Meshes => meshes;
    public int References { get; private set; }
    /// <summary>Every mesh the asset names must be present. Fewer is not ready.</summary>
    public bool Loaded => Asset.Meshes.Count>0&&meshes.Count==Asset.Meshes.Count;
    public void Retain()=>References++;
    public void Release(){if(References>0)References--;}
}

/// <summary>What an acquisition pass actually achieved.</summary>
public sealed record NativeRouteResourceAcquisitionReport(
    int Links,int Acquired,int Unacquired,IReadOnlyList<string> MissingKuids)
{
    public bool Complete=>Unacquired==0;
}

/// <summary>Initialize the TrackStretch +0xc0 owning scenery objects, not the
/// spline definitions at +0xa8. Original captured owners are MOTurntable and
/// MOCrossing instances; ordinary track/road stretches have a valid null owner.
/// A new ready resource per link incorrectly makes every ordinary neighbour
/// incompatible and turns its native cubic into a straight chord.
/// The owning object is shared by its exact authored member handles. Shape
/// readiness is supplied by that object's loaded placed meshes, never by a
/// neighbouring same-KUID spline or by a fabricated ready bit.</summary>
public static class NativeRouteResourceAcquisition
{
    private sealed class PlacedShapeReference(IReadOnlyList<int> meshIds, SceneAssets assets)
        : INativeRouteShapeReference
    {
        private int references;
        public bool Loaded => meshIds.Count > 0 && meshIds.All(id => id >= 0 && id < assets.Meshes.Count);
        public void Retain() => references++;
        public void Release() { if (references > 0) references--; }
    }

    /// <summary>Source instance identity and ordered member handles. No native
    /// pointer, selected branch, coefficients or generated edge ID is stored.</summary>
    public sealed record SceneOwner(string Tag, int Offset, string Kuid,
        IReadOnlyList<uint> Handles, IReadOnlyList<int> Placements)
    {
        public string Bank98 { get; init; } = "route";
        internal IReadOnlyList<int>? ModelMeshIds98 { get; init; }
    }

    private sealed record SourceOwners925(IReadOnlyList<SceneOwner> Rows);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SceneAssets,SourceOwners925> SourceRows925=new();
    public static IReadOnlyList<SceneOwner> ReadSceneOwners(SceneAssets assets)
    {
#if TRAINZLAB_SURVEYOR_90S1
        if (!PreparedGeometry97f11.IsImmutableDriver(assets)) return ReadSceneOwnersCold925(assets);
#endif
        // These are immutable admitted source-record identities, not resource
        // readiness/refcounts or branch state. Each acquisition still creates
        // its own live wrappers and checks actual placed-mesh readiness.
        return SourceRows925.GetValue(assets,static a=>new(ReadSceneOwnersCold925(a))).Rows;
    }
    private static IReadOnlyList<SceneOwner> ReadSceneOwnersCold925(SceneAssets assets)
    {
        string dir = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
        byte[] sceneryBytes=NativeEffectiveMetadata93.Read(assets,dir,"source_scenery.json");
        using var scenery = JsonDocument.Parse(sceneryBytes);
        using var attachments = JsonDocument.Parse(NativeEffectiveMetadata93.Read(assets,dir,"source_attachments.json"));
        using var crossings = JsonDocument.Parse(NativeEffectiveMetadata93.Read(assets,dir,"crossing_data.json"));
        string Bank(JsonElement row) => row.TryGetProperty("bank", out var bank) && bank.GetString() == "session" ||
            row.TryGetProperty("native_source_member", out var member) && member.GetString() == "session/profile.obs"
                ? "session" : "route";
        var records = scenery.RootElement.GetProperty("records").EnumerateArray()
            .Where(r => (r.GetProperty("tag").GetString() is "rCbo" or "bOtt" or "TXFm") &&
                !(r.TryGetProperty("native_fixed_track_fresh98", out var fresh) && fresh.ValueKind == JsonValueKind.True) &&
                !HighlandCompoundDriver98.IsDormantTable(assets,r,sceneryBytes))
            .ToDictionary(r => (Bank(r), r.GetProperty("tag").GetString()!, r.GetProperty("recordOffset").GetInt32()));
        var result = new List<SceneOwner>();
        var sourceCrossings = attachments.RootElement.GetProperty("instances").EnumerateArray()
            .Where(r => r.GetProperty("tag").GetString() == "rCbo").ToArray();
        var crossingRows = crossings.RootElement.GetProperty("instances").EnumerateArray().ToArray();
        if (sourceCrossings.Length != crossingRows.Length)
            throw new InvalidDataException("Crossing owner source order/count differs from the attachment export.");
        for (int i = 0; i < sourceCrossings.Length; i++)
        {
            var source = sourceCrossings[i]; var crossing = crossingRows[i];
            string kuid = source.GetProperty("kuid").GetString()!;
            if (crossing.GetProperty("kuid").GetString() != kuid)
                throw new InvalidDataException("Crossing owner source KUID/order differs.");
            var p = source.GetProperty("resolvedPosition"); var q = crossing.GetProperty("pos_gl");
            for (int axis = 0; axis < 3; axis++)
                if (Math.Abs(p[axis].GetDouble() - q[axis].GetDouble()) > .002)
                    throw new InvalidDataException("Crossing owner source position/order differs.");
            Add(Bank(source), "rCbo", source.GetProperty("recordOffset").GetInt32(), kuid,
                crossing.GetProperty("attached").EnumerateArray().Select(r => r.GetProperty("handle").GetUInt32()).ToArray());
        }
        string specialPath = Path.Combine(dir, "special_records.json");
        if (assets.NativeRemainingPlan93 is{}plan93 ? plan93.Scenery.DocumentHashes.ContainsKey("special_records.json") : File.Exists(specialPath))
        {
            using var special = JsonDocument.Parse(NativeEffectiveMetadata93.Read(assets,dir,"special_records.json"));
            foreach (var table in special.RootElement.EnumerateArray().Where(r =>
                r.GetProperty("classification").GetString() == "turntable"))
                Add(Bank(table), "bOtt", table.GetProperty("offset").GetInt32(), table.GetProperty("kuid").GetString()!,
                    table.GetProperty("outlets").EnumerateArray().Select(r => r.GetProperty("handle").GetUInt32()).ToArray());
            var fixedTracks = special.RootElement.EnumerateArray()
                .Where(r => r.GetProperty("classification").GetString() == "fixedtrack").ToArray();
            if (fixedTracks.Length > 0)
            {
                const string member = "route/mapfile.obs";
                var authored = assets.AuthoredRoute ??
                    throw new InvalidDataException("Fixed track has no saved TRK authority.");
                var actors = assets.NativeRemainingPlan93 is { } current
                    ? current.Source.Obs.Actors
                    : NativeObsPopulation93.ReadBank93(member,
                        File.ReadAllBytes(Path.Combine(dir, "native-source", "route", "mapfile.obs")))
                        .ToDictionary(actor => actor.Key);
                var seen = new HashSet<NativeDomainKey93>();
                foreach (var track in fixedTracks)
                {
                    var key = new NativeDomainKey93(member, track.GetProperty("recordId").GetUInt32());
                    if (Bank(track) != "route" || !seen.Add(key) || !actors.TryGetValue(key, out var actor) ||
                        !records.TryGetValue(("route", "TXFm", actor.IdOffset + 4), out var ledger) ||
                        ledger.GetProperty("sourceKuid").GetString() != actor.Resource.ToString())
                        throw new InvalidDataException("Fixed track has no unique matching original route actor: " + key);
                    var handles = ValidateFixedTrackOwner98(actor, track, authored.Links);
                    Add("route", "TXFm", actor.IdOffset + 4, NativeDomainBytes93.Kuid(actor.Resource), handles);
                }
            }
        }
        if (result.Count != records.Count)
            throw new InvalidDataException("An authored scenery-track owner was not initialized.");
#if TRAINZLAB_SURVEYOR_90S1
        if (assets.NativeRemainingPlan93 is { } added)
            result.AddRange(added.Scenery.DriverOtherCompoundOwners98);
#endif
        return result;

        void Add(string bank, string tag, int offset, string kuid, uint[] handles)
        {
            if (!records.TryGetValue((bank, tag, offset), out var record) || record.GetProperty("kuid").GetString() != kuid)
                throw new InvalidDataException("Scenery-track owner source identity differs.");
            if (handles.Length == 0 || handles.Distinct().Count() != handles.Length)
                throw new InvalidDataException("Scenery-track owner has empty/duplicate source membership.");
            int[] placements = tag == "bOtt" && bank == "route" &&
                assets.HighlandTurntableVisuals98?.PlacementsByOwner.TryGetValue(offset, out var admitted) == true
                ? admitted : record.GetProperty("placementIndices").EnumerateArray().Select(r => r.GetInt32()).ToArray();
            result.Add(new(tag, offset, kuid, handles, placements) { Bank98 = bank });
        }
    }

    // ANG1 MOFixedTrack type slot 0x4dfcb8 writes TXFm. Its version-zero
    // compound body ends immediately after the ordered knot-use table.
    internal static uint[] ValidateFixedTrackOwner98(NativeObsActor93 actor, JsonElement row,
        IReadOnlyDictionary<uint, AuthoredRouteLink> links)
    {
        if (actor.Tag != 0x6d465854 || row.GetProperty("tag").GetString() != "TXFm" ||
            row.GetProperty("offset").GetInt32() != actor.IdOffset + 4 ||
            row.GetProperty("recordId").GetUInt32() != actor.Key.Id ||
            row.GetProperty("sourceKuid").GetString() != actor.Resource.ToString() ||
            row.GetProperty("kuid").GetString() != NativeDomainBytes93.Kuid(actor.Resource))
            throw new InvalidDataException("Fixed track source identity differs: " + actor.Key);

        var (expectedOutlets, expectedKnots) = ReadFixedTrackOwner98(actor, links);
        var outlets = row.GetProperty("outlets");
        var knots = row.GetProperty("knotStates");
        if (outlets.GetArrayLength() != expectedOutlets.Length || knots.GetArrayLength() != expectedKnots.Length)
            throw new InvalidDataException("Fixed track compound extent or metadata differs: " + actor.Key);
        for (int i = 0; i < expectedOutlets.Length; i++)
        {
            var outlet = outlets[i];
            if (outlet.GetProperty("handle").GetUInt32() != expectedOutlets[i].Handle ||
                !Words(outlet.GetProperty("knots")).SequenceEqual(expectedOutlets[i].Knots))
                throw new InvalidDataException("Fixed track outlet differs from the saved TRK: " + actor.Key);
        }
        for (int i = 0; i < expectedKnots.Length; i++)
            if (!Words(knots[i]).SequenceEqual(expectedKnots[i]))
                throw new InvalidDataException("Fixed track knot-use metadata differs: " + actor.Key);
        return expectedOutlets.Select(outlet => outlet.Handle).ToArray();

        static IEnumerable<uint> Words(JsonElement array) => array.EnumerateArray().Select(word => word.GetUInt32());
    }

    internal sealed record FixedTrackOutlet98(uint Handle, uint[] Knots);

    internal static (FixedTrackOutlet98[] Outlets, uint[][] KnotStates) ReadFixedTrackOwner98(
        NativeObsActor93 actor, IReadOnlyDictionary<uint, AuthoredRouteLink> links)
    {
        if (actor.Tag != 0x6d465854)
            throw new InvalidDataException("Expected an original fixed-track actor: " + actor.Key);
        byte[] frame = actor.Record.Capture();
        int nameLengthAt = checked(actor.LayerRecordOffset93 + 1);
        int nameLength = NativeBytes.Size(NativeBytes.U32(frame, nameLengthAt), frame.Length);
        int subclass = checked(nameLengthAt + 4 + nameLength);
        if (NativeBytes.U32(frame, subclass) != 0)
            throw new InvalidDataException("Unknown fixed track source version: " + actor.Key);
        int cursor = subclass + 4;
        var nodes = ArrayWords(4);
        var handles = ArrayWords(4);
        var knots = ArrayWords(8);
        if (cursor != frame.Length || handles.Length == 0 || handles.Distinct().Count() != handles.Length ||
            nodes.Length != 2 * handles.Length)
            throw new InvalidDataException("Fixed track compound extent differs: " + actor.Key);

        var uses = new int[knots.Length / 2];
        var distinct = new HashSet<uint>();
        var knotStates = new uint[uses.Length][];
        for (int i = 0; i < uses.Length; i++)
        {
            if (!distinct.Add(knots[2 * i]))
                throw new InvalidDataException("Repeated fixed track knot: " + actor.Key);
            knotStates[i] = [knots[2 * i], knots[2 * i + 1]];
        }
        var outlets = new FixedTrackOutlet98[handles.Length];
        for (int i = 0; i < handles.Length; i++)
        {
            uint a = nodes[2 * i], b = nodes[2 * i + 1];
            uint id = handles[i];
            if (a >= uses.Length || b >= uses.Length || !links.TryGetValue(id, out var link) ||
                link.Kind != "tSkt" || link.Start != knots[2 * a] || link.End != knots[2 * b])
                throw new InvalidDataException("Fixed track outlet differs from the saved TRK: " + actor.Key);
            outlets[i] = new(id, [link.Start, link.End]);
            uses[a]++;
            uses[b]++;
        }
        for (int i = 0; i < uses.Length; i++)
            if (uses[i] == 0 || uses[i] != knots[2 * i + 1])
                throw new InvalidDataException("Fixed track knot-use count differs: " + actor.Key);
        return (outlets, knotStates);

        uint[] ArrayWords(int stride)
        {
            int count = NativeBytes.Size(NativeBytes.U32(frame, cursor), (frame.Length - cursor - 4) / stride);
            cursor += 4;
            int words = checked(count * (stride / 4));
            var values = new uint[words];
            for (int i = 0; i < words; i++, cursor += 4)
                values[i] = NativeBytes.U32(frame, cursor);
            return values;
        }
    }

    public static NativeRouteResourceAcquisitionReport Initialize(
        NativeRouteResourceOwner owner, SceneAssets assets)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(assets);
        return InitializeSurveyorOwners98(owner, assets, ReadSceneOwners(assets));
    }

    internal static NativeRouteResourceAcquisitionReport InitializeSurveyorOwners98(
        NativeRouteResourceOwner owner, SceneAssets assets, IReadOnlyList<SceneOwner> sceneOwners)
    {
        var missing=new List<string>();
        var owned = new HashSet<uint>();
        foreach (var record in sceneOwners)
        {
            foreach (uint handle in record.Handles)
                if (!owner.Source.Links.ContainsKey(handle) || !owned.Add(handle))
                    throw new InvalidDataException("Scenery-track owner has foreign/duplicate source handle.");
            var meshes = record.ModelMeshIds98 ?? record.Placements.Select(index =>
                (uint)index < (uint)assets.Placements.Count ? assets.Placements[index].MeshId : -1).ToArray();
            var shape = new PlacedShapeReference(meshes, assets);
            if (!shape.Loaded) { missing.Add(record.Kuid); continue; }
            string ownerPath = record.Bank98 == "session" ? assets.MapId + "/session" : assets.MapId;
            var asset = new NativeRouteResourceAsset(IdentityOf($"{ownerPath}/{record.Tag}/{record.Offset}/{record.Kuid}"),
                () => { shape.Retain(); return shape; }, () => shape);
            foreach (uint handle in record.Handles)
                if (!owner[handle].AssignReference(asset, () => null)) missing.Add(record.Kuid);
            // +0xc4 is a separate named track-spec record, not the object's
            // cached shape at +0x340. The port comparator consumes only the
            // latter; do not publish the wrong reference into +0xc4.
        }
        foreach (uint handle in owner.Source.Links.Keys)
            if (!owned.Contains(handle)) owner[handle].Remove(null, null);
        int acquired = owner.Source.Links.Keys.Count(h => owner[h].Initialized);
        return new(owner.Source.Links.Count, acquired, owner.Source.Links.Count - acquired, missing);
    }

    /// <summary>Stable logical identity from the map and authored scenery instance
    /// key. FNV-1a over text, never zero (the asset constructor rejects zero).</summary>
    public static ulong IdentityOf(string kuid)
    {
        ulong hash=14695981039346656037UL;
        foreach(char c in kuid){hash^=c;hash*=1099511628211UL;}
        return hash==0?1UL:hash;
    }
}
