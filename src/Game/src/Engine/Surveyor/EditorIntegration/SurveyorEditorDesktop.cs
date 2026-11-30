#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SaveIntegration;
using TrainzLab.Engine.Surveyor.SceneIntegration;
using TrainzLab.Engine.Surveyor.TerrainIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public enum SurveyorEditorTool {Select,Add,Move,Rotate,Duplicate,Delete,Raise,Lower,Water,RemoveWater,Paint,TrackAdd,TrackSelect,TrackMove,TrackDelete,TrackStraighten,TrackCurve,TrackConnect,TrackDisconnect,BoardSelect,None}

/// <summary>Window-facing real editor workflow. Pointer input uses the current
/// fitted/cut terrain's triangle picker, not a caller-supplied position/flat plane.
/// Root paints returned controls and routes its own native-window input here.
/// All mutations/history/saving go through the ONE typed editor-session owner.</summary>
public sealed partial class SurveyorEditorDesktop
{
// ROOT actual desktop successor members. Input comes from the current camera,
// viewport and fitted terrain picker already owned by SurveyorEditorDesktop.
private uint? _trackStart18,_trackPoint18,_trackStretch18;
private SurveyorNativeCoordinate? _splineDraft98;
private (SurveyorEditorSession.SplineInsertion98 Placement, long Revision)? _splineDraftSplit98;
private SurveyorNativeKuid? _trackAsset18,_paintAsset18;
public void SelectTrackAsset18(SurveyorNativeKuid actualKey)
{
        Cancel();
        if (!_editor.TrackPalette18.Contains(actualKey))
            throw new InvalidOperationException("Actual loaded track profile is unavailable.");
        SelectSplinePalette98(actualKey, remember:true);
        ClearTrackDraft90();
    }
public void SelectPaintAsset18(SurveyorNativeKuid actualKey)
{Cancel();if(!_editor.GroundPalette18.Contains(actualKey))throw new InvalidOperationException("Actual loaded original ground texture is unavailable.");CommitPaletteChoice98(saved=>saved with{LastGroundContent=actualKey.Content,LastGroundPackedUser=actualKey.PackedUser});_paintAsset18=actualKey;}
public bool AddTrackAtRay18(SurveyorWorldRay actualRay,byte actualStartSide,byte actualEndSide)
{
    if (_modal) return false;
    if (_trackAsset18 is not { } resource) throw new InvalidOperationException("Select an actual track resource.");
    if (SplineToolTrackScope98 is bool track && _editor.SplineAssetIsTrack98(resource)!=track)
        return false;
    if (_splineDraftSplit98 is { } staged && staged.Revision != _editor.Revision)
        ClearTrackDraft90();
    var existing = PickSplineAddKnot98(_viewCamera90, _viewPixel90, _viewSize90, resource);
    SurveyorEditorSession.SplineInsertion98? insertion = null;
    if (existing is null && SplineToolTrackScope98 == true && _viewCamera90 is { } camera &&
        PickGround97f10(actualRay) is { } query)
        (existing,insertion) = _editor.FindPlainRailAddHost98(query,camera,_viewSize90,resource,
            _trackStart18,_splineDraftSplit98?.Placement.Handle);
    if (existing == _trackStart18 && existing.HasValue) return false;
    if (_trackStart18 is null && _splineDraft98 is null && existing is uint start)
    {
        _trackStart18 = start;
        NoteTrackPoint97f10(true, start);
        return true;
    }
    if (_trackStart18 is uint previousEndpoint && existing is uint chosen &&
        _editor.SplineEndpointsAlreadyConnected98(previousEndpoint,chosen))
        existing = null; // Original Add allocates a separate knot instead of reusing the adjacent endpoint.
    if (_splineDraftSplit98 is { } seed && existing is uint seedNeighbour &&
        _editor.CurrentSource20.Links[seed.Placement.Handle] is { } seedLink &&
        (seedNeighbour == seedLink.Start || seedNeighbour == seedLink.End))
        existing = null;
    var point = insertion?.Position ?? PlacementKnotPosition98(actualRay, existing);
    if (point is null) return false;
    if (OriginalMode93 && _trackStart18 is null && _splineDraft98 is null)
    {
        _editor.ValidateSplineDraft98(point.Value, ActiveLayer);
        if (insertion is { } firstHost)
        {
            _editor.CheckStretchEditable96(firstHost.Handle);
            _splineDraftSplit98 = (firstHost,_editor.Revision);
        }
        _splineDraft98 = point;
        return true;
    }
    if (_trackStart18 is uint previousPoint)
        actualStartSide = OpenEndpointSide97f11(previousPoint, actualStartSide);
    if (existing is uint endPoint)
        actualEndSide = OpenEndpointSide97f11(endPoint, actualEndSide);
    _editor.BeginTrackStroke20(ActiveLayer);
    try
    {
        bool fresh97f10=_trackStart18 is null; // build97-fix10: chain of the spline being laid
        var position93=point.Value;
        uint? splitStart = _splineDraftSplit98 is { } initial ? _editor.SplitSpline98(initial.Placement) : null;
        if (splitStart is uint newStart && insertion.HasValue && _viewCamera90 is { } freshCamera)
        {
            // ANG1 has already split the start when its completion picker
            // runs. A neighboring destination's curve can have changed.
            (existing,insertion) = PickGround97f10(actualRay) is { } freshQuery
                ? _editor.FindPlainRailAddHost98(freshQuery,freshCamera,_viewSize90,resource,
                    newStart,_splineDraftSplit98?.Placement.Handle)
                : default;
            if (existing is uint target &&
                (target == newStart || _editor.SplineEndpointsAlreadyConnected98(newStart,target)))
                existing = null;
            if ((insertion?.Position ?? PlacementKnotPosition98(actualRay,existing)) is not { } revised)
            {
                _editor.CancelStroke();
                return false;
            }
            position93 = revised;
            if (existing is uint nearby)
                actualEndSide = OpenEndpointSide97f11(nearby,actualEndSide);
        }
        if (insertion is { } endHost)
            existing = _editor.SplitSpline98(endHost);
        uint? previousStart = _trackStart18 ?? splitStart;
        if (splitStart is null && _splineDraft98 is { } first)
        {
            // The initial knot and its first stretch enter one native undo
            // transaction. Closing a tools tab discards only the draft.
            var stretch=_editor.CompleteSplineDraft98(first,position93,existing,resource,ActiveLayer,actualStartSide,actualEndSide,OriginalMode93);
            _editor.EndStroke();
            _splineDraft98=null;
            if (existing.HasValue) ClearTrackDraft90();
            else
            {
                _trackStart18=stretch.End;
                NoteTrackPoint97f10(true,stretch.Start);
                NoteTrackPoint97f10(false,stretch.End);
            }
            return true;
        }
        uint next;
        if (previousStart is uint previous && existing is null)
            next = _editor.ExtendSpline97f11(previous, position93, resource, ActiveLayer, actualStartSide, actualEndSide,OriginalMode93);
        else
        {
            next = existing ?? _editor.CreateTrackPoint20(position93, ActiveLayer);
            if (previousStart is uint startPoint)
                _editor.CreateAddedTrackStretch98(startPoint, next, resource, ActiveLayer,
                    actualStartSide, actualEndSide, OriginalMode93, existing.HasValue);
        }
        _editor.EndStroke();
        if (OriginalMode93 && existing.HasValue) ClearTrackDraft90();
        else
        {
            _trackStart18=next;
            if (splitStart is uint attached)
            {
                _splineDraft98=null;
                _splineDraftSplit98=null;
                NoteTrackPoint97f10(true,attached);
            }
            NoteTrackPoint97f10(fresh97f10 && splitStart is null,next);
        }
        return true;
    }
    catch{if(!_editor.HasFault&&_editor.InStroke)_editor.CancelStroke();throw;}
}
private byte OpenEndpointSide97f11(uint point, byte fallback)
{
    var ports = _editor.PointPorts20(point);
    if (ports.Count == 1) return ports[0].Side == 0 ? (byte)1 : (byte)0;
    return fallback;
}
public bool SelectTrackPoint18(Camera actualCamera,Vector2 physicalPixel,Vector2 physicalViewport,float actualPixelRadius)
{Cancel();_trackPoint18=_editor.PickTrackPoint20(actualCamera,physicalPixel,physicalViewport,actualPixelRadius);return _trackPoint18.HasValue;}
public bool MoveTrackPointAtRay18(SurveyorWorldRay actualRay)
{if(_trackPoint18 is not {} point)return false;var hit=Ground(actualRay);if(hit is null)return false;_editor.MoveTrackPoint20(point,hit.Value,ActiveLayer);return true;}
public bool DeleteTrackAtRay18(SurveyorWorldRay actualRay)
{Cancel();_trackStretch18=PickSplineToolStretch98(actualRay);if(_trackStretch18 is not {} handle)return false;_editor.DeleteTrackStretch20(handle,true);return true;}
public bool StraightenTrackAtRay18(SurveyorWorldRay actualRay,bool enabled)
{Cancel();_trackStretch18=PickSplineToolStretch98(actualRay);if(_trackStretch18 is not {} handle)return false;_editor.StraightenTrack18(handle,enabled);return true;}
public void ConnectSelectedTrackPoints18(uint actualOtherPoint,IReadOnlyDictionary<uint,byte> actualSideAssignments)
{Cancel();uint selected=_trackPoint18??throw new InvalidOperationException("Select an actual native point.");_editor.ConnectTrackPoints20(selected,actualOtherPoint,actualSideAssignments,ActiveLayer);}
public void DisconnectSelectedTrack18(uint actualStretch)
{Cancel();uint selected=_trackPoint18??throw new InvalidOperationException("Select an actual native endpoint.");_trackPoint18=_editor.DisconnectTrack20(actualStretch,selected,ActiveLayer);}
public void BeginPaint18(SurveyorWorldRay actualRay)
{
    if(_paintAsset18 is not {} resource)throw new InvalidOperationException("Select an actual original ground texture.");
    _editor.BeginTerrainStroke(ActiveLayer);_pointer=true;_terrainGesture=true;_editor.PreviewPaint18(actualRay,resource,BrushRadius,PaintRotation96);
}


