namespace TrainzLab.Engine;

public static class SessionNavigationCoordinates93
{
    public static SessionNavigationLocation93? ResolveMapTarget(string key, NativeMapObjectIdentityMap? ledger)
    {
        if (string.IsNullOrWhiteSpace(key) || ledger is null) return null;
        bool signal = key.StartsWith("signal:", StringComparison.Ordinal);
        if (!signal && !key.StartsWith("route:", StringComparison.Ordinal)) return null;
        string id = key[(signal ? 7 : 6)..];
        if (!ledger.TryEntry(id, out var entry)) return null;
        if (signal && entry.NativeClass != "MOSignal") return null;
        return World(entry.Pose);
    }

    /// <summary>Inverse of NativeMapObjectIdentityMap.PoseFromAuthoredWorldPosition:
    /// native axes (x,y,z) map to rendered world (x,z,-y), on the 720m sector grid.</summary>
    public static SessionNavigationLocation93 World(NativeSpatialPosition position)
        => new(position.SectorX * 720d + position.X, position.Z,
            -(position.SectorY * 720d + position.Y));
}
