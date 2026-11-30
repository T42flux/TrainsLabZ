using OpenTK.Mathematics;

namespace TrainzLab.Engine;

// The UI selects an existing physical connection. Proximity and fitted app
// lengths cannot establish either a coupling or its physical end identity.
internal static class NativeCouplerUi118
{
    internal static bool TryEnds(NativeMotionVehicle a,NativeMotionVehicle b,out bool frontA,out bool frontB)
    {
        frontA=ReferenceEquals(a.Front,b);frontB=ReferenceEquals(b.Front,a);
        bool rearA=ReferenceEquals(a.Rear,b),rearB=ReferenceEquals(b.Rear,a);
        return frontA!=rearA&&frontB!=rearB&&
            (frontA?a.FrontConnected:a.RearConnected)&&
            (frontB?b.FrontConnected:b.RearConnected);
    }

    internal static bool TryHitBounds(float cx,float cy,float width,float height,float w,float h,
        out (float X,float Y,float W,float H) bounds)
    {
        bounds=default;
        if(!float.IsFinite(cx)||!float.IsFinite(cy)||!float.IsFinite(width)||!float.IsFinite(height)||
            !float.IsFinite(w)||!float.IsFinite(h)||w<=0||h<=0)return false;
        float hw=MathF.Max(32,width)/2,hh=MathF.Max(32,height)/2;
        float x=MathF.Max(0,cx-hw),y=MathF.Max(0,cy-hh);
        float right=MathF.Min(w,cx+hw),bottom=MathF.Min(h,cy+hh);
        if(right<=x||bottom<=y)return false;
        bounds=(x,y,right-x,bottom-y);return true;
    }
}

public sealed partial class TrainzLabWindow
{
    private TrainSim? _decoupleWorld118;
    private object? _decoupleManager118;
    private TrainVehicle[]? _decoupleMembers118;
    private DriverAssignment? _decoupleDriver118;
    private ulong _decoupleSelectionSerial118;

    private void RetireManualDecoupleSelection118(object nextManager)
    {
        // A queued command retains its own target when the player merely
        // views another train. Only a manual marker selection follows the
        // current viewing selection; reselecting its same manager is inert.
        if(_queuedDecouple is null&&_sim?.NativeWorld is null&&!ReferenceEquals(_decoupleManager118,nextManager))
            ExitDecoupleMode();
    }

    private void ClearDecoupleSelection118()
    {
        _decoupleWorld118=null;_decoupleManager118=null;_decoupleMembers118=null;_decoupleDriver118=null;
        _decoupleSelectionSerial118++;
        if(_uiPressedControl?.StartsWith("coupler-marker-",StringComparison.Ordinal)==true)_uiPressedControl=null;
        if(_uiPressActivatedControl?.StartsWith("coupler-marker-",StringComparison.Ordinal)==true)_uiPressActivatedControl=null;
    }

    private void CaptureDecoupleSelection118(object manager,IReadOnlyList<TrainVehicle> members)
    {
        ClearDecoupleSelection118();
        _decoupleWorld118=_sim;_decoupleManager118=manager;_decoupleMembers118=members.ToArray();
        _decoupleDriver118=_sim?.NativeWorld is not null?
            _sim.QuickDriveRouteDriver(new(_sim,manager,_sim.NativeManagerIdentityOf(members[0]))):
            (manager as Train)?.Driver;
    }

    private bool TryResolveNativeDecoupleTarget118(out NativeQuickDriveRouteTarget? target,
        out IReadOnlyList<TrainVehicle> members,out string reason)
    {
        target=null;members=Array.Empty<TrainVehicle>();reason="No active train.";
        if(_sim?.NativeWorld is null)return false;
        if(HasSelectedNativeRouteManager)target=_quickDriveNativeSelection;
        else if(ActiveShellTrain() is{}train)target=new(_sim,train,train.NativeIdentity);
        if(target is null||!_sim.TryQuickDriveRouteMembers(target,out members)||members.Count<2)
        {reason="Select a coupled train.";return false;}
        float speed=_sim.QuickDriveRouteSpeed(target);
        if(!float.IsFinite(speed)||MathF.Abs(speed)>.01f)
        {reason="Stop the train before decoupling.";return false;}
        if(!SelectedDriverAllowsUserControl115)
        {reason="Release script/AI control before decoupling.";return false;}
        if(_sim.QuickDriveRouteDriver(target) is null)
        {reason="Assign a driver to this consist first.";return false;}
        bool connected=false;
        for(int i=1;i<members.Count;i++)
            if(members[i-1].SourceGeometry is{}a&&members[i].SourceGeometry is{}b&&
                NativeCouplerUi118.TryEnds(a.Motion,b.Motion,out _,out _))
            {connected=true;break;}
        if(!connected)
        {reason="The selected train has no connected native coupling.";return false;}
        reason="";return true;
    }

    private void EnterNativeDecoupleMode118()
    {
        DecoupleEntryAttempts++;
        ClearDecoupleSelection118();_decoupleWorld118=_sim;
        _decoupleRouteTarget=null;_decoupleTrain=null;
        _decoupleMode=true;DecoupleModeEntries++;
        // Original 0x44a3c4 dispatches this table entry directly to world history
        // after enabling manual coupler mode. Queued marker commands own a separate path.
        _worldMessageText ??= NativeDriverMessageText.Load(_options.AssetsDir);
        string notice = _worldMessageText.InterfaceText98("$drvr_decouple_msg");
        _sim!.DriverMessageEvents.History.Append(notice);
        NotifySourceDriverHistory83();
        _driverMenuOpen=_driverCameraOpen=_driverToolsOpen=_driverHelpOpen=false;CloseDriverCommandMenu();
        PlayerMessage("Decouple mode: tap a coupling marker.", recordHistory: false);
    }

