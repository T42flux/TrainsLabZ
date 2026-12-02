using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private NativeQuickDriveRouteTarget? _quickDriveDeleteTarget;
    private NativeQuickDriveRouteDescriptor? _quickDriveDeletePreview;
    private NativeQuickDriveRouteTarget? _quickDriveNativeSelection;
    private NativeQuickDriveRouteTarget? _selectDriverRouteTarget;
    private NativeQuickDriveRouteTarget? _quickDriveRoutePick;
    private string? _quickDriveRoutePickKey;
    internal bool QuickDriveDeleteConfirmationOpen=>_quickDriveDeleteTarget is{} target&&
        ReferenceEquals(target.World,_sim);

    // Root's ActiveShellTrain entry adapter uses this instead of returning the
    // unrelated application Train left at _consistIndex for a native clone.
    private bool HasSelectedNativeRouteManager=>SelectedNativeRouteMembers().Count>0;
    private IReadOnlyList<TrainVehicle> SelectedNativeRouteMembers()
    {
        if(_quickDriveNativeSelection is{} target&&ReferenceEquals(target.World,_sim))
        {
            if(_sim!.TryQuickDriveRouteMembers(target,out var members)&&
                (_activeSelectedVehicleKey is null||members.Any(c=>c.SourceKey==_activeSelectedVehicleKey)))return members;
            // Follow the selected physical car through a genuine membership
            // migration, just as ordinary application selection does.
            foreach(var current in _sim.QuickDriveRouteTargets())
                if(_sim.TryQuickDriveRouteMembers(current,out var moved)&&moved.Any(c=>c.SourceKey==_activeSelectedVehicleKey))
                {
                    if(current.Manager is Train train)
                    {_consistIndex=_sim.Trains.IndexOf(train);_quickDriveNativeSelection=null;return Array.Empty<TrainVehicle>();}
                    _quickDriveNativeSelection=current;return moved;
                }
        }
        _quickDriveNativeSelection=null;return Array.Empty<TrainVehicle>();
    }
    private bool TryPickNativeRouteTarget(Vector2 pixel,out NativeQuickDriveRouteTarget? picked,out string? vehicleKey)
    {
        picked=null;vehicleKey=null;
        if(_scene is null||_sim is null||_camera is null||_shellState is not(ShellStateKind.Driver or ShellStateKind.Paused))return false;
        float w=MathF.Max(1,ClientSize.X),h=MathF.Max(1,ClientSize.Y);
        float tan=MathF.Tan(MathHelper.DegreesToRadians(_camera.EffectiveFovDegrees)*.5f);
        var up=Vector3.Normalize(Vector3.Cross(_camera.Right,_camera.Forward));
        var ray=Vector3.Normalize(_camera.Forward+_camera.Right*((pixel.X/w*2-1)*tan*w/h)+up*((1-pixel.Y/h*2)*tan));
        float nearest=float.PositiveInfinity;
        if(TryPickCompassGround(pixel,out var ground))nearest=(ground-_camera.Position).Length+.15f;
        foreach(var target in _sim.QuickDriveRouteTargets())
        {
            if(!_sim.TryQuickDriveRouteMembers(target,out var members))continue;
            foreach(var car in members)
            {
                if(car.SourceConsistIndex<0||car.SourceConsistIndex>=_scene.Consists.Count)continue;
                var group=_scene.Consists[car.SourceConsistIndex];
                if(group.Hidden||car.SourceVehicleIndex<0||car.SourceVehicleIndex>=group.VehiclePartStarts.Length)continue;
                int start=group.VehiclePartStarts[car.SourceVehicleIndex],count=group.VehiclePartCounts[car.SourceVehicleIndex];
                for(int part=start;part<start+count;part++)
                {
                    var draw=group.Parts[part];if(draw.Hidden)continue;
                    var inverse=Matrix4.Invert(draw.Model);
                    var origin=Vector4.TransformRow(new Vector4(_camera.Position,1),inverse).Xyz;
                    var direction=Vector4.TransformRow(new Vector4(ray,0),inverse).Xyz;
                    if(RayVehicleBox(origin,direction,draw.LocalMin,draw.LocalMax,out float distance)&&distance<nearest)
                    {nearest=distance;picked=target;vehicleKey=car.SourceKey;}
                }
            }
        }
        return picked?.Manager is NativeManagerClone;
    }
    private TrainVehicle? SelectedNativeRouteCameraVehicle()
    {
        var members=SelectedNativeRouteMembers();
        var driver=_quickDriveNativeSelection is{} target?_sim?.QuickDriveRouteDriver(target):null;
        return members.FirstOrDefault(c=>c.SourceKey==_activeSelectedVehicleKey)
            ??members.FirstOrDefault(c=>c.SourceKey==driver?.VehicleKey)??members.FirstOrDefault();
    }
    private DriverAssignment? ActiveUiDriver()=>HasSelectedNativeRouteManager?
        _sim!.QuickDriveRouteDriver(_quickDriveNativeSelection!):ActiveShellTrain()?.Driver;
    private IReadOnlyList<TrainVehicle> ActiveUiMembers()
    {
        var members=SelectedNativeRouteMembers();
        if(members.Count!=0)return members;
        if(ActiveShellTrain() is { } train)return train.Vehicles;
        // ActiveShellTrain can just have resolved a new split manager for this same physical car.
        return _quickDriveNativeSelection is not null?SelectedNativeRouteMembers():Array.Empty<TrainVehicle>();
    }
    private float ActiveUiSpeedKmh=>HasSelectedNativeRouteManager?
        _sim!.QuickDriveRouteSpeed(_quickDriveNativeSelection!)*3.6f:ActiveShellTrain()?.SpeedKmh??0;
    private bool HasActiveUiManager=>HasSelectedNativeRouteManager||ActiveShellTrain() is not null;
    private int SelectedNativeRouteWireId=>_sim!.Trains.Count+
        _sim.ActiveCloneManagers.Where(_sim.IsSplitCloneActive).ToList().IndexOf((NativeManagerClone)_quickDriveNativeSelection!.Manager);
    private Vector3 SelectedNativeRouteTravel()
    {
        var car=SelectedNativeRouteCameraVehicle()??throw new InvalidDataException("No current native camera member.");
        var geometry=car.SourceGeometry??throw new InvalidDataException("Native camera member has no source geometry.");
        var route=_sim!.AuthoredGeometry!.Route.Route;
        var front=route.SamplePoint(NativeTrackTraversal.Advance(route,geometry.Coordinate,geometry.Offsets.FrontCoupler).Coordinate).Coordinates;
        var rear=route.SamplePoint(NativeTrackTraversal.Advance(route,geometry.Coordinate,-geometry.Offsets.RearCoupler).Coordinate).Coordinates;
        var axis=NativeVehicleRenderPlacement.ToRender(NativePortDirection.Difference(front,rear));
        return Vector3.Normalize(axis)*(_sim.PhysicalMembership!.ControlOrientation(car)==0?1: -1);
    }
    private bool ControlSelectedNativeRoute(float value,bool turnaround=false)
    {
        if(!HasSelectedNativeRouteManager)return false;
        if(!SynchronizeQuickDriveRouteObservations())return true;
        if(!_sim!.TryControlQuickDriveRoute(_quickDriveNativeSelection!,value,turnaround,out string reason))
        {PlayerMessage(reason);return true;}
        _driverDcc=value;if(value!=0)_driverLastDccSign=Math.Sign(value);_sessionDirty=true;
        if (_gslHost is { } host &&
            !host.TryNotifyAppliedNativeControl89(_quickDriveNativeSelection!.ManagerIdentity))
            host.SendControl(SelectedNativeRouteWireId,dcc:value,autopilotMode:NativeTrainControl.Manual,clearTarget:true);
        return true;
    }
    private bool ToggleSelectedNativeRouteHeadlight()
    {
        if(!HasSelectedNativeRouteManager)return false;
        if(!SynchronizeQuickDriveRouteObservations())return true;
        var clone=(NativeManagerClone)_quickDriveNativeSelection!.Manager;
        var car=SelectedNativeRouteCameraVehicle()!;
        var lightResult89=_sim!.CycleNativeHeadlightFromHud89(car);
        if(lightResult89!=NativeHeadlightHud89.Result.Success)
            PlayerMessage(lightResult89==NativeHeadlightHud89.Result.PermissionDenied?"Native headlight control is not authorised.":"The selected native headlight owner is unavailable.");
        else
        {
            if (_gslHost is { } host &&
                !host.TryNotifyAppliedNativeControl89(_sim.NativeManagerIdentityOf(car)))
                host.SendControl(SelectedNativeRouteWireId,head:clone.State.MemberFlag!=0,highbeam:clone.State.Highbeam!=0);
            _sessionDirty=true;
            PlayerMessage($"Headlights {NativeHeadlightCycle89.Label(clone.State.MemberFlag!=0,clone.State.Highbeam!=0)}.");
        }
        return true;
    }
    private bool HornDownSelectedNativeRoute()
    {
        if(!HasSelectedNativeRouteManager)return false;
        var car=SelectedNativeRouteMembers().FirstOrDefault(c=>_audio?.ResolveHornForTraincar(c.Spec.Traincar) is not null);
        if(_nativeHeldHornCar is{} previous&&!ReferenceEquals(previous,car))_sim?.SetNativeHornDemand(previous,0);
        _nativeHeldHornCar=car;_nativeHornRequested=car is not null;
        if(car is not null)_sim!.SetNativeHornDemand(car,1);
        return true;
    }
    private bool ToggleSelectedNativeRouteBell()
    {
        if(!HasSelectedNativeRouteManager)return false;
        if(_gslHost is{IsInProcess83:true} direct&&SelectedNativeRouteCameraVehicle() is{}car)
        {
            uint identity=_sim!.NativeManagerIdentityOf(car);
            bool on=!direct.InProcessBellState83(identity);
            direct.SetInProcessBellState83(identity,on);_bellOn=on;_sessionDirty=true;
            return true;
        }
        if(!SynchronizeQuickDriveRouteObservations())return true;
        _bellOn=!_bellOn;_gslHost?.Bell(SelectedNativeRouteWireId,_bellOn);return true;
    }
    private bool SynchronizeQuickDriveRouteObservations()
    {
        if(!_options.Vm)return true;
        string? error=null;
        if(_gslHost is not{Available:true} host||!host.SynchronizeTrainObservations(_clock,_gslState,out error))
        {PlayerMessage(error??"The source train observations are unavailable.");return false;}
        ProcessGsl();return true;
    }
    private void LayoutNativeRouteCouplerMarkers(float w,float h)
    {
        var target=_decoupleRouteTarget;
        if(target is null||_sim is null||!ValidateDecoupleSelection118(out _))
        {ExitDecoupleMode("Decouple mode off: the native target changed.");return;}
        if(_camera is null||w<=1||h<=1)return;
        var members=_decoupleMembers118!;
        var matrix=_camera.ViewMatrix*_camera.ProjectionMatrix(w/h);
        for(int cut=1;cut<members.Length;cut++)
        {
            if(_decoupleTrain is{}train&&!QueuedDecoupleAllowsCut(train,cut))continue;
            if(!TryNativeCouplerWorldPoint118(members[cut-1],members[cut],out var point))continue;
            if(!JunctionOverlay.TryProject(matrix,point,(int)w,(int)h,out var centre,out float depth)||depth<=0||
                !JunctionOverlay.TryProject(matrix,point+Vector3.UnitY*(CouplerMarkerWorldHeight*.5f),(int)w,(int)h,out var top,out _)||
                !JunctionOverlay.TryProject(matrix,point-Vector3.UnitY*(CouplerMarkerWorldHeight*.5f),(int)w,(int)h,out var bottom,out _))continue;
            float size=MathF.Max(12,MathF.Abs(top.Y-bottom.Y)),width=MathF.Max(14,size*CouplerMarkerAspect);
            _couplerMarkers.Add(new(cut,centre,size,width,depth));
        }
        RegisterCouplerMarkerControls118(w,h);
    }

    private bool QuickDriveRouteEditingAllowed()
    {
        if(_sim?.NativeWorld is null||_sim.NativeWorldRefusal is not null)return false;
        if(_options.Vm)
        {
            if(_gslHost is not{Available:true} host){PlayerMessage("The source QuickDrive runtime is unavailable.");return false;}
            bool preplanned;
            if(host.IsInProcess83)
            {
                if(!TryReadCompiledQuickDriveEditingPolicy104(host,out preplanned,out string? refusal))
                {PlayerMessage(refusal??"The selected session has no current QuickDrive editing policy.");return false;}
            }
            else
            {
                // The legacy VM still owns its explicit field schema. Direct C#
                // gameplay reads the bound typed rule above, not display JSON.
                using var doc=JsonDocument.Parse(host.CaptureSessionRuntime());
                var rules=doc.RootElement.GetProperty("ruleStates").EnumerateArray()
                    .Where(row=>row.GetProperty("className").GetString()=="QuickDrive").ToArray();
                if(rules.Length!=1||!rules[0].GetProperty("fields").TryGetProperty("m_isPrePlannedSession",out var flag))
                {PlayerMessage("The selected session has no current QuickDrive editing policy.");return false;}
                preplanned=flag.ValueKind==JsonValueKind.True||flag.ValueKind==JsonValueKind.Number&&flag.GetInt32()!=0;
            }
            if(preplanned){PlayerMessage("QuickDrive editing is disabled in this pre-planned session.");return false;}
        }
        // This application owns a local single-player world. The original
        // browser's multiplayer non-server admin restriction has no remote
        // session producer here; no remote editing semantics are claimed.
        return true;
    }

    private void BeginQuickDriveRouteClone(NativeQuickDriveRouteTarget target)
    {
        if(!QuickDriveRouteEditingAllowed()||!ReferenceEquals(target.World,_sim))return;
        try
        {
            var descriptor=_sim!.CaptureQuickDriveRouteConsist(target,_scene!.Assets);
            // Reuse the same placement browser and lifecycle. A route capture
            // is not assigned an invented installed-consist asset identity.
            BeginQuickDrivePlacement98(new("",descriptor.Origin.Name,
                descriptor.Origin.Vehicles.Select(v=>new QuickDriveSavedVehicle(v.Kuid,v.Facing)).ToArray(),
                descriptor.Origin.DescriptorSha256),route:descriptor);
        }
        catch(Exception error)when(error is InvalidDataException or InvalidOperationException)
        {PlayerMessage(error.Message);}
    }

    private void BeginQuickDriveRouteDelete(NativeQuickDriveRouteTarget target)
    {
        if(!QuickDriveRouteEditingAllowed()||!ReferenceEquals(target.World,_sim))return;
        try
        {
            EnsureQuickDriveSavedConsists();
            _quickDriveDeletePreview=_sim!.CaptureQuickDriveRouteConsist(target,_scene!.Assets);
            _quickDriveDeleteTarget=target;
        }
        catch(Exception error)when(error is InvalidDataException or InvalidOperationException)
        {PlayerMessage(error.Message);}
    }
    private void CloseQuickDriveRouteDelete()
    {_quickDriveDeleteTarget=null;_quickDriveDeletePreview=null;}
    private void ConfirmQuickDriveRouteDelete()
    {
        var target=_quickDriveDeleteTarget;
        CloseQuickDriveRouteDelete();
        if(target is null||!ReferenceEquals(target.World,_sim)||!QuickDriveRouteEditingAllowed())return;
        int wireId=target.Manager is Train train?_sim!.Trains.IndexOf(train):
            _sim!.Trains.Count+_sim.ActiveCloneManagers.Where(_sim.IsSplitCloneActive).ToList().IndexOf((NativeManagerClone)target.Manager);
        if(!_sim.TryDeleteQuickDriveRouteConsist(target,out string error)){PlayerMessage(error);return;}
        if(ReferenceEquals(_quickDriveNativeSelection?.Manager,target.Manager))_quickDriveNativeSelection=null;
        _sessionDirty=true;
        // Route confirmation retires vehicle owners without posting ConsistDeleted.
        PostCommittedQuickDriveDeletion98(wireId,null,postNotification:false);
    }

    private void SelectQuickDriveRouteTarget(NativeQuickDriveRouteTarget target)
    {
        string? cameraVehicleKey89=_pickedCameraVehicleKey89;
        if(_sim is null||!_sim.TryQuickDriveRouteMembers(target,out var members))return;
        ClearSourceMapObjectCamera89();
        if(target.Manager is Train train)SelectActiveTrain(_sim.Trains.IndexOf(train),cameraVehicleKey89);
        else SelectNativeClone98(target,members,cameraVehicleKey89);
        SelectDriverCamera("Chase view");CloseQuickDrive();
    }

    private void SelectNativeClone98(NativeQuickDriveRouteTarget target,IReadOnlyList<TrainVehicle> members,
        string? cameraVehicleKey)
    {
        bool sameClone = ReferenceEquals(_quickDriveNativeSelection?.World, target.World) &&
            ReferenceEquals(_quickDriveNativeSelection?.Manager, target.Manager);
        RetireManualDecoupleSelection118(target.Manager);
        if(_hornHeldActive||_nativeHornRequested)HornUp();
        _quickDriveNativeSelection=target;_activeSelectionSim=_sim;
        _activeSelectedVehicleKey=cameraVehicleKey is not null&&members.Any(c=>c.SourceKey==cameraVehicleKey)
            ?cameraVehicleKey:members[0].SourceKey;
        _driverDcc=_sim!.QuickDriveRouteDcc(target);
        if (target.Manager is NativeManagerClone { State.Reverser: 0 })
            _driverLastDccSign = -1;
        else if (!sameClone || target.Manager is NativeManagerClone { State.Reverser: 2 })
            _driverLastDccSign = 1;
        _driverOrdersScroll=0;ResetDriverChase();
    }

    private void AssignQuickDriveRouteDriver(NativeQuickDriveRouteTarget target,DriverAssignment definition)
    {
        if(_sim is null||!_sim.TryQuickDriveRouteMembers(target,out var members)||!QuickDriveRouteEditingAllowed())return;
        if(!SynchronizeQuickDriveRouteObservations())return;
        // Original SelectDriver chooses the frontmost locomotive, with the
        // first vehicle as its explicit fallback for a wagon-only consist.
        // This path keeps the exact live source actor selected by the popup.
        if(definition.SourceVmOwned)
        {
            if(!_sim.NativeDrivers.Drivers.Any(d=>ReferenceEquals(d,definition)))return;
            var sourceCar=members.FirstOrDefault(c=>c.Spec.OriginalDccDisabledByte==0)??members.FirstOrDefault();
            if(sourceCar is null)return;
            if(_gslHost is not{Available:true}sourceHost){PlayerMessage("The source driver runtime is unavailable.");return;}
            if(!sourceHost.SetDriverLocation(definition,sourceCar.SourceKey,out string? sourceError))
            {PlayerMessage(sourceError??"The source driver location was refused.");return;}
            _driverOrdersScroll=0;_sessionDirty=true;return;
        }
        if(target.Manager is Train train){AssignDriver(train,definition);return;}
        var loco=members.FirstOrDefault(c=>c.Spec.OriginalDccDisabledByte==0);
        if(loco is null){PlayerMessage("This consist has no locomotive for the driver.");return;}
        if(_gslHost is not{Available:true} host){PlayerMessage("The source driver runtime is unavailable.");return;}
        if(!definition.SourceVmOwned)
        {
            var actors=_sim.NativeDrivers.Drivers.Where(d=>d.SourceVmOwned&&d.Kuid==definition.Kuid).ToArray();
            var actor=actors.FirstOrDefault(d=>d.IdentityKey==definition.IdentityKey)
                ??actors.FirstOrDefault(d=>ReferenceEquals(_sim.QuickDriveRouteDriver(target),d))
                ??actors.FirstOrDefault(d=>d.VehicleKey is null)??(actors.Length==1?actors[0]:null);
            if(actor is null&&actors.Length>1){PlayerMessage("Select the individual driver from Available Drivers.");return;}
            if(actor is null&&!host.CreateDriver(definition.Kuid,out actor,out string? createError))
            {PlayerMessage(createError??"The source driver constructor refused.");return;}
            definition=actor!;
        }
        if(!host.SetDriverLocation(definition,loco.SourceKey,out string? error)){PlayerMessage(error??"The source driver location was refused.");return;}
        _driverOrdersScroll=0;_sessionDirty=true;PlayerMessage($"{definition.Name} assigned to {_sim.QuickDriveRouteName(target)}.");
    }

    private (float X,float Y,float W,float H,float S) QuickDriveRouteDeleteBounds(float w,float h)
    {
        if(RemainingMobileScale87)return RemainingFloatingBounds87(w,h,
            300*2.4f+184,100*2.4f+218,MathF.Max(.2f,MobileUiMetricHeight87(h)/1440f),w/3f,h/3f);
        float s=MathF.Max(.2f,h/1440f);
        // Source Browser client300x100 with the existing rigid browser insets.
        return(w/3f,h/3f,(300*2.4f+184)*s,(100*2.4f+218)*s,s);
    }
    private void LayoutQuickDriveRouteDelete(float w,float h)
    {
        if(!QuickDriveDeleteConfirmationOpen){CloseQuickDriveRouteDelete();return;}
        _shellControls.Clear();var(x,y,width,height,s)=QuickDriveRouteDeleteBounds(w,h);
        void Button(string id,float px,float py,float ww,float hh,Action action)
        {DriverButton(id,"",x+px*s,y+py*s,ww*s,hh*s,action);_shellControls[^1].HitOnly=true;}
        Button("quick-route-delete-close",width/s-89,5,60,60,CloseQuickDriveRouteDelete);
        Button("quick-route-delete-confirm",120,height/s-95,300,50,ConfirmQuickDriveRouteDelete);
        Button("quick-route-delete-cancel",480,height/s-95,300,50,CloseQuickDriveRouteDelete);
        ApplyNativeDialogFooterHits926(NativeDialogFooter926.AtFrame(new(x,y,width,height),2.4f*s,true),"quick-route-delete-confirm","quick-route-delete-cancel");
    }
    private void DrawQuickDriveRouteDelete(float w,float h)
    {
        if(!QuickDriveDeleteConfirmationOpen||_quickDriveDeletePreview is not{} preview)return;
        var(x,y,width,height,s)=QuickDriveRouteDeleteBounds(w,h);
        NativeDialogFrame(x,y,width,height,2.4f*s);
        QuickDriveNativeText(x+100*s,y+105*s,"Confirm delete",ShellInk,s);
        DrawQuickDriveNativeWrapped(x+100*s,y+155*s,width-200*s,preview.Origin.Name,ShellInk,s,38.4f*s);
        for(int i=0;i<Math.Min(5,preview.Origin.Vehicles.Count);i++)
            DrawQuickDriveTemplateThumbnail(new(preview.Origin.Vehicles[i].Kuid,preview.Origin.Vehicles[i].Facing),
                x+(100+i*135)*s,y+240*s,125*s,42*s);
        DrawUiAtlasButton("quick-route-delete-close",x+width-89*s,y+5*s,60*s,100);
        DrawNativeDialogFooter926(NativeDialogFooter926.AtFrame(new(x,y,width,height),2.4f*s,true),"quick-route-delete-confirm","quick-route-delete-cancel");
    }
}
