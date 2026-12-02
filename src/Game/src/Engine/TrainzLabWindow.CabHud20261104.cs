using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace TrainzLab.Engine;

/// <summary>fix7 (4 Nov 2026): the original Cab-mode HUD, the lower-right five-lever panel shown while the native
/// driver mode is Cab (1) instead of the DCC dial. Original art only: hud_background_diesel.png and
/// hud_background_steam.png (kuid 447264:1111 ui/background_diesel.tga / background_steam.tga, 183x158), the
/// hud_slider.png knob and the round hud_btn_*.png buttons. Slot centres x 23/57/91/125/159 and the knob travel
/// y 37..90 are measured from those backgrounds (dark slot run y 33..94); the button row (decouple, sander,
/// lights, horn) follows the four original Cab screenshots in Driver/Warnings-Sanders-and-Wheelslip.
/// Every lever writes the same native setting the 3-D cab levers use (TrainSim.SetNativeEngineSetting, the
/// GslHost.SetInProcessCabUser83 route) and every knob paints the native getter, never a pending UI value.
/// No DCC hit area is registered while this panel is shown.</summary>
public sealed partial class TrainzLabWindow
{
    private sealed record CabHudLever(string Id,string Label,string Setting,float Min,float Max,bool Discrete,int Slot);
    private int _cabHudDrag=-1;
    private bool _cabHudKeyUp,_cabHudKeyDown;
    private static readonly float[] CabHudSlotX={23f,57f,91f,125f,159f};
    private const float CabHudTravelTop=37f,CabHudTravelBottom=90f,CabHudW=183f,CabHudH=158f;

    /// <summary>The effective native driver mode, the same predicate layout, paint and input use.</summary>
    private bool CabHudActive=>_sim?.NativeDriverMode==1;

    private (float X,float Y,float S) CabHudBounds(float w,float h)
    {
        float s=DriverDp;
        return (w-CabHudW*s,h-CabHudH*s,s);
    }

    /// <summary>The current locomotive, with the authored frontmost locomotive fallback.</summary>
    private TrainVehicle? CabHudVehicle()
    {
        if (_sim is not { } world) return null;
        var members = ActiveUiMembers();
        // All members share a throttle register, including unpowered wagons.
        bool HasCabControls(TrainVehicle car) =>
            world.GetNativeEngineType(car) is { HasValue: true, Value: > 0f } &&
            world.GetNativeEngineSetting(car, "throttle").HasValue;

        if (InteriorCameraActive && _scene?.CurrentCabView?.Controls?.Vehicle is { } cab &&
            members.Contains(cab) && world.GetNativeEngineSetting(cab, "throttle").HasValue) return cab;

        // TrainControlsHUDlib uses the camera target's Locomotive, then
        // Train.GetFrontmostLocomotive when the target is a wagon.
        TrainVehicle? frontmost = null;
        foreach (var car in members)
        {
            if (!HasCabControls(car)) continue;
            if (car.SourceKey == _activeSelectedVehicleKey) return car;
            frontmost ??= car;
        }
        return frontmost;
    }

    private bool CabHudSteam(TrainVehicle car)=>_sim!.GetNativeEngineSetting(car,"regulator").HasValue;

    /// <summary>Authored ranges in the receivers' own units: notched throttle, 0..2 reverser (diesel/electric),
    /// -1..1 cut-off (steam), 0..4 train brake, 0..32 independent brake. Bottom of a slot is the minimum.</summary>
    private IReadOnlyList<CabHudLever> CabHudLevers(TrainVehicle car)
    {
        if(CabHudSteam(car))return new CabHudLever[]
        {
            new("hud-cab-reverser","Reverser","reverser",-1f,1f,false,0),
            new("hud-cab-throttle","Regulator","regulator",0f,1f,false,1),
            new("hud-cab-trainbrake","Train brake","train-lap-brake",0f,4f,true,2),
            new("hud-cab-indbrake","Independent brake","loco-auto-brake",0f,32f,false,3),
            new("hud-cab-water","Water injector","injector",0f,1f,false,4),
        };
        var notches=_sim!.GetNativeEngineParam(car,"throttle-notches");
        float max=notches.HasValue&&notches.Value>=1f?notches.Value:8f;
        return new CabHudLever[]
        {
            new("hud-cab-reverser","Reverser","reverser",0f,2f,true,0),
            new("hud-cab-throttle","Throttle","throttle",0f,max,true,1),
            new("hud-cab-dynbrake","Dynamic brake","dynamic-brake",0f,2f,true,2),
            new("hud-cab-trainbrake","Train brake","train-lap-brake",0f,4f,true,3),
            new("hud-cab-indbrake","Independent brake","loco-auto-brake",0f,32f,false,4),
        };
    }