    private readonly SurveyorEditorSession _editor;
    private readonly SurveyorTerrainScene _terrain;
    private readonly Dictionary<string,Action> _actions=new(StringComparer.Ordinal);
    private IReadOnlyList<SurveyorS1Control> _controls=Array.Empty<SurveyorS1Control>();
    private Vector2? _trackMoveDown98;
    private SurveyorWorldRay _sceneryDownRay98;
    private Vector2 _sceneryDownPixel98;
    private bool _sceneryMoved98;
    private bool _pointer,_modal,_terrainGesture;private float _startX,_heightOffset;private uint _startYaw;
    private SurveyorNativeCoordinate _startPosition;
    private float _panelLeft;
    public SurveyorEditorTool Tool {get;private set;}
    public SurveyorNativeKuid? Asset {get;private set;}
    public bool SessionScope {get;private set;}
    public byte ActiveLayer {get;private set;}
    public string Search {get;set;}="";
    public string Status {get;private set;}="";
    internal bool ConsumeStatus98(string expected)
    {
        if (Status!=expected) return false;
        Status="";
        return true;
    }
    public float BrushRadius {get;set;}=20;
    public float HeightStrength {get;set;}=.2f;
    public float WaterHeight {get;set;}=2f; // build97-fix10: original default 2.00
    private float? _waterAddPreviousHeight98;
    public bool ModalOpen=>_modal;
    public SurveyorEditorActor? Selection=>_editor.Selection;
    private readonly NativeSessionRandom _sceneryRandom98;

