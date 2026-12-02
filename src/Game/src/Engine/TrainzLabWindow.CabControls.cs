namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private TrainzLab.Assets.CabSoundSources? _cabSoundSources;
    private CabControlRuntime? _cabSoundControls;
    private OriginalCabSoundPlayer? _cabSoundPlayer;
    private void StopOriginalCabSounds()
    {_cabSoundPlayer?.Dispose();_cabSoundPlayer=null;_cabSoundControls=null;}
    private void BindOriginalCabSounds()
    {
        var owner=InteriorCameraActive?_scene?.CurrentCabView?.Controls:null;
        if(!ReferenceEquals(owner,_cabSoundControls))
        {
            _cabSoundPlayer?.Dispose();_cabSoundPlayer=null;_cabSoundControls=owner;
            if(owner is not null&&_audio is not null&&_sim is {} world)
            {
                if (owner.GarrattFireman98 is not null)
                {
                    // This source script uses named World.PlaySound, and the
                    // original asset has no cabin.txt table-control records.
                    if (_audio.Enabled)
                        (_worldRawSounds ?? throw new InvalidOperationException("The Garratt's named world sound owner is absent."))
                            .RequireGarrattCab98(owner);
                }
                else if (_scene?.Assets.PreparedVehicles98.SingleOrDefault(vehicle =>
                    vehicle.Template.Kuid == owner.Vehicle.Spec.Traincar &&
                    (vehicle.ClassicSteamCab98 is not null || vehicle.ClassicElectricCab98 is not null)) is { } localCab)
                {
                    if ((localCab.ClassicSteamCabAudio98 ?? localCab.ClassicElectricCabAudio98) is { } prepared)
                        _cabSoundPlayer = new(_audio, prepared, owner, () => world.NativeCabSoundsEligible(owner.Vehicle));
                    else
                        DebugLog.Add(DebugSeverity.Info, "cab-sound", "Classic cab control sound source unavailable: " + owner.Source.Kuid);
                }
                else
                {
                    _cabSoundSources??=new(System.IO.Path.Combine(_options.AssetsDir,"sounds"));
                    _cabSoundPlayer=new(_audio,_cabSoundSources,owner,()=>world.NativeCabSoundsEligible(owner.Vehicle));
                }
            }
        }
        _cabSoundPlayer?.ReconcileEligibility();
    }
    private readonly NativeCabRestoreBoundary89 _cabRestoreBoundary89=new();
    private TrainSim? lastCabScriptWorld;
    private string? lastCabScriptVehicle;
    private double lastCabScriptClock=double.NaN;
    public string CabScriptError {get;private set;}="";
    public int CabScriptUpdates {get;private set;}
    public string CabScriptVehicle=>lastCabScriptVehicle??"";
    public double LastCabScriptMs {get;private set;}

    private void UpdateOriginalCabControls()
    {
        BindOriginalCabSounds();
        if(!InteriorCameraActive||_sim is not {} world||_nativeSession is not {Suspended:false}||
            _gslHost is not {Available:true} host||_scene?.CurrentCabView is not {} view)return;
        string key=view.Host.ConsistIndex+":"+view.Host.VehicleIndex;
        if(_cabRestoreBoundary89.Hold(world,key,_clock))
        {
            // The original saved raw Value/Target/flags already own this clock.
            // Keep ordinary visual/slot/sound binding above, without a fixed-step script update.
            lastCabScriptWorld=world;lastCabScriptVehicle=key;lastCabScriptClock=_clock;
            CabScriptError="";LastCabScriptMs=0;return;
        }
        if(ReferenceEquals(lastCabScriptWorld,world)&&lastCabScriptVehicle==key&&lastCabScriptClock==_clock)return;
        long stamp=System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            host.DccCabVehicle92Fix4=DccCabVehicle92Fix4();
            host.UpdateOriginalCab(key);
            ShowDccOnCabLevers92Fix4();
            lastCabScriptWorld=world;lastCabScriptVehicle=key;lastCabScriptClock=_clock;
            CabScriptError="";CabScriptUpdates++;
        }
        catch(Exception error)when(error is IOException or InvalidDataException or InvalidOperationException or TimeoutException or System.Text.Json.JsonException)
        {
            if(CabScriptError!=error.Message)
                DebugLog.Add(DebugSeverity.Error,"cab-script",error.Message);
            CabScriptError=error.Message;
            // Preserve a failing callback as a failed owner, not a substitute
            // gauge value. Retry on the next actual simulation clock boundary.
            lastCabScriptWorld=world;lastCabScriptVehicle=key;lastCabScriptClock=_clock;
        }
        finally
        {
            LastCabScriptMs=System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
            _performanceCabMs+=LastCabScriptMs;
        }
    }
}