    private void LayoutCabHud20261104(float w,float h,bool live)
    {
        live=live&&SelectedPlayerConsistHealthy93;
        var (x,y,s)=CabHudBounds(w,h);
        var car=live?CabHudVehicle():null;
        if(car is not null)
        {
            var levers=CabHudLevers(car);
            for(int i=0;i<levers.Count;i++)
            {
                var lever=levers[i];int index=i;
                bool has=_sim!.GetNativeEngineSetting(car,lever.Setting).HasValue;
                float cx=x+CabHudSlotX[lever.Slot]*s;
                AddControl(new UiControl{Id=lever.Id,Text=lever.Label,X=cx-15f*s,Y=y+24f*s,W=30f*s,H=78f*s,HitOnly=true,
                    Enabled=has,DisabledReason=has?null:"This locomotive has no "+lever.Label.ToLowerInvariant()+" control.",
                    OnClick=()=>{_cabHudDrag=index;SetCabHudLeverFromPointer(index);}});
            }
        }
        else _cabHudDrag=-1;
        void CabButton(string id,string text,float px,Action? action,string image,bool enabled,string? reason=null)
            =>DriverButton(id,text,x+px*s,y+117f*s,32f*s,32f*s,action is null?null:()=>{if(PlayerDrivingInputAllowed93)action();},image,enabled&&SelectedPlayerConsistHealthy93&&AuthoredControlEnabled98(id),reason);
        ResolveDecoupleEntryGating(out bool decoupleEnabled,out string? decoupleReason);
        CabButton("hud-decouple",_decoupleMode?"Disable decouple mode":"Enable decouple mode",16f,ToggleDecoupleMode,
            _decoupleMode?"hud_btn_decouple_on.png":"hud_btn_decouple_off.png",decoupleEnabled,decoupleReason);
        bool sanding=car is not null&&_sim!.GetNativeEngineSetting(car,"sanding") is {HasValue:true} sand&&sand.Value>.5f;
        CabButton("hud-cab-sander","Sander",56f,ToggleCabHudSander20261104,sanding?"hud_btn_sander_on.png":"hud_btn_sander_off.png",
            car is not null,car is null?"No active locomotive":null);
        CabButton("hud-lights","Headlights",96f,ToggleHeadlightCommand,"hud_btn_lights_off.png",live);
        // Original TrainControlsHUDlib live://button/horn is one native pulse, as on the DCC panel.
        CabButton("hud-horn","Horn",138f,SoundHudHorn83,"hud_btn_horn_off.png",live);
    }

    private void DrawCabHud20261104(float w,float h)
    {
        var (x,y,s)=CabHudBounds(w,h);
        var car=HasActiveUiManager?CabHudVehicle():null;
        bool steam=car is not null&&CabHudSteam(car);
        DriverImage(steam?"hud_background_steam.png":"hud_background_diesel.png",x,y,CabHudW*s,CabHudH*s);
        if(car is null||Art("hud_slider.png") is not UiImage knob)return;
        foreach(var lever in CabHudLevers(car))
        {
            var value=_sim!.GetNativeEngineSetting(car,lever.Setting);
            if(!value.HasValue)continue;
            float t=lever.Max>lever.Min?Math.Clamp((value.Value-lever.Min)/(lever.Max-lever.Min),0f,1f):0f;
            float cy=y+(CabHudTravelBottom-t*(CabHudTravelBottom-CabHudTravelTop))*s;
            float cx=x+CabHudSlotX[lever.Slot]*s;
            // hud_slider.png's visible bar is x2..14, y2..8 of its 16x16 frame; centre it on the slot.
            const float k=1.7f;
            _ui!.Image(knob,cx-8f*k*s,cy-5f*k*s,16f*k*s,16f*k*s,Vector4.One);
        }
    }

    private void SetCabHudLeverFromPointer(int index)
    {
        if(!PlayerDrivingInputAllowed93){_cabHudDrag=-1;return;}
        if(CabHudVehicle() is not {} car){_cabHudDrag=-1;return;}
        var levers=CabHudLevers(car);
        if(index<0||index>=levers.Count){_cabHudDrag=-1;return;}
        var lever=levers[index];
        var (_,y,s)=CabHudBounds(ShellUiW,ShellUiH);
        float t=Math.Clamp((y+CabHudTravelBottom*s-UiPointer.Y)/((CabHudTravelBottom-CabHudTravelTop)*s),0f,1f);
        float value=lever.Min+t*(lever.Max-lever.Min);
        if(lever.Discrete)value=MathF.Round(value);
        SetCabHudLever20261104(car,lever,value);
    }

