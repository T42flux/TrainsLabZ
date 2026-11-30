using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Retained input is released by control ID, so scene enumeration indexes
    // cannot be identities. Peer/state also retire a press when this same end
    // is detached or reattached between pointer-down and pointer-up.
    internal static string NativeCouplerControlId119(NativeCouplerSceneEnd119 end)
        =>"coupler-marker-native-"+end.Vehicle.SourceKey+"-end-"+end.End+"-peer-"+end.Peer.SourceKey+(end.Connected?"-closed":"-open");
    private string ResolveCouplerMarkerControlAlias119(string id)
    {
        const string prefix="coupler-marker-";
        if(!id.StartsWith(prefix,StringComparison.Ordinal)||!int.TryParse(id[prefix.Length..],out int cut))return id;
        return _couplerMarkers.FirstOrDefault(m=>m.Cut==cut)?.NativeEnd is{}end?NativeCouplerControlId119(end):id;
    }
    internal const string NativeCoupledArt119="hud_native_couplers_coupled_on119.png";
    internal const string NativeDecoupledArt119="hud_native_couplers_decoupled_on119.png";
    private sealed class CouplerFade119
    {
        public float Alpha;
        public float LastAction=NativeCouplerUi119.InitialActionTime;
    }
    private TrainSim? _couplerSceneWorld119;
    private double _couplerSceneClock119;
    private readonly Dictionary<(TrainVehicle Car,int End),CouplerFade119> _couplerFade119=[];

    private void ResetCouplerPresentation93()
    {
        _couplerMarkers.Clear();_couplerFade119.Clear();_couplerSceneWorld119=null;_couplerSceneClock119=0;
        markerWorld931=null;markerQueue931=null;markerStamp931=default;
        _autoCoupleWorld=null;_autoCoupleTrain=null;_autoCoupleArmed=false;
        _decoupleTrain=null;_decoupleRouteTarget=null;ClearDecoupleSelection118();
    }

    private int NativeQueuedCouplerCut119(NativeCouplerSceneEnd119 end)
    {
        if(_queuedDecouple is null)return -1;
        if(!end.Connected||_decoupleTrain is null||_decoupleMembers118 is not{}members)return 0;
        for(int cut=1;cut<members.Length;cut++)
            if((ReferenceEquals(members[cut-1],end.Vehicle)&&ReferenceEquals(members[cut],end.Peer)||
                ReferenceEquals(members[cut-1],end.Peer)&&ReferenceEquals(members[cut],end.Vehicle))&&
                QueuedDecoupleAllowsCut(_decoupleTrain,cut))return cut;
        return 0;
    }

    private bool TryNativeCouplerMarkerCentre119(NativeCouplerSceneEnd119 end,out Vector3 centre)
    {
        var car = end.Vehicle;
        return TryNativeCouplerMarkerCentre119(car.Spec.Traincar, car.SourceConsistIndex, car.SourceVehicleIndex,
            end.End, out centre);
    }

    private bool TryNativeCouplerMarkerCentre119(string model, int consist, int ordinal, int end, out Vector3 centre)
    {
        centre=default;
        if (_scene is null || !_scene.TryVehicleBodyFrame(consist, ordinal, out var body, out int bodyMeshId))
            return false;
        string name = end == 1 ? "a.limfront" : "a.limback";
        Vector3 nativePosition;
        float[] nativeOrientation;
        if (_scene.Cabs?.RenderAttachments is { } catalogue &&
            catalogue.Vehicles.TryGetValue(model, out var vehicle) && vehicle.TryFrame(name, bodyMeshId, out var attachment))
        {
            nativePosition = attachment.NativePosition;
            nativeOrientation = attachment.NativeOrientation;
        }
        else
        {
            var localModel = _scene.Assets.PreparedVehicles98.FirstOrDefault(entry => entry.Template.Kuid == model);
            var frame = localModel?.Skeletons.Values.SelectMany(source => source.Attachments)
                .FirstOrDefault(point => point.Name == name);
            if (frame is null) return false;
            nativePosition = frame.Position;
            nativeOrientation = frame.Orientation;
        }
        var local = nativePosition + NativeActorFrameRotation.Rotate(
            NativeBodyOrientation.FromMatrix(nativeOrientation), Vector3.UnitZ * NativeCouplerUi119.HeightAboveAttachment);
        centre=body.Position+Vector3.TransformVector(NativeVehicleRenderPlacement.ToRender(local),body.Rotation);
        return float.IsFinite(centre.X)&&float.IsFinite(centre.Y)&&float.IsFinite(centre.Z);
    }

    private void LayoutNativeCouplerScene119(float w,float h)
    {
        // build97-fix3: nothing to draw outside decouple mode once every marker has faded (CouplerMarkersIdle97f3).
        if(!_decoupleMode&&_queuedDecouple is null&&CouplerMarkersIdle97f3())
        {_couplerMarkers.Clear();markerWorld931=null;LayoutNativeCouplerControls931(w,h);return;}
        var stamp=(uiUpdateStamp931,_sim?.NativeWorld?.CompletedFrames??-1,
            _sim?.MembershipGeneration??-1,NativeManagerMembers<TrainVehicle>.MutationVersion931,
            w,h,_camera?.ViewMatrix??default,_decoupleMode,_decoupleSelectionSerial118);
        if(!ReferenceEquals(markerWorld931,_sim)||markerStamp931!=stamp||!ReferenceEquals(markerQueue931,_queuedDecouple))
        {
            _couplerMarkers.Clear();PrepareNativeCouplerScene931(w,h);
            markerWorld931=_sim;markerStamp931=stamp;markerQueue931=_queuedDecouple;
        }
        LayoutNativeCouplerControls931(w,h);
    }
    private TrainSim? markerWorld931;
    private readonly HashSet<(TrainVehicle,int)> couplerLive931=new();
    private readonly List<(TrainVehicle,int)> couplerStale931=new();
    private object? markerQueue931;
    private (long Frame,long WorldFrame,int Generation,long Membership,float W,float H,Matrix4 View,bool Mode,ulong Serial) markerStamp931;
    private void PrepareNativeCouplerScene931(float w,float h)
    {
        if(_sim is null)return;
        double clock=_shellWall.Elapsed.TotalSeconds;
        if(!ReferenceEquals(_couplerSceneWorld119,_sim))
        {
            _couplerFade119.Clear();_couplerSceneClock119=clock;_couplerSceneWorld119=_sim;
            if(_decoupleMode&&!ReferenceEquals(_decoupleWorld118,_sim))ExitDecoupleMode();
        }
        float dt=(float)Math.Max(0,clock-_couplerSceneClock119),now=(float)clock;
        _couplerSceneClock119=clock;
        var scene=_sim.NativeCouplerScene119();
        var live=couplerLive931;live.Clear();
        foreach(var e in scene)live.Add((e.Vehicle,e.End));
        couplerStale931.Clear();
        foreach(var key in _couplerFade119.Keys)if(!live.Contains(key))couplerStale931.Add(key);
        foreach(var key in couplerStale931)_couplerFade119.Remove(key);
        if(_camera is null||w<=1||h<=1)return;
        var vp=_camera.ViewMatrix*_camera.ProjectionMatrix(w/h);
        // Original28f530 cancels view rotation. The original554f94 quad is
        // (-1,-1)..(+1,+1), centred on this end's authored a.lim* node+1m.
        var right=Vector3.Normalize(Vector3.Cross(_camera.Forward,_camera.Up));
        var up=Vector3.Normalize(Vector3.Cross(right,_camera.Forward));
        foreach(var end in scene)
        {
            int queuedCut=NativeQueuedCouplerCut119(end);if(queuedCut==0)continue;
            var key=(end.Vehicle,end.End);
            if(!_couplerFade119.TryGetValue(key,out var fade))_couplerFade119[key]=fade=new();
            fade.Alpha=NativeCouplerUi119.Opacity(fade.Alpha,now,fade.LastAction,dt,_decoupleMode,end.Allowed);
            if(fade.Alpha<=0||!TryNativeCouplerMarkerCentre119(end,out var point))continue;
            if(!JunctionOverlay.TryProject(vp,point,(int)w,(int)h,out var centre,out float depth)||depth<=0||
                !JunctionOverlay.TryProject(vp,point+up,(int)w,(int)h,out var top,out _)||
                !JunctionOverlay.TryProject(vp,point-up,(int)w,(int)h,out var bottom,out _)||
                !JunctionOverlay.TryProject(vp,point-right,(int)w,(int)h,out var left,out _)||
                !JunctionOverlay.TryProject(vp,point+right,(int)w,(int)h,out var rightEdge,out _))continue;
            float height=MathF.Abs(bottom.Y-top.Y),width=MathF.Abs(rightEdge.X-left.X);
            if(!float.IsFinite(height)||!float.IsFinite(width)||height<=0||width<=0)continue;
            _couplerMarkers.Add(new(queuedCut>0?queuedCut:_couplerMarkers.Count+1,centre,height,width,depth,end,fade.Alpha));
        }
        _couplerMarkers.Sort((a,b)=>b.Depth.CompareTo(a.Depth));
    }
    private void LayoutNativeCouplerControls931(float w,float h)
    {
        if(_sim is null||ContinuousMapBlocksWorldActions93||!CouplerPresentationPolicy93.Interactive(DriverMapVisible,_decoupleMode,_queuedDecouple is not null))return;
        foreach(var marker in _couplerMarkers)
        {
            float x=MathF.Max(0,marker.Screen.X-marker.WidthPx*.5f),y=MathF.Max(0,marker.Screen.Y-marker.SizePx*.5f);
            float r=MathF.Min(w,marker.Screen.X+marker.WidthPx*.5f),b=MathF.Min(h,marker.Screen.Y+marker.SizePx*.5f);
            if(r<=x||b<=y)continue;
            var end=marker.NativeEnd!;var world=_sim;ulong serial=_decoupleSelectionSerial118;
            DriverButton(NativeCouplerControlId119(end),end.Connected?"Decouple":"Couple",x,y,r-x,b-y,()=>
            {
                if(DriverMapVisible||ContinuousMapBlocksWorldActions93||!ReferenceEquals(_sim,world)||serial!=_decoupleSelectionSerial118||
                    !CouplerPresentationPolicy93.Interactive(false,_decoupleMode,_queuedDecouple is not null))return;
                // An existing queued command retains its own cut/cursor owner.
                // The source scene's manual action does not complete a remote queue.
                if(_queuedDecouple is not null){SplitNativeDecoupleMarker118(marker.Cut);return;}
                int before=world.CouplerBreakEndpointCalls;
                bool accepted=world.TryNativeCouplerUiAction119(end.Vehicle,end.Peer,end.End,end.Connected,out string detail,out var feedback);
                LastNativeCouplerUiDetail119=detail;
                if(feedback.ErrorSound)PlayNativeCouplerRefusal119();
                LastMarkerSplitPath=end.Connected?"native-0x5437ec":"native-0x523664";
                LastMarkerSplitEndpointDelta=world.CouplerBreakEndpointCalls-before;
                // A refused grey marker settles the manual UI too. This never
                // performs a forbidden endpoint or completes a queued command.
                if(CouplerPresentationPolicy93.SettleAfterTap(_queuedDecouple is not null))
                    SettleManualCouplerMode93();
                if(!feedback.Invoked)return;
                if(_couplerFade119.TryGetValue((end.Vehicle,end.End),out var fade))fade.LastAction=(float)_shellWall.Elapsed.TotalSeconds;
                _sessionDirty=true;RestoreAutoCoupleArming(false);RefreshTrainHorns();
                // Native endpoints/events own success feedback. The source
                // manual click path neither opens a dialog nor posts UI text.
            });
            _shellControls[^1].HitOnly=true;
        }
    }

    private void SettleManualCouplerMode93()
    {
        if(_queuedDecouple is not null)return;
        _decoupleMode=false;
        ClearDecoupleSelection118();_decoupleTrain=null;_decoupleRouteTarget=null;
        _uiPressedControl=_uiPressActivatedControl=null;
        // Keep current native fade values. With mode off, the existing source
        // opacity owner decays to zero instead of clamping back to0.6 forever.
        // Their visual tail has no hit controls, even during the fade.
    }

    private void DrawNativeCouplerMarker119(CouplerMarker marker)
    {
        var end=marker.NativeEnd!;
        if(Art(end.Connected?NativeCoupledArt119:NativeDecoupledArt119)is not UiImage art)return;
        var tint=end.Allowed?new Vector4(1,0,0,marker.Alpha):new Vector4(.7f,.7f,.7f,MathF.Min(.8f,marker.Alpha));
        _ui!.Image(art,marker.Screen.X-marker.WidthPx*.5f,marker.Screen.Y-marker.SizePx*.5f,
            marker.WidthPx,marker.SizePx,tint);
    }
}
