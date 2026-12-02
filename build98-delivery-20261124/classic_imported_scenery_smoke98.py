"""Admit rigid Classic scenery smoke after the general Classic night and SoundScript supplier."""

add("ClassicScenerySmoke98.cs")
add("ClassicPlacedScenerySmoke98.cs")

edit("ClassicScenerySound98.cs", "            private static JsonObject BinaryObject(byte[] chump, int depth)",
     "            internal static JsonObject BinaryObject(byte[] chump, int depth)")
edit("ClassicScenerySound98.cs", "            private static JsonObject TextObject(object source, int depth)",
     "            internal static JsonObject TextObject(object source, int depth)")
edit("ClassicStaticScenery98.cs", '''        private static readonly Regex SmokeField = new(@"^smoke[0-9]+$", RegexOptions.CultureInvariant);
''', '')
edit("ClassicStaticScenery98.cs", "using System.Text.RegularExpressions;\n", "")
edit("ClassicStaticScenery98.cs", '''            internal RawScenerySound98.Declaration? Sound98 { get; init; }
''', '''            internal RawScenerySound98.Declaration? Sound98 { get; init; }
            internal RawScenerySmoke98.Definition[] Smoke98 { get; init; } = [];
''')
edit("ClassicStaticScenery98.cs", '''                    if (UnsupportedFields.Contains(field) || SmokeField.IsMatch(field))
''', '''                    if (UnsupportedFields.Contains(field))
''')
edit("ClassicStaticScenery98.cs", '''            return new(key, name, dependencies, rotation, ReadMeshReferences(config, trackside is not null), kind, trackside)
''', '''            var smoke = RawScenerySmoke98.Read(configName, bytes, config);
#if !TRAINZLAB_SURVEYOR_90S1
            if (smoke.Length > 0)
                throw new InvalidDataException("Classic scenery smoke requires the placed scenery runtime.");
#endif
            if (trackside is not null && smoke.Length > 0)
                throw new InvalidDataException("Classic Track Object smoke requires an attached emitter owner.");
            return new(key, name, dependencies, rotation, ReadMeshReferences(config, trackside is not null), kind, trackside)
''')
edit("ClassicStaticScenery98.cs", '''                Sound98 = trackside is null ? RawScenerySound98.Read(configName, bytes, config) : null
''', '''                Sound98 = trackside is null ? RawScenerySound98.Read(configName, bytes, config) : null,
                Smoke98 = smoke
''')
edit("ClassicStaticScenery98.cs", '''            var meshFiles = new List<string>();
''', '''            List<ClassicStaticIm98.Attachment>? smokeAnchors = owner.Smoke98.Length > 0 ? [] : null;
            var meshFiles = new List<string>();
''')
edit("ClassicStaticScenery98.cs", '''                foreach (var geometry in ClassicStaticIm98.Read(files[member], member, cancellation, lamps))
''', '''                var anchors = night98 ? null : smokeAnchors ?? lamps;
                foreach (var geometry in ClassicStaticIm98.Read(files[member], member, cancellation, anchors))
''')
edit("ClassicStaticScenery98.cs", '''                    description.Add("sound", RawScenerySound98.Definition(sound98, owner.Name, files));
''', '''                    description.Add("sound", RawScenerySound98.Definition(sound98, owner.Name, files));
                if (smokeAnchors is not null)
                    description.Add("smoke", RawScenerySmoke98.Bind(owner.Smoke98, smokeAnchors));
''')
edit("LocalKuidAddons98.cs", '''    internal readonly Dictionary<SurveyorNativeKuid, SurveyorS1Resource> NightScenery98 = new();
''', '''    internal readonly Dictionary<SurveyorNativeKuid, SurveyorS1Resource> NightScenery98 = new();
    internal readonly Dictionary<SurveyorNativeKuid, TrainzLab.Engine.PlacedSceneryPfxCatalog27.Resource> Smoke98 = new();
''')
edit("LocalKuidAddons98.cs", '''                ReadLocalScenerySound98(row, root, key);
#endif
                loaded.Scenery.Add(key,''', '''                ReadLocalScenerySound98(row, root, key);
                var smoke = ClassicSourceGroundTextures98.RawScenerySmoke98.ReadInstalled(row, key);
#endif
                loaded.Scenery.Add(key,''')
edit("LocalKuidAddons98.cs", '''                    Enumerable.Range(meshes.Count, localMeshes.Count).ToArray()));
            }
''', '''                    Enumerable.Range(meshes.Count, localMeshes.Count).ToArray()));
#if TRAINZLAB_SURVEYOR_90S1
                if (smoke is not null) loaded.Smoke98.Add(key, smoke);
#endif
            }
''')

