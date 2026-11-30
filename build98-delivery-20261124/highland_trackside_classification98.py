"""Bind the admitted Highland source asset names and original buffer-speed tag."""

add("HighlandTracksideClassification98.cs")

edit("NativeAuthoredClassification.cs",
    '''        var table = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));''',
    '''        return LoadVerified98(File.ReadAllBytes(path));
    }

    internal static Func<string, IReadOnlyList<string>> LoadVerified98(byte[] bytes)
    {
        var table = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        using var doc = JsonDocument.Parse(bytes);''')

edit("NativeNormalSession.cs",
    '''        var original = AuthoredAssetMeshes.Load(mapDir);
        if (assets.MapId == NorthbayFreeDrive98.MapId)''',
    '''        if (assets.MapId == HighlandCompoundDriver98.Map)
            return HighlandTracksideClassification98.Load(assets, mapDir);
        var original = AuthoredAssetMeshes.Load(mapDir);
        if (assets.MapId == NorthbayFreeDrive98.MapId)''')

edit("NativeNormalSession.cs",
    '''        if (assets.MapId == NorthbayFreeDrive98.MapId)
            assembled.Services.BufferSpeed98 = id =>''',
    '''        if (assets.MapId is NorthbayFreeDrive98.MapId or HighlandCompoundDriver98.Map)
            assembled.Services.BufferSpeed98 = id =>''')
