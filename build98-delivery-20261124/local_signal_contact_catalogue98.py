"""Use the placed signal's authored mesh names in the existing native classifier."""

edit("NativeObsSceneProjection93.cs",
     """                            if (installed.MeshFiles98 is { } files)
                                trackObjectMeshes98.TryAdd(NativeDomainBytes93.Kuid(actor.Resource), files);""",
     """                            if (installed.MeshFiles98 is { } files)
                                trackObjectMeshes98.TryAdd(LocalTrackSignal98.ScriptKuid(assets, actor.Resource), files);""")

edit("NativeAuthoredClassification.cs",
     """    /// <summary>True when the authored asset carries a rail-end mesh - the buffer stop whose""",
     """#if TRAINZLAB_SURVEYOR_90S1
    internal NativeAuthoredClassification WithInstalledMeshes98(IReadOnlyDictionary<string, IReadOnlyList<string>>? installed)
        => installed is { Count: > 0 }
            ? new(kuid => installed.TryGetValue(kuid, out var files) ? files : assetMeshes(kuid), bufferSpeeds, northbayJunctions)
            : this;
#endif

    /// <summary>True when the authored asset carries a rail-end mesh - the buffer stop whose""")

edit("NativeNormalSession.cs",
     """        if (assets.MapId == HighlandCompoundDriver98.Map)
            return HighlandTracksideClassification98.Load(assets, mapDir);
        var original = AuthoredAssetMeshes.Load(mapDir);
        if (assets.MapId == NorthbayFreeDrive98.MapId)
            return new(original, NorthbayBufferSignals98.LoadBufferSpeeds(mapDir), NorthbayJunctionScene98.IsVerified(mapDir));
        var bufferSpeeds = ClassicRouteBufferData98.Load(assets, mapDir);
#if TRAINZLAB_SURVEYOR_90S1
        if (assets.NativeRemainingPlan93?.Scenery.InstalledTrackObjectMeshes98 is { Count: > 0 } installed)
            return new(kuid => installed.TryGetValue(kuid, out var files) ? files : original(kuid), bufferSpeeds);
#endif
        return new(original, bufferSpeeds);""",
     """        NativeAuthoredClassification classification;
        if (assets.MapId == HighlandCompoundDriver98.Map)
            classification = HighlandTracksideClassification98.Load(assets, mapDir);
        else
        {
            var original = AuthoredAssetMeshes.Load(mapDir);
            classification = assets.MapId == NorthbayFreeDrive98.MapId
                ? new(original, NorthbayBufferSignals98.LoadBufferSpeeds(mapDir), NorthbayJunctionScene98.IsVerified(mapDir))
                : new(original, ClassicRouteBufferData98.Load(assets, mapDir));
        }
#if TRAINZLAB_SURVEYOR_90S1
        classification = classification.WithInstalledMeshes98(assets.NativeRemainingPlan93?.Scenery.InstalledTrackObjectMeshes98);
#endif
        return classification;""")

edit("LocalTrackside98.cs",
     """            files[index++] = file;""",
     """            if (signal is not null && Path.GetFileName(file).StartsWith("rail_end", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("A local rail-end signal requires its own buffer runtime support.");
            files[index++] = file;""")