edit("PlacedSceneryPfxCatalog27.cs", '''    public string TexturePath {get;}
''', '''    public string TexturePath {get;}
    internal IReadOnlyDictionary<SurveyorNativeKuid,Resource>? ImportedResources98 { get; init; }
    internal string? ImportedTexture98 { get; init; }
''')
edit("PlacedSceneryPfx27.cs", '''        private readonly Publication[] _rows;
        private Prepared(PlacedSceneryPfx27 owner,long epoch,Publication[] rows){_owner=owner;_epoch=epoch;_rows=rows;}
        internal static Prepared Create(PlacedSceneryPfx27 owner,long epoch,object rows)=>new(owner,epoch,(Publication[])rows);
''', '''        private readonly Publication[] _rows;
        private readonly EmitterOwner[]? _owners98;
        private Prepared(PlacedSceneryPfx27 owner,long epoch,Publication[] rows,EmitterOwner[]? owners)
        { _owner=owner; _epoch=epoch; _rows=rows; _owners98=owners; }
        internal static Prepared Create(PlacedSceneryPfx27 owner,long epoch,object rows,object? owners=null) =>
            new(owner,epoch,(Publication[])rows,(EmitterOwner[]?)owners);
''')
edit("PlacedSceneryPfx27.cs", '''            for(int i=0;i<_rows.Length;i++){owner._emitters[i].Frame=_rows[i].Frame;owner._emitters[i].Visible=_rows[i].Visible;owner._emitters[i].Pose28=_rows[i].Pose28;}
''', '''            if (_owners98 is { } next)
            {
                var retained = next.ToHashSet();
                owner._particles.RemoveAll(particle => !retained.Contains(particle.Owner));
                owner._emitters.Clear();
                owner._emitters.AddRange(next);
            }
            for(int i=0;i<_rows.Length;i++){owner._emitters[i].Frame=_rows[i].Frame;owner._emitters[i].Visible=_rows[i].Visible;owner._emitters[i].Pose28=_rows[i].Pose28;}
''')
edit("PlacedSceneryPfx27.cs", '''            foreach(var definition in resource.Emitters.OrderBy(e=>e.ScriptIndex))_emitters.Add(new(){Identity=identity,Definition=definition,Enabled=definition.Enabled});
        }
''', '''            foreach(var definition in resource.Emitters.OrderBy(e=>e.ScriptIndex))_emitters.Add(new(){Identity=identity,Definition=definition,Enabled=definition.Enabled});
        }
        _pinnedEmitters98 = _emitters.Count;
        _importedResources98 = catalog.ImportedResources98?.Where(pair => !catalog.Resources.ContainsKey(pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        _importedTexture98 = catalog.ImportedTexture98;
''')
edit("PlacedSceneryPfx27.cs", '''        var rows=new SurveyorNativeRecords(currentObs,0,9);if(rows.EndOffset!=currentObs.Length)throw new InvalidDataException("Unowned current OBS suffix.");var records=rows.Records.ToDictionary(r=>r.Id);var states=new Publication[_emitters.Count];long epoch=_epoch;
        for(int i=0;i<_emitters.Count;i++)
        {
            var owner=_emitters[i];if(!records.TryGetValue(owner.Identity.RecordId,out var record)||record.Asset!=owner.Identity.Asset||record.Tag!=owner.Identity.Tag)throw new InvalidDataException("Placed PFX owner disappeared or changed resource/class.");
''', '''        var rows=new SurveyorNativeRecords(currentObs,0,9);if(rows.EndOffset!=currentObs.Length)throw new InvalidDataException("Unowned current OBS suffix.");
        var records=rows.Records.ToDictionary(r=>r.Id);
        var next=ReadImportedEmitterOwners98(rows.Records);
        IReadOnlyList<EmitterOwner> owners=next is null ? _emitters : next;
        var states=new Publication[owners.Count];long epoch=_epoch;
        for(int i=0;i<owners.Count;i++)
        {
            var owner=owners[i];if(!records.TryGetValue(owner.Identity.RecordId,out var record)||record.Asset!=owner.Identity.Asset||record.Tag!=owner.Identity.Tag)throw new InvalidDataException("Placed PFX owner disappeared or changed resource/class.");
''')
edit("PlacedSceneryPfx27.cs", '''        Ready();if(epoch!=_epoch)throw new InvalidOperationException("Placed PFX changed during preparation.");return Prepared.Create(this,epoch,states);
''', '''        Ready();if(epoch!=_epoch)throw new InvalidOperationException("Placed PFX changed during preparation.");return Prepared.Create(this,epoch,states,next);
''')
edit("PlacedSceneryPfx27.cs", '''        foreach(var particle in _particles)
        {if(!particle.Owner.Visible)continue;particles.Add(new(particle.Position,particle.Size,particle.Color,particle.Rotation));}
        return particles.Chunk(actualRendererBatchCapacity).Select(rows=>new DrawBatch(_texture,Array.AsReadOnly(rows))).ToArray();
''', '''        List<EngineSmokeParticle>? imported = _importedTexture98 is null ? null : new();
        foreach(var particle in _particles)
        {
            if(!particle.Owner.Visible)continue;
            var destination = imported is not null && _importedResources98!.ContainsKey(particle.Owner.Identity.Asset)
                ? imported : particles;
            destination.Add(new(particle.Position,particle.Size,particle.Color,particle.Rotation));
        }
        var stockBatches = particles.Chunk(actualRendererBatchCapacity).Select(rows=>new DrawBatch(_texture,Array.AsReadOnly(rows)));
        return (imported is null ? stockBatches : stockBatches.Concat(imported.Chunk(actualRendererBatchCapacity)
            .Select(rows=>new DrawBatch(_importedTexture98!,Array.AsReadOnly(rows))))).ToArray();
''')
edit("SurveyorEnvironmentHost28.cs", '''        string texture=new EngineSmokeCatalog(_assetsRoot).TexturePath;
''', '''        var sprites=new EngineSmokeCatalog(_assetsRoot);
        string texture=sprites.TexturePath;
''')
edit("SurveyorEnvironmentHost28.cs", '''        Catalog=new(catalog,CatalogSha256,texture,File.ReadAllBytes(texture),Config);
''', '''        var importedSmoke=actualScene.Assets.LocalAddons98.Smoke98;
        Catalog=new(catalog,CatalogSha256,texture,File.ReadAllBytes(texture),Config)
        {
            ImportedResources98 = importedSmoke,
            ImportedTexture98 = importedSmoke.Count == 0 ? null : sprites.SteamTexturePath ??
                throw new InvalidDataException("Original -1:6329 scenery smoke sprite is absent.")
        };
''')
edit("SurveyorEnvironmentHost28.cs", '''        Matrix4 delta=Matrix4.Identity;
''', '''        if (!Catalog.Resources.ContainsKey(pose.Owner.Asset) && Catalog.ImportedResources98?.ContainsKey(pose.Owner.Asset) == true)
            return PlacedSceneryPfx27.StaticYawAttachment(pose, emitter);
        Matrix4 delta=Matrix4.Identity;
''')
edit("TrainzLabWindow.Smoke.cs", '''        _engineSmokeSystem?.Clear();_engineSmokeSystem=null;_engineSmokeCatalog98=null;
''', '''        _engineSmokeSystem?.Clear();_engineSmokeSystem=null;_engineSmokeCatalog98=null;
#if TRAINZLAB_SURVEYOR_90S1
        ResetImportedDriverSmoke98();
#endif
''')
edit("TrainzLabWindow.Smoke.cs", '''        if(!ReferenceEquals(_scene,_engineSmokeScene))
''', '''#if TRAINZLAB_SURVEYOR_90S1
        bool sceneryChanged = !ReferenceEquals(_scene,_engineSmokeScene) || !ReferenceEquals(_sim,_engineSmokeWorld83);
#endif
        if(!ReferenceEquals(_scene,_engineSmokeScene))
''')
edit("TrainzLabWindow.Smoke.cs", '''        float dt=(float)Math.Max(0,_clock-_engineSmokeLastClock);_engineSmokeLastClock=_clock;
''', '''        float dt=(float)Math.Max(0,_clock-_engineSmokeLastClock);_engineSmokeLastClock=_clock;
#if TRAINZLAB_SURVEYOR_90S1
        if (sceneryChanged)
        {
            ResetImportedDriverSmoke98();
            BindImportedDriverSmoke98(_scene, _renderer, _engineSmokeCatalog98!);
        }
#endif
''')
edit("TrainzLabWindow.Smoke.cs", '''        _renderer.SmokeParticles=_engineSmokeSystem.Particles;
''', '''        _renderer.SmokeParticles=_engineSmokeSystem.Particles;
#if TRAINZLAB_SURVEYOR_90S1
        if (dt > 0 && _importedDriverSmoke98 is { } scenery)
            scenery.Advance(dt, ScenerySoundEnvironment27.NativeDayPhase(_environment.TimeOfDayHours), _sim.WorldSettings.WindVector98);
#endif
''')
