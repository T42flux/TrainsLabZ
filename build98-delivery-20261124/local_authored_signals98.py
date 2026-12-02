"""Admit local authored default MOSignal content through the shared Track Objects owners."""

add("LocalTrackSignal98.cs")

edit("InstalledSignals98.cs",
     """        internal IReadOnlyList<string>? MeshFiles98 { get; init; }""",
     """        internal IReadOnlyList<string>? MeshFiles98 { get; init; }
        internal TrainzLab.Assets.LocalTrackSignal98? LocalSignal98 { get; init; }""")

edit("LocalKuidAddons98.cs",
     """        var missing = localMaterials.Where(m => !textures.ContainsKey(m.Texture!)).ToList();
        foreach (string path in missing.Select(m => m.Texture!).Distinct(StringComparer.Ordinal))""",
     """        var missing = localMaterials.Where(m => !textures.ContainsKey(m.Texture!)).ToList();
#if TRAINZLAB_SURVEYOR_90S1
        LocalTrackSignal98? localSignal = null;
        if (kind == "trackside" && row.GetProperty("trackside").TryGetProperty("signal", out var definition))
        {
            localSignal = ReadLocalTrackSignal98(definition, root);
            missing.AddRange(localSignal.Lamps.Where(lamp => !textures.ContainsKey(lamp.Texture))
                .Select(lamp => new MaterialData { Id = lamp.Index, Name = name, Texture = lamp.Texture }));
        }
#endif
        foreach (string path in missing.Select(m => m.Texture!).Distinct(StringComparer.Ordinal))""")
edit("LocalKuidAddons98.cs",
     """                loaded.Trackside.Add(key, ReadLocalTrackside98(row.GetProperty("trackside"), key, name,
                    meshes.Count, localMeshes.Count));""",
     """                loaded.Trackside.Add(key, ReadLocalTrackside98(row.GetProperty("trackside"), key, name,
                    meshes.Count, localMeshes.Count, localSignal));""")

edit("LocalTrackside98.cs",
     """        string name, int meshStart, int meshCount)
    {
        float offset""",
     """        string name, int meshStart, int meshCount, LocalTrackSignal98? signal)
    {
        float offset""")
edit("LocalTrackside98.cs",
     """        // 0x48fd48 -> 0x457b0c -> 0x1b32b4. All 91 ordinary decoration factory
        // records have this MapObject4 / Actor1 / MOTrackside2 shape. The existing
        // placement writer fills the ID, pose, layer, name and track coordinate.
        const int headerBytes = 20, actor = 29, suffix = 64, coordinate = 69;
        byte[] frame = new byte[87];
        NativeBytes.U32(frame, 4, SurveyorTrackside97.Trackside2);""",
     """        // The original factory at 0x1b32b4 emits this frame for ordinary
        // MOTrackside2 and default MOSignal actors, using their distinct tags.
        // The shared placement writer fills the ID, pose, layer, and rail coordinate.
        const int headerBytes = 20, actor = 29, suffix = 64, coordinate = 69;
        byte[] frame = new byte[87];
        uint tag = signal is null ? SurveyorTrackside97.Trackside2 : SurveyorTrackside97.Signal;
        NativeBytes.U32(frame, 4, tag);""")
edit("LocalTrackside98.cs",
     """        var template = new SurveyorTracksideTemplate97(key, SurveyorTrackside97.Trackside2, name, false,""",
     """        var template = new SurveyorTracksideTemplate97(key, tag, name, false,""")
edit("LocalTrackside98.cs",
     """            ["kuid"] = SurveyorTrackside97.Wire(key), ["tag"] = "2Ost", ["assetName"] = name,""",
     """            ["kuid"] = SurveyorTrackside97.Wire(key), ["tag"] = signal is null ? "2Ost" : "bOgs",
            ["assetName"] = name,""")
edit("LocalTrackside98.cs",
     """            float speed = declaredSpeed.GetSingle();""",
     """            if (signal is not null) throw new InvalidDataException("A local signal cannot also be a speedboard.");
            float speed = declaredSpeed.GetSingle();""")
edit("LocalTrackside98.cs",
     """        return new(template, attachment, []) { MeshFiles98 = files, Speedboard98 = speedboard };""",
     """        JsonObject[] scripts = signal is null ? [] : [
            new JsonObject
            {
                ["kind"] = "signal", ["class"] = "Signal", ["fresh_mosignal98"] = true,
                ["asset"] = new JsonObject
                {
                    ["kuid"] = SurveyorTrackside97.Wire(key), ["asset_kind"] = "mosignal", ["username"] = name
                },
                ["script"] = new JsonObject
                {
                    ["library"] = "signal.gsl", ["libId"] = "50538d7025ecad98",
                    ["compiledSha256"] = "240361e544666d222e7696e5157d0ce457c8349e5ae2115b14e827896090d166"
                }
            }
        ];
        return new(template, attachment, scripts)
        {
            MeshFiles98 = files, Speedboard98 = speedboard, LocalSignal98 = signal
        };""")

edit("CompiledSignalRuntime83.cs",
     """    public static CompiledSignalConfigSet83 Load(string bridgeDir,string mapDir)""",
     """    public static CompiledSignalConfigSet83 Load(string bridgeDir, string mapDir,
        TrainzLab.Assets.SceneAssets? sceneAssets = null)""")
