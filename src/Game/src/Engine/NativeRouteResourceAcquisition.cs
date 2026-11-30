using TrainzLab.Assets;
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
            .Where(r => (r.GetProperty("tag").GetString() is "rCbo" or "bOtt") &&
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
        }
        if (result.Count != records.Count)
            throw new InvalidDataException("An authored scenery-track owner was not initialized.");
#if TRAINZLAB_SURVEYOR_90S1
        if (assets.NativeRemainingPlan93 is { } added)
            result.AddRange(added.Scenery.DriverIndustryOwners98);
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
