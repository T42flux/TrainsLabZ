"""Join the exact older Highland trigger inputs and configured rail-end speed."""

edit("ClassicTrackNavigation98.cs",
     '    internal const string OlderHighlandSha = "48ad5ecc3a54b56fe660f11ed8c6ac4c6cfd81b6aaa2b9097c50032d3156d48a";',
     '    internal const string OlderHighlandSha = "aa18815d1e573f56a4e31fa49324ecbaee767db4aba1432e42c17a74e1086d19";')
edit("NativeNormalSession.cs", '''        if (assets.MapId == NorthbayFreeDrive98.MapId)
            return new(original, NorthbayBufferSignals98.LoadBufferSpeeds(mapDir), NorthbayJunctionScene98.IsVerified(mapDir));
#if TRAINZLAB_SURVEYOR_90S1
        if (assets.NativeRemainingPlan93?.Scenery.InstalledTrackObjectMeshes98 is { Count: > 0 } installed)
            return new(kuid => installed.TryGetValue(kuid, out var files) ? files : original(kuid));
#endif
        return new(original);''', '''        if (assets.MapId == NorthbayFreeDrive98.MapId)
            return new(original, NorthbayBufferSignals98.LoadBufferSpeeds(mapDir), NorthbayJunctionScene98.IsVerified(mapDir));
        IReadOnlyDictionary<string, float>? bufferSpeeds = null;
        if (assets.MapId == ClassicTrackNavigation98.OlderHighlandMap)
        {
            const string railEnd = "-1:110007";
            if (!original(railEnd).Any(file => Path.GetFileName(file) == "rail_end_us.im"))
                throw new InvalidDataException("The original older Highland rail-end owner differs.");
            // Exact Classic buffer-speed from the source MOSignal config.
            bufferSpeeds = new Dictionary<string, float>(StringComparer.Ordinal) { [railEnd] = 3f };
        }
#if TRAINZLAB_SURVEYOR_90S1
        if (assets.NativeRemainingPlan93?.Scenery.InstalledTrackObjectMeshes98 is { Count: > 0 } installed)
            return new(kuid => installed.TryGetValue(kuid, out var files) ? files : original(kuid), bufferSpeeds);
#endif
        return new(original, bufferSpeeds);''')