edit("CompiledSignalRuntime83.cs",
     """        if(byKuid.Count==0)throw new InvalidDataException("No original signal config soup is admitted.");""",
     """#if TRAINZLAB_SURVEYOR_90S1
        if (sceneAssets is not null)
            foreach (var (key, entry) in sceneAssets.LocalAddons98.Trackside)
            {
                if (entry.LocalSignal98 is not { } localSignal) continue;
                string kuid = Surveyor.ManagedS1.SurveyorTrackside97.Wire(key);
                if (byKuid.TryAdd(kuid, Parse(kuid, localSignal.Config, false, true,
                    new HashSet<int>(), new Dictionary<int, Vector3>())))
                {
                    freshDefaults.Add(kuid);
                    defaulted++;
                }
            }
#endif
        if(byKuid.Count==0)throw new InvalidDataException("No original signal config soup is admitted.");""")
edit("CompiledSignalRuntime83.cs",
     """        if (configs?.FreshDefaults98.Contains(info.Kuid) != true || info.RecordIds.Count != 1 ||
            host.InProcessRegistry83?.EffectiveTrackInput53?.Assets93.NativeRemainingPlan93?.Scenery is not { } scene)""",
     """        var assets = host.InProcessRegistry83?.EffectiveTrackInput53?.Assets93;
        if (configs?.FreshDefaults98.Contains(info.Kuid) != true || info.RecordIds.Count != 1 ||
            assets?.NativeRemainingPlan93?.Scenery is not { } scene)""")
edit("CompiledSignalRuntime83.cs",
     """        return NativeDomainBytes93.Kuid(projected.Actor.Resource) == info.Kuid;""",
     """        var resource = projected.Actor.Resource;
        if (assets.LocalAddons98.Trackside.GetValueOrDefault(resource)?.LocalSignal98 is not null)
            return Surveyor.ManagedS1.SurveyorTrackside97.Wire(resource) == info.Kuid;
        return NativeDomainBytes93.Kuid(resource) == info.Kuid;""")
edit("GslHost.InProcessFrame83.cs",
     """            CompiledSignalConfigs83 = CompiledSignalConfigLoader83.Load(compiledSignalBridgeDir83,compiledSignalMapDir83);""",
     """            CompiledSignalConfigs83 = CompiledSignalConfigLoader83.Load(compiledSignalBridgeDir83,
                compiledSignalMapDir83, InProcessRegistry83?.EffectiveTrackInput53?.Assets93);""")

edit("Scene.Lighting.cs",
     """        scene=owner;
        string path=Path.Combine""",
     """        scene=owner;
#if TRAINZLAB_SURVEYOR_90S1
        foreach (var (resource, entry) in scene.Assets.LocalAddons98.Trackside)
            if (entry.LocalSignal98 is { } localSignal)
                signals.Add(Surveyor.ManagedS1.SurveyorTrackside97.Wire(resource), new(
                    localSignal.Lamps.Select(lamp => new Point(lamp.Index, lamp.Position, lamp.Facing,
                        localSignal.TexturePath(lamp), 0, 0, .5f, false)).ToArray(), localSignal.Aspects, Vector3.One));
#endif
        string path=Path.Combine""")
edit("Scene.Lighting.cs",
     """            Console.WriteLine("lighting: original ATCH/catalog absent; no fabricated emitters");
            return;""",
     """            JoinEditedSignalLamps98();
            Console.WriteLine("lighting: route lighting catalogue absent");
            return;""")
edit("Scene.Lighting.cs",
     """        if(edited is null) LoadClassicMounts98(doc.RootElement.GetProperty("signals"), supplementalDefinitions98);
        if(edited is not null)
        {
            foreach(var (alias,key) in edited.ActorAliases)""",
     """        if(edited is null) LoadClassicMounts98(doc.RootElement.GetProperty("signals"), supplementalDefinitions98);
        JoinEditedSignalLamps98();
        Console.WriteLine($"lighting: {signals.Count} source signal assets, {vehicles.Count} traincars, {instances.Count} authored record joins");
    }

    private void JoinEditedSignalLamps98()
    {
        if (scene.Assets.NativeRemainingPlan93?.Scenery is { } edited)
        {
            foreach(var (alias,key) in edited.ActorAliases)""")
edit("Scene.Lighting.cs",
     """                string kuid=NativeDomainBytes93.Kuid(signal.Actor.Resource);
                if(!signals.ContainsKey(kuid))continue;""",
     """                var resource = signal.Actor.Resource;
                string kuid=NativeDomainBytes93.Kuid(resource);
#if TRAINZLAB_SURVEYOR_90S1
                if (scene.Assets.LocalAddons98.Trackside.GetValueOrDefault(resource)?.LocalSignal98 is not null)
                    kuid = Surveyor.ManagedS1.SurveyorTrackside97.Wire(resource);
#endif
                if(!signals.ContainsKey(kuid))continue;""")
edit("Scene.Lighting.cs",
     """                instances[alias["route:".Length..]]=instance;
            }
        }
        Console.WriteLine($"lighting: {signals.Count} source signal assets, {vehicles.Count} traincars, {instances.Count} authored record joins");
    }""",
     """                instances[alias["route:".Length..]]=instance;
            }
        }
    }""")

edit("SurveyorSignalLamps98.cs",
     """            if (points.Count > 0) _emitters.Add(entry.Name, points.ToArray());
        }
    }""",
     """            if (points.Count > 0) _emitters.Add(entry.Name, points.ToArray());
        }
        // Original cold MOSignal state is aspect zero with the lamp receiver enabled.
        foreach (var (resource, entry) in assets.LocalAddons98.Trackside)
            if (entry.LocalSignal98 is { } signal && signal.Aspects.TryGetValue(0, out var mask))
                _emitters.TryAdd(resource.ToString(), signal.Lamps.Where(lamp => mask.Contains(lamp.Index))
                    .Select(lamp => new Emitter(lamp.Index, lamp.Position, lamp.Facing, signal.TexturePath(lamp))).ToArray());
    }""")
