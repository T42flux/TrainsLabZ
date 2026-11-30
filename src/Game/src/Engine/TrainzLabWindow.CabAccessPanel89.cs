using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Optional PORT accessibility surface. This never participates in a 3D ray.
    private bool _cabAccessOpen89,_cabAccessCapture89;
    private CabControlRuntime? _cabAccessOwner89;
    private int _cabAccessPage89;
    private readonly Dictionary<string,CabControlRuntime.Control> _cabAccessRows89=new(StringComparer.Ordinal);
    private bool CabAccessCovered89=>DriverOtherUiOwnsInput||_driverRosterOpen||
        _commandDragDriver78 is not null||SessionBrowserOwnsInput83||GameplayAwardOwnsInput83||
        SourceHelpOwnsInput78||DebugTyping||DriverMapVisible||_achievements78 is not null||_vehicleDetails78 is not null;

    private bool TryCabAccessOwner89(out CabControlRuntime? owner,out string reason,bool opening=false)
    {
        owner=_scene?.CurrentCabView?.Controls;reason="Select a live cab interior first.";
        if(_shellState is not(ShellStateKind.Driver or ShellStateKind.Paused)||!InteriorCameraActive||
            !_shellFocus||_pointerRouter.Cancelled||owner is null||!CurrentCabPointerOwner89(owner)||
            owner.Vehicle.SourceKey!=_activeSelectedVehicleKey||_gslHost is not{Available:true,IsInProcess83:true})return false;
        if(!opening&&CabAccessCovered89){reason="Another window owns input.";return false;}
        string cls=owner.Source.ClassName;
        if(!string.IsNullOrEmpty(cls)&&cls is not("DefaultLocomotiveCabin" or "GenCabin" or "DD40Cabin" or "DefaultSteamCabin" or "Bigsteam_Interior"))
        {reason="This cab has no admitted source handler: "+cls;return false;}
        try
        {
            var world=_sim!;uint identity=world.NativeManagerIdentityOf(owner.Vehicle);
            var manager=world.ResolveNativePriorityManager(identity);var state=manager.ManagerGraph.State;
            if(!NativeTrainControl.AllowsUserControl((int)state.ControlType,world.DriverOwnerFor(manager.Key).IsLive(),state.ForceEnabled==1))
            {reason="The current native manager does not allow user control.";return false;}
        }
        catch(Exception error)when(error is InvalidDataException or IOException or InvalidOperationException or TimeoutException)
        {reason=error.Message;return false;}
        reason="";return true;
    }
    private bool CabAccessOwnerAuthorized89(CabControlRuntime owner)
        =>_cabAccessOpen89&&ReferenceEquals(owner,_cabAccessOwner89)&&
          TryCabAccessOwner89(out var current,out _)&&ReferenceEquals(current,owner);
    private bool CabAccessControlAuthorized89(CabControlRuntime owner,CabControlRuntime.Control control)
        =>CabAccessOwnerAuthorized89(owner)&&control.Visible&&!control.Locked&&control.PointerInteractive&&
          owner.Controls.TryGetValue(control.Name,out var current)&&ReferenceEquals(current,control);

    private void AppendCabAccessTools89()
    {
        bool enabled=TryCabAccessOwner89(out _,out string reason,opening:true);
        _toolbarEntries.Add(new ToolbarEntry("Cab controls (port)","",Math.Max(0,(_sourceToolsGroups83?.Length??1)-1),OpenCabAccessPanel89,enabled,enabled?null:reason));
        if(_sourceToolsGroups83 is{Length:>0})_sourceToolsGroups83[^1]++;
    }
    private void OpenCabAccessPanel89()
    {
        // Close only menus through their real owners; do not force gameplay mode,
        // resume clocks or change the physical camera/vehicle to gain admission.
        CloseDriverToolbarMenus();_driverRosterOpen=false;CloseDriverCommandMenu();CancelFreeCameraGesture();
        ReleaseCabControlPointer89();
        if(!TryCabAccessOwner89(out var owner,out string reason)){PlayerMessage(reason);return;}
        _uiPressedControl=_uiPressActivatedControl=null;_junctionTap.Cancel();_driverDccDragging=false;
        _driverTrainPick=null;_quickDriveRoutePick=null;
        CancelQuickDriveTrackPointer88();CancelQuickDriveWindowGesture83();CancelQuickDriveListGesture96();
        _cabAccessOwner89=owner;_cabAccessPage89=0;_cabAccessOpen89=true;
    }
    private void CloseCabAccessPanel89()=>ReleaseCabControlPointer89();
    private void ReconcileCabAccessPanel89()
    {
        if(!_cabAccessOpen89)return;
        if(_cabAccessOwner89 is not{}owner||!CabAccessOwnerAuthorized89(owner))CloseCabAccessPanel89();
        else if(_cabAccessCapture89&&_cabPointerControl is{}held&&!CabAccessControlAuthorized89(owner,held))CloseCabAccessPanel89();
    }
    private void ChangeCabAccessPage89(int delta)
    {
        if(_cabAccessOwner89 is not{}owner||!CabAccessOwnerAuthorized89(owner)){CloseCabAccessPanel89();return;}
        ReleaseCabControlPointer89(clearHover:false);
        _cabAccessPage89=Math.Max(0,_cabAccessPage89+delta);
    }

    private bool HandleCabAccessPointer89(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(!_cabAccessOpen89)return false;
        if(_cabAccessOwner89 is not{}owner||!CabAccessOwnerAuthorized89(owner))
        {CloseCabAccessPanel89();_shellClickConsumed=true;_uiPressedControl=_uiPressActivatedControl=null;return true;}
        if(_cabAccessCapture89)
        {
            // Exactly the existing cab capture/delta/release router; do not also
            // dispatch this sample to generic UI, 3D, camera or train selection.
            HandleCabControlPointer(point,hit,false,down,accessSurface:true);
            return true;
        }
        CabControlRuntime.Control? control=null;
        if(hit is not null)_cabAccessRows89.TryGetValue(hit.Id,out control);
        if(control is not null&&!CabAccessControlAuthorized89(owner,control))
        {CloseCabAccessPanel89();_shellClickConsumed=true;return true;}
        bool row=control is not null;
        HandleCabControlPointer(point,hit,pressed&&row,down,accessSurface:true,accessControl:control);
        if(row){_uiPressedControl=_uiPressActivatedControl=null;_shellClickConsumed=true;return true;}
        // Navigation/close alone use the established generic UI click router.
        // Every other point is a modal backdrop, never a click through the cab.
        if(hit?.Id is "cab-access-close" or "cab-access-prev" or "cab-access-next")return false;
        _uiPressedControl=_uiPressActivatedControl=null;_shellClickConsumed=true;return true;
    }

    private CabControlRuntime.Control[] CabAccessControls89(CabControlRuntime owner)
        =>owner.Slots.Where(c=>c is{Visible:true,Locked:false,PointerInteractive:true}).Select(c=>c!).ToArray();
    private (float X,float Y,float W,float H,float S,int Rows) CabAccessBounds89(float w,float h)
    {
        float s=MathF.Min(w/800f,h/600f),pw=760*s,ph=550*s;
        return ((w-pw)/2,(h-ph)/2,pw,ph,s,6);
    }
    private bool LayoutCabAccessPanel89(float w,float h)
    {
        ReconcileCabAccessPanel89();if(!_cabAccessOpen89||_cabAccessOwner89 is not{}owner)return false;
        _shellControls.Clear();_driverBackdropControls.Clear();_cabAccessRows89.Clear();
        var b=CabAccessBounds89(w,h);var controls=CabAccessControls89(owner);
        int pages=Math.Max(1,(controls.Length+b.Rows-1)/b.Rows);_cabAccessPage89=Math.Clamp(_cabAccessPage89,0,pages-1);
        void Button(string id,string text,float x,float y,float width,Action action,bool enabled=true)
            =>AddControl(new UiControl{Id=id,Text=text,X=b.X+x*b.S,Y=b.Y+y*b.S,W=width*b.S,H=34*b.S,OnClick=action,Enabled=enabled,HitOnly=true});
        Button("cab-access-close","Close",660,12,85,CloseCabAccessPanel89);
        Button("cab-access-prev","Previous",12,500,100,()=>ChangeCabAccessPage89(-1),_cabAccessPage89>0);
        Button("cab-access-next","Next",640,500,100,()=>ChangeCabAccessPage89(1),_cabAccessPage89+1<pages);
        for(int i=0;i<b.Rows&&_cabAccessPage89*b.Rows+i<controls.Length;i++)
        {
            var c=controls[_cabAccessPage89*b.Rows+i];string id="cab-access-row:"+c.Name;
            _cabAccessRows89.Add(id,c);
            AddControl(new UiControl{Id=id,Text=c.Name,X=b.X+12*b.S,Y=b.Y+(116+i*62)*b.S,W=736*b.S,H=58*b.S,HitOnly=true});
        }
        return true;
    }
    private static string CabAccessBinding89(CabControlRuntime owner,CabControlRuntime.Control control)
    {
        if(DesktopCabInteraction16.IsParkingBrake(owner.Source.Kuid,control.Source))return "port pointer adapter parking/handbrake binding";
        string cls=owner.Source.ClassName??"DefaultLocomotiveCabin",name=control.Name;
        bool steam=cls is "DefaultSteamCabin" or "Bigsteam_Interior";
        if(steam&&name is "reverser" or "regulator" or "trainbrake_lever" or "trainbrakelap_lever" or "independantbrake_lever" or "sanding_lever" or "light_switch" or "water_injector_0" or "water_injector_1" or "blower" or "horn")return "Source engine binding";
        if(!steam&&name is "throttle_lever" or "reverser_lever" or "trainbrake_lever" or "trainbrakelap_lever" or "independantbrake_lever" or "dynamicbrake_lever" or "pantograph_lever" or "light_switch" or "throttle_brake_lever" or "horn")return "Source engine binding";
        if(cls=="DD40Cabin"&&name is "fan_switch" or "wiper_switch")return "Source cab animation / indicator";
        if(cls=="DD40Cabin"&&name is "switch_3" or "switch_4" or "switch_5" or "switch_6" or "switch_7" or "switch_8")return "Source local switch / indicator only";
        if(cls=="GenCabin"&&name is "switch0" or "switch1" or "switch2" or "switch3" or "switch4" or "switch5" or "switch6" or "switch7")return "Source local switch / indicator only";
        return steam?"Local/saved source control; no mapped engine action":"Source base handler is a no-op; no engine action";
    }
    private void DrawCabAccessPanel89(float w,float h)
    {
        if(_ui is null||_cabAccessOwner89 is not{}owner)return;
        var b=CabAccessBounds89(w,h);
        _ui.Rect(0,0,w,h,new Vector4(0,0,0,.65f));_ui.Rect(b.X,b.Y,b.W,b.H,ShellPanel);
        void Text(float x,float y,string text,float size=1)=>_ui.Text(b.X+x*b.S,b.Y+y*b.S,text,ShellInk,size*b.S);
        Text(14,14,"Cab controls (port)",1.1f);
        Text(14,44,Fit(owner.Vehicle.SourceKey+" / "+owner.Source.Kuid+" / "+owner.Source.ClassName,90),.8f);
        Text(14,65,"Hold a row and drag vertically; release ends selection. Source mousespeed applies.",.78f);
        Text(14,84,"Alternate input only: 3D occlusion is unchanged. Local controls need not affect the engine.",.73f);
        foreach(var pair in _cabAccessRows89)
        {
            var hit=_shellControls.FirstOrDefault(c=>c.Id==pair.Key);if(hit is null)continue;var c=pair.Value;
            _ui.Rect(hit.X,hit.Y,hit.W,hit.H,ReferenceEquals(c,_cabPointerControl)?new Vector4(.14f,.30f,.4f,1):ShellRow);
            _ui.Text(hit.X+8*b.S,hit.Y+5*b.S,Fit(c.Name+"  ("+c.Kind+")",75),ShellInk,.9f*b.S);
            _ui.Text(hit.X+8*b.S,hit.Y+23*b.S,$"value {c.Value:G6}  target {c.Target:G6}  [{c.Minimum:G6}, {c.Maximum:G6}]  mouse {c.MouseSpeed:G6}",ShellCyan,.75f*b.S);
            _ui.Text(hit.X+8*b.S,hit.Y+39*b.S,CabAccessBinding89(owner,c),ShellAmber,.7f*b.S);
        }
        foreach(var id in new[]{"cab-access-close","cab-access-prev","cab-access-next"})
        {
            var c=_shellControls.FirstOrDefault(c=>c.Id==id);if(c is null)continue;
            _ui.Rect(c.X,c.Y,c.W,c.H,ShellRow);_ui.Text(c.X+5*b.S,c.Y+8*b.S,c.Text,c.Enabled?ShellInk:ShellAmber,.85f*b.S);
        }
        Text(140,510,$"Page {_cabAccessPage89+1} / {Math.Max(1,(CabAccessControls89(owner).Length+b.Rows-1)/b.Rows)} — visible, unlocked source controls",.75f);
        if(_cabAccessRows89.Count==0)Text(16,140,"No visible, unlocked pointer-interactive source controls.",.9f);
    }
}
