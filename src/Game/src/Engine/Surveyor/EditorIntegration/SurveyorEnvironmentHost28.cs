#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Backend25;
using TrainzLab.Engine.Surveyor.Backend26;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed record SurveyorEnvironmentContent28(string AssetsRoot,string SceneAssetsRoot,string Resources,
    string SceneObs,string Mapping,string Assembly,string MappingSha256,SurveyorDormantSceneryScope26? Dormant26=null,SurveyorJunctionRecovery28? Junction28=null);

/// <summary>Concrete actual-app host, not an unbound collection of callbacks.
/// All lifetime resources are borrowed; environment owns its sounds/particles.
/// Scene/Renderer/Window proposals are integrated only by Root.</summary>
internal sealed class SurveyorEnvironmentHost28 : ISurveyorEnvironmentHost28
{
    internal const string CatalogRelative="local/effects/scenery-pfx27.json";
    internal const string CatalogSha256="62c487f420181650ba26c93ffefab9d41001f5e224abd7113cd75eab3e407080";
    private readonly Scene _scene;private readonly Renderer _renderer;private readonly Camera _camera;
    private readonly Dictionary<uint, (SurveyorNativeCoordinate Position, uint Yaw, uint Other, Matrix4 Body)> _routeSmokeFrames98 = new();
    private readonly EnvironmentClock _clock;private readonly AudioEngine? _audio;private readonly string _assetsRoot;
    private readonly NativeWorldSettings _weather;
    private readonly SurveyorAuthoring93 _authoring93;
    private readonly SurveyorDormantSceneryScope26? _dormant26;
    private readonly SurveyorJunctionRecovery28? _junction28;
    private readonly string _mappingSha256;
    private readonly NativeWorldSettings.WeatherSnapshot _baseWeather93;
    private readonly double _baseHours93,_baseRate93;
    private readonly double? _baseAuthoredRate93;
    private readonly DateOnly _baseDate93;
    private readonly int _baseWeatherRate93;
    private long _environmentRevision93=-1;
    private long _originRevision98=-1;
    private sealed record PreviewState93(double Hours,double Rate,double? AuthoredRate,DateOnly Date,int WeatherRate,NativeWorldSettings.WeatherSnapshot Weather,SurveyorEnvironment93? Definition);
    private PreviewState93? _previewState93;
    private readonly Dictionary<(uint Id,int Emitter),(int Placement,int Mesh)[]> _frames=new();
    private double _animationSeconds;
    public PlacedSceneryPfxCatalog27 Catalog {get;}
    public byte[] OriginalObs {get;}
    public byte[] Mapping {get;}
    // a94 has rain/snow but no scene wind producer. The actual managed editor
    // environment is explicitly calm, not an unbound/fabricated native callback.
    private readonly Vector3 _managedWind=Vector3.Zero;
    private readonly Func<float, float?>? _lightingCycle97f11;
    public string AudioPolicy=>_audio is not{Enabled:true}?"off:backend unavailable":_audio.MasterVolume==0?"enabled:muted by settings":"enabled:current sound settings";
    internal SurveyorEnvironmentHost28(Scene actualScene,Renderer actualRenderer,Camera actualCamera,
        EnvironmentClock actualEnvironment,AudioEngine? actualAudio,SurveyorEnvironmentContent28 content,double animationSeconds,SurveyorAuthoring93 authoring93, Func<float, float?>? lightingCycle97f11 = null)
    {
        _scene=actualScene;_renderer=actualRenderer;_camera=actualCamera;_clock=actualEnvironment;_audio=actualAudio;
        _lightingCycle97f11 = lightingCycle97f11;
        _assetsRoot=Path.GetFullPath(content.AssetsRoot);_animationSeconds=animationSeconds;_dormant26=content.Dormant26;_junction28=content.Junction28;
        OriginalObs=File.ReadAllBytes(content.SceneObs);Mapping=File.ReadAllBytes(content.Mapping);
        _mappingSha256 = content.MappingSha256;
        byte[] catalog=File.ReadAllBytes(Member(_assetsRoot,CatalogRelative));
        // This is the genuine EXISTING driver texture loader, not a vehicle
        // actor/proxy. Both published/development resource layouts are supported.
        var sprites=new EngineSmokeCatalog(_assetsRoot);
        string texture=sprites.TexturePath;
        byte[] Config(string relative)
        {
            string prefix="maps/"+actualScene.Assets.MapId+"/surveyor/resources/";
            return File.ReadAllBytes(relative.StartsWith(prefix,StringComparison.Ordinal)
                ?Member(content.Resources,relative[prefix.Length..]):Member(_assetsRoot,relative));
        }
        var importedSmoke=actualScene.Assets.LocalAddons98.Smoke98;
        Catalog=new(catalog,CatalogSha256,texture,File.ReadAllBytes(texture),Config)
        {
            ImportedResources98 = importedSmoke,
            PreparedRouteSmoke98 = actualScene.Assets.RouteScenerySmoke98,
            ImportedTexture98 = importedSmoke.Count == 0 && actualScene.Assets.RouteScenerySmoke98.Count == 0
                ? null : sprites.SteamTexturePath ??
                throw new InvalidDataException("Original -1:6329 scenery smoke sprite is absent.")
        };
        BuildFrameBindings(catalog,File.ReadAllBytes(content.Assembly));
        // Borrow the real Scene's already-loaded visual weather settings, not a
        // fabricated Driver World/session. A settings-only default is valid when
        // a Scene legitimately has no viewer model.
        _weather=actualScene.ViewerSim?.WorldSettings??new NativeWorldSettings();
        _authoring93=authoring93;_baseWeather93=_weather.CaptureWeather();_baseWeatherRate93=_weather.RateIndex;
        _baseHours93=_clock.TimeOfDayHours;_baseRate93=_clock.Rate;_baseAuthoredRate93=_clock.AuthoredRateIndex;_baseDate93=_clock.WorldDate;
        ApplyAuthoringEnvironment93();

    }
    private static string Member(string root,string relative)
    {
        relative=relative.Replace('\\','/');if(relative.StartsWith('/')||relative.Contains(':')||relative.Split('/').Any(s=>s is "" or "." or ".."))throw new InvalidDataException("Unsafe editor environment resource path.");
        return Path.GetFullPath(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar)));
    }
    private void BuildFrameBindings(byte[] catalogBytes,byte[] assemblyBytes)
    {
        using var catalog=JsonDocument.Parse(catalogBytes);using var assembly=JsonDocument.Parse(assemblyBytes);using var mapping=JsonDocument.Parse(Mapping);
        if(assembly.RootElement.GetProperty("schema").GetString()!="source-scenery-assembly/1")throw new InvalidDataException("Unknown actual source assembly.");
        var native=new SurveyorNativeRecords(OriginalObs,0,9).Records.ToDictionary(r=>r.Id);
        var metadata=catalog.RootElement.GetProperty("assets").EnumerateArray().ToDictionary(a=>new SurveyorNativeKuid(a.GetProperty("content").GetUInt32(),a.GetProperty("packedUser").GetUInt32()));
        foreach(var row in mapping.RootElement.GetProperty("records").EnumerateArray())
        {
            uint id=row.GetProperty("recordId").GetUInt32();var record=native[id];
            if (Catalog.PreparedRouteSmoke98?.TryGetValue(id, out var smoke) == true)
            {
                if (!smoke.Matches(record.Tag, record.Asset) ||
                    !row.GetProperty("placementIndices").EnumerateArray().Any(index => index.GetInt32() == smoke.PlacementIndex))
                    throw new InvalidDataException("Prepared route smoke differs from the Surveyor actor placement.");
                var reference = SurveyorObsLayerAuthority25.Read(OriginalObs, record);
                int common = reference.LayerOffset - 29;
                uint yaw = NativeBytes.U32(OriginalObs, common + 17);
                uint pitch = NativeBytes.U32(OriginalObs, common + 21);
                uint other = NativeBytes.U32(OriginalObs, common + 25);
                if ((pitch & 0x7fffffffu) != 0)
                    throw new InvalidDataException("Prepared route smoke Surveyor body is not yaw-only.");
                var placement = _scene.Assets.Placements[smoke.PlacementIndex];
                _routeSmokeFrames98.Add(id, (reference.Position, yaw, other,
                    Scene.SceneryModel97f11(placement, Matrix4.Identity, placement.YawDeg)));
                continue;
            }
            if(!Catalog.Resources.TryGetValue(record.Asset,out var resource))continue;
            string wire=$"{unchecked((int)record.Asset.PackedUser)}:{record.Asset.Content}";
            var actual=assembly.RootElement.GetProperty("assets").GetProperty(wire);string directory=actual.GetProperty("directory").GetString()!.Replace('\\','/').TrimEnd('/')+"/";
            int[] indices=row.GetProperty("placementIndices").EnumerateArray().Select(i=>i.GetInt32()).ToArray();
            foreach(var emitter in resource.Emitters)
            {
                var definition=metadata[record.Asset].GetProperty("emitters").EnumerateArray().Single(e=>e.GetProperty("scriptIndex").GetInt32()==emitter.ScriptIndex);
                var files=definition.GetProperty("meshSources").EnumerateArray().Select(m=>m.GetProperty("entry").GetString()!.Replace('\\','/')).Select(p=>p.StartsWith(directory,StringComparison.OrdinalIgnoreCase)?p[directory.Length..]:throw new InvalidDataException("PFX attachment mesh is outside actual resource assembly.")).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var meshIds=actual.GetProperty("meshes").EnumerateArray().Where(m=>!m.GetProperty("nightMesh").GetBoolean()&&files.Contains(m.GetProperty("file").GetString()!.Replace('\\','/'))).Select(m=>m.GetProperty("meshId").GetInt32()).ToHashSet();
                var occurrences=indices.Where(i=>i>=0&&i<_scene.Assets.Placements.Count&&meshIds.Contains(_scene.Assets.Placements[i].MeshId)).Select(i=>(Placement:i,Mesh:_scene.Assets.Placements[i].MeshId)).ToArray();
                if(occurrences.Length==0)throw new InvalidDataException("Actual PFX attachment mesh has no original registered occurrence.");
                _frames.Add((id,emitter.ScriptIndex),occurrences);
            }
        }
        if (_routeSmokeFrames98.Count != (Catalog.PreparedRouteSmoke98?.Count ?? 0))
            throw new InvalidDataException("A prepared route smoke actor is absent from the Surveyor scene.");
    }
    public Matrix4 Attachment(bool session,PlacedSceneryPfx27.Pose pose,PlacedSceneryPfxCatalog27.Emitter emitter)
    {
        if (!session && _routeSmokeFrames98.TryGetValue(pose.Owner.RecordId, out var source) &&
            Catalog.PreparedRouteSmoke98![pose.Owner.RecordId].Matches(pose.Owner.Tag, pose.Owner.Asset))
        {
            if ((pose.Pitch & 0x7fffffffu) != 0 || pose.Roll != source.Other)
                throw new InvalidDataException("A prepared route smoke actor has a different source transform type.");
            Matrix4 body = source.Body;
            if (pose.Position != source.Position || pose.Yaw != source.Yaw)
                body = body * Matrix4.Invert(SurveyorWideCatalog97.PoseModel(source.Position, source.Yaw)) *
                    SurveyorWideCatalog97.PoseModel(pose.Position, pose.Yaw);
            return emitter.LocalFrame * body;
        }
        if(pose.Pitch!=0||pose.Roll!=0)throw new NotSupportedException("Actual pitch/roll PFX body consumer is not admitted by this simple scenery context.");
        if (!Catalog.Resources.ContainsKey(pose.Owner.Asset) && Catalog.ImportedResources98?.ContainsKey(pose.Owner.Asset) == true)
            return PlacedSceneryPfx27.StaticYawAttachment(pose, emitter);
        Matrix4 delta=Matrix4.Identity;
        if(!session)
        {
            var occurrences=_frames[(pose.Owner.RecordId,emitter.ScriptIndex)];delta=_scene.SurveyorAnimationDelta28(occurrences[0].Placement,occurrences[0].Mesh);
            // build97: parts of one attachment file may animate separately (Black Forest); the emitter follows the first part.
        }
        var p=pose.Position;var world=new Vector3((float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y));
        return emitter.LocalFrame*delta*Matrix4.CreateRotationY(BitConverter.UInt32BitsToSingle(pose.Yaw))*Matrix4.CreateTranslation(world);
    }
    public SurveyorEnvironmentFrame28 Advance(float seconds)
    {
        ApplyAuthoringEnvironment93();
        _animationSeconds += seconds;
        if (_lightingCycle97f11?.Invoke(seconds) is { } phase)
        {
            _clock.SetTimeOfDay(SurveyorLighting97f11.ClockFraction(phase) * 24d, "Surveyor diurnal preview");
            _weather.SetTime(phase);
        }
        else
        {
            _clock.Advance(seconds);
            _clock.PublishGameTime(_weather);
        }
        _weather.AdvanceWeather(seconds,_application!.Random.Range);
        _scene.UpdateSceneryAnimation(_animationSeconds);
        _renderer.MarkEditorFog97();_renderer.ApplyEnvironment(EnvironmentPalette.Sample(_clock.TimeOfDayHours)); // build97
        _renderer.SetStarRotation(_clock.TimeOfDayHours);_renderer.AdvanceWeather113(_animationSeconds,_camera);
        return new(_clock.TimeOfDayHours,_managedWind,_camera.Position);
    }
    internal void ApplyPreviewImmediately97f11()
    {
        ApplyAuthoringEnvironment93();
        _renderer.MarkEditorFog97();
        _renderer.ApplyEnvironment(EnvironmentPalette.Sample(_clock.TimeOfDayHours));
        _renderer.SetStarRotation(_clock.TimeOfDayHours);
    }

    private void ApplyAuthoringEnvironment93()
    {
        if (_originRevision98 != _authoring93.Revision)
        {
            _weather.AuthoredWorldOrigin98 = SurveyorWorldOrigin98.ReadEditorTools(_authoring93.ToolExtras97f11);
            _originRevision98 = _authoring93.Revision;
        }
        if(_environmentRevision93==_authoring93.EnvironmentRevision)return;
        _weather.LightingKeys97f11 = _authoring93.EffectiveEnvironment?.LightingKeys97f11;
        _weather.WaterColour97f11 = _authoring93.EffectiveEnvironment?.WaterColour97f11;
        _weather.SkyAsset97f11 = _authoring93.EffectiveEnvironment?.SkyAsset97f11;
        _weather.WaterAsset97f11 = _authoring93.EffectiveEnvironment?.WaterAsset97f11;
        _weather.WindStrength97f11 = _authoring93.EffectiveEnvironment?.WindStrength97f11 ?? NativeWorldSettings.DefaultWind97f11;
        _weather.SnowLine97f11 = _authoring93.EffectiveEnvironment?.SnowLine97f11 ?? NativeWorldSettings.DefaultSnowLine97f11;
        if(_authoring93.PreviewActive&&_previewState93 is null)
        {
            _previewState93=new(_clock.TimeOfDayHours,_clock.Rate,_clock.AuthoredRateIndex,_clock.WorldDate,
                _weather.RateIndex,_weather.CaptureWeather(),_authoring93.CommittedEnvironment98);
        }
        if(!_authoring93.PreviewActive&&_previewState93 is{}preview)
        {
            _previewState93=null;
            if(SameEnvironmentDefinition98(_authoring93.CommittedEnvironment98,preview.Definition))
            {
                _clock.SetTimeOfDay(preview.Hours,"Surveyor preview cancelled");_clock.SetAuthoredRateIndex(preview.AuthoredRate);_clock.Rate=preview.Rate;_clock.SetDate(preview.Date);
                _weather.RestoreWeather(preview.Weather);_weather.SetRate(preview.WeatherRate);_clock.PublishGameTime(_weather);_environmentRevision93=_authoring93.EnvironmentRevision;return;
            }
        }
        if(_authoring93.EffectiveEnvironment is{}value)
        {
            value.Validate();_clock.SetTimeOfDay(value.Hours,_authoring93.PreviewActive?"Surveyor temporary preview":"Surveyor authored environment");
            _clock.SetAuthoredRateIndex(value.RateIndex+1);_clock.SetDate(value.IsoDate is{}date?DateOnly.ParseExact(date,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture):_baseDate93);
            _weather.SetWeather(value.WeatherKind,value.WeatherMode);_weather.SetRate(value.RateIndex);
            _weather.SetSurveyorPrecipitation97f11(value.Precipitation97f11);
        }
        else
        {
            _clock.SetTimeOfDay(_baseHours93,"Surveyor original environment restored");_clock.SetAuthoredRateIndex(_baseAuthoredRate93);_clock.Rate=_baseRate93;_clock.SetDate(_baseDate93);
            _weather.RestoreWeather(_baseWeather93);_weather.SetRate(_baseWeatherRate93);
        }
        _clock.PublishGameTime(_weather);_environmentRevision93=_authoring93.EnvironmentRevision;
    }
    private static bool SameEnvironmentDefinition98(SurveyorEnvironment93? before,SurveyorEnvironment93? after)
    {
        if (ReferenceEquals(before,after)) return true;
        if (before is null || after is null ||
            (before with { LightingKeys97f11=null, WaterColour97f11=null }) !=
            (after with { LightingKeys97f11=null, WaterColour97f11=null }) ||
            !SameFloats(before.WaterColour97f11,after.WaterColour97f11)) return false;
        var a=before.LightingKeys97f11;
        var b=after.LightingKeys97f11;
        if (ReferenceEquals(a,b)) return true;
        if (a is null || b is null || a.Length!=b.Length) return false;
        for (int i=0;i<a.Length;i++)
            if (!SameFloats(a[i],b[i])) return false;
        return true;

        static bool SameFloats(float[]? a,float[]? b) => ReferenceEquals(a,b) ||
            a is not null && b is not null &&
            System.Runtime.InteropServices.MemoryMarshal.AsBytes(a.AsSpan()).SequenceEqual(
                System.Runtime.InteropServices.MemoryMarshal.AsBytes(b.AsSpan()));
    }
    private ScenerySoundEnvironment27? _application;
    public ISurveyorEnvironmentSounds28? LoadSounds(ScenerySoundEnvironment27 application)
    {
        _application=application; // Also the actual shared visual-weather RNG.
        if(_audio is not{Enabled:true})return null;
        var sounds=ScenerySoundSystem.LoadEditor27(_scene.Assets,_audio,application,_assetsRoot);
        try
        {
            if(_dormant26 is{}dormant26)sounds.BindDormantEditorResources26(dormant26);
            if(_junction28 is{}junction28)sounds.BindJunctionEditorRecovery28(junction28);
            // fix2: bind against this editor scene's own occurrence numbering (British builtin context).
            int adopted = _scene.Assets.MapId switch
            {
                HighlandProfile4Placement98.Map => sounds.AdoptHighlandEditorSidecar98(Mapping, OriginalObs),
                NorthbayFreeDrive98.MapId => sounds.AdoptNorthbayEditorSidecar98(Mapping, _mappingSha256),
                _ => sounds.AdoptEditorSidecar26(Mapping),
            };
            if(adopted!=0)FixTrace20261103.Once("surveyor-sidecar",$"editor sound owners renumbered from the editor sidecar: {adopted}");
            var route = RouteAmbientSoundSystem.Load(_assetsRoot, _scene.Assets.MapId, _audio,
                application.Random.Integer, application.Random.Range);
            return new Sounds(sounds, route, application);
        }
        catch{sounds.Dispose();throw;}
    }
    private sealed class Sounds(ScenerySoundSystem actual, RouteAmbientSoundSystem? route, ScenerySoundEnvironment27 application)
        : ISurveyorEnvironmentSounds28
    {
        private readonly RouteAmbientSoundSystem? _route = route;
        public int Owners=>actual.PlacedOwners;
        public IDisposable Bind(SurveyorExistingConsumerLayers26 actualRoute)=>actual.BindEditorLayers26(actualRoute);
        public void Tick(double hours, Vector3 listener)
        {
            actual.TickEditor27(hours, listener);
            _route?.Tick(application.Clock, hours);
        }

        public void Dispose()
        {
            try { _route?.Dispose(); }
            finally { actual.Dispose(); }
        }
    }
    public IDisposable BindParticles(Func<IReadOnlyList<PlacedSceneryPfx27.DrawBatch>> actualProducer)
    {
        var particles = _renderer.BindPlacedParticleProducer27(actualProducer);
        try
        {
            _renderer.BindSurveyorEnvironment97f11(_scene.Assets.MapId, _weather);
            return new DrawLease97f11(particles, _renderer, _weather);
        }
        catch
        {
            particles.Dispose();
            throw;
        }
    }
    private sealed class DrawLease97f11(IDisposable particles, Renderer renderer, NativeWorldSettings weather) : IDisposable
    {
        public void Dispose()
        {
            renderer.ReleaseSurveyorEnvironment97f11(weather);
            particles.Dispose();
        }
    }
    public void FinishAudio(float seconds)
    {if(_audio is{Enabled:true}){_audio.SetListener(_camera.Position,_camera.Forward,_camera.Up);
        // Claude, 2 Dec 2026: the Surveyor camera has no target, so its listener has no Doppler speed (original
        // 0x5512d8), and the scenery voices are timed over the Surveyor frame, not a Driver step left from F2.
        _audio.SetListenerMotionAnchor98(AudioEngine.ListenerMotionAnchor98.Fixed);
        _audio.MotionSeconds97f9=_audio.ListenerMotionSeconds97f9=float.NaN;
        _audio.Tick(seconds);}}
}
#endif