    public SurveyorEditorDesktop(SurveyorEditorSession editor,bool sessionScope,byte activeLayer)
        : this(editor,sessionScope,activeLayer,new NativeSessionRandom(unchecked((uint)Environment.TickCount))) { }

    internal SurveyorEditorDesktop(SurveyorEditorSession editor,bool sessionScope,byte activeLayer,NativeSessionRandom random)
    {
        _sceneryRandom98 = random;
        _editor=editor;_terrain=editor.TerrainForDesktop;
        // Pick refuses until Root has attached the exact actual fitted/cut render
        // packet for CurrentGndSha256; there is no source-grid fallback here.
        _terrain.RequireActualRenderedSurface();SetScope(sessionScope,activeLayer);
    }
    public void SetScope(bool session,byte layer)
    {
        Cancel();if(session?layer<128||layer>=192:layer>=64)throw new ArgumentException("Active layer is outside the chosen original bank.");
        if(session?!_editor.AllowsSessionEditing:!_editor.AllowsRouteEditing)throw new InvalidOperationException("This editor mode does not own that layer bank.");
        _=_editor.Layers(session?2:1).Single(r=>r.Slot==layer);
        SessionScope=session;ActiveLayer=layer;
    }
    internal bool WorldToolArmed98 => _tool96 is not null ||
        (_panel90 == Panel90.Trains && !_authoringOpen93 ? _trainPlacementArmed93 : Tool != SurveyorEditorTool.None);

