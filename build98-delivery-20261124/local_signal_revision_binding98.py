"""Join placed local signals at their exact saved revision in Driver."""

edit("LocalTrackSignal98.cs",
     """using TrainzLab.Engine;""",
     """using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;""")
edit("LocalTrackSignal98.cs",
     """    internal string TexturePath(Lamp lamp) => Path.Combine(Root, lamp.Texture["addons/".Length..]);""",
     """    internal string TexturePath(Lamp lamp) => Path.Combine(Root, lamp.Texture["addons/".Length..]);

    internal static string ScriptKuid(SceneAssets assets, SurveyorNativeKuid resource)
        => assets.LocalAddons98.Trackside.GetValueOrDefault(resource)?.LocalSignal98 is not null
            ? SurveyorTrackside97.Wire(resource) : NativeDomainBytes93.Kuid(resource);""")

edit("TracksideObjectSource.cs",
     """            if(host.GetProperty("source_handle").GetUInt32()!=(uint)coordinate.Edge||BitConverter.SingleToUInt32Bits(host.GetProperty("source_distance").GetSingle())!=BitConverter.SingleToUInt32Bits(coordinate.Distance)||host.GetProperty("facing").GetInt32()!=(coordinate.Flipped?1:-1)||row.GetProperty("asset").GetProperty("kuid").GetString()!=NativeDomainBytes93.Kuid(projected.Actor.Resource))throw new InvalidDataException("Current script metadata differs from its native actor resource/coordinate: "+id);""",
     """            var resource = projected.Actor.Resource;
#if TRAINZLAB_SURVEYOR_90S1
            string scriptKuid = LocalTrackSignal98.ScriptKuid(assets, resource);
#else
            string scriptKuid = NativeDomainBytes93.Kuid(resource);
#endif
            if (host.GetProperty("source_handle").GetUInt32() != (uint)coordinate.Edge ||
                BitConverter.SingleToUInt32Bits(host.GetProperty("source_distance").GetSingle()) !=
                    BitConverter.SingleToUInt32Bits(coordinate.Distance) ||
                host.GetProperty("facing").GetInt32() != (coordinate.Flipped ? 1 : -1) ||
                row.GetProperty("asset").GetProperty("kuid").GetString() != scriptKuid)
                throw new InvalidDataException("Current script metadata differs from its native actor resource/coordinate: " + id);""")

edit("CompiledSignalRuntime83.cs",
     """        var resource = projected.Actor.Resource;
        if (assets.LocalAddons98.Trackside.GetValueOrDefault(resource)?.LocalSignal98 is not null)
            return Surveyor.ManagedS1.SurveyorTrackside97.Wire(resource) == info.Kuid;
        return NativeDomainBytes93.Kuid(resource) == info.Kuid;""",
     """        return TrainzLab.Assets.LocalTrackSignal98.ScriptKuid(assets, projected.Actor.Resource) == info.Kuid;""")

edit("Scene.Lighting.cs",
     """                var resource = signal.Actor.Resource;
                string kuid=NativeDomainBytes93.Kuid(resource);
#if TRAINZLAB_SURVEYOR_90S1
                if (scene.Assets.LocalAddons98.Trackside.GetValueOrDefault(resource)?.LocalSignal98 is not null)
                    kuid = Surveyor.ManagedS1.SurveyorTrackside97.Wire(resource);
#endif""",
     """                var resource = signal.Actor.Resource;
#if TRAINZLAB_SURVEYOR_90S1
                string kuid = LocalTrackSignal98.ScriptKuid(scene.Assets, resource);
#else
                string kuid = NativeDomainBytes93.Kuid(resource);
#endif""")
