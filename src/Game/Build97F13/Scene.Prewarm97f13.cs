namespace TrainzLab.Engine;

/// <summary>build97-fix13: the per-KUID cab interior cache for the cab prewarm.</summary>
public sealed partial class Scene
{
    internal bool CabBuilt97f13(string interiorKuid) => _cabInteriors.ContainsKey(interiorKuid);

    /// <summary>Builds and caches an interior exactly as <see cref="CabFor"/> does, ahead of the first cab entry. It does
    /// not write CabFor's "CAB87 ENTRY ATTEMPT" crash breadcrumb (stderr), because no camera is entering the cab here; the
    /// real entry still writes it when it selects this interior.</summary>
    internal CabInterior? PrewarmCab97f13(string interiorKuid)
    {
        if (_cabInteriors.TryGetValue(interiorKuid, out CabInterior? built)) return built;
        if (Cabs?.CatalogueFor(interiorKuid) is not { } data) return null;
        CabCrashDiagnostics87.Phase("cab-prewarm97f13");
        using (new LoadTiming("cab interior prewarm " + interiorKuid))
            built = CabInterior.Build(data, Materials, GetConsistMesh, Assets.Meshes, Assets.AssetsDir);
        _cabInteriors[interiorKuid] = built;
        return built;
    }
}
