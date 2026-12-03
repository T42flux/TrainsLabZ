#if TRAINZLAB_SURVEYOR_90S1
using System;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Backend21;
using TrainzLab.Engine.Surveyor.Backend22;
using TrainzLab.Engine.Surveyor.Backend23;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using TrainzLab.Engine.Surveyor.LayerIntegration;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SaveIntegration;
using TrainzLab.Engine.Surveyor.SceneIntegration;
using TrainzLab.Engine.Surveyor.TerrainIntegration;
using TrainzLab.Engine.Surveyor.CoreOperations18;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>Exclusive two-bank scenery/layer editor owner. It owns actual source,
/// history order, Scene publication and complete original bundle saves. No public
/// mutable source/controller escapes this owner. Other editor domains must join
/// this ordered owner before they may mutate the same loaded bundle.</summary>
public sealed partial class SurveyorEditorSession : IDisposable, ISurveyorEnvironmentSession28
{
private static void RequireTerrainReplay23(bool result)
{if(!result)throw new InvalidOperationException("Actual terrain journal head is missing.");}
private void ReplayModule23(Domain domain,bool redo,SurveyorReplayRollback23 transaction)
{
    if(domain==Domain.Route)transaction.Apply("route OBS",()=>{if(redo)_route.Redo();else _route.Undo();},()=>{if(redo)_route.Undo();else _route.Redo();});
    else if(domain==Domain.Session)transaction.Apply("profile OBS",()=>{if(redo)_session.Redo();else _session.Undo();},()=>{if(redo)_session.Undo();else _session.Redo();});
    else if(domain==Domain.Track18)transaction.Apply("two-bank TRK",()=>{if(redo)_routeTrack18.Redo();else _routeTrack18.Undo();},()=>{if(redo)_routeTrack18.Undo();else _routeTrack18.Redo();});
    else if(domain==Domain.Terrain)transaction.Apply("GND/construction",()=>RequireTerrainReplay23(redo?_terrain.Redo():_terrain.Undo()),()=>RequireTerrainReplay23(redo?_terrain.Undo():_terrain.Redo()));
    else throw new InvalidOperationException("Not an actual replay module.");
}
private void AssignLayers23(HistoryState value){_layers=new(value.RouteLayers,value.SessionLayers);_layerRevision++;}


