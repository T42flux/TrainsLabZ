namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private ScenerySoundSystem? _sceneryAudio;
    private RouteAmbientSoundSystem? _routeAmbience;
    private WeatherSound113? _weatherSound113;
    private VehicleSoundScriptSystem? _vehicleSoundScripts;
    private TrainSim? _garrattNamedSoundWorld98;
    private ClassicRoadTrafficDriver98? _carzSoundFrame98;
    private ClassicCarzSoundLifetime98? _carzSoundLifetime98;
    private void InitScenerySounds()
    {
        StopScenerySounds();
        if(_audio is null||_nativeSession is not{Suspended:false}session||_scene is null)return;
        if(!_audio.Enabled&&!HasUserScenerySoundRequirement93)return;
        _sceneryAudio=ScenerySoundSystem.Load(_scene.Assets,_audio,session);
        if(_scene.Assets.NativeRemainingPlan93 is not null)_sceneryAudio.BindEditedJunctionSounds93(session.World.SourceTrackGraph);
        _sceneryAudio.BindUserPoseVoiceRelocator93(_audio,_audio.RelocateSourcePose93);
        ApplyUserScenerySound93();
        if(!_audio.Enabled)return; // required logical owner exists; hardware playback is unavailable
        _routeAmbience=RouteAmbientSoundSystem.Load(_options.AssetsDir,_scene.Assets.MapId,_audio,session);
        _weatherSound113=_audio.CreateWeatherSound113(Path.Combine(_options.AssetsDir,"sounds","weather113","catalog.json"));
        _vehicleSoundScripts=new(_scene.Assets,_audio,session,
            car=>_network!.PositionAt(car.Pose),()=>(float)_clock);
        _worldRawSounds=new(_scene.Assets.AssetsDir,_audio,ResolveRawSoundNode,PlayWaveRule98.CataloguePath(_options.AssetsDir));
        if (_scene.Assets.HighlandProfile498 is not null)
            _worldRawSounds.IncludeHighlandFreight98(HighlandFreightCallbacks98.Read(
                Path.Combine(_scene.Assets.AssetsDir, "maps", _scene.Assets.MapId)));
        foreach (var vehicle in _scene.Assets.PreparedVehicles98)
            if (vehicle.GarrattCabSounds98 is { } sound)
            {
                _worldRawSounds.IncludeGarrattCab98(sound);
                _garrattNamedSoundWorld98 = session.World;
                _garrattNamedSoundWorld98.GarrattCabPlay98 = _worldRawSounds.PlayGarrattCab98;
            }
        DebugLog.Add(DebugSeverity.Info,"scenery-audio",$"{_sceneryAudio.PlacedOwners} original placed owners, {_sceneryAudio.SourceMissingSamples} original absent samples; bounded PC admission");
    }
    private void TickScenerySounds()
    {
        // Shared visual/event owner advances even when sound is unavailable.
        if(_camera is not null)_renderer?.AdvanceWeather113(_clock,_camera);
        if(_weatherSound113 is not null&&_renderer is not null&&_sim is not null)
        {
            var weather=_renderer.Weather113;
            _weatherSound113.Update(_sim.WorldSettings.RainValue,_clock,weather.Epoch113,weather.AudioEvents);
        }
        _worldRawSounds?.Tick();
        _vehicleSoundScripts?.Tick();
        TickClassicCarzSound98();
        if(_sceneryAudio is not null&&_nativeSession is {Suspended:false}&&_environment is not null&&_camera is not null)
            _sceneryAudio.Tick((float)_clock,_environment.TimeOfDayHours,_camera.Position);
        if(_routeAmbience is not null&&_nativeSession is {Suspended:false}&&_environment is not null)
            _routeAmbience.Tick((float)_clock,_environment.TimeOfDayHours);
    }
    private void TickClassicCarzSound98()
    {
        var session = _nativeSession;
        var frame = session?.RoadTrafficFrame98;
        if (!ReferenceEquals(frame, _carzSoundFrame98)) StopClassicCarzSound98();
        if (frame is null || session is not { Suspended: false } ||
            _audio is not { Enabled: true } audio || _camera is null) return;
        _carzSoundFrame98 = frame;
        _carzSoundLifetime98 ??= new(audio, session.SoundScriptInteger, session.SoundScriptRange);
        _carzSoundLifetime98.Tick(frame.Draws(), _camera.Position, (float)_clock);
    }

    private void StopClassicCarzSound98()
    {
        _carzSoundLifetime98?.Dispose();
        _carzSoundLifetime98 = null;
        _carzSoundFrame98 = null;
    }

    private void StopScenerySounds()
    {
        StopClassicCarzSound98();
        _weatherSound113?.Dispose();_weatherSound113=null;
        _renderer?.Weather113.Reset();
        if (_garrattNamedSoundWorld98 is { } garrattWorld) garrattWorld.GarrattCabPlay98 = null;
        _garrattNamedSoundWorld98 = null;
        _worldRawSounds?.Dispose();_worldRawSounds=null;
        _vehicleSoundScripts?.Dispose();_vehicleSoundScripts=null;
        _sceneryAudio?.Dispose();_sceneryAudio=null;
        _routeAmbience?.Dispose();_routeAmbience=null;
    }
}