    /// <summary>One write through the native setter; unchanged values are not re-sent every drag frame.</summary>
    private void SetCabHudLever20261104(TrainVehicle car,CabHudLever lever,float value)
    {
        if (!PlayerDrivingInputAllowed93 || !ActiveUiMembers().Contains(car) || !SelectedDriverAllowsUserControl115)
        {
            _cabHudDrag = -1;
            return;
        }
        var current=_sim!.GetNativeEngineSetting(car,lever.Setting);
        if(current.HasValue&&MathF.Abs(current.Value-value)<.0001f)return;
        var status=_sim.SetNativeEngineSetting(car,lever.Setting,value);
        if(status!=NativeEngineQueryStatus.Success)
        {
            PlayerMessage(lever.Label+": "+status);
            DebugLog.Add(DebugSeverity.Warning,"cab-hud",lever.Setting+" refused: "+status);
            _cabHudDrag=-1;return;
        }
        _sessionDirty=true;
    }

    // fix8: Legacy DriverModule Cab-panel reminders (IdleCabinPanel, Cab mode = manager model 2; DCC model 1 shows
    // none). Original strings from assets/backend/driver-module-source83.json string-table; the page is the recorded
    // original MessageTicker style 3 (rect [73,H-112,W-193,H-88] dp, one trainz-text 'tickertext' slot), polled every
    // 0.5 s of world time and rotated every 15 s when several reminders apply.
    private const string CabReminderHtml20261104="<html help-label=Message_Ticker><body><table cellspacing=3 width=100%><tr><td align=center><nowrap><b><trainz-text id='tickertext'></trainz-text></b></nowrap></td></tr></table></body></html>";
    private double _cabReminderPolled20261104=double.NaN;
    private int _cabReminderPolls20261104;
    private Dictionary<string,string>? _cabReminderStrings20261104;
    private string CabReminderString20261104(string key,string fallback)
    {
        if(_cabReminderStrings20261104 is null)
        {
            _cabReminderStrings20261104=new(StringComparer.Ordinal);
            try
            {
                using var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_options.AssetsDir,"backend","driver-module-source83.json")));
                foreach(var p in doc.RootElement.GetProperty("config").GetProperty("string-table").EnumerateObject())
                    if(p.Value.ValueKind==System.Text.Json.JsonValueKind.String)_cabReminderStrings20261104[p.Name]=p.Value.GetString()!;
            }
            catch(Exception error)when(error is IOException or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException)
            {DebugLog.Add(DebugSeverity.Warning,"cab-reminders","original DriverModule strings unavailable: "+error.Message);}
        }
        return _cabReminderStrings20261104.TryGetValue(key,out var text)&&text.Length>0?text:fallback;
    }
    private void UpdateCabReminders20261104()
    {
        if(_gslHost is not {} host||_sim is not {} world)return;
        double now=world.FrameTime.Seconds;
        if(!double.IsNaN(_cabReminderPolled20261104)&&now>=_cabReminderPolled20261104&&now-_cabReminderPolled20261104<.5)return;
        _cabReminderPolled20261104=now;
        var car=CabHudActive?CabHudVehicle():null;
        var messages=new List<string>(3);
        if(car is not null&&world.ResolveNativePriorityManager(world.NativeManagerIdentityOf(car)).ManagerGraph.State.Mode==2)
        {
            if(world.GetNativeEngineSetting(car,"sanding") is {HasValue:true} sand&&sand.Value>.5f)
                messages.Add(CabReminderString20261104("html_sanding_reminder","Locomotive sanders are active."));
            // Native manager +0xc8 (the cab wheelslip_light source). fix10: the original touch-interface threshold
            // (IdleCabinPanel / IdleCabinSteamPanel: GetEngineParam("wheelslip") > 0.005), not fix8's 0.5.
            if(world.GetNativeEngineParam(car,"wheelslip") is {HasValue:true} slip&&slip.Value>.005f)
                messages.Add(CabReminderString20261104("html_wheelslip_reminder","Wheelslip is occurring."));
            // fix10: the original steam-only reminder (IdleCabinSteamPanel: GetEngineParam("thrashing") > 1.0).
            if(world.GetNativeEngineType(car) is {HasValue:true} type&&type.Value==2f&&
                world.GetNativeEngineParam(car,"thrashing") is {HasValue:true} thrash&&thrash.Value>1f)
                messages.Add(CabReminderString20261104("html_thrashing_reminder","Steam locomotive is being excessively drafted."));
        }
        if(SessionGuidance20261105() is {} guidance)messages.Add(guidance);
        if(messages.Count==0){host.SetCabReminderTicker20261104(null);return;}
        float d=DriverDp;
        int width=(int)MathF.Round((_shellReferenceSize?.X??ClientSize.X)/d),height=(int)MathF.Round((_shellReferenceSize?.Y??ClientSize.Y)/d);
        if(width<320||height<320)return;
        string text=messages[(int)(now/15)%messages.Count];
        _cabReminderPolls20261104++;
        host.SetCabReminderTicker20261104(new(true,new[]{73,height-112,width-193,height-88},CabReminderHtml20261104,text,3,now,
            _cabReminderPolls20261104,car?.SourceKey,GslHost.CabReminderConsumer20261104));
    }

    /// <summary>fix10: British Midlands Local Passenger Service. After the fourth station the session only says "OK
    /// Driver, back her up into the yard now." and finishes when consists_parked reaches 3 (score 90+, the coaches in
    /// carriage siding CS1/CS2, the Class 37 stopped at ES1/ES2 outside the shed). What to do is only on the intro's
    /// last page (html_bm_local_passenger_info_6), so the ticker repeats that original instruction until the session
    /// completes.</summary>
    private string? SessionGuidance20261105()
    {
        if(_gslHost?.DirectSessionRuntime83?.Sessions.GetValueOrDefault("447264-100004") is not {State:CompiledSessionState83.Active} session)
            return null;
        double score=session.Statics.TryGetValue("variable:score",out var value)&&value is not null
            ?Convert.ToDouble(value,System.Globalization.CultureInfo.InvariantCulture):0;
        return score>=100?"Put the coaches back in the carriage sidings, and the loco back outside the shed.":null;
    }

    /// <summary>Release, cancel or focus loss ends the drag; the lever stays where it was released.</summary>
    private void UpdateCabHud20261104()
    {
        UpdateCabReminders20261104();
        if(_cabHudDrag<0)return;
        if(!PlayerDrivingInputAllowed93||!CabHudActive||DriverKeyboardBlocked||!_shellFocus||_pointerRouter.Cancelled||_mobileTouch136.SuppressTap||!UiPointerDown)
            _cabHudDrag=-1;
        else SetCabHudLeverFromPointer(_cabHudDrag);
    }

    /// <summary>Cab mode keyboard: W/Up and S/Down move the power lever one notch per press. Returns true while
    /// Cab mode owns the keys, so the DCC W/S path never reapplies a stale DCC demand.</summary>
    private bool UpdateCabHudKeys20261104()
    {
        if(!PlayerDrivingInputAllowed93){_cabHudKeyUp=_cabHudKeyDown=false;return CabHudActive;}
        if(!CabHudActive){_cabHudKeyUp=_cabHudKeyDown=false;return false;}
        bool up=!FreeCameraActive&&(KeyboardState.IsKeyDown(Keys.W)||KeyboardState.IsKeyDown(Keys.Up));
        bool down=!FreeCameraActive&&(KeyboardState.IsKeyDown(Keys.S)||KeyboardState.IsKeyDown(Keys.Down));
        bool upPressed = up && !_cabHudKeyUp;
        bool downPressed = down && !_cabHudKeyDown;
        if ((upPressed || downPressed) && CabHudVehicle() is { } car)
        {
            var lever=CabHudLevers(car)[1];
            var current=_sim!.GetNativeEngineSetting(car,lever.Setting);
            if(current.HasValue)
            {
                float step=lever.Discrete?1f:(lever.Max-lever.Min)/10f;
                SetCabHudLever20261104(car,lever,Math.Clamp(current.Value+(upPressed?step:-step),lever.Min,lever.Max));
            }
        }
        _cabHudKeyUp=up;_cabHudKeyDown=down;
        return true;
    }

    private void ToggleCabHudSander20261104()
    {
        if(!PlayerDrivingInputAllowed93)return;
        if(CabHudVehicle() is not {} car)return;
        bool on=_sim!.GetNativeEngineSetting(car,"sanding") is {HasValue:true} v&&v.Value>.5f;
        var status=_sim.SetNativeEngineSetting(car,"sanding",on?0f:1f);
        if(status!=NativeEngineQueryStatus.Success)PlayerMessage("Sander: "+status);
    }
}