    public event Action? PublicationCompleted90;
    public IReadOnlyDictionary<int,bool> CapturePublishedVehicleVisibility90()
    {
        Ready(false);
        if (_highlandRoster98 is { } highland)
            return highland.EditorTrains().SelectMany(train => train.Vehicles)
                .ToDictionary(vehicle => vehicle.BodyOffset, vehicle => (_layers.EffectiveFlags(vehicle.Layer)&4)==0);
        return _profileTrains20.Members.ToDictionary(m=>m.BodyOffset,m=>(_layers.EffectiveFlags(m.Layer)&4)==0);
    }
// These concrete backend members are inserted into the guarded Session owner.
private SurveyorTrackBanks20 _trackBanks20=null!;
private SurveyorSourceGeometry20 _sourceGeometry20=null!;
private SurveyorBoardSource22 _boards20=null!;
internal SurveyorBoardConstruction22 DecodeCurrentBoardCompanion97f11(byte[] companion, IReadOnlyDictionary<string, byte[]> files)
{
    Ready();
    return _boards20.DecodeReopen97f11(companion, files);
}
internal void ValidateBoardReopen97f11(SurveyorBoardConstruction22 doc, byte[] ground)
{
    Ready();
    _boards20.ValidateReopen97f11(doc, new SurveyorNativeGround(ground), _terrainScene.Current);
}
private SurveyorProfileTrains20 _profileTrains20=null!;
public bool ProfileTrainLayerAuthority20=>_profileTrains20.CompleteAuthority;
public string? ProfileTrainLayerAuthorityFailure20=>_profileTrains20.AuthorityFailure;
public SurveyorSourcePacket20 CurrentSource20
{
    get
    {
        Thread();var source=_routeTrack18.CurrentSource20??throw new InvalidOperationException("Actual current source geometry is not prepared.");
        if(source.TrkSha256!=_routeTrack18.Sha256||source.GndSha256!=_terrainScene.Current.CurrentGndSha256)throw new InvalidOperationException("Prepare the actual current source cohort before consuming its projections.");return source;
    }
}
private TrainzLab.Assets.TerrainData? _geometryTerrain97f11;
private readonly HashSet<uint> _geometryPreferred97f11 = new();

public SurveyorSourcePacket20 PrepareSource20(TrainzLab.Assets.TerrainData actualCurrentTerrain)
{
    Thread();
    var current = _routeTrack18.CurrentSource20;
    bool sameTerrain = ReferenceEquals(_geometryTerrain97f11, actualCurrentTerrain) &&
        current?.GndSha256 == _terrainScene.Current.CurrentGndSha256;
    bool samePreferences = _geometryPreferred97f11.SetEquals(_preferredTracks18);
    if (sameTerrain && samePreferences && current is not null) return _routeTrack18.ApplyHighlandEndpoints98(ActiveHighlandEndpoints98);

    var ground = sameTerrain ? null : new SurveyorNativeGround(_terrain.GroundBytes96);
    if (ground is null || !samePreferences || !_routeTrack18.RebindSameHeights98(ground,actualCurrentTerrain))
    {
        if (ground is not null) _sourceGeometry20.SetGround20(ground,actualCurrentTerrain);
        _sourceGeometry20.SetPreferred20(_preferredTracks18);
        _routeTrack18.BindSource20(_sourceGeometry20);
    }
    _geometryTerrain97f11 = actualCurrentTerrain;
    _geometryPreferred97f11.Clear();
    _geometryPreferred97f11.UnionWith(_preferredTracks18);
    return _routeTrack18.ApplyHighlandEndpoints98(ActiveHighlandEndpoints98);
}
private void PointEditable20(uint id)
{
    var ports=_routeTrack18.PointPorts20(id);
    if(ports.Count==0)
    {Bank(_trackBanks20.PointSession20(id));}
    foreach(uint handle in _routeTrack18.PointDependencyHandles20(id))AssemblyEditable20(handle);
}
private void AssemblyEditable20(uint selected)
{foreach(uint handle in _routeTrack18.AssemblyHandles20(selected))TrackEditable18(handle);}
private bool PointVisible20(uint id)
{
    var ports=_routeTrack18.PointPorts20(id);var layers=_trackBanks20.LayerReferences().ToDictionary(r=>r.Id,r=>r.Layer);
    return ports.Count==0||ports.Any(p=>HandleVisible20(p.Handle));
}
private SurveyorSourcePacket20? _visibilityPacket97f11;
private long _visibilityLayers97f11 = -1;
private readonly HashSet<uint> _visibleHandles97f11 = new();

private bool HandleVisible20(uint id)
{
    var packet=_routeTrack18.CurrentSource20!;
    if (!ReferenceEquals(packet,_visibilityPacket97f11) || _visibilityLayers97f11!=_layerRevision)
    {
        var layers=_trackBanks20.LayerReferences().ToDictionary(row=>row.Id,row=>row.Layer);
        _visibleHandles97f11.Clear();
        foreach (uint handle in packet.Links.Keys)
        {
            uint current = handle;
            while (layers.TryGetValue(current,out byte layer) && (_layers.EffectiveFlags(layer)&4)==0)
            {
                if (packet.Source is { } source && source.CompositeParents.TryGetValue(current,out uint parent))
                {
                    current = parent;
                    continue;
                }
                _visibleHandles97f11.Add(handle);
                break;
            }
        }
        _visibilityPacket97f11=packet;
        _visibilityLayers97f11=_layerRevision;
    }
    return _visibleHandles97f11.Contains(id);
}
public IReadOnlyList<(int Slot,uint Handle,byte Side)> PointPorts20(uint point)
{Ready(false);return _routeTrack18.PointPorts20(point);}
public SurveyorNativeCoordinate PointPosition20(uint point)
{Ready(false);return _routeTrack18.PointPosition20(point);}
internal void ValidateSplineDraft98(SurveyorNativeCoordinate position, byte layer)
{Ready();Destination(layer>=128,layer);LoadedPosition(position);}
public uint CreateTrackPoint20(SurveyorNativeCoordinate position,byte actualLayer)
{Destination(actualLayer>=128,actualLayer);return CreateTrackPoint18(position,actualLayer);}
public uint CreateTrackStretch20(uint start,uint end,SurveyorNativeKuid resource,byte actualLayer,bool straight,byte startSide,byte endSide,bool originalGroups=false)
{Destination(actualLayer>=128,actualLayer);return CreateTrackStretch18(start,end,resource,actualLayer,straight,startSide,endSide,originalGroups);}
public void MoveTrackPoint20(uint point,SurveyorNativeCoordinate position,byte actualScopeLayer)
{Destination(actualScopeLayer>=128,actualScopeLayer);MoveTrackPoint18(point,position);}
public void DeleteTrackStretch20(uint handle,bool removeOrphans){AssemblyEditable20(handle);DeleteTrackStretch18(handle,removeOrphans);}
public void DeleteTrackPoint20(uint point,bool deleteConnected,bool removeOtherOrphans,byte actualScopeLayer)
{DeleteTrackPointWithJunctions28(point,deleteConnected,removeOtherOrphans,actualScopeLayer);}
public void ConnectTrackPoints20(uint survivor,uint removed,IReadOnlyDictionary<uint,byte> actualPortSides,byte actualScopeLayer)
{Destination(actualScopeLayer>=128,actualScopeLayer);ConnectTrackPoints18(survivor,removed,actualPortSides);}
public uint DisconnectTrack20(uint handle,uint point,byte actualLayer)
{return DisconnectTrack18(handle,point,actualLayer);}
public uint? PickTrackPoint20(Camera actualCamera,Vector2 pixel,Vector2 viewport,float radius)=>PickTrackPoint18(actualCamera,pixel,viewport,radius);
public uint? PickTrackStretch20(SurveyorWorldRay actualRay)=>PickTrackStretch18(actualRay);
private bool BoardReferenced08(int x, int y)
{
    var track = _routeTrack18.CurrentSource20!;
    bool OnBoard(SurveyorNativeCoordinate point) => point.SectorX == x && point.SectorY == y;
    if (track.Points.Values.Any(OnBoard)) return true;
    foreach (var bounds in track.Bounds.Values)
    {
        int minX = (int)Math.Floor(bounds.MinX / 36d), maxX = (int)Math.Floor(bounds.MaxX / 36d);
        int minY = (int)Math.Floor(bounds.MinY / 36d), maxY = (int)Math.Floor(bounds.MaxY / 36d);
        if (x >= minX && x <= maxX && y >= minY && y <= maxY) return true;
    }
    double west = x * 720d, east = (x + 1d) * 720d, south = y * 720d, north = (y + 1d) * 720d;
    foreach (var mesh in track.Meshes)
    {
        if (mesh.Packed97f11 is { } packed)
        {
            var minimum = packed.WorldMin922;
            var maximum = packed.WorldMax922;
            if (west <= maximum.X && east >= minimum.X && south <= -minimum.Z && north >= -maximum.Z) return true;
            continue;
        }
        if (mesh.Vertices.Length == 0) continue;
        float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
        float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
        for (int p = 0; p < mesh.Vertices.Length; p += 8)
        {
            minX = MathF.Min(minX, mesh.Vertices[p]); maxX = MathF.Max(maxX, mesh.Vertices[p]);
            minY = MathF.Min(minY, -mesh.Vertices[p + 2]); maxY = MathF.Max(maxY, -mesh.Vertices[p + 2]);
        }
        if (west <= maxX && east >= minX && south <= maxY && north >= minY) return true;
    }
    foreach (var source in new[] { _route, _session })
        foreach (var reference in TrainzLab.Engine.Surveyor.Backend25.SurveyorObsLayerAuthority25.ReadAll(source.Snapshot().Encode()))
            if (OnBoard(reference.Position)) return true;
    return SurveyorTrainReferences20.Read(_trainLayers19).Any(train => OnBoard(train.Position)) ||
        SurveyorTrainReferences20.Read(_profileTrains20).Any(train => OnBoard(train.Position));
}
public void DuplicateBoard20(int sourceX,int sourceY,int destinationX,int destinationY,byte actualRouteLayer)
{
    Ready();TerrainPermission(actualRouteLayer);
    try
    {
        var candidate=_boards20.Duplicate(new(_terrain.SnapshotOriginalGround18()),sourceX,sourceY,destinationX,destinationY);
        Change(Domain.Terrain,"Duplicate original board",()=>_terrain.ApplyBoardBytes20(candidate));
    }
    finally{_terrainLayer=null;}
}
public void RemoveBoard20(int x,int y,byte actualRouteLayer)
{
    Ready();TerrainPermission(actualRouteLayer);
    try
    {
        (int X,int Y)[] references = BoardReferenced08(x, y) ? [(x, y)] : [];
        var candidate = _boards20.Remove(_terrain.GroundMaterialSnapshot98, x, y, references);
        Change(Domain.Terrain,"Remove original board",()=>_terrain.ApplyBoardBytes20(candidate));
    }
    finally{_terrainLayer=null;}
}
public void BeginTrackStroke20(byte actualLayer){Destination(actualLayer>=128,actualLayer);BeginTrackStroke18();}


// Insert inside SurveyorEditorSession; guarded by its existing90s1 file guard.
private TrainzLab.Engine.Surveyor.Backend20.SurveyorTrainLayers20 _trainLayers19=null!;
public TrainzLab.Engine.Surveyor.Backend19.SurveyorLocalSaveAs19.Registration LocalSaveAs19(
    TrainzLab.Engine.Surveyor.Backend19.SurveyorLocalSaveAs19 registry,
    TrainzLab.Engine.Surveyor.Backend19.SurveyorLocalSaveAs19.IdentityContext allocatedKeys,
    string routeName,string profileName)
{
    Ready();RequireNoAuthoringLoss93();_=PrepareSave();
    // The original owner/save admission has already succeeded. Registration does
    // not alter this editor's baseline IDs or pretend the new bundle is rebound.
    return registry.SaveAs(CurrentBundle(),allocatedKeys,_nativeCatalog,routeName,profileName,_boards20.CaptureSave22(CurrentFiles()));
}


// ROOT successor members for SurveyorEditorSession. Requires the explicit field/
// call-site hunks in R17-core18-hooks.patch; never a replacement of sealed R17.
private SurveyorTrackGraph20 _routeTrack18=null!;
private SurveyorSourcePublication21 _trackPublication18=null!;
private readonly SurveyorOwnedResources21 _owners21=new();
private SurveyorEditorTerrain? _terrainGpu21;
private readonly HashSet<byte> _createdLayers18=new(),_retiredLayers18=new();
private bool _hasLayerTableMerge98;
private byte[] _originalTrack18=Array.Empty<byte>(),_originalGround18=Array.Empty<byte>();
private Scene _actualScene18=null!;
private readonly HashSet<uint> _preferredTracks18=new();
private SurveyorSourcePacket20? _currentTrack18;
private SurveyorGroundTextures18 _groundTextures18=null!;
private SurveyorGroundPublication21 _groundPublication18=null!;

private void InitializeCore18(Scene actualScene,byte[] originalTrack,byte[] originalGround)
{
    _trainLayers19=new(_baseline.OriginalFile("route/mapfile.trc"));
    _profileTrains20=OpenProfileTrainLayers98(_baseline.RouteOnly98 ? _savedTrainAuthority93?.LocalSessionTrainBank98 ?? [] :
        StripOpenedProfileJunctions98(_baseline.OriginalFile("session/profile.dat")));
    _actualScene18=actualScene;
    _originalTrack18=(byte[])originalTrack.Clone();_originalGround18=(byte[])originalGround.Clone();
    _groundTextures18 = new(new SurveyorNativeGround(originalGround), actualScene.Assets);
    if (actualScene.GroundArray is not null)
        _groundTextures18.BindGroundCapacity98(GroundPaletteBankBindings98.Capacity(),
            GroundPaletteBankBindings98.MaximumExtent());
    _terrain.BindMaterialOwner18(_groundTextures18);
    _groundPublication18 = _owners21.Own(new SurveyorGroundPublication21(actualScene, _groundTextures18));
    _terrain.BindBoardSource20(_boards20);_terrain.BindOriginalGround20(_baseline.OriginalFile("route/mapfile.gnd"));
    _trackBanks20=new(_baseline.OriginalFile("route/mapfile.trk"),_baseline.OriginalFile("session/profile.trk"));_routeTrack18=_trackBanks20.Graph;
    var external=actualScene.Turntables.Tables.Select(t=>unchecked((uint)t.Record.DeckHandle)).ToHashSet();
    var liveTerrain = _terrainScene.Current.Terrain;
    _sourceGeometry20 = new(actualScene.Assets, new(_terrain.SnapshotOriginalGround18()), liveTerrain, external);
    _sourceGeometry20.BindEditorCompoundOwners98(ReadEditorCompoundCurveOwners98);
    using (new LoadTiming("Surveyor initial spline source"))
        _routeTrack18.BindSource97f11(_sourceGeometry20, actualScene.ReopenTrack97f11);
    // The mandatory first publication is for this same authoritative terrain
    // and graph. Transfer the exact packet already validated above.
    _geometryTerrain97f11 = liveTerrain;
    _trackPublication18 = _owners21.Own(new SurveyorSourcePublication21(actualScene, originalTrack,
        _baseline.OriginalFile("route/mapfile.trk"), _baseline.OriginalFile("session/profile.trk"), _routeTrack18.CurrentSource20!));
    if (actualScene.Assets.MapId == NativeRouteContent111.Rosworth)
        using (new LoadTiming("Surveyor initial build collection"))
            GpuUploadQueue.CollectCompletedBuildPhase();
    using (new LoadTiming("Surveyor initial world publication"))
        Publish();
}
private void PublishTrack18(bool splineDragPreview = false)
{
    if (_groundPublication18.GndSha256 != _terrainScene.Current.CurrentGndSha256)
    {
        _groundPublication18.Publish(_terrain.GroundMaterialSnapshot98, _terrainScene.Current.Terrain);
    }
    var current = _routeTrack18.CurrentSource20!;
    var visible=_layers.Rows(1).Concat(_layers.Rows(2)).Where(r=>(_layers.EffectiveFlags(r.Slot)&4)==0).Select(r=>r.Slot).ToHashSet();
    // A held coordinate packet carries an exact unchanged-link-row proof.
    // Its layer bytes are identical to the last canonical publication.
    if (!splineDragPreview || !_trackPublication18.TryPublishPackedMove98(current,visible))
    {
        var layers = _trackBanks20.LayerReferences().ToDictionary(r => r.Id,r => r.Layer);
        _trackPublication18.Publish(current,layers,visible);
    }
    if (!ReferenceEquals(_currentTrack18,current))
    {
        _trackPickPacket97f11=null;
        _trackPickBounds97f11.Clear();
        _visibilityPacket97f11=null;
    }
    _currentTrack18=current;
}
public IReadOnlyList<SurveyorNativeKuid> GroundPalette18=>_groundTextures18.Palette;
public string? GroundTexturePath94(SurveyorNativeKuid key)=>_groundTextures18.TexturePath94(key);
internal string? LocalGroundName98(SurveyorNativeKuid key)=>_actualScene18.Assets.LocalAddons98.GroundNames.GetValueOrDefault(key);
internal string? LocalGroundRegion98(SurveyorNativeKuid key)=>_actualScene18.Assets.LocalAddons98.ClassicGround98.GetValueOrDefault(key).Region;
public IReadOnlyList<SurveyorNativeKuid> TrackPalette18=>_actualScene18.Assets.SplineAssets
    .Where(p => !p.Value.RuntimeOnlyStock98 && !_actualScene18.Assets.CarriedSplineAliases98.Contains(p.Key))
    .Where(p=>p.Value.ChunkyTrack is not null || _actualScene18.Assets.HasSplineGeometry98(p.Value) &&
        (p.Value.Class is "rail" or "road" or "fence" or "wire" or "trees" or "other" ||
         BridgeGuideGeometry97f11.AuthoringPlan(_actualScene18.Assets, p.Value) is not null)).Select(p=>
    {var words=p.Key.Split(':');if(words.Length!=2)throw new InvalidDataException("Actual track resource key is not its original wire pair.");return new SurveyorNativeKuid(uint.Parse(words[1],System.Globalization.CultureInfo.InvariantCulture),unchecked((uint)int.Parse(words[0],System.Globalization.CultureInfo.InvariantCulture)));}).ToArray();
public uint? PickTrackPoint18(Camera actualCamera,Vector2 physicalPixel,Vector2 physicalViewport,float actualPixelRadius)
{
    RequirePointerRead98(idle: true, track: true);
    return PickSplineControl98(actualCamera,physicalPixel,physicalViewport,actualPixelRadius,null);
}
internal uint? PickSplineControl98(Camera actualCamera, Vector2 physicalPixel, Vector2 physicalViewport,
    float actualPixelRadius, Func<SurveyorSplineControlPoint93,bool>? eligible)
    => PickSplineControlFrom98(actualCamera, physicalPixel, physicalViewport, actualPixelRadius,
        eligible, CaptureSplineControls93(), _terrainScene.Pick);

internal uint? PickSplineSnapControl98(Camera camera, Vector2 pixel, Vector2 viewport,
    float radius, Func<SurveyorSplineControlPoint93,bool> visible, Func<uint,bool> snapEligible)
    => PickSplineControlFrom98(camera, pixel, viewport, radius, visible,
        CaptureSplineControls93(), _terrainScene.Pick, snapEligible);

internal uint? PickSplineMoveDestination98(Camera camera, Vector2 pixel, Vector2 viewport,
    float radius, Func<SurveyorSplineControlPoint93,bool> eligible, Func<uint,bool> snapEligible)
{
    RequireReadyOwner98(idle: false);
    if (_strokeDomain != Domain.TrackFactory27)
        throw new InvalidOperationException("Only the owning spline move can inspect its pending join positions.");
    return PickSplineControlFrom98(camera, pixel, viewport, radius, eligible,
        CaptureSplineControls98(CurrentSource20), _terrainScene.Pick, snapEligible);
}

private static uint? PickSplineControlFrom98(Camera actualCamera, Vector2 physicalPixel, Vector2 physicalViewport,
    float actualPixelRadius, Func<SurveyorSplineControlPoint93,bool>? eligible,
    IReadOnlyList<SurveyorSplineControlPoint93> currentControls,
    Func<SurveyorWorldRay, SurveyorTerrainHit?> pickGround, Func<uint,bool>? snapEligible = null)
{
    if(!float.IsFinite(actualPixelRadius)||actualPixelRadius<=0||physicalViewport.X<=0||physicalViewport.Y<=0)throw new ArgumentException("Actual current point-pick viewport/radius required.");
    var matrix=actualCamera.ViewMatrix*actualCamera.ProjectionMatrix(physicalViewport.X/physicalViewport.Y);
    var pointerRay = SurveyorWorldRay.FromCamera(actualCamera,physicalPixel,Vector2.Zero,physicalViewport);
    // ANG1 0x61832c first queries a 10 m horizontal box (0x862448,
    // 0x861c3c), then compares viewport X/Y and reciprocal depth (0x9b3e20).
    var groundHit = pickGround(pointerRay);
    var pointer = groundHit is not null ? ProjectKnot98(groundHit.Position, matrix) : null;
    float nativeLimit = BitConverter.UInt32BitsToSingle(0x3b23d70b);
    uint? best=null;
    bool bestNative=false;
    float bestDistance=float.PositiveInfinity,bestDepth=float.PositiveInfinity;
    float screenTolerance=actualPixelRadius*actualPixelRadius;
    float ringRadius=TrainzLabWindow.SplineRingHalfMetres97f10;
    foreach (var point in currentControls)
    {
        if (eligible is not null && !eligible(point)) continue;
        var centre = new Vector3((float)point.X, point.RingHeight98, (float)point.Z);
        if (pointer is { } nativePointer && groundHit is not null &&
            MathF.Abs(centre.X - groundHit.Position.X) <= 10f &&
            MathF.Abs(centre.Z - groundHit.Position.Z) <= 10f &&
            point.GroundHeight98 is float sourceGround &&
            ProjectKnot98(new Vector3(centre.X, sourceGround, centre.Z), matrix) is { } nativeKnot)
        {
            Vector3 delta = nativeKnot - nativePointer;
            float nativeDistance = delta.Y * delta.Y + delta.X * delta.X + delta.Z * delta.Z;
            // The native receiver replaces the candidate on equality too.
            if (nativeDistance <= nativeLimit && (!bestNative || nativeDistance <= bestDistance) &&
                (snapEligible is null || snapEligible(point.Id)))
            {
                best = point.Id;
                bestDistance = nativeDistance;
                bestNative = true;
            }
        }
        if (bestNative) continue;
        var clip=Vector4.TransformRow(new Vector4(centre,1),matrix);
        if(clip.W<=0)continue;
        var ndc=clip.Xyz/clip.W;
        if(ndc.Z< -1||ndc.Z>1)continue;
        var screen=new Vector2((ndc.X+1)*.5f*physicalViewport.X,(1-ndc.Y)*.5f*physicalViewport.Y);float square=(screen-physicalPixel).LengthSquared;
        if (square > screenTolerance && point.HeightIndicator98)
        {
            // Keep the existing elevated-point hit as well as the ground ring.
            var elevated = Vector4.TransformRow(new Vector4(centre.X, (float)point.Y, centre.Z, 1), matrix);
            if (elevated.W > 0 && MathF.Abs(elevated.Z) <= elevated.W)
            {
                var top = new Vector2((elevated.X/elevated.W+1)*.5f*physicalViewport.X,
                    (1-elevated.Y/elevated.W)*.5f*physicalViewport.Y);
                square = Math.Min(square, (top-physicalPixel).LengthSquared);
            }
        }
        if (square > screenTolerance)
        {
            if (MathF.Abs(pointerRay.Direction.Y) < 1e-6f) continue;
            // The visible spline helper is one metre above its ring anchor.
            float planeDistance=(centre.Y+1f-pointerRay.Origin.Y)/pointerRay.Direction.Y;
            if (planeDistance < 0) continue;
            var onRingPlane = pointerRay.Origin + pointerRay.Direction * planeDistance;
            var offset = new Vector2(onRingPlane.X-centre.X,onRingPlane.Z-centre.Z);
            if (offset.LengthSquared > ringRadius*ringRadius) continue;
        }
        if ((square < bestDistance || square == bestDistance && clip.W < bestDepth) &&
            (snapEligible is null || snapEligible(point.Id)))
        {
            best = point.Id; bestDistance = square; bestDepth = clip.W;
        }
    }
    return best;
}

private static Vector3? ProjectKnot98(Vector3 position, Matrix4 matrix)
{
    var clip = Vector4.TransformRow(new Vector4(position, 1), matrix);
    if (clip.W <= 0) return null;
    float inverseDepth = 1f / clip.W;
    return new((1f + clip.X * inverseDepth) * .5f,
        (1f - clip.Y * inverseDepth) * .5f, inverseDepth);
}
private SurveyorSourcePacket20? _trackPickPacket97f11;
private readonly List<(SurveyorSourceMesh20 Mesh,Vector3 Min,Vector3 Max)> _trackPickBounds97f11=new();

private void PrepareTrackPickBounds97f11(SurveyorSourcePacket20 source)
{
    if (ReferenceEquals(_trackPickPacket97f11,source)) return;
    _trackPickBounds97f11.Clear();
    foreach (var mesh in source.Meshes)
    {
        if (!mesh.Handle.HasValue || mesh.IndexCount97f11 == 0) continue;
        var epsilon = new Vector3(.005f);
        if (mesh.Packed97f11 is { } packed)
        {
            _trackPickBounds97f11.Add((mesh, packed.WorldMin922-epsilon, packed.WorldMax922+epsilon));
            continue;
        }
        Vector3 min=new(float.PositiveInfinity), max=new(float.NegativeInfinity);
        for (int i=0;i<mesh.Vertices.Length;i+=8)
        {
            var point=new Vector3(mesh.Vertices[i],mesh.Vertices[i+1],mesh.Vertices[i+2]);
            min=Vector3.ComponentMin(min,point);
            max=Vector3.ComponentMax(max,point);
        }
        _trackPickBounds97f11.Add((mesh,min-epsilon,max+epsilon));
    }
    _trackPickPacket97f11=source;
}

public uint? PickTrackStretch18(SurveyorWorldRay actualRay)
{
    RequirePointerRead98(idle: true, track: true);
    return PickPublishedTrackStretch98(actualRay);
}
private uint? PickPublishedTrackStretch98(SurveyorWorldRay actualRay, Func<uint, bool>? accept = null)
{
    if(_currentTrack18 is null)return null;var ray=actualRay.Normalized();uint? best=null;float distance=float.PositiveInfinity;
    PrepareTrackPickBounds97f11(_currentTrack18);
    foreach (var row in _trackPickBounds97f11)
    {
        var packet=row.Mesh;
        if (!SurveyorWideCatalog97.RayBox(ray.Origin,ray.Direction,row.Min,row.Max) ||
            packet.Handle is not uint id || !HandleVisible20(id) || (accept is not null && !accept(id))) continue;
        var geometry = packet.Packed97f11 is { } packed
            ? packed.BorrowDeferredGeometry97f11() : (packet.Vertices, packet.Indices);
        try
        {
            int stride = packet.Packed97f11?.WorldFloatsPerVertex98 ?? 8;
            Vector3 P(uint index){int p=checked((int)index*stride);return new(geometry.Vertices[p],geometry.Vertices[p+1],geometry.Vertices[p+2]);}
            for(int i=0;i<packet.IndexCount97f11;i+=3)
            {
                var a=P(geometry.Indices[i]);var e1=P(geometry.Indices[i+1])-a;var e2=P(geometry.Indices[i+2])-a;var cross=Vector3.Cross(ray.Direction,e2);float determinant=Vector3.Dot(e1,cross);if(MathF.Abs(determinant)<1e-8f)continue;
                var offset=ray.Origin-a;float inverse=1/determinant,u=Vector3.Dot(offset,cross)*inverse;if(u<0||u>1)continue;var q=Vector3.Cross(offset,e1);float v=Vector3.Dot(ray.Direction,q)*inverse;if(v<0||u+v>1)continue;
                float hit=Vector3.Dot(e2,q)*inverse;if(hit>=0&&hit<distance){distance=hit;best=packet.Handle;}
            }
        }
        finally
        {
            if (packet.Packed97f11 is not null) Mesh.ReturnDeferredGeometry97f11(geometry);
        }
    }
    return best;
}
public void PreviewPaint18(SurveyorWorldRay actualRay,SurveyorNativeKuid actualMaterial,float radius,byte rotation)
{TerrainPreview(()=>_terrain.PaintAtRay18(actualRay,actualMaterial,radius,rotation), paint:true);}
private void EditTrack18(string label,Action actualEdit)
{
    if(!InStroke){Change(Domain.Track18,label,actualEdit);return;}
    Ready(false);if(_strokeDomain!=Domain.Track18&&_strokeDomain!=Domain.TrackFactory27)throw new InvalidOperationException("Another editor domain owns the current stroke.");
    try{actualEdit();Observe(Capture());}catch(Exception error){_fault=error;_retryPublication=false;throw;}Publish();
}
public void BeginTrackStroke18()
{BeginJunctionTrackStroke27();}
public uint CreateTrackPoint18(SurveyorNativeCoordinate position,byte routeLayer)
{
    Ready(false);Destination(routeLayer>=128,routeLayer);LoadedPosition(position);uint point=uint.MaxValue;
    EditTrack18("Create track point",()=>point=_routeTrack18.CreatePoint(position,routeLayer));return point;
}
public uint CreateTrackStretch18(uint start,uint end,SurveyorNativeKuid resource,byte layer,bool straight,byte startSide,byte endSide,bool originalGroups=false)
    => CreateTrackStretchCore98(start, end, resource, layer, straight, startSide, endSide, originalGroups, false);

internal uint CreateAddedTrackStretch98(uint start,uint end,SurveyorNativeKuid resource,byte layer,
    byte startSide,byte endSide,bool originalGroups,bool existingDestination)
    => CreateTrackStretchCore98(start, end, resource, layer, false, startSide, endSide, originalGroups, existingDestination);

private uint CreateTrackStretchCore98(uint start,uint end,SurveyorNativeKuid resource,byte layer,
    bool straight,byte startSide,byte endSide,bool originalGroups,bool existingDestination)
{
    Ready(false);Destination(layer>=128,layer);
    RequireSplineResource97f11(resource);
    RequireUnoccupiedSplinePoint98(start);RequireUnoccupiedSplinePoint98(end);
    PointEditable20(start);PointEditable20(end);uint handle=uint.MaxValue;
    var bridge = BridgeAuthoringPlan97f11(resource);
    void CreateStretch() => handle = bridge is null
        ? _routeTrack18.CreateStretch(start,end,resource,layer,straight,startSide,endSide,originalGroups)
        : WriteBridgeAndRefreshAttachments98(start,end,null,resource,bridge,layer,straight,startSide,endSide,originalGroups);
    if (existingDestination && bridge is null)
        AuthorJunctionTrack27("Create native track stretch", CreateStretch, new[] { start, end }, (end, () => handle, layer));
    else
        AuthorJunctionTrack27("Create native track stretch", CreateStretch, start, end);
    return handle;
}
private SurveyorBridgePlan97f11? BridgeAuthoringPlan97f11(SurveyorNativeKuid resource)
    => SplineAsset96(resource) is { } asset ? BridgeGuideGeometry97f11.AuthoringPlan(_actualScene18.Assets, asset) : null;

private void RequireSplineResource97f11(SurveyorNativeKuid resource)
{
    string key=$"{unchecked((int)resource.PackedUser)}:{resource.Content}";
    if (!_actualScene18.Assets.SplineAssets.TryGetValue(key,out var asset) || !_actualScene18.Assets.HasSplineGeometry98(asset) ||
        asset.Class is ("bridge" or "road-bridge") && BridgeGuideGeometry97f11.AuthoringPlan(_actualScene18.Assets, asset) is null)
        throw new NotSupportedException("The selected spline resource is unavailable in this route.");
}

internal bool SplineEndpointsAlreadyConnected98(uint start,uint end)
    => _routeTrack18.PointPorts20(start).Any(port=>CurrentSource20.Links.TryGetValue(port.Handle,out var link) &&
        (link.Start==end || link.End==end));

internal bool CanAttachSpline97f11(uint point, SurveyorNativeKuid resource)
{
    var ports = _routeTrack18.PointPorts20(point);
    if (ports.Count == 0) return true;
    if (SplineAsset96(resource) is not { } selected) return false;
    var links = CurrentSource20.Links;
    return ports.All(port =>
        links.TryGetValue(port.Handle, out var link) &&
        (_actualScene18.Assets.SplineAssets.TryGetValue(link.Kuid, out var asset) && asset.Class == selected.Class));
}

internal uint ExtendSpline97f11(uint start, SurveyorNativeCoordinate position, SurveyorNativeKuid resource,
    byte layer, byte startSide, byte endSide,bool originalGroups=false)
{
    Ready(false);
    Destination(layer>=128,layer);
    RequireSplineResource97f11(resource);
    RequireUnoccupiedSplinePoint98(start);
    PointEditable20(start);
    uint next = uint.MaxValue;
    var bridge = BridgeAuthoringPlan97f11(resource);
    if (bridge is not null && SplineAsset96(resource) is { } asset)
        position = BridgeGuideGeometry97f11.ConstrainEndpoint98(_actualScene18.Assets,asset,position,
            CurrentSource20.Points[start]);
    LoadedPosition(position);
    AuthorJunctionTrack27("Extend spline", () => next = bridge is null
        ? _routeTrack18.ExtendSpline97f11(start, position, resource, layer, startSide, endSide,originalGroups)
        : WriteBridgeAndRefreshAttachments98(start,null,position,resource,bridge,layer,false,startSide,endSide,originalGroups), start);
    return next;
}
internal (uint Start,uint End) CompleteSplineDraft98(SurveyorNativeCoordinate first,
    SurveyorNativeCoordinate next, uint? existing, SurveyorNativeKuid resource,byte layer,byte startSide,byte endSide,bool originalGroups=false)
{
    Ready(false);
    Destination(layer>=128,layer);
    LoadedPosition(first);
    if (existing is uint selected)
    {
        RequireUnoccupiedSplinePoint98(selected);
        PointEditable20(selected);
    }
    else LoadedPosition(next);
    RequireSplineResource97f11(resource);
    if (BridgeAuthoringPlan97f11(resource) is not null)
    {
        uint start=CreateTrackPoint20(first,layer);
        if (!existing.HasValue)
            return (start,ExtendSpline97f11(start,next,resource,layer,startSide,endSide,originalGroups));
        CreateTrackStretchCore98(start,existing.Value,resource,layer,false,startSide,endSide,originalGroups,true);
        return (start,existing.Value);
    }
    (uint Start,uint End) result=default;
    void CreateStretch() => result = _routeTrack18.CreateFirstSpline98(
        first,next,existing,resource,layer,startSide,endSide,originalGroups);
    if (existing is uint end)
        AuthorJunctionTrack27("Create initial spline", CreateStretch, new[] { end },
            (end, () => _routeTrack18.PointPorts20(result.Start).Single().Handle, layer));
    else
        AuthorJunctionTrack27("Create initial spline", CreateStretch);
    return result;
}

private HashSet<uint>? _installedTrackOwners04;
private (SurveyorTrainLayers20 Owner, long Revision, HashSet<uint> Handles)? _routeTrackTrainRefs98;
private (SurveyorProfileTrains20 Owner, long Revision, HashSet<uint> Handles)? _profileTrackTrainRefs98;
private void TrackEditable18(uint handle)
{
    byte layer=_routeTrack18.TrackLayer98(handle);Destination(layer>=128,layer);
    // Existing scenery-owned stretches cannot be removed through the plain track
    // tool. Their real owner must perform its retirement, never a fake callback.
    _installedTrackOwners04 ??= NativeRouteResourceAcquisition.ReadSceneOwners(_actualScene18.Assets)
        .SelectMany(owner=>owner.Handles).ToHashSet();
    if(_installedTrackOwners04.Contains(handle))throw new InvalidOperationException("Stretch belongs to an actual scenery/turntable/crossing resource owner.");
    var route=_trainLayers19;
    if (_routeTrackTrainRefs98 is not { } routeRefs || !ReferenceEquals(routeRefs.Owner,route) || routeRefs.Revision!=route.Revision)
        _routeTrackTrainRefs98=routeRefs=(route,route.Revision,SurveyorTrainReferences20.Read(route).Select(t=>t.TrackHandle).ToHashSet());
    if(routeRefs.Handles.Contains(handle))throw new InvalidOperationException("An actual serialized train member depends on this stretch.");
    var profile=_profileTrains20;
    if (_profileTrackTrainRefs98 is not { } profileRefs || !ReferenceEquals(profileRefs.Owner,profile) || profileRefs.Revision!=profile.Revision)
        _profileTrackTrainRefs98=profileRefs=(profile,profile.Revision,SurveyorTrainReferences20.Read(profile).Select(t=>t.TrackHandle).ToHashSet());
    if(profileRefs.Handles.Contains(handle))throw new InvalidOperationException("An actual loaded profile train member depends on this stretch.");
    foreach(var vehicle in _actualScene18.Assets.Consists.SelectMany(c=>c.Vehicles))
        if(vehicle.AuthoredSeed is {} seed&&(seed.Handle==handle||seed.ResolvedHandle==handle))throw new InvalidOperationException("A real authored train member still depends on this stretch.");
}
public void DeleteTrackStretch18(uint handle,bool removeOrphanEndpoints)
{DeleteTrackWithJunctions28(handle,removeOrphanEndpoints);}
public void MoveTrackPoint18(uint point,SurveyorNativeCoordinate position)
{
    Ready();
    if (MoveHighlandEndpoint98(point, position)) return;
    CheckPointMovable96(point);
    position = ConstrainMovedSplineKnot98(point, position);
    LoadedPosition(position);
    AuthorJunctionTrack27("Move native point and reproject typed Junction",()=>MoveSplineKnotSource98(point,position));
}
public void StraightenTrack18(uint handle,bool enabled)
{Ready();CheckStretchEditable96(handle);Change(Domain.Track18,"Straighten native track",()=>_routeTrack18.Straighten(handle,enabled));}
public void ConnectTrackPoints18(uint survivor,uint removed,IReadOnlyDictionary<uint,byte> actualSides)
{
    Ready(false);
    RequireUnoccupiedSplinePoint98(survivor);RequireUnoccupiedSplinePoint98(removed);
    PointEditable20(survivor);PointEditable20(removed);RequireJunctionConnect28(survivor,removed);
    AuthorJunctionTrack27("Connect native track points",()=>_routeTrack18.ConnectPoints(survivor,removed,actualSides),survivor);
}
public uint DisconnectTrack18(uint handle,uint point,byte layer)
{return DisconnectTrackWithJunctions28(handle,point,layer);}
public void CreateLayer18(byte explicitVacantSlot,byte[] exactName,byte originalFlags)
{
    Ready();Bank(explicitVacantSlot>=128);var next=new SurveyorLayerMembership18(_layers.Encode(1),_layers.Encode(2));next.Create(explicitVacantSlot,exactName,originalFlags);
    Change(Domain.Layers,"Create original layer",()=>{_layers=next;_createdLayers18.Add(explicitVacantSlot);_layerRevision++;});
}
public void ReorderLayer18(byte slot,int newIndex)
{ChangeLayers("Reorder original layer",d=>d.Reorder(slot,newIndex),slot>=128);}
public void SetLayerVisibilityMembership18(byte routeSlot,bool? hidden,bool explicitV1Upgrade)
{ChangeLayers("Original visibility membership",d=>d.SetVisibilityOverride(routeSlot,hidden,explicitV1Upgrade),true);}
private IReadOnlyList<SurveyorLayerReference18> ActualLayerReferences18(bool includeProfileTrains = true)
{
    var rows=new List<SurveyorLayerReference18>();rows.AddRange(SurveyorLayerReferences18.ReadActors("route/mapfile.obs",_route.Snapshot().Encode()));rows.AddRange(SurveyorLayerReferences18.ReadActors("session/profile.obs",_session.Snapshot().Encode()));
    rows.AddRange(_trackBanks20.LayerReferences().Select(r=>new SurveyorLayerReference18(r.RelativeFile,r.Id,r.Layer)));
    // Native train ID plus actual member layer; ordinal stays in the decoder,
    // never repurposed as a fabricated native vehicle ID.
    rows.AddRange(_trainLayers19.Members.Select(m=>new SurveyorLayerReference18("route/mapfile.trc",m.TrainId,m.Layer)));
    if (includeProfileTrains)
    {
        _profileTrains20.RequireRetirementAuthority();
        rows.AddRange(_profileTrains20.Members.Select(m=>new SurveyorLayerReference18(LocalSessionTrains98 ? NativeVehiclePopulation93.LocalSessionMember98 : "session/profile.dat",m.TrainId,m.Layer)));
    }
    return rows;
}
internal bool LayerContainsAssets98(byte slot)
{
    Ready();
    return ActualLayerReferences18().Any(reference => reference.Layer == slot);
}
public void DeleteEmptyLayer18(byte slot)
{
    Ready();Bank(slot>=128);if((_layers.EffectiveFlags(slot)&2)!=0)throw new InvalidOperationException("Unlock the actual source layer before retiring it.");var actual=ActualLayerReferences18();var next=new SurveyorLayerMembership18(_layers.Encode(1),_layers.Encode(2));next.Remove(slot,actual);
    Change(Domain.Layers,"Retire empty original layer",()=>{_layers=next;_retiredLayers18.Add(slot);_layerRevision++;});
}
internal (bool MovesTrack, byte Layer)? LayerMergeAttachmentConflict98(byte source, byte target)
{
    if (source == target) return null;
    Ready();
    var trackLayers = _trackBanks20.LayerReferences().ToDictionary(row => row.Id, row => row.Layer);
    (bool MovesTrack, byte Layer)? Conflict(byte attached, uint handle)
    {
        if (!trackLayers.TryGetValue(handle, out byte track)) return null;
        if (source < target && track == source && attached > source && attached < target)
            return (true, target);
        if (source > target && attached == source && track > target && track < source)
            return (false, track);
        return null;
    }

    foreach (var bank in new[] { (File: "route/mapfile.obs", Owner: _route), (File: "session/profile.obs", Owner: _session) })
        foreach (var actor in NativeObsPopulation93.ReadBank93(bank.File, bank.Owner.Snapshot().Encode()))
            if (actor.Coordinate is { Edge: >= 0 } location && Conflict(actor.Layer, (uint)location.Edge) is { } conflict)
                return conflict;

    var routeLayers = _trainLayers19.Members.ToDictionary(row => (row.TrainId, row.Ordinal), row => row.Layer);
    foreach (var train in SurveyorTrainReferences20.Read(_trainLayers19))
        if (Conflict(routeLayers[(train.TrainId, train.Ordinal)], train.TrackHandle) is { } conflict)
            return conflict;

    var profileLayers = _profileTrains20.Members.ToDictionary(row => (row.TrainId, row.Ordinal), row => row.Layer);
    foreach (var train in SurveyorTrainReferences20.Read(_profileTrains20))
        if (Conflict(profileLayers[(train.TrainId, train.Ordinal)], train.TrackHandle) is { } conflict)
            return conflict;
    return null;
}

public void MergeLayers18(byte sourceSlot, byte targetSlot)
    => MergeLayerBanks98(sourceSlot, targetSlot, false, null, null);

internal byte MergeLayerBanks98(byte source, byte target, bool confirmed, byte[]? routeDefault, byte[]? profileDefault)
{
    Ready();
    if (source == target) throw new ArgumentException("Choose distinct native layers.");
    Bank(source >= 128);
    Destination(target >= 128, target);
    if ((_layers.EffectiveFlags(source) & 6) != 0)
        throw new InvalidOperationException("Source layer is hidden or locked.");
    if (LayerMergeAttachmentConflict98(source, target) is { } blocked &&
        (!blocked.MovesTrack || !confirmed))
        throw new InvalidOperationException("Resolve the attached-object layer warning before merging.");

    var before = _expected;
    var selection = Selection;
    var layerPlan = _layers.PlanMerge(source, target, routeDefault, profileDefault);
    byte[] nextRouteLayers = layerPlan.Encode(1), nextProfileLayers = layerPlan.Encode(2);
    if (!nextRouteLayers.AsSpan().SequenceEqual(before.RouteLayers)) Bank(false);
    if (!nextProfileLayers.AsSpan().SequenceEqual(before.SessionLayers)) Bank(true);
    var track = _trackBanks20.LayerReferences();
    var transferredTrackLayers = track.ToDictionary(row => row.Id, row => checked((byte)layerPlan.Transfer[row.Layer]));
    foreach (var bank in new[] { (File: "route/mapfile.obs", Owner: _route), (File: "session/profile.obs", Owner: _session) })
        foreach (var actor in NativeObsPopulation93.ReadBank93(bank.File, bank.Owner.Snapshot().Encode()))
        {
            if (actor.Layer != source || !NativeObsPopulation93.OwnsCompositeTracks98(actor.Tag)) continue;
            foreach (uint handle in NativeObsPopulation93.CompositeMergeTrackIds98(actor))
            {
                if (!transferredTrackLayers.ContainsKey(handle))
                    throw new InvalidDataException("A composite layer change has an unresolved internal track owner.");
                transferredTrackLayers[handle] = target;
            }
        }
    var transferredSpans = track.Where(row => transferredTrackLayers[row.Id] != row.Layer)
        .Select(row => row.Id).ToHashSet();
    var nextTrackLayers = transferredTrackLayers.ToDictionary(row => row.Key,
        row => checked((byte)layerPlan.Compaction[row.Value]));
    bool trackChanged = track.Any(row => nextTrackLayers[row.Id] != row.Layer);
    var obs = SurveyorS1Source.PlanLayerMergeObs98(_route, _session, layerPlan.Transfer, layerPlan.Compaction,
        (actor, layer) => layer < target && actor.Coordinate is { Edge: >= 0 } position &&
            transferredSpans.Contains((uint)position.Edge) ? target : layer,
        (actor, layer) => NativeObsPopulation93.CompositeMergeTrackIds98(actor)
            .All(handle => nextTrackLayers.TryGetValue(handle, out byte trackLayer) && trackLayer == layer));
    if (obs.RouteChanged) Bank(false);
    if (obs.ProfileChanged) Bank(true);
    if (_nativeTrains93 is null)
        throw new InvalidOperationException("The native train owner must load before merging layers.");

    var oldLayerIds = _layers.Rows(1).Concat(_layers.Rows(2)).Select(row => row.Slot).ToHashSet();
    var next = new SurveyorLayerMembership18(nextRouteLayers, nextProfileLayers);
    var nextLayerIds = next.Rows(1).Concat(next.Rows(2)).Select(row => row.Slot).ToHashSet();
    byte[] routeTrains = _trainLayers19.Encode(), profileTrains = _profileTrains20.Encode();
    var trainsBefore = BeginNativeTrainLayerMerge93();
    byte[] createdBefore = _createdLayers18.ToArray(), retiredBefore = _retiredLayers18.ToArray();
    bool hadMerge = _hasLayerTableMerge98;
    int begun = 0, committed = 0;
    uint mask = (obs.RouteChanged ? 1u : 0u) | (obs.ProfileChanged ? 2u : 0u) | (trackChanged ? 4u : 0u);
    try
    {
        if (obs.RouteChanged) { _route.BeginStroke(); begun |= 1; }
        if (obs.ProfileChanged) { _session.BeginStroke(); begun |= 2; }
        if (trackChanged) { _routeTrack18.BeginStroke(); begun |= 4; }
        obs.ApplyRoute();
        obs.ApplyProfile();
        if (trackChanged) _routeTrack18.RemapLayers98(nextTrackLayers);
        if (_nativeTrains93.RemapLayers98(layerPlan.Transfer, layerPlan.Compaction, transferredSpans, target))
        {
            _trainLayers19 = new(_nativeTrains93.RouteBytes());
            _profileTrains20 = OpenProfileTrainLayers98(_nativeTrains93.ProfileBytes());
            Authoring93.AssignNativeTrainAuthority93(_nativeTrains93.CaptureAuthority());
        }
        foreach (var reference in ActualLayerReferences18()) _ = next.Row(reference.Layer);
        if ((begun & 1) != 0) { _route.EndStroke(); begun &= ~1; committed |= 1; }
        if ((begun & 2) != 0) { _session.EndStroke(); begun &= ~2; committed |= 2; }
        if ((begun & 4) != 0) { _routeTrack18.EndStroke(); begun &= ~4; committed |= 4; }
        _layers = next;
        _layerRevision++;
        _createdLayers18.UnionWith(nextLayerIds.Except(oldLayerIds));
        _retiredLayers18.UnionWith(oldLayerIds.Except(nextLayerIds));
        _hasLayerTableMerge98 = true;
        if (Selection is { } picked && obs.RelocatedActors.TryGetValue(
            new(picked.Session ? "session/profile.obs" : "route/mapfile.obs", picked.Id), out var moved))
            Selection = new(moved.Member == "session/profile.obs", moved.Id);
        var after = Capture();
        if (_cursor < _history.Count)
        {
            _history.RemoveRange(_cursor, _history.Count - _cursor);
            _routeTrack18.DiscardRedo20();
        }
        var frame = new Frame(Domain.LayerWorld18, new(before.RouteLayers, before.SessionLayers, before.Fingerprint),
            new(after.RouteLayers, after.SessionLayers, after.Fingerprint), selection, Selection,
            "Merge original populated layers", mask, routeTrains, _trainLayers19.Encode(), profileTrains, _profileTrains20.Encode());
        EndNativeTrainLayerMerge93(frame, trainsBefore);
        _history.Add(frame);
        _cursor++;
        if (_history.Count > 64) { _history.RemoveAt(0); _cursor--; }
        foreach (var key in _nativeTrainFrames93.Keys.Where(frame => !_history.Contains(frame)).ToArray())
            _nativeTrainFrames93.Remove(key);
        Observe(after);
    }
    catch (Exception error)
    {
        var failures = new List<Exception> { error };
        void Repair(Action action)
        {
            try { action(); }
            catch (Exception failure) { failures.Add(failure); }
        }
        if ((begun & 4) != 0) Repair(_routeTrack18.CancelStroke);
        if ((begun & 2) != 0) Repair(_session.CancelStroke);
        if ((begun & 1) != 0) Repair(_route.CancelStroke);
        if ((committed & 4) != 0) Repair(_routeTrack18.Undo);
        if ((committed & 2) != 0) Repair(_session.Undo);
        if ((committed & 1) != 0) Repair(_route.Undo);
        Repair(() =>
        {
            _layers = new(before.RouteLayers, before.SessionLayers);
            _layerRevision++;
            Selection = selection;
            _createdLayers18.Clear(); _createdLayers18.UnionWith(createdBefore);
            _retiredLayers18.Clear(); _retiredLayers18.UnionWith(retiredBefore);
            _hasLayerTableMerge98 = hadMerge;
            _trainLayers19 = new(routeTrains);
            _profileTrains20 = OpenProfileTrainLayers98(profileTrains);
            CancelNativeTrainLayerMerge93(trainsBefore);
            var restored = Capture();
            if (restored.Fingerprint != before.Fingerprint)
                throw new InvalidDataException("Layer Merge rollback did not restore the previous native bundle.");
            Observe(restored);
        });
        if (failures.Count == 1)
        {
            Publish();
            throw;
        }
        _fault = new AggregateException("Layer Merge rollback failed.", failures);
        _retryPublication = false;
        throw _fault;
    }
    Publish();
    return layerPlan.FinalDestination;
}
private void ReplayLayerWorld18(uint mask,bool redo)
{
    // Replay exactly the modules that actually committed bytes. A no-op module
    // must not consume an unrelated previous local history item.
    if((mask&1)!=0){if(redo)_route.Redo();else _route.Undo();}
    if((mask&2)!=0){if(redo)_session.Redo();else _session.Undo();}
    if((mask&4)!=0){if(redo)_routeTrack18.Redo();else _routeTrack18.Undo();}

}
public SurveyorLocalContent18.Registration SaveAs18(SurveyorLocalContent18 actualUserRegistry,SurveyorNativeKuid allocatedMap,
    SurveyorNativeKuid allocatedProfile,string mapName,string profileName)
{
    Ready();RequireNoAuthoringLoss93();_=PrepareSave();var source=CurrentBundle();var result=actualUserRegistry.SaveAs23(source,allocatedMap,allocatedProfile,mapName,profileName,_nativeCatalog,_boards20.CaptureSave22(CurrentFiles()));
    Ready();return result; // new identities require an actual fresh editor rebind
}