    private bool ValidateDecoupleSelection118(out string reason)
    {
        reason="Decouple mode off: the selected coupling changed.";
        if(!_decoupleMode||!ReferenceEquals(_decoupleWorld118,_sim)||_sim is null||
            _decoupleMembers118 is not{}before||before.Length<2)return false;
        if(_decoupleRouteTarget is{}target)
        {
            if(!ReferenceEquals(target.Manager,_decoupleManager118)||
                !_sim.TryQuickDriveRouteMembers(target,out var current)||!before.SequenceEqual(current)||
                !ReferenceEquals(_decoupleDriver118,_sim.QuickDriveRouteDriver(target)))return false;
            bool selected=_queuedDecouple is{}pending?ReferenceEquals(pending.Train,target.Manager):
                target.Manager is Train train?ReferenceEquals(ActiveShellTrain(),train):
                HasSelectedNativeRouteManager&&ReferenceEquals(_quickDriveNativeSelection?.Manager,target.Manager);
            if(!selected)return false;
            float speed=_sim.QuickDriveRouteSpeed(target);
            if(!float.IsFinite(speed)||MathF.Abs(speed)>.01f)
            {reason="Decouple mode off: the train is moving.";return false;}
            var state=_sim.ResolveNativePriorityManager(target.ManagerIdentity).ManagerGraph.State;
            if(!NativeTrainControl.AllowsUserControl((int)state.ControlType,
                _sim.DriverOwnerFor(target.Manager).IsLive(),state.ForceEnabled==1))
            {reason="Decouple mode off: source control changed.";return false;}
            return true;
        }
        return _decoupleTrain is{}legacy&&ReferenceEquals(legacy,_decoupleManager118)&&
            _sim.Trains.Contains(legacy)&&!legacy.Consumed&&before.SequenceEqual(legacy.Vehicles)&&
            ReferenceEquals(legacy.Driver,_decoupleDriver118)&&
            (_queuedDecouple is not null||ReferenceEquals(ActiveShellTrain(),legacy))&&
            legacy.ControlOwner==TrainControlOwner.Manual&&float.IsFinite(legacy.Speed)&&MathF.Abs(legacy.Speed)<=.01f;
    }

    private bool TryNativeCouplerWorldPoint118(TrainVehicle a,TrainVehicle b,out Vector3 point)
    {
        point=default;
        if(_sim?.AuthoredGeometry is not{}world||a.SourceGeometry is not{}ag||b.SourceGeometry is not{}bg||
            !NativeCouplerUi118.TryEnds(ag.Motion,bg.Motion,out bool frontA,out bool frontB))return false;
        var pa=NativeNormalReadback.RenderPosition(world.Geometry.Point(ag,
            frontA?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler).Coordinates);
        var pb=NativeNormalReadback.RenderPosition(world.Geometry.Point(bg,
            frontB?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler).Coordinates);
        point=(pa+pb)*.5f;return float.IsFinite(point.X)&&float.IsFinite(point.Y)&&float.IsFinite(point.Z);
    }

    private void RegisterCouplerMarkerControls118(float w,float h)
    {
        _couplerMarkers.Sort((a,b)=>b.Depth.CompareTo(a.Depth));
        foreach(var marker in _couplerMarkers)
        {
            if(!NativeCouplerUi118.TryHitBounds(marker.Screen.X,marker.Screen.Y,marker.WidthPx,marker.SizePx,w,h,out var b))continue;
            int cut=marker.Cut;ulong serial=_decoupleSelectionSerial118;
            DriverButton("coupler-marker-"+cut,"",b.X,b.Y,b.W,b.H,()=>
            {if(serial==_decoupleSelectionSerial118)SplitAtCouplerMarker(cut);});
            _shellControls[^1].HitOnly=true;
        }
    }

    private void SplitNativeDecoupleMarker118(int cut)
    {
        if(_sim is null||_decoupleRouteTarget is not{}target||_decoupleMembers118 is not{}members||
            cut<=0||cut>=members.Length)return;
        if(_decoupleTrain is{}train&&!QueuedDecoupleAllowsCut(train,cut))return;
        if(!TryNativeCouplerWorldPoint118(members[cut-1],members[cut],out _))
        {ExitDecoupleMode("The selected coupling is no longer connected.");return;}
        int before=_sim.CouplerBreakEndpointCalls;
        bool accepted=_sim.TrySplitQuickDriveRouteConsist(target,cut,out string detail);
        LastMarkerSplitPath="native-0x5437ec";LastMarkerSplitEndpointDelta=_sim.CouplerBreakEndpointCalls-before;
        PlayerMessage(detail);
        if(!accepted)return;
        _sessionDirty=true;
        if(_decoupleTrain is{}queuedTrain)CompleteQueuedDecouple(queuedTrain);
        RestoreAutoCoupleArming(false);ExitDecoupleMode();RefreshTrainHorns();
    }
}