    private void DeactivateWorldTool98()
    {
        SetTool(SurveyorEditorTool.None);
        ClearTrackDraft90();
        CurveRadius96 = null;
        Status = "";
    }

    internal void YieldEditPointerToCamera98()
    {
        bool wasArmed = _trainPlacementArmed93;
        FocusLost();
        _trainPlacementArmed93 = wasArmed;
    }

    public void SetTool(SurveyorEditorTool tool){Cancel();_tool96=null;Tool=tool;if(tool is SurveyorEditorTool.Add or SurveyorEditorTool.TrackAdd or SurveyorEditorTool.Paint)RestoreLastSceneryAsset93();if(tool is SurveyorEditorTool.TrackMove or SurveyorEditorTool.TrackDelete)Status=ContextInformation93("Composite point movement translates its owning assembly; child deletion retires that assembly.");}
    public void SelectAsset(SurveyorNativeKuid key)
    {
        Cancel();_=_editor.Palette.Single(r=>r.Key==key);
        CommitPaletteChoice98(saved=>saved with{LastSceneryContent=key.Content,LastSceneryPackedUser=key.PackedUser});
        Asset=key;Tool=SurveyorEditorTool.Add;
    }
    public void SetModal(bool modal){if(modal&&!_editor.HasFault)Cancel();if(modal)EndTextEntry90();_modal=modal;}
    public void FocusLost(){CancelAdvancedFilterPointer98();try{Cancel();}catch(Exception error)when(InputError(error)){Status=error.Message;}finally{_actions.Clear();_trainActions93.Clear();_controls=Array.Empty<SurveyorS1Control>();}}
    private SurveyorNativeCoordinate? Ground(SurveyorWorldRay ray)
    {
        var hit=_terrain.Pick(ray);if(hit is null)return null;var p=hit.Position;
        if(!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z)||p.X/720d<short.MinValue||p.X/720d>=short.MaxValue+1d||-p.Z/720d<short.MinValue||-p.Z/720d>=short.MaxValue+1d)throw new ArgumentException("Terrain hit is outside original signed-sector coordinates.");
        // Construct a canonical REQUEST from an actual GL world hit. Do not run
        // the original sector-relative normalizer on a global-first float: its
        // negative-boundary law can legitimately produce local720, outside the
        // S1 creator's admitted request domain. This does not alter native output.
        int sx=(int)Math.Floor(p.X/720d),sy=(int)Math.Floor(-p.Z/720d);
        float east=(float)((double)p.X-sx*720d),north=(float)(-(double)p.Z-sy*720d);
        if(east>=720){sx++;east=0;}if(north>=720){sy++;north=0;}
        if(sx<short.MinValue||sx>short.MaxValue||sy<short.MinValue||sy>short.MaxValue)throw new ArgumentException("Terrain hit sector is outside original signed coordinates.");
        return SurveyorNativeCoordinate.FromLocal((short)sx,(short)sy,east,north,p.Y);
    }
    private static bool InputError(Exception error)=>error is ArgumentException or FormatException or OverflowException or InvalidOperationException or NotSupportedException or IOException or InvalidDataException or System.Text.Json.JsonException or KeyNotFoundException;
    public bool PointerDown(float x,float y,SurveyorWorldRay actualWindowRay)
    {try{return DispatchPointerDown(x,y,actualWindowRay);}catch(Exception error)when(InputError(error)){Status=error.Message;global::TrainzLab.Engine.DebugLog.Add(global::TrainzLab.Engine.DebugSeverity.Warning,"surveyor-input",error.ToString());return true;}}
    private SurveyorEditorHit? SelectVisibleObject98(SurveyorWorldRay ray)
    {
        if (_viewCamera90 is not { } camera || _viewSize90.X<=0 || _viewSize90.Y<=0)
            return _editor.Select(ray);
        const float margin=8f;
        float density=UiDensity93>0 ? UiDensity93 : 1f;
        float projectionY=camera.ProjectionMatrix(_viewSize90.X/_viewSize90.Y).M22;
        float slope=2f*margin*density/(_viewSize90.Y*projectionY);
        return _editor.SelectObjectAtView98(ray,slope,camera.Forward,camera.Near);
    }

    private bool DispatchPointerDown(float x,float y,SurveyorWorldRay actualWindowRay)
    {
        if(_modal)return false;
        _pointerX97f11 = x;
        _pointerY97f11 = y;
        var control=_controls.LastOrDefault(c=>c.Contains(x,y));
        if(control is not null){if(control.Enabled&&ActivateNativeTrainControl93(control.Id))return true;if(control.Enabled&&_actions.TryGetValue(control.Id,out var action))action();return true;}
        _filterMenu98 = null;
        if(_pointer)throw new InvalidOperationException("Editor already owns a pointer stroke.");
        if(x>=_panelLeft&&_panelLeft>0)return true;
        EndTextEntry90();Status="";
        if (CatalogueGetArmed98) { _catalogueGetPressed98 = true; return true; }
        if(_tool96 is not null)return DispatchPointerDown96(x,y,actualWindowRay); // build96 original tools
        if(Tool==SurveyorEditorTool.None&&!_trainPlacementArmed93)return false;
        if(DispatchNativeTrainPointer93(actualWindowRay))return true;
        if(DispatchCorePointer90(x,y,actualWindowRay,out bool coreHandled))return coreHandled;
        if(Tool is SurveyorEditorTool.Raise or SurveyorEditorTool.Lower or SurveyorEditorTool.Water or SurveyorEditorTool.RemoveWater)
        {
            _editor.BeginTerrainStroke(ActiveLayer);_pointer=true;_terrainGesture=true;
            if (Tool==SurveyorEditorTool.Water)
            {
                _waterAddPreviousHeight98=WaterHeight;
                WaterHeight=_editor.StartWaterBrush98(actualWindowRay,WaterHeight);
            }
            else PreviewTerrain(actualWindowRay);
            return true;
        }
        if(Tool==SurveyorEditorTool.Add)
        {
            if(Asset is not {} resource){Status="Choose an original resource first.";return true;}
            var position=Ground(actualWindowRay);if(position is null){Status="No current terrain triangle under pointer.";return true;}
            uint yaw93=0;
            if(_editor.Preferences93?.Values.RandomlyRotateNewObjects==true)
                yaw93=BitConverter.SingleToUInt32Bits(_sceneryRandom98.Range(0f, 100f));
            _editor.Create(SessionScope,resource,position.Value,yaw93,ActiveLayer);return true;
        }
        if(Tool==SurveyorEditorTool.Duplicate)
        {
            if(_editor.Selection is not {} actor){Status="Select an object before duplicating.";return true;}
            var position=Ground(actualWindowRay);if(position is null){Status="No current terrain triangle under pointer.";return true;}
            _editor.Duplicate(actor,position.Value,actor.Session==SessionScope?ActiveLayer:_editor.ReadActor(actor).Layer);return true;
        }
        var selected=SelectVisibleObject98(actualWindowRay);if(selected is null)return true;
        if(Tool==SurveyorEditorTool.Delete){_editor.Delete(selected.Actor);return true;}
        if(Tool is SurveyorEditorTool.Move or SurveyorEditorTool.Rotate)
        {
            var actor=_editor.ReadActor(selected.Actor);_startPosition=actor.Position;_startYaw=actor.YawBits;_startX=x;
            var ground = Ground(actualWindowRay);
            _heightOffset = actor.HasCargoShipHeightOffset97f11 ? BitConverter.UInt32BitsToSingle(actor.Rotation2Bits) :
                ground is { } position ? actor.Position.Z - position.Z : 0;
            _editor.BeginPoseStroke(selected.Actor);_pointer=true;
            _sceneryDownRay98=actualWindowRay;
            _sceneryDownPixel98=_viewPixel90;
            _sceneryMoved98=false;
        }
        return true;
    }
    public void PointerMove(float x,SurveyorWorldRay actualWindowRay)
    {try{DispatchPointerMove(x,actualWindowRay);}catch(Exception error)when(InputError(error)){Status=error.Message;}}
    private void DispatchPointerMove(float x,SurveyorWorldRay actualWindowRay)
    {
        if(TrackDragMove97f10(actualWindowRay))return; // build97-fix10: rubber band
        if(_modal||!_pointer)return;
        if(_terrainGesture){PreviewTerrain(actualWindowRay);return;}
        if (!_sceneryMoved98 && Tool is (SurveyorEditorTool.Move or SurveyorEditorTool.Rotate))
        {
            bool moved = Tool == SurveyorEditorTool.Rotate ? x != _startX :
                _viewCamera90 is not null ? _viewPixel90 != _sceneryDownPixel98 : !actualWindowRay.Equals(_sceneryDownRay98);
            if (!moved) return;
            _sceneryMoved98 = true;
        }
        bool trace=SurveyorS1Source.TraceObjectDrag98 && Tool is (SurveyorEditorTool.Move or SurveyorEditorTool.Rotate);
        using var timing=trace ? new LoadTiming("Surveyor object held pointer") : null;
        if(Tool==SurveyorEditorTool.Move)
        {
            var ground=Ground(actualWindowRay);if(ground is not {} position)return;
            _editor.PreviewPose(position with{ZBits=BitConverter.SingleToUInt32Bits(position.Z+_heightOffset)});
        }
        else if(Tool==SurveyorEditorTool.Rotate)
        {
            if(!float.IsFinite(x))throw new ArgumentException("Nonfinite pointer coordinate.");
            // Desktop drag sensitivity is a port input policy. The resource's
            // independently proved binary32 snap law still determines stored yaw.
            float yaw=BitConverter.UInt32BitsToSingle(_startYaw)+(x-_startX)*(MathF.PI/180f);
            _editor.PreviewPose(_startPosition,BitConverter.SingleToUInt32Bits(yaw));
        }
    }
    private void PreviewTerrain(SurveyorWorldRay ray)
    {
        if(Tool==SurveyorEditorTool.Paint){_editor.PreviewPaint18(ray,_paintAsset18??throw new InvalidOperationException("Select an actual ground material."),BrushRadius,PaintRotation96);return;}
        if(Tool==SurveyorEditorTool.Raise)_editor.PreviewHeight(ray,BrushRadius,HeightStrength);
        else if(Tool==SurveyorEditorTool.Lower)_editor.PreviewHeight(ray,BrushRadius,-HeightStrength);
        else if(Tool==SurveyorEditorTool.Water)_editor.PreviewWater(ray,WaterHeight);
        else if(Tool==SurveyorEditorTool.RemoveWater)_editor.PreviewWater(ray,null);
    }
    public void PointerUp()
    {
        if(PreviewDragUp97f11()||EndScroll97f11()||DialPointerUp93()||PointerUp96()||TrackDragUp97f10()||!_pointer)return;
        bool trace=SurveyorS1Source.TraceObjectDrag98 && Tool is (SurveyorEditorTool.Move or SurveyorEditorTool.Rotate);
        using var timing=trace ? new LoadTiming("Surveyor object pointer release") : null;
        try{_editor.EndStroke();_pointer=false;_terrainGesture=false;_waterAddPreviousHeight98=null;}
        catch(Exception error)when(InputError(error)){Status=error.Message;}
    }
    private void CancelNativePointer93()
    {
        if(!_pointer)return;
        try{_editor.CancelStroke();_pointer=false;_terrainGesture=false;}
        finally
        {
            if(_waterAddPreviousHeight98 is float height)WaterHeight=height;
            _waterAddPreviousHeight98=null;
        }
    }
    public void Cancel(){_catalogueGetPressed98=false;CancelSplineMove98();_previewDrag97f11=false;EndScroll97f11();DialPointerUp93();CancelTrackDrag97f10();CancelPointer96();CancelAuthoringPresentation93();CancelNativePointer93();_trainPlacementArmed93=false;}
    public void Undo() => ReplayWithLayerFocus98(false);
    public void Redo() => ReplayWithLayerFocus98(true);

    private void ReplayWithLayerFocus98(bool redo)
    {
        Cancel(); ClearTrackDraft90(); PublishEditorTools97f11();
        int bank = SessionScope ? 2 : 1;
        var prior = _editor.Layers(bank);
        byte[]? activeName = prior.FirstOrDefault(layer => layer.Slot == ActiveLayer)?.NameBytes;
        if (redo) _editor.Redo(); else _editor.Undo();
        var current = _editor.Layers(bank);
        var active = current.FirstOrDefault(layer => layer.Slot == ActiveLayer &&
            (prior.Count == current.Count || activeName is not null && layer.NameBytes.AsSpan().SequenceEqual(activeName)));
        active ??= activeName is null ? null : current.FirstOrDefault(layer => layer.NameBytes.AsSpan().SequenceEqual(activeName));
        active ??= current.FirstOrDefault(layer => (_editor.EffectiveLayerFlags(layer.Slot) & 6) == 0) ?? current.First();
        ActiveLayer = active.Slot;
        RefreshEditorTools97f11();
    }
    public void MoveSelectionToLayer(byte layer)
    {Cancel();var actor=_editor.Selection??throw new InvalidOperationException("Select an object first.");var pose=_editor.ReadActor(actor);_editor.SetPose(actor,pose.Position,layer:layer);}
    private bool HasLiveEditorGesture98 => _pointer || _pointer96 || _trackDrag97f10 || _trackMoveDown98.HasValue;

    public SurveyorSaveArtifactReceipt SaveNewDirectory(string chosenFreshDirectory)
    {
        if (HasLiveEditorGesture98 || _modal)
            throw new InvalidOperationException("Finish the pointer gesture/dialog before saving.");
        PublishEditorTools97f11();
        return _editor.SaveWithOpeningView98(chosenFreshDirectory,CaptureBookmarkCamera98);
    }
    public bool Activate(string id)
    {
        if(_modal)return false;
        try{if(ActivateNativeTrainControl93(id))return true;if(!_actions.TryGetValue(id,out var action))return false;action();}
        catch(Exception error)when(InputError(error)){Status=error.Message;}return true;
    }
    private IReadOnlyList<SurveyorS1Control> LayoutOriginalScenery17(float width,float height)
    {
        _actions.Clear();if(!float.IsFinite(width)||!float.IsFinite(height)||width<1||height<1)return _controls=Array.Empty<SurveyorS1Control>();
        float scale=MathF.Min(width/1258,height/600),left=width-248*scale;_panelLeft=left;var rows=new List<SurveyorS1Control>();
        void Button(string id,string label,float x,float y,float w,Action action,bool enabled=true,bool selected=false)
        {rows.Add(new(id,label,x*scale,(y+52)*scale,w*scale,29*scale,enabled&&!_modal,selected));if(enabled&&!_modal)_actions.Add(id,action);}
        Button("editor-undo","Undo",12,4,85,Undo,_editor.CanUndo);Button("editor-redo","Redo",105,4,85,Redo,_editor.CanRedo);
        if(_editor.HasFault)
        {
            Status=_editor.PublicationOrSourceFailure?.Message??"Editor publication failed.";
            Button("editor-retry-publication",_editor.CanRetryPublication?"Retry Scene publication":"Reopen required",205,4,240,()=>_editor.RetryPublication(),_editor.CanRetryPublication);
            return _controls=rows.AsReadOnly();
        }
        void Scope(bool session)
        {var layer=_editor.Layers(session?2:1).FirstOrDefault(l=>(_editor.EffectiveLayerFlags(l.Slot)&6)==0)??throw new InvalidOperationException("No visible unlocked layer in this original bank.");SetScope(session,layer.Slot);}
        Button("editor-route-scope","Route",700,4,100,()=>Scope(false),_editor.AllowsRouteEditing,!SessionScope);
        Button("editor-session-scope","Session",808,4,100,()=>Scope(true),_editor.AllowsSessionEditing,SessionScope);
        int row=0;foreach(var tool in Enum.GetValues<SurveyorEditorTool>())
        {var captured=tool;bool terrain=tool is SurveyorEditorTool.Raise or SurveyorEditorTool.Lower or SurveyorEditorTool.Water or SurveyorEditorTool.RemoveWater;int index=row++;Button("editor-tool-"+tool,tool.ToString(),left/scale+(index%2)*119,42+(index/2)*32,115,()=>SetTool(captured),!terrain||(_editor.AllowsTerrainEditing&&!SessionScope),Tool==tool);}
        row=0;foreach(var asset in _editor.Palette.Where(a=>a.Name.Contains(Search,StringComparison.OrdinalIgnoreCase)||a.Key.ToString().Contains(Search,StringComparison.OrdinalIgnoreCase)))
        {var captured=asset;Button("editor-asset-"+asset.Key,asset.Name,left/scale,245+row++*32,238,()=>SelectAsset(captured.Key),true,Asset==asset.Key);}
        row=0;foreach(var layer in _editor.Layers(SessionScope?2:1))
        {var captured=layer;string name=System.Text.Encoding.UTF8.GetString(layer.NameBytes,0,layer.NameBytes.Length-1);Button("editor-layer-"+layer.Slot,name,left/scale,340+row++*32,120,()=>SetScope(SessionScope,captured.Slot),true,ActiveLayer==layer.Slot);Button("editor-visible-"+layer.Slot,"Visible",left/scale+124,340+(row-1)*32,65,()=>{Cancel();_editor.SetLayerVisible(captured.Slot,(_editor.EffectiveLayerFlags(captured.Slot)&4)!=0,false);});Button("editor-lock-"+layer.Slot,"Lock",left/scale+193,340+(row-1)*32,45,()=>{Cancel();_editor.SetLayerLocked(captured.Slot,(_editor.EffectiveLayerFlags(captured.Slot)&2)==0);});}
        return _controls=rows.AsReadOnly();
    }
}
#endif