    private enum Domain {Route,Session,Layers,Terrain,Track18,TrackFactory27,LayerWorld18,Authoring93,TrainAuthoring93,Bookmarks98,ObsPair98,HighlandEndpoint98}
    private sealed record State(byte[] Route,byte[] Session,byte[] RouteLayers,byte[] SessionLayers,byte[] RouteTrack,byte[] SessionTrack,string Fingerprint,string TerrainStrokeAuthority);
    private sealed record HistoryState(byte[] RouteLayers,byte[] SessionLayers,string Fingerprint);
    private sealed record Frame(Domain Domain,HistoryState Before,HistoryState After,SurveyorEditorActor? BeforeSelection,SurveyorEditorActor? AfterSelection,string Label,uint ReplayMask18=0,byte[]? BeforeTrains19=null,byte[]? AfterTrains19=null,byte[]? BeforeProfileTrains20=null,byte[]? AfterProfileTrains20=null,byte[]? BeforeAuthoring93=null,byte[]? AfterAuthoring93=null,byte[]? BeforeBookmarks98=null,byte[]? AfterBookmarks98=null);
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly SurveyorNativeRoute _baseline;
    private readonly SurveyorNativeCatalog _nativeCatalog;
    private readonly SurveyorS1Catalog _resources;
    private readonly SurveyorS1Source _route,_session;
    private readonly SurveyorEditorScene _scene;
    private readonly SurveyorTerrainScene _terrainScene;
    private readonly SurveyorTerrainController _terrain;
    private byte? _terrainLayer;
    internal SurveyorTerrainScene TerrainForDesktop=>_terrainScene;
    private readonly SurveyorSaveSession _save;
    private SurveyorLayerMembership18 _layers;
    private readonly List<Frame> _history=new();private int _cursor;
    private State _expected;
    private string _savedStateFingerprint="";
    private State? _strokeBefore;private Domain? _strokeDomain;private SurveyorEditorActor? _strokeSelection;
    private Exception? _fault;private bool _retryPublication,_disposed;
    private long _layerRevision;
    private readonly bool _allowRoute,_allowSession;
    public long Revision {get;private set;}
    public SurveyorEditorActor? Selection {get;private set;}
    public bool InStroke=>_strokeDomain.HasValue;
    public bool HasFault=>_fault is not null;
    public bool CanRetryPublication=>_fault is not null&&_retryPublication;
    public Exception? PublicationOrSourceFailure=>_fault;
    public bool CanUndo=>!_disposed&&!InStroke&&!HasFault&&Authoring93?.PreviewActive!=true&&Preferences93?.Values.DisableUndo!=true&&_cursor>0;
    public bool CanRedo=>!_disposed&&!InStroke&&!HasFault&&Authoring93?.PreviewActive!=true&&Preferences93?.Values.DisableUndo!=true&&_cursor<_history.Count;
    public bool AllowsTerrainEditing=>_allowRoute;
    public bool AllowsRouteEditing=>_allowRoute;
    public bool AllowsSessionEditing=>_allowSession;
    internal RosworthEditorGeometry97f11? CaptureDriverGeometry97f11()
    {
        Ready();
        var scene = _actualScene18;
        if (scene is null || scene.Assets.MapId != NativeRouteContent111.Rosworth) return null;

        RosworthEditorGeometry97f11? Refuse(string reason)
        {
            Console.WriteLine($"loading: Rosworth editor spline capture skipped ({reason})");
            return null;
        }

        if (_preferredTracks18.Count != 0) return Refuse("preferred spline owners");
        if (_routeTrack18.CurrentSource20 is not { } packet) return Refuse("current source packet unavailable");
        if (packet.TrkSha256 != _routeTrack18.Sha256) return Refuse("editor track digest");
        if (packet.GndSha256 != _terrainScene.Current.CurrentGndSha256) return Refuse("editor ground digest");
        byte[]? sourceIdentity = PreparedGeometry97f11.ReadSourcePinEarly(scene.Assets.AssetsDir, scene.Assets.MapId);
        if (sourceIdentity is null) return Refuse("prepared spline source pin unavailable");
        return new(sourceIdentity,packet,_trackBanks20.SnapshotCombined(),
            RosworthEditorGeometry97f11.CaptureSplineInputs98(scene.Assets),_terrainGpu21?.CaptureDriver97f11());
    }

    internal void CaptureReopenGeometry97f11(Scene scene)
    {
        Ready();
        if (!ReferenceEquals(_actualScene18, scene)) throw new InvalidOperationException("Foreign editor reopen scene.");
        scene.ReopenTrack97f11 = _preferredTracks18.Count == 0 ? _routeTrack18.CurrentSource20 : null;
        scene.ReopenTerrain97f11 = _terrainGpu21?.CaptureReopen97f11();
    }

    public object HistoryIdentity {get;}=new object();
    public bool HasUnsavedChanges {get{Thread();return RecoveryNeedsManualSave93||_checkpointPublicationPending98||Capture().Fingerprint!=_savedStateFingerprint;}}

    private readonly string? _routeOnlySourceSha98;

    public SurveyorEditorSession(Scene actualScene,SurveyorNativeRoute actualLoadedBundle,
        SurveyorNativeCatalog actualOriginalCatalog,SurveyorS1Catalog actualResources,
        SurveyorSceneBindings originalSceneRouteBindings,byte[] sceneOriginalRouteObs,byte[] sceneOriginalGround,byte[] sceneOriginalTrack,
        bool allowRouteEditing,bool allowSessionEditing,string? verifiedPackagedOriginalNativeFingerprint22=null,SurveyorAuthoringDocument93? authoring93=null,SurveyorJunctionResource27? junction27=null,byte[]? originalSessionObs28=null,byte[]? originalRouteTrains93=null,byte[]? originalProfileTrains93=null,string? originalProfileObsDirectory98=null,string? routeOnlySourceSha98=null,string? classicLocalSessionId98=null)
    {
        _nativeCatalog=actualOriginalCatalog;_resources=actualResources;
        var incoming22=actualLoadedBundle.EncodeFiles();incoming22.TryGetValue(SurveyorBoardConstruction22.RelativeFile,out var construction22);
        _baseline=new(SurveyorBoardConstruction22.NativeFiles(incoming22),actualOriginalCatalog,actualLoadedBundle.RouteOnly98);
        _allowRoute=allowRouteEditing;_allowSession=allowSessionEditing;
        _routeOnlySourceSha98=routeOnlySourceSha98;
        _classicLocalSessionId98 = classicLocalSessionId98;
        if (_classicLocalSessionId98 is not null) ClassicLocalSession98.RequireId(_classicLocalSessionId98);
        bool localSession = _classicLocalSessionId98 is not null;
        if ((_baseline.RouteOnly98 && (_allowRoute == localSession || _allowSession != localSession ||
                _routeOnlySourceSha98 is null || actualScene.Assets.AuthoredSession is not null)) ||
            (localSession && !_baseline.RouteOnly98))
            throw new InvalidDataException("Classic editing requires the verified map and matching editing scope.");
        if(incoming22.TryGetValue(SurveyorNativeBookmarks98.File,out var bookmarkBytes))
            _bookmarks98=SurveyorNativeBookmarks98.Open(bookmarkBytes);
        else _canCreateBookmarkBank98=actualScene.Assets.MapId==NativeRouteContent111.NewRoute97f1;
        _originalTrainRoute93=(byte[])(originalRouteTrains93??_baseline.OriginalFile("route/mapfile.trc")).Clone();
        _originalTrainProfile93=_baseline.RouteOnly98 ? Array.Empty<byte>() :
            (byte[])(originalProfileTrains93??_baseline.OriginalFile("session/profile.dat")).Clone();
        _savedTrainAuthority93=authoring93?.TrainAuthoring93;
        _openedProfileJunctions98=authoring93?.ProfileJunctions98;
        NativeProfileJunctions98.RequireStockOwners(sceneOriginalRouteObs,_baseline.OriginalFile("route/mapfile.obs"),_openedProfileJunctions98);
        if(_savedTrainAuthority93 is not null)_installedTrainStockUi93=TrainAuthoring.LocalClass47Stock98.Installed(actualScene.Assets);
        _layers=new(_baseline.OriginalFile("route/mapfile.lyr"),_baseline.OriginalFile("session/profile.lyr"));
        try
        {
            _route=_owners21.Own(new SurveyorS1Source(_baseline.OriginalFile("route/mapfile.obs"),actualResources));
            _session=_owners21.Own(new SurveyorS1Source(_baseline.OriginalFile("session/profile.obs"),actualResources));
            _route.BindDirectStockJunctionBaseline98(false,sceneOriginalRouteObs);
            if (originalSessionObs28 is not null)
                _session.BindDirectStockJunctionBaseline98(true,originalSessionObs28);
            SurveyorS1Source.BindLayerMergeObsPeers98(_route, _session);
            BindHighlandObs98(actualScene.Assets, incoming22, sceneOriginalRouteObs, originalProfileObsDirectory98);
            if(junction27 is not null)_junctionRecovery28=new SurveyorJunctionRecovery28(actualScene.Assets,junction27,_route,_session);
            byte[] currentRouteTrack = _baseline.OriginalFile("route/mapfile.trk");
            var bridgeSplitProof = SurveyorTrackGraph20.BridgeJunctionSplitDirectionProof98(sceneOriginalTrack, currentRouteTrack);
            var retiredPlainSpan = SurveyorTrackGraph20.PlainSpliceRetirementProof98(sceneOriginalTrack, currentRouteTrack);
            _route.AdmitReopenedSpliceJunctions98(sceneOriginalRouteObs, retiredPlainSpan);
            if (originalSessionObs28 is not null)
                _session.AdmitReopenedSpliceJunctions98(originalSessionObs28, retiredPlainSpan);
            if (authoring93?.StockJunctionRetirements98 is { Length:>0 } retirements)
                SurveyorJunctionColdValidation28.AdmitDirectStockRetirements98(_route,_session,
                    sceneOriginalRouteObs,originalSessionObs28??_baseline.OriginalFile("session/profile.obs"),retirements);

            SurveyorJunctionColdValidation28.AdmitDirectStockMoves98(_route,_session,sceneOriginalRouteObs,
                originalSessionObs28??_baseline.OriginalFile("session/profile.obs"),authoring93?.StockJunctionMoves98);

            Console.WriteLine("surveyor: native object stores ready");
            var originalGround=new SurveyorNativeGround(sceneOriginalGround);
            using (new LoadTiming("Surveyor initial terrain snapshot"))
            {
                string context;
                if (_baseline.RouteOnly98)
                    context = actualScene.Assets.MapId + "@" + ClassicRouteEditorSource98.Context + "@" + _routeOnlySourceSha98;
                else
                {
                    var authored = actualScene.Assets.AuthoredSession ??
                        throw new InvalidDataException("Exact original profile source identity is required.");
                    context = actualScene.Assets.MapId+"@"+authored.Kuid+"@"+authored.SourceSha256;
                }
                _boards20 = new(context,
                    sceneOriginalTrack,originalGround,actualScene.Assets.Terrain,_baseline.EncodeFiles(),construction22,
                    verifiedPackagedOriginalNativeFingerprint22,out var initial,out var surface);
                // The constructor has verified provenance and built these arrays
                // from the same imported GND and construction checkpoint.
                _terrainScene = new(surface,initial,SurveyorBoardConstruction22.Hash(_baseline.Ground.Encode()));
            }
            _terrain=new(_baseline.Ground,_terrainScene,()=>_allowRoute&&_terrainLayer is {} slot&&(_layers.EffectiveFlags(slot)&6)==0);
            _terrainGpu21=_owners21.Own(new SurveyorEditorTerrain(actualScene,_terrainScene));
            _scene=_owners21.Own(new SurveyorEditorScene(actualScene,_route,_session,originalSceneRouteBindings,sceneOriginalRouteObs,_layers.ExistingDocument(),_terrainGpu21,_junctionRecovery28,bridgeSplitProof,originalSessionObs28,_highlandObs98?.RetainedLayers98));
            Console.WriteLine("surveyor: native terrain and scenery ready");
            InitializeCore18(actualScene,sceneOriginalTrack,sceneOriginalGround);
            Console.WriteLine("surveyor: native track ready");
            InitializeAuthoring93(actualScene,authoring93);
            if (actualScene.Assets.NorthbayFirstSave98 is { } firstSave)
            {
                firstSave.Vertices.RequireReadback(incoming22, _openedProfileJunctions98);
                var originalObs = _baseline.OriginalFile("route/mapfile.obs");
                var junctions = new NativeJunctionBank93(originalObs, originalObs, false);
                _ = NativeProfileJunctions98.Bind(firstSave.Points.Values.Select(point =>
                    new SurveyorProfileJunctionEdit98(point.ActorId, point.LegacyKnotId, point.Branch)).ToArray(),
                    junctions, CurrentSource20);
            }
            if (_baseline.Track.IsPartitioned)
                BindHighlandJunctionEditor98(sceneOriginalTrack);
            _expected=Capture();_savedStateFingerprint=_expected.Fingerprint;_save=new(_baseline,actualOriginalCatalog,CurrentBundle);
            // Existing R6 capture/current-generation/flush/readback guards are
            // retained. PrepareSave below supplies narrow typed S1 admission;
            // it never changes the default R6 membership rejection.
            _save.Register("route/mapfile.obs","editor-route-s1",_expected.Route,()=>_route.Generation,_route.Encode);
            _save.Register("session/profile.obs","editor-session-s1",_expected.Session,()=>_session.Generation,_session.Encode);
            _save.Register("route/mapfile.lyr","editor-route-layers",_expected.RouteLayers,()=>_layerRevision,()=>_layers.Encode(1));
            _save.Register("session/profile.lyr","editor-session-layers",_expected.SessionLayers,()=>_layerRevision,()=>_layers.Encode(2));
            _save.Register("route/mapfile.gnd","editor-terrain-water",_terrain.EncodeOriginalGround(),()=>_terrainScene.Revision,_terrain.EncodeOriginalGround);
            _save.Register("route/mapfile.trk","editor-route-track",_expected.RouteTrack,()=>_routeTrack18.Revision,()=>_trackBanks20.Encode().Route);
            _save.Register("session/profile.trk","editor-session-track",_expected.SessionTrack,()=>_routeTrack18.Revision,()=>_trackBanks20.Encode().Session);
            _save.Register(WorldOriginConfigFile98, WorldOriginConfigOwner98, _baseline.OriginalFile(WorldOriginConfigFile98),
                () => Authoring93.Revision, RouteConfigBytes98);
            if(_bookmarks98 is { } bookmarks)
                _save.Register(SurveyorNativeBookmarks98.File,SurveyorNativeBookmarks98.Owner,bookmarks.Encode(),
                    ()=>_bookmarkRevision98,BookmarkFileBytes98);
            else if(_canCreateBookmarkBank98)
                _save.RegisterNewBookmark98(()=>_bookmarkRevision98,BookmarkFileBytes98);
            if (actualScene.Assets.NorthbayFirstSave98 is { } vertexSource)
                foreach (string file in vertexSource.Vertices.Files)
                {
                    incoming22.TryGetValue(file, out var original);
                    _save.RegisterNorthbayVertex98(file, original, () => Authoring93.Revision,
                        () => vertexSource.Vertices.Encode(file, Authoring93.ProfileJunctions98, original is not null));
                }
            _save.RegisterCurrentNativeTrainOwners93("editor-train-layers","editor-profile-train-layers",()=>_trainLayers19,()=>_profileTrains20,
                CaptureNativeTrainSaveProofUi93,WriteProfileJunctions98,ProfileNativeRevision98);
            if(junction27 is not null)BindJunctionFactory27(junction27);
            if (Authoring93.HighlandEndpoints98 is not null) Publish();
            using (new LoadTiming("Surveyor initial save validation"))
                _=PrepareSave(); // any late admission failure retires every actual constructed owner once
        }
        catch(Exception error){_owners21.Abort(error);throw;}
    }
    private void Thread()
    {if(_disposed)throw new ObjectDisposedException(nameof(SurveyorEditorSession));if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Editor session requires its owning Scene thread.");}
    private void Ready(bool idle=true)
    {
        RequireReadyOwner98(idle);
        if (!idle && _strokeDomain == Domain.Terrain && _terrain.InStroke) return;
        RequireActualEditorGeneration98();
    }

    private void RequireReadyOwner98(bool idle)
    {
        Thread();if(_fault is not null)throw new InvalidOperationException("Editor source/publication fault must be repaired or reopened; save is blocked.",_fault);
        if(idle&&InStroke)throw new InvalidOperationException("Finish/cancel the current editor stroke.");
        if(idle&&Authoring93 is{PreviewActive:true})throw new InvalidOperationException("Apply or cancel the environment preview first.");
    }
    private void RequirePointerRead98(bool idle, bool track = false)
    {
        RequireReadyOwner98(idle);
        if (!idle && _strokeDomain == Domain.Terrain && _terrain.InStroke) return;
        // These queries consume published geometry only. Its owners already
        // enforce the relevant generation, with exact byte gates on edits/save.
        if (!_scene.IsCurrent || track && !ReferenceEquals(_currentTrack18, _routeTrack18.CurrentSource20))
            throw new InvalidOperationException("Current source geometry has not been published.");
    }

    private void RequireActualEditorGeneration98()
    {
        if(Capture().Fingerprint!=_expected.Fingerprint)throw new InvalidOperationException("An external owner changed canonical editor bytes/history.");
        _scene.RequireCurrent();
        if(_trackPublication18.TrkSha256!=_routeTrack18.Sha256||_trackPublication18.GndSha256!=_terrainScene.Current.CurrentGndSha256)throw new InvalidOperationException("Current source track/GND generation is not actually published.");
    }
    private SurveyorS1Source Source(bool session)=>session?_session:_route;
    private SurveyorS1Source Source(Domain domain)=>domain switch{Domain.Route=>_route,Domain.Session=>_session,_=>throw new InvalidOperationException("Layer frame has no OBS source.")};
    private void Bank(bool session)
    {if(session?!_allowSession:!_allowRoute)throw new InvalidOperationException("The current editor mode does not own that original bank.");}
    private void Editable(SurveyorEditorActor actor)
    {Bank(actor.Session);byte layer=Source(actor.Session).Actor(actor.Id).Layer;if((_layers.EffectiveFlags(layer)&6)!=0)throw new InvalidOperationException("Original actor layer is hidden or locked.");}
    private void Destination(bool session,byte layer)
    {
        Bank(session);if(session?layer<128||layer>=192:layer>=64)throw new ArgumentException("Destination layer belongs to another original bank.");
        if((_layers.EffectiveFlags(layer)&6)!=0)throw new InvalidOperationException("Destination original layer is hidden or locked.");
    }
    private void LoadedPosition(SurveyorNativeCoordinate position)
    {
        uint sector=(ushort)position.SectorX|((uint)(ushort)position.SectorY<<16);
        if(!_terrainScene.Current.NativeBoards.ContainsKey(sector))throw new InvalidOperationException("The destination original terrain board is not loaded/admitted.");
    }
    private sealed record ObsCheckpoint98(long Generation, byte[] Bytes, string Sha256);
    private ObsCheckpoint98? _routeObsCheckpoint98, _sessionObsCheckpoint98;
    private sealed record TrackCheckpoint98(long Revision, byte[] Route, byte[] Session, string Hashes);
    private TrackCheckpoint98? _trackCheckpoint98;

    private TrackCheckpoint98 CaptureTrack98()
    {
        long revision = _routeTrack18.Revision;
        if (_trackCheckpoint98 is { } checkpoint && checkpoint.Revision == revision) return checkpoint;
        var (route, session) = _trackBanks20.Snapshot();
        return _trackCheckpoint98 = new(revision, route, session, NativeBytes.Hash(route) + ":" + NativeBytes.Hash(session));
    }

    private static ObsCheckpoint98 CaptureObs98(SurveyorS1Source source, ref ObsCheckpoint98? cache)
    {
        long generation = source.Generation;
        if (cache is not null && cache.Generation == generation) return cache;
        byte[] bytes = source.CaptureBytes98();
        cache = new(generation, bytes, NativeBytes.Hash(bytes));
        return cache;
    }

    private State Capture()
    {
        var route = CaptureObs98(_route, ref _routeObsCheckpoint98);
        var session = CaptureObs98(_session, ref _sessionObsCheckpoint98);
        byte[] a=_layers.Encode(1),b=_layers.Encode(2);
        var track = CaptureTrack98();
        string prefix=route.Sha256+":"+session.Sha256+":"+NativeBytes.Hash(a)+":"+NativeBytes.Hash(b)+":"+track.Hashes+":"+NativeBytes.Hash(_trainLayers19.Encode())+":"+NativeBytes.Hash(_profileTrains20.Encode());
        if(_bookmarks98 is { } bookmarks)prefix+=":"+bookmarks.Hash;
        string authoring=Authoring93 is null ? "" : ":"+Authoring93.Fingerprint97f11();
        string hash=prefix+":"+_terrainScene.Current.CurrentGndSha256+":"+_boards20.StateKey22+authoring;
        return new(route.Bytes,session.Bytes,a,b,track.Route,track.Session,hash,prefix+authoring);
    }
    private void Observe(State state){_expected=state;Revision++;}
    private void Remember(Domain domain,State before,State after,SurveyorEditorActor? beforeSelection,string label,uint replayMask=0)
    {
        if(before.Fingerprint==after.Fingerprint)return;
        if(_cursor<_history.Count){_history.RemoveRange(_cursor,_history.Count-_cursor);_routeTrack18.DiscardRedo20();}
        // Module controllers already own exact OBS/GND history buffers. Keep
        // global ordering/guards and layer bytes here, not another full terrain
        // copy for every scenery pointer gesture.
        _history.Add(new(domain,new(before.RouteLayers,before.SessionLayers,before.Fingerprint),new(after.RouteLayers,after.SessionLayers,after.Fingerprint),beforeSelection,Selection,label,replayMask));_cursor++;
        // Match the existing terrain controller's bounded 64-entry history so
        // a global head can never refer to a module entry already evicted there.
        if(_history.Count>64){_history.RemoveAt(0);_cursor--;}
        if(!_history.Any(f=>f.Domain==Domain.Track18||(f.Domain==Domain.LayerWorld18&&(f.ReplayMask18&4)!=0))&&!_routeTrack18.InStroke)_routeTrack18.ClearHistory20();
        if(!_history.Any(f=>f.Domain==Domain.Route||((f.Domain is Domain.LayerWorld18 or Domain.ObsPair98)&&(f.ReplayMask18&1)!=0))&&!_route.StrokeOpen)_route.ClearHistory();
        if(!_history.Any(f=>f.Domain==Domain.Session||((f.Domain is Domain.LayerWorld18 or Domain.ObsPair98)&&(f.ReplayMask18&2)!=0))&&!_session.StrokeOpen)_session.ClearHistory();
    }
    private bool _heldEnvironmentPublication98, _heldPlainEnvironmentPublication98, _releaseSplineEnvironment98;

    private void Publish(bool splineDragPreview = false, bool plainPosePreview98 = false)
    {
        var previous=_fault;
        try
        {
            bool brush = _strokeDomain == Domain.Terrain &&
                Environment.GetEnvironmentVariable("TRAINZLAB_TRACE_SURVEYOR_BRUSH98") == "1";
            string? trace = brush ? "Surveyor brush" : !TraceSplineDrag98 ? null :
                splineDragPreview ? "Surveyor spline" : _splineTerrainPreviewPending98 ? "Surveyor spline release" : null;
            SurveyorSourcePacket20 source21;
            using (trace is not null ? new LoadTiming(trace + " source curves") : null)
                source21=PrepareSource20(_terrainScene.Current.Terrain);
            var terrain = _terrainGpu21 ?? throw new InvalidOperationException("Terrain owner is not constructed.");
            if (splineDragPreview)
            {
                if (_strokeDomain is not (Domain.TrackFactory27 or Domain.Track18) || !terrain.IsCurrent)
                    throw new InvalidOperationException("Spline preview requires a current committed terrain surface.");
            }
            else
            {
                using (trace is not null ? new LoadTiming(trace + " fit inputs") : null)
                    terrain.BindSource21(source21, ReadRotaryTerrainCuts98());
            }
            using (trace is not null ? new LoadTiming(trace + " terrain and scene") : null)
                _scene.Publish(_layers.ExistingDocument(), source21, keepCommittedTerrain: splineDragPreview);
            if (splineDragPreview)
                using (TraceSplineDrag98 ? new LoadTiming("Surveyor spline local terrain fit") : null)
                    terrain.PreviewRailFit98(source21);
            using (trace is not null ? new LoadTiming(trace + " materials and track") : null)
                PublishTrack18(splineDragPreview);
            using (trace is not null ? new LoadTiming(trace + " junctions") : null)
                PublishJunctions27();
            // Real subscriber (vehicle visibility) reads Ready during its update.
            // Clear only after all actual GPU owners are current, then restore a
            // retryable fault if that real subscriber/publication throws.
            _releaseSplineEnvironment98 = previous is null && !splineDragPreview && _splineTerrainPreviewPending98 &&
                _strokeDomain is (Domain.TrackFactory27 or Domain.Track18);
            _splineTerrainPreviewPending98 = splineDragPreview;
            _fault = null;
            _retryPublication = false;
            _heldEnvironmentPublication98 = previous is null && splineDragPreview &&
                source21.SameLinkRowsBeforeMove98 is not null;
            _heldPlainEnvironmentPublication98 = previous is null && plainPosePreview98;
            try
            {
                using var timing = trace is not null ? new LoadTiming(trace + " publication subscribers") : null;
                PublicationCompleted90?.Invoke();
            }
            finally { _heldEnvironmentPublication98 = _heldPlainEnvironmentPublication98 = _releaseSplineEnvironment98 = false; }
        }
        catch(Exception error)
        {
            _fault=previous is null||ReferenceEquals(previous,error)?error:new AggregateException("Publication retry failed; preserve previous and current failures.",previous,error);
            _retryPublication=true;throw _fault;
        }
    }
    private void Change(Domain domain,string label,Action mutate,uint replayMask=0)
    {
        Ready();var before=_expected;var selection=Selection;long routeGeneration=_route.Generation,sessionGeneration=_session.Generation,terrainRevision=_terrainScene.Revision;
        try{mutate();var after=Capture();Remember(domain,before,after,selection,label,replayMask);Observe(after);}
        catch(Exception error)
        {
            if(IsInputRejection(error)&&_route.Generation==routeGeneration&&_session.Generation==sessionGeneration&&_terrainScene.Revision==terrainRevision&&Capture().Fingerprint==before.Fingerprint){Selection=selection;throw;}
            _fault=error;_retryPublication=false;throw;
        }
        Publish();
    }
    private static bool IsInputRejection(Exception error)=>error is ArgumentException or NotSupportedException or KeyNotFoundException or InvalidOperationException;
    /// <summary>Retry only a completed CPU edit whose REAL GPU publication failed.
    /// It cannot clear a source/history fault or acknowledge a callback as repair.</summary>
    public void RetryPublication()
    {
        Thread();if(!_retryPublication||_fault is null)throw new InvalidOperationException("No retryable completed source publication.");
        if(Capture().Fingerprint!=_expected.Fingerprint)throw new InvalidOperationException("Source changed after the failed publication.");
        Publish();
    }
    public IReadOnlyList<SurveyorS1Resource> Palette {get{ReadyRead97f10();return _resources.Palette;}} // build97-fix10: no per-frame bundle re-hash
    public IReadOnlyList<SurveyorLayerRow> Layers(int bank){Ready(false);return _layers.Rows(bank);}
    public byte EffectiveLayerFlags(byte slot){Ready(false);return _layers.EffectiveFlags(slot);}
    public SurveyorNativeActor ReadActor(SurveyorEditorActor actor){Ready(false);return Source(actor.Session).Actor(actor.Id);}
    public SurveyorEditorHit? Select(SurveyorWorldRay actualRay) => SelectObjectAtView98(actualRay,0,default);
    internal SurveyorEditorHit? SelectObjectAtView98(SurveyorWorldRay ray,float toleranceSlope,Vector3 viewForward,
        float nearDepth = 0)
    {
        RequirePointerRead98(idle: true);
        var hit=_scene.PickAtView98(ray,false,toleranceSlope,viewForward,_terrainScene,nearDepth);
        Selection=hit?.Actor;
        return hit;
    }
    public void Select(SurveyorEditorActor actor){Ready();_=Source(actor.Session).Actor(actor.Id);Selection=actor;}
    private IEnumerable<(SurveyorEditorActor Actor,SurveyorNativeCoordinate? Position)> WorldOriginActors98()
    {
        foreach (var row in _route.WorldOriginMarkers98()) yield return (new(false,row.Id),row.Position);
        foreach (var row in _session.WorldOriginMarkers98()) yield return (new(true,row.Id),row.Position);
    }

    private void RequireSingleWorldOrigin98(SurveyorNativeKuid asset)
    {
        if (asset == SurveyorS1Source.WorldOriginResource98 && WorldOriginActors98().Any())
            throw new InvalidOperationException("A World Origin marker already exists. Use Add/Move World Origin to move it.");
    }

    public SurveyorEditorActor Create(bool session,SurveyorNativeKuid resource,SurveyorNativeCoordinate actualPosition,uint requestedYaw,byte layer)
    {
        Ready();
        RequireSingleWorldOrigin98(resource);
        Destination(session, layer);
        LoadedPosition(actualPosition);
        var original = _resources.Resolve(resource);
        if (CompoundShape98(resource) is { } shape)
            return CreateCompound98(session, resource, original, shape, actualPosition, requestedYaw, layer);
        actualPosition = SnapImportedScenery98(resource, actualPosition);
        SurveyorEditorActor created=default;
        Change(session?Domain.Session:Domain.Route,"Create scenery",()=>{created=new(session,Source(session).Create(resource,actualPosition,requestedYaw,layer));Selection=created;});return created;
    }
    public SurveyorEditorActor Duplicate(SurveyorEditorActor actor,SurveyorNativeCoordinate actualPosition,byte layer)
    {
        Ready();
        Editable(actor);
        var current = Source(actor.Session).Actor(actor.Id);
        RequireSingleWorldOrigin98(current.Asset);
        if (SurveyorCompositeObs98.IsSupportedTag(current.Tag))
            return Create(actor.Session, current.Asset, actualPosition, current.YawBits, layer);
        Destination(actor.Session,layer);LoadedPosition(actualPosition);
        actualPosition = SnapImportedScenery98(current.Asset, actualPosition);
        SurveyorEditorActor created=default;
        Change(actor.Session?Domain.Session:Domain.Route,"Duplicate scenery",()=>{created=new(actor.Session,Source(actor.Session).Duplicate(actor.Id,actualPosition,layer));Selection=created;});return created;
    }
    public void Delete(SurveyorEditorActor actor)
    {
        Ready();
        Editable(actor);
        var current = Source(actor.Session).Actor(actor.Id);
        if (SurveyorCompositeObs98.IsSupportedTag(current.Tag)) DeleteCompound98(actor, current.Layer);
        else Change(actor.Session ? Domain.Session : Domain.Route, "Delete scenery", () =>
        {
            Source(actor.Session).Delete(actor.Id);
            if (Selection == actor) Selection = null;
        });
    }
    public void SetPose(SurveyorEditorActor actor,SurveyorNativeCoordinate position,uint? requestedYaw=null,byte? layer=null)
    {
        Ready();
        Editable(actor);
        LoadedPosition(position);
        if (layer is {} slot) Destination(actor.Session, slot);
        var current = Source(actor.Session).Actor(actor.Id);
        if (SurveyorCompositeObs98.IsSupportedTag(current.Tag))
        {
            if (layer is byte next && next != current.Layer)
                throw new NotSupportedException("Use the attached object's layer operation to move its tracks together.");
            MoveCompound98(actor, current, position, requestedYaw);
        }
        else
        {
            position = SnapImportedScenery98(current.Asset, position, current.Position);
            Change(actor.Session ? Domain.Session : Domain.Route, "Scenery pose/layer",
                () => Source(actor.Session).SetPose(actor.Id, position, requestedYaw, layer));
        }
    }
    public void BeginPoseStroke(SurveyorEditorActor actor)
    {
        Ready();
        Editable(actor);
        var current = Source(actor.Session).Actor(actor.Id);
        if (SurveyorCompositeObs98.IsSupportedTag(current.Tag))
        {
            BeginJunctionTrackStroke27();
            Selection = actor;
            return;
        }
        BeginSceneryStroke98(actor.Session);
        Selection = actor;
    }

    private void BeginSceneryStroke98(bool session)
    {
        var domain = session ? Domain.Session : Domain.Route;
        Source(domain).BeginStroke();
        _strokeBefore = _expected;
        _strokeSelection = Selection;
        _strokeDomain = domain;
    }

    internal void BeginWorldOriginStroke98(bool session,byte layer,SurveyorNativeCoordinate position)
    {
        Ready();
        Destination(session,layer);
        LoadedPosition(position);
        var markers = WorldOriginActors98().Take(2).ToArray();
        if (markers.Length > 1 || markers.Length == 1 && markers[0].Position is null)
            throw new NotSupportedException("The saved World Origin marker is ambiguous or unsupported.");
        _ = _resources.Resolve(SurveyorS1Source.WorldOriginResource98);
        if (markers.Length == 1)
        {
            BeginPoseStroke(markers[0].Actor);
            PreviewPose(position);
            return;
        }

        // Use the same native constructor and owner as normal scenery. Keep the
        // new marker and any held movement in a single undoable OBS stroke.
        BeginSceneryStroke98(session);
        var source = Source(session);
        Selection = new SurveyorEditorActor(session,source.Create(SurveyorS1Source.WorldOriginResource98,position,0,layer));
        Observe(Capture());
        Publish();
    }

    internal void PreviewObjectHeight98(SurveyorNativeActor start, float delta)
    {
        uint? savedOffset = null;
        if (_resources.TryResolve97(start.Asset, out var resource) &&
            resource.AllowsCrossingHeight98(start.Tag, start.Rotation2Bits) && resource.CrossingHeightLimits98 is { } limits)
        {
            float initialOffset = BitConverter.UInt32BitsToSingle(start.Rotation2Bits);
            float offset = limits.Adjust(initialOffset + delta);
            delta = offset - initialOffset;
            savedOffset = BitConverter.SingleToUInt32Bits(offset);
        }
        var position = start.Position with { ZBits = BitConverter.SingleToUInt32Bits(start.Position.Z + delta) };
        PreviewPose98(position, null, savedOffset);
    }

    public void PreviewPose(SurveyorNativeCoordinate position,uint? requestedYaw=null) => PreviewPose98(position, requestedYaw, null);

    private void PreviewPose98(SurveyorNativeCoordinate position, uint? requestedYaw, uint? heightOffset)
    {
        Ready(false);if(_strokeDomain is not {} domain||domain==Domain.Terrain||Selection is not {} actor)throw new InvalidOperationException("No selected scenery stroke.");Editable(actor);LoadedPosition(position);
        if (domain == Domain.TrackFactory27)
        {
            MoveCompound98(actor, Source(actor.Session).Actor(actor.Id), position, requestedYaw, heightOffset);
            return;
        }
        var source = Source(domain);
        var current = source.Actor(actor.Id);
        position = SnapImportedScenery98(current.Asset, position, current.Position);
        long generation=source.Generation;var before=_expected;
        try
        {
            source.SetPose(actor.Id,position,requestedYaw);
            if (Source(domain).Generation==generation) return;
            Observe(Capture());
        }
        catch(Exception error){if(IsInputRejection(error)&&Source(domain).Generation==generation&&Capture().Fingerprint==before.Fingerprint)throw;_fault=error;_retryPublication=false;throw;}
        Publish(plainPosePreview98:true);
    }
    public void EndStroke()
    {
        FlushSplineMovePublication98(commitTerrain: true);
        if (_strokeDomain == Domain.Terrain)
        {
            FlushTerrainStroke96();
            RequireActualEditorGeneration98();
        }
        Ready(false);var domain=_strokeDomain??throw new InvalidOperationException("No editor stroke.");var before=_strokeBefore!;
        if (domain == Domain.HighlandEndpoint98) { CommitHighlandEndpointStroke98(); return; }
        if (domain == Domain.TrackFactory27)
        {
            EndJunctionTrackStroke27();
            RefreshTrainsAfterStroke96();
            return;
        }
        try{if(domain==Domain.Terrain)_terrain.EndStroke();else if(domain==Domain.Track18)_routeTrack18.EndStroke();else Source(domain).EndStroke();var after=Capture();Remember(domain,before,after,_strokeSelection,"Editor stroke");_strokeDomain=null;_strokeBefore=null;_terrainLayer=null;Observe(after);RefreshTrainsAfterStroke96();}
        catch(Exception error){_fault=error;_retryPublication=false;throw;}
    }
    public void CancelStroke()
    {
        Thread();if(_fault is not null&&!_retryPublication)throw new InvalidOperationException("A source/history fault cannot be acknowledged by cancel.",_fault);
        if(Capture().Fingerprint!=_expected.Fingerprint)throw new InvalidOperationException("Source changed outside the pending stroke.");
        var domain=_strokeDomain??throw new InvalidOperationException("No editor stroke.");
        try
        {
            if(domain==Domain.HighlandEndpoint98)ClearHighlandEndpointStroke98();else if(domain==Domain.TrackFactory27)CancelJunctionTrackStroke27();else if(domain==Domain.Terrain)_terrain.CancelStroke();else if(domain==Domain.Track18)_routeTrack18.CancelStroke();else Source(domain).CancelStroke();var after=Capture();if(after.Fingerprint!=_strokeBefore!.Fingerprint)throw new InvalidDataException("Canceled source stroke failed its complete original byte restoration.");
            Selection=_strokeSelection;_strokeDomain=null;_strokeBefore=null;_terrainLayer=null;
            _strokePublishPending96=_strokePaintPending98=_strokeWaterPublished05=_splineMovePublicationPending98=false;Observe(after);
        }
        catch(Exception error){_fault=error;_retryPublication=false;throw;}
        Publish();
    }
    private void Replay(bool redo)
    {
        Ready();if(redo?!CanRedo:!CanUndo)throw new InvalidOperationException("No global editor history entry at this boundary.");
        var frame=_history[redo?_cursor:_cursor-1];var wanted=redo?frame.After:frame.Before;
        if(_expected.Fingerprint!=(redo?frame.Before:frame.After).Fingerprint)throw new InvalidOperationException("Global history head no longer matches canonical editor sources.");
        var before=_expected;var beforeSelection=Selection;var priorLayers=new HistoryState(before.RouteLayers,before.SessionLayers,before.Fingerprint);
        var transaction=new SurveyorReplayRollback23();
        try
        {
            if(frame.Domain==Domain.Authoring93)
            {
                byte[] prior=Authoring93.Encode();var bytes=(redo?frame.AfterAuthoring93:frame.BeforeAuthoring93)??throw new InvalidDataException("Missing authoring history.");
                transaction.Apply("authoring",()=>Authoring93.RestoreHistory(bytes),()=>Authoring93.RestoreHistory(prior));
            }
            else if(frame.Domain==Domain.Bookmarks98)
            {
                byte[] prior=BookmarkBankBytes98();
                byte[] next=(redo?frame.AfterBookmarks98:frame.BeforeBookmarks98)??
                    throw new InvalidDataException("Missing native bookmark history.");
                transaction.Apply("route bookmarks",()=>RestoreBookmarkBank98(next),()=>RestoreBookmarkBank98(prior));
            }
            else if(frame.Domain==Domain.TrainAuthoring93)transaction.Apply("native train source/preview",()=>ReplayNativeTrain93(frame,redo),()=>ReplayNativeTrain93(frame,!redo));
            else if(frame.Domain==Domain.Layers)transaction.Apply("LYR",()=>AssignLayers23(wanted),()=>AssignLayers23(priorLayers));
            else if(frame.Domain==Domain.LayerWorld18)
            {
                byte[] routeTrainBefore=_trainLayers19.Encode(),profileTrainBefore=_profileTrains20.Encode();
                byte[] routeTrainWanted=(redo?frame.AfterTrains19:frame.BeforeTrains19)??throw new InvalidDataException("Missing actual route train snapshot.");
                byte[] profileTrainWanted=(redo?frame.AfterProfileTrains20:frame.BeforeProfileTrains20)??throw new InvalidDataException("Missing actual profile train snapshot.");
                transaction.Apply("route train layers",()=>_trainLayers19=new(routeTrainWanted),()=>_trainLayers19=new(routeTrainBefore));
                transaction.Apply("profile train layers",()=>_profileTrains20=OpenProfileTrainLayers98(profileTrainWanted),()=>_profileTrains20=OpenProfileTrainLayers98(profileTrainBefore));
                transaction.Apply("native train layer authority",()=>RestoreNativeTrainLayerMerge93(frame,redo),()=>RestoreNativeTrainLayerMerge93(frame,!redo));
                if((frame.ReplayMask18&1)!=0)ReplayModule23(Domain.Route,redo,transaction);
                if((frame.ReplayMask18&2)!=0)ReplayModule23(Domain.Session,redo,transaction);
                if((frame.ReplayMask18&4)!=0)ReplayModule23(Domain.Track18,redo,transaction);
                transaction.Apply("LYR",()=>AssignLayers23(wanted),()=>AssignLayers23(priorLayers));
            }
            else if(frame.Domain==Domain.ObsPair98)
            {
                if((frame.ReplayMask18&1)!=0)ReplayModule23(Domain.Route,redo,transaction);
                if((frame.ReplayMask18&2)!=0)ReplayModule23(Domain.Session,redo,transaction);
            }
            else ReplayModule23(frame.Domain,redo,transaction);
            var actual=Capture();if(actual.Fingerprint!=wanted.Fingerprint)throw new InvalidDataException("Actual modules did not restore the global entry.");
            _cursor+=redo?1:-1;Selection=redo?frame.AfterSelection:frame.BeforeSelection;Observe(actual);transaction.Commit();
        }
        catch(Exception error)
        {
            var failures=new List<Exception>{error};failures.AddRange(transaction.Rollback());bool restored=false;
            try{var actual=Capture();restored=actual.Fingerprint==before.Fingerprint;if(restored){Selection=beforeSelection;Observe(actual);}else failures.Add(new InvalidDataException("Replay compensation did not restore the complete native/construction fingerprint."));}catch(Exception capture){failures.Add(capture);}
            _fault=failures.Count==1?error:new AggregateException("Global replay failed; actual source compensation results retained.",failures);
            // Even an exact CPU rollback changed source generations. It needs a
            // REAL republish, never a callback or stale-geometry acknowledgement.
            _retryPublication=restored&&failures.Count==1;throw _fault;
        }
        Publish();
    }
    public void Undo()=>Replay(false);
    public void Redo()=>Replay(true);
    private void TerrainPermission(byte routeLayer)
    {Destination(false,routeLayer);_terrainLayer=routeLayer;}
    public void BeginTerrainStroke(byte routeLayer)
    {
        Ready();TerrainPermission(routeLayer);
        try{_terrain.BeginStroke();}catch{_terrainLayer=null;throw;}
        _strokeBefore=_expected;_strokeSelection=Selection;_strokeDomain=Domain.Terrain;
    }
    private void TerrainPreview(Action actualEdit,bool paint=false,bool water=false)
    {
        if(_strokeDomain!=Domain.Terrain)throw new InvalidOperationException("No terrain/water stroke.");
        // Pending dabs remain pickable from the current CPU terrain. Keep the
        // unrelated graph, scenery and junction publication on the stroke cadence.
        Ready(false);
        long revision=_terrainScene.Revision;var before=_expected;
        try
        {
            actualEdit();
            var after = Capture();
            if (after.TerrainStrokeAuthority != before.TerrainStrokeAuthority)
                throw new InvalidDataException("A terrain stroke changed an unrelated editor owner.");
            if (after.Fingerprint != before.Fingerprint) Observe(after);
        }
        catch(Exception error){if(IsInputRejection(error)&&_terrainScene.Revision==revision&&Capture().Fingerprint==before.Fingerprint)throw;_fault=error;_retryPublication=false;throw;}
        if (_terrainScene.Revision != revision || _strokePublishPending96)
            PublishTerrainStroke96(paint && _terrainScene.Revision != revision,water);
    }
    public void PreviewHeight(SurveyorWorldRay actualRay,float radius,float signedStrength)
        =>TerrainPreview(()=>_terrain.AdjustAtRay(actualRay,radius,signedStrength));
    public void PreviewWater(SurveyorWorldRay actualRay,float? height)
        =>TerrainPreview(()=>_terrain.SetWaterAtRay(actualRay,height), water:true);
    internal float StartWaterBrush98(SurveyorWorldRay actualRay,float height)
    {
        float adoptedHeight=height;
        TerrainPreview(()=>adoptedHeight=_terrain.StartWaterAtRay98(actualRay,height),water:true);
        return adoptedHeight;
    }
    public void AdjustHeight(SurveyorWorldRay actualRay,float radius,float signedStrength,byte routeLayer)
    {
        Ready();TerrainPermission(routeLayer);
        try{Change(Domain.Terrain,"Terrain height",()=>_terrain.AdjustAtRay(actualRay,radius,signedStrength));}
        finally{_terrainLayer=null;}
    }
    public void SetWater(SurveyorWorldRay actualRay,float? height,byte routeLayer)
    {
        Ready();TerrainPermission(routeLayer);
        try{Change(Domain.Terrain,"Terrain water",()=>_terrain.SetWaterAtRay(actualRay,height));}
        finally{_terrainLayer=null;}
    }
    private void ChangeLayers(string label,Action<SurveyorLayerMembership18> edit,bool session)
    {
        Ready();Bank(session);var next=new SurveyorLayerMembership18(_layers.Encode(1),_layers.Encode(2));edit(next);
        Change(Domain.Layers,label,()=>{_layers=next;_layerRevision++;});
    }
    public void RenameLayer(byte slot,byte[] originalNulTerminatedName)
    {var copy=(byte[])originalNulTerminatedName.Clone();ChangeLayers("Rename layer",d=>{if(!d.Rename(slot,copy))_=d.Row(slot);},slot>=128);}
    public void SetLayerLocked(byte slot,bool locked)
    {ChangeLayers("Layer lock",d=>{var row=d.Row(slot);d.SetRawFlags(slot,locked?(uint)(row.Flags|2):(uint)(row.Flags&~2));},slot>=128);}
    public void SetLayerVisible(byte slot,bool visible,bool routeOverrideInSession)
    {
        if(routeOverrideInSession&&slot>=64)throw new ArgumentException("Session override targets a route layer.");
        ChangeLayers("Layer visibility",d=>{if(routeOverrideInSession)d.SetExistingRouteVisibilityOverride(slot,!visible);else{var row=d.Row(slot);d.SetRawFlags(slot,visible?(uint)(row.Flags&~4):(uint)(row.Flags|4));}},routeOverrideInSession||slot>=128);
    }
    private bool LocalSessionTrains98 => _classicLocalSessionId98 is not null;
    private SurveyorProfileTrains20 OpenProfileTrainLayers98(byte[] bytes)
        => new(bytes, _baseline.RouteOnly98 && !LocalSessionTrains98, LocalSessionTrains98);

    private const string WorldOriginConfigFile98 = "route/config.chump";
    private const string WorldOriginConfigOwner98 = "editor-route-world-origin";

    private byte[] RouteConfigBytes98()
    {
        var config = _baseline.RouteConfig;
        return AllowsRouteEditing && SurveyorWorldOrigin98.ReadEditorTools(Authoring93?.ToolExtras97f11) is { } origin
            ? config.EncodeWorldOrigin98(origin) : config.Encode();
    }

    private Dictionary<string,byte[]> CurrentFiles()
    {
        // EncodeFiles already returns independently owned byte buffers.
        var files=_baseline.EncodeFiles().ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
        files[WorldOriginConfigFile98] = RouteConfigBytes98();
        byte[] bookmarkFile=BookmarkFileBytes98();
        if(bookmarkFile.Length!=0)files[SurveyorNativeBookmarks98.File]=bookmarkFile;
        files["route/mapfile.obs"]=_route.Encode();files["session/profile.obs"]=_session.Encode();files["route/mapfile.lyr"]=_layers.Encode(1);files["session/profile.lyr"]=_layers.Encode(2);files["route/mapfile.gnd"]=_terrain.EncodeOriginalGround();var track20=_trackBanks20.Encode();files["route/mapfile.trk"]=track20.Route;files["session/profile.trk"]=track20.Session;files["route/mapfile.trc"]=_trainLayers19.Encode();
        if (!_baseline.RouteOnly98) files["session/profile.dat"]=WriteProfileJunctions98(_profileTrains20.Encode());
        if (_actualScene18.Assets.NorthbayFirstSave98 is { } northbay)
            foreach (string file in northbay.Vertices.Files)
            {
                byte[] data = northbay.Vertices.Encode(file, Authoring93.ProfileJunctions98, files.ContainsKey(file));
                if (data.Length != 0) files[file] = data;
            }
        return files;
    }
    private SurveyorNativeRoute CurrentBundle()=>new(CurrentFiles(),_nativeCatalog,_baseline.RouteOnly98);
    internal SurveyorWorldOrigin98 NativeWorldOrigin98 => _baseline.RouteConfig.ReadWorldOrigin98();
    public SurveyorNativeRoute SnapshotBundle(){Ready();return CurrentBundle();}
    public SurveyorSavePlan PrepareSave()
    {
        Ready();var current=CurrentFiles();var baseline=_baseline.EncodeFiles();
        if (_actualScene18.Assets.NorthbayFirstSave98 is { } firstSave)
        {
            NorthbayFirstSaveEditor98.RequireDat(current["session/profile.dat"]);
            _ = NorthbayFirstSaveEditor98.Authoring(firstSave, _baseline, Authoring93.Snapshot());
        }
        if (HasHighlandEndpointTrack98 && !CurrentSource20.MatchesHighlandEndpoints98(Authoring93.HighlandEndpoints98))
            throw new InvalidDataException("The published Highland refit differs from its saved endpoint journal.");
        ValidateHighlandObs98(current);
        ValidateProfileJunctionOwners98(current["route/mapfile.obs"]);
        SurveyorS1Source.ValidateLayerMergeObsSave98(_route,_session,baseline["route/mapfile.obs"],baseline["session/profile.obs"],
            current["route/mapfile.obs"],current["session/profile.obs"]);
        _layers.ValidateSave(baseline["route/mapfile.lyr"],baseline["session/profile.lyr"],_createdLayers18,_retiredLayers18,
            layerSlotsRebound: _hasLayerTableMerge98);
        bool retainedProfile = !_baseline.RouteOnly98 && SurveyorHighlandProfileRetention98.Preserve(baseline, current);
        foreach(var reference in ActualLayerReferences18(includeProfileTrains: !retainedProfile))
            _ = _layers.Row(reference.Layer);
        _boards20.ValidateSave(baseline["route/mapfile.gnd"],current["route/mapfile.gnd"]);
        _trackBanks20.ValidateSave(baseline["route/mapfile.trk"],baseline["session/profile.trk"],current["route/mapfile.trk"],current["session/profile.trk"]);
        byte[] trainProfile=_profileTrains20.Encode();
        if(!ValidateNativeTrainSave93(current["route/mapfile.trc"],trainProfile))
        {
            _trainLayers19.ValidateSave(baseline["route/mapfile.trc"],current["route/mapfile.trc"]);
            if (!_baseline.RouteOnly98)
                _profileTrains20.ValidateSave(StripOpenedProfileJunctions98(baseline["session/profile.dat"]),trainProfile);
        }
        var contributions=new List<SurveyorSaveFileEdit>();var changes=new List<SurveyorSaveChange>();
        foreach(var (file,owner,revision) in new[]{("route/mapfile.obs","editor-route-s1",_route.Generation),("session/profile.obs","editor-session-s1",_session.Generation),("route/mapfile.lyr","editor-route-layers",_layerRevision),("session/profile.lyr","editor-session-layers",_layerRevision),("route/mapfile.gnd","editor-terrain-water",_terrainScene.Revision),("route/mapfile.trk","editor-route-track",_routeTrack18.Revision),("session/profile.trk","editor-session-track",_routeTrack18.Revision),("route/mapfile.trc","editor-train-layers",_trainLayers19.Revision),("session/profile.dat","editor-profile-train-layers",ProfileNativeRevision98())})
        {
            if (_baseline.RouteOnly98 && file == "session/profile.dat") continue;
            string before=SurveyorSaveBytes.Hash(baseline[file]),after=SurveyorSaveBytes.Hash(current[file]);contributions.Add(new(file,owner,before,revision,current[file]));
            if(before!=after)changes.Add(new(file,owner,before,after,true));
        }
        string originBefore = SurveyorSaveBytes.Hash(baseline[WorldOriginConfigFile98]);
        string originAfter = SurveyorSaveBytes.Hash(current[WorldOriginConfigFile98]);
        contributions.Add(new(WorldOriginConfigFile98, WorldOriginConfigOwner98, originBefore, Authoring93.Revision, current[WorldOriginConfigFile98]));
        if (originBefore != originAfter)
            changes.Add(new(WorldOriginConfigFile98, WorldOriginConfigOwner98, originBefore, originAfter, true));
        if((_bookmarks98 is not null||_canCreateBookmarkBank98)&&current.ContainsKey(SurveyorNativeBookmarks98.File))
        {
            const string file=SurveyorNativeBookmarks98.File;
            const string owner=SurveyorNativeBookmarks98.Owner;
            byte[] bytes=current[file];
            if(baseline.TryGetValue(file,out var originalBookmarks))
                SurveyorNativeBookmarks98.ValidateEdit(originalBookmarks,bytes);
            else if(_canCreateBookmarkBank98) SurveyorNativeBookmarks98.ValidateNew(bytes);
            else throw new InvalidDataException("Unowned bookmark member.");
            string before=SurveyorSaveBytes.Hash(originalBookmarks??Array.Empty<byte>()),after=SurveyorSaveBytes.Hash(bytes);
            contributions.Add(new(file,owner,before,_bookmarkRevision98,bytes));
            if(before!=after)changes.Add(new(file,owner,before,after,true));
        }
        if (_actualScene18.Assets.NorthbayFirstSave98 is not null)
            foreach (var pair in current.Where(pair => NorthbayFirstSaveVertices98.IsMember(pair.Key)))
            {
                const string owner = NorthbayFirstSaveVertices98.Owner;
                baseline.TryGetValue(pair.Key, out var originalVertex);
                string before = SurveyorSaveBytes.Hash(originalVertex ?? Array.Empty<byte>());
                string after = SurveyorSaveBytes.Hash(pair.Value);
                contributions.Add(new(pair.Key, owner, before, Authoring93.Revision, pair.Value));
                if (before != after) changes.Add(new(pair.Key, owner, before, after, true));
            }
        // No unowned file can disappear/change while preparing a scenery save.
        foreach(var pair in baseline)if(!contributions.Any(c=>c.RelativeFile==pair.Key)&&!pair.Value.AsSpan().SequenceEqual(current[pair.Key]))throw new InvalidDataException("Unowned original bundle member changed: "+pair.Key);
        var decoded=new SurveyorNativeRoute(current,_nativeCatalog,_baseline.RouteOnly98);
        if(decoded.RouteId!=_baseline.RouteId||decoded.SessionId!=_baseline.SessionId)throw new InvalidDataException("Editor save changed original content identities.");
        var plan=new SurveyorSavePlan(current,contributions,changes,SurveyorSaveBytes.BundleHash(current),decoded.RouteId,decoded.SessionId,decoded.RouteOnly98);_save.VerifyStillCurrent(plan);_scene.RequireCurrent();return plan;
    }
    public SurveyorSaveArtifactReceipt SaveNewDirectory(string freshDestination,CancellationToken cancellation=default)
        =>SaveDirectoryCore93(freshDestination,true,null,cancellation);
    public SurveyorSaveArtifactReceipt SaveRecoveryDirectory93(string freshDestination,SurveyorRecoveryMetadata93 metadata,CancellationToken cancellation=default)
    {ArgumentNullException.ThrowIfNull(metadata);return SaveDirectoryCore93(freshDestination,false,metadata,cancellation);}
    private SurveyorSaveArtifactReceipt SaveDirectoryCore93(string freshDestination,bool manual,SurveyorRecoveryMetadata93? metadata,CancellationToken cancellation)
    {
        var sourcePlan=PrepareSave();SurveyorSaveArtifactReceipt? receipt=null;
        byte[]? sourceGround=null;
        PreparedMinimap98? minimaps=null;
        if(manual&&sourcePlan.Changes.FirstOrDefault(change=>change.RelativeFile=="route/mapfile.gnd") is { } groundChange)
        {
            try
            {
                sourceGround=sourcePlan.EncodeGround98();
                minimaps=PrepareMinimaps98(groundChange.AfterSha256,sourceGround);
            }
            catch(Exception error) when(error is InvalidOperationException or InvalidDataException or ArgumentException or NotSupportedException or KeyNotFoundException)
            { DebugLog.Add(DebugSeverity.Warning,"surveyor96","Minimap tiles not redrawn: "+error.Message); }
        }
        var plan=minimaps is { } prepared && !prepared.Ground.AsSpan().SequenceEqual(sourceGround)
            ? sourcePlan.WithGroundMinimap98(prepared.Ground) : sourcePlan;
        if(metadata is not null)
        {metadata.Context.Require(Authoring93.Snapshot());if(metadata.FingerprintHash!=SurveyorAutosave93.Fingerprint(_expected.Fingerprint))throw new InvalidOperationException("Recovery capture no longer matches the actual editor source.");}
        string destination=SurveyorAuthoringStore93.SaveNewPinned98(freshDestination,Authoring93,native=>
        {
            var files=plan.EncodeFiles();
            var boardSave = ReferenceEquals(sourcePlan,plan) ? _boards20.CaptureSave22(files) :
                _boards20.CaptureMinimapSave98(sourceGround!,files);
            receipt=SurveyorSaveExport.ExportNew(_save,plan,_nativeCatalog,native,cancellation,construction22:boardSave);
            if(metadata is not null)SurveyorAutosave93.WriteMetadata(Path.GetDirectoryName(native)!,metadata);
        },manual,out string manifestSha256,CaptureDirectStockJunctionRetirements98(),
            _route.CaptureDirectStockJunctionMoves98().Concat(_session.CaptureDirectStockJunctionMoves98()).ToArray());
        Ready();if(manual)
        {
            _publishedMinimap98=minimaps;
            _savedStateFingerprint=_expected.Fingerprint;RecoveryNeedsManualSave93=false;ManualSaveGeneration93++;
        }
        return receipt! with{Destination=destination,EnvelopeManifestSha25698=manifestSha256};
    }
    public void Dispose()
    {
        Thread();if(InStroke)throw new InvalidOperationException("Finish/cancel the editor stroke before closing.");
        try{_owners21.Dispose();}finally{_disposed=true;}
    }
    /// <summary>Explicit confirmed discard/teardown, not a successful save or a
    /// source-fault reset. Reverts any actual open source stroke before releasing
    /// the real Scene/catalog owners; an unsuccessful retirement still throws.</summary>
    public void DiscardAndClose()
    {
        Thread();var failures=new List<Exception>();
        void Retire(Action actual){try{actual();}catch(Exception error){failures.Add(error);}}
        // A failed source cancellation must not skip the remaining real owners.
        if(_routeTrack18.InStroke)Retire(_routeTrack18.CancelStroke);
        if(_route.StrokeOpen)Retire(_route.CancelStroke);if(_session.StrokeOpen)Retire(_session.CancelStroke);if(_terrain.InStroke)Retire(_terrain.CancelStroke);
        try{Retire(_owners21.Dispose);}finally{_disposed=true;}
        if(failures.Count>0)throw new AggregateException("Discard attempted every actual source/owner retirement; failures retained.",failures);
    }

}
#endif
