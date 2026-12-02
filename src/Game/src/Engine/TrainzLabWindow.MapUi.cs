using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Live route map: authored terrain coverage, native rail identities,
/// current signals, junctions, scenery and dynamic train membership. All ten
/// display filters correspond to the original 19:58:37 reference, not debug UI.
/// Terrain uses the original64x64 bake over GND vertices and texture header
/// averages, including submerged ground. Whole Map viewport equivalence is
/// measured separately from source pixel and projection contracts.</summary>
public sealed partial class TrainzLabWindow
{
    internal static readonly string[] MapOptionLabels = ["Gradients", "Junctions", "Signals", "Triggers",
        "Markers", "Trackside Labels", "Terrain Objects", "Industry Names", "Named Objects", "Consists"];
    private SceneAssets? _mapAssets;
    private NativeMapNameSource? _mapNames;
    private NativeMapTerrainSource? _mapTerrain;
    private readonly List<(UiImage Image, float X, float Z, float W, float H)> _mapTiles = [];
    private Vector2 _mapCentre, _mapDragOrigin, _mapDragCentre;
    private float _mapScale=NativeMapLifecycle.InitialScale,_mapHeading=NativeMapLifecycle.InitialHeading;
    private float _mapRetainedDistance=NativeMapLifecycle.InitialRetainedDistance;
    private bool _mapManualVisible;
    private string? _mapCameraModeBeforeOverlay;
    private NativeMapView _mapView;
    private (Vector2 Centre,Vector2 Viewport,float Zoom,float Heading,float Density)? _mapViewKey;
    private bool _mapOptionsOpen, _mapDragging;
    private NativeMapOptionsIndicator _mapOptionsIndicator=new();
    private int _mapOptionsIndicatorFrame=-1,_mapOptionsIndicatorArtFrame;
    private float _mapOptionsUiFrameDelta;
    private object? _mapTapTrain;
    private string? _mapTapVehicle;
    private int _mapTapJunction=-1;
    private bool _mapDragMoved, _mapDragTouch98;
    private readonly Dictionary<int,MapSymbolQuad> _mapJunctionQuads=[];
    private int _mapSourceJunctionGlyphs,_mapSourceSignalGlyphs;
    private int _mapTracksideLabelCount;
    private int _mapLabelCount,_mapUnverifiedNames;
    private readonly Dictionary<int,GslSignalState> _mapSignalStates925=[];
    private bool DriverMapVisible => _driverCameraMode == "Map view" && _scene is not null;
    // The phone display service returns integer logical pixels. DriverDp is
    // the existing desktop viewport adapter; round its derived logical height
    // before entering the original conversion, including capture FBOs.
    private float MapSourceDisplayHeight=>MathF.Round(ShellUiH/DriverDp);

    private void SetDriverMapVisible(bool visible,bool repeatEntry=false)
    {
        if(visible==_mapManualVisible&&!repeatEntry)return;
        if(visible)
        {
            EnsureDriverMap();
            if(_driverCameraMode!="Map view")_mapInteriorLook137=CaptureActiveInteriorLook137();
            _mapCameraModeBeforeOverlay=_driverCameraMode=="Map view"
                ?_mapCameraModeBeforeOverlay??"Chase view":_driverCameraMode;
            _mapScale=NativeMapLifecycle.ConvertDistanceScale(MapSourceDisplayHeight,_mapRetainedDistance);
        }
        else
        {
            RestoreMapInteriorLook137();
            _mapRetainedDistance=NativeMapLifecycle.ConvertDistanceScale(MapSourceDisplayHeight,_mapScale);
            _mapDragging=false;
            _mapFollowVehicle98=null;
        }
        _mapManualVisible=visible;
    }
    private bool MapOption(int index) => _shellSettings.MapDisplayOptions.TryGetValue(MapOptionLabels[index], out bool on)
        ? on : index is not (0 or 3);
    private NativeMapView MapView
    {
        get
        {
            float density=DriverDp;
            var key=(_mapCentre,new Vector2(ShellUiW/density,ShellUiH/density),_mapScale,_mapHeading,density);
            if(_mapViewKey!=key){_mapViewKey=key;_mapView=NativeMapProjection.View(key.Item1,key.Item2,key.Item3,key.Item4,key.Item5);}
            return _mapView;
        }
    }
    private float MapPixelsPerMetre=>_mapScale*DriverDp/640f;
    private Vector2 MapProject(Vector3 p)=>MapView.Project(new(p.X,p.Z));
    private Vector3 MapCarPosition(TrainVehicle car) => _nativeSession?.Readback.CarOf(car) is {Published:true} actor
        ? actor.PublishedPosition : _network?.PositionAt(car.Pose) ?? Vector3.Zero;

    private Vector3 MapCarDirection10(TrainVehicle car)
        => _sim is { } world && _nativeSession?.Readback.CarOf(car) is { Published: true } actor &&
            world.DerailState(car).Read()
                ? NativeVisualPlacement.Nose(actor.Body.Orientation)
                : _network?.DirectionAt(car.Pose) ?? Vector3.UnitX;

    private void DisposeDriverMap()
    {
        foreach (var tile in _mapTiles) tile.Image.Dispose();
        _mapRailNetwork925=null;_mapRailGrid925.Clear();_mapTerrainObjects925.Clear();_mapRailSeen925.Clear();_mapRailVisible925.Clear();
        _mapTiles.Clear();_mapAssets=null;_mapNames=null;_mapTerrain=null;_mapDragging=false;_mapJunctionQuads.Clear();_mapViewKey=null;
        _mapScale=NativeMapLifecycle.InitialScale;_mapHeading=NativeMapLifecycle.InitialHeading;
        _mapRetainedDistance=NativeMapLifecycle.InitialRetainedDistance;
        _mapManualVisible=false;_mapCameraModeBeforeOverlay=null;_mapInteriorLook137=null;
        _mapFollowVehicle98=null;
        _mapOptionsIndicator=new();_mapOptionsIndicatorFrame=-1;_mapOptionsIndicatorArtFrame=0;
    }

    private void EnsureDriverMap()
    {
        if (_scene is null || ReferenceEquals(_mapAssets, _scene.Assets)) return;
        // Validate source inputs before publishing ownership. A refused map
        // must not leave a half-initialized assets sentinel that skips retries.
        var nextAssets925=_scene.Assets;
        string mapDirectory=Path.Combine(nextAssets925.AssetsDir,"maps",nextAssets925.MapId);
        var sample = _coldDriverUiDetails97f11;
        using var mapNames = PreparedGeometry97f11.ShareMapNames(nextAssets925);
        var names925=NativeMapNameSource.Load(nextAssets925);
        sample?.Part("Map source names");
        string? originalGround=nextAssets925.UserTerrainHeight93?.Proof.OriginalGroundSha256 ??
            nextAssets925.AuthoredTerrain?.SourceSha256;
        var terrain925=nextAssets925.BlankRouteMap97f1() ?? NativeMapTerrainSource.Load(mapDirectory,originalGround);
        sample?.Part("Map source terrain");
        // First texture admission can run during the Chase fade. The live
        // follow sample belongs to the same continuous scene, not the tiles.
        var chaseFollow=_chaseMapTransition98&&ReferenceEquals(_continuousMapScene93,_scene)?_mapFollowVehicle98:null;
        DisposeDriverMap();_mapAssets=nextAssets925;_mapNames=names925;_mapTerrain=terrain925;
        _mapFollowVehicle98=chaseFollow;
        if(_network is not null && _junctionOverlay is not null)
            _junctionOverlay.MapNames(_network);
        Vector3 target=_freeCameraMode!=FreeCameraMode.Off&&_nativeRoamingCamera.IsAdopted
            ?_nativeRoamingCamera.DesiredGroundPivot
            :ActiveShellTrain()?.FrontPosition??_cameraService.Position;
        _mapCentre=new(target.X,target.Z);
        foreach(var board in _mapTerrain.Boards)
        {
            const int pixels=NativeMapTerrainSource.Pixels,metres=NativeMapTerrainSource.BoardMetres;
            int texture=GL.GenTexture();GL.BindTexture(TextureTarget.Texture2D,texture);
            GL.TexImage2D(TextureTarget.Texture2D,0,PixelInternalFormat.Rgb8,pixels,pixels,0,
                PixelFormat.Rgb,PixelType.UnsignedByte,board.Rgb);
            GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureWrapS,(int)TextureWrapMode.Repeat);
            GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureWrapT,(int)TextureWrapMode.Repeat);
            GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMinFilter,(int)TextureMinFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMagFilter,(int)TextureMagFilter.Linear);
            // Row0 is the source positive-V origin. The desktop world negates
            // source V, so retain that UV row with the negative Z span.
            _mapTiles.Add((new UiImage(texture,pixels,pixels,"source64-map:"+_mapAssets.MapId),
                board.H*metres,-board.V*metres,metres,-metres));
        }
        // Asset installation does not choose a camera heading or entry scale.
        // Those belong to the retained Map owner and SetMapView lifecycle.
        sample?.Part("Map terrain texture upload and setup");
    }

    private static (float X,float Y,float W,float H) DriverMapOptionsBody98(float sx,float sy)
        =>(26*sx,138*sy,412*sx,751*sy);

    private bool DismissDriverMapOptions98()
    {
        if(!DriverMapVisible||!_mapOptionsOpen)return false;
        _mapOptionsOpen=false;
        return true;
    }

    private void LayoutDriverMap(float w,float h)
    {
        if(!DriverMapVisible)return;
        EnsureDriverMap();float sx=w/3020f,sy=h/1440f;
        AddControl(new UiControl{Id="map-options",Text="Map Display Options",X=25*sx,Y=87*sy,W=414*sx,H=51*sy,
            HitOnly=true,OnClick=()=>_mapOptionsOpen=!_mapOptionsOpen});
        if(!_mapOptionsOpen)return;
        var body=DriverMapOptionsBody98(sx,sy);
        AddControl(new UiControl{Id="map-options-body",X=body.X,Y=body.Y,W=body.W,H=body.H,HitOnly=true});
        for(int i=0;i<MapOptionLabels.Length;i++)
        {
            int option=i;AddControl(new UiControl{Id="map-filter-"+i,Text=MapOptionLabels[i],
                X=27*sx,Y=(143+i*72)*sy,W=410*sx,H=72*sy,HitOnly=true,OnClick=()=>ToggleDriverMapOption98(option)});
        }
    }

    private void ToggleDriverMapOption98(int index)
    {
        var options=_shellSettings.MapDisplayOptions;
        string key=MapOptionLabels[index];
        bool stored=options.TryGetValue(key,out bool previous);
        options[key]=!MapOption(index);
        try { _shellSettings.Save(_options.StateDir); }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException)
        {
            if(stored)options[key]=previous;
            else options.Remove(key);
            PlayerMessage("Map display option could not be saved.");
            DebugLog.Add(DebugSeverity.Warning,"settings",error.Message);
        }
    }

    private int PickPaddedMapJunction98(Vector2 point)
    {
        float viewportTop = 36.25f * DriverBaseDp * DriverToolbarScale;
        if (point.X < 0 || point.X >= ShellUiW || point.Y < viewportTop || point.Y >= ShellUiH)
            return -1;
        const float marginDp = 8f;
        float margin = marginDp * DriverDp;
        float bestDistance = margin * margin;
        int bestVertex = -1;
        foreach (var (vertex, quad) in _mapJunctionQuads)
        {
            if (!IntersectsViewport(quad, ShellUiW, ShellUiH, viewportTop)) continue;
            float distance = MathF.Min(
                MathF.Min(EdgeDistanceSquared(point, quad.TopLeft, quad.TopRight),
                          EdgeDistanceSquared(point, quad.TopRight, quad.BottomRight)),
                MathF.Min(EdgeDistanceSquared(point, quad.BottomRight, quad.BottomLeft),
                          EdgeDistanceSquared(point, quad.BottomLeft, quad.TopLeft)));
            if (distance > bestDistance || (distance == bestDistance && bestVertex >= 0 && vertex >= bestVertex))
                continue;
            bestDistance = distance;
            bestVertex = vertex;
        }
        return bestVertex;

        static bool IntersectsViewport(MapSymbolQuad quad, float width, float height, float top)
        {
            var min = Vector2.ComponentMin(Vector2.ComponentMin(quad.TopLeft, quad.TopRight),
                                          Vector2.ComponentMin(quad.BottomRight, quad.BottomLeft));
            var max = Vector2.ComponentMax(Vector2.ComponentMax(quad.TopLeft, quad.TopRight),
                                          Vector2.ComponentMax(quad.BottomRight, quad.BottomLeft));
            return max.X > 0 && min.X < width && max.Y > top && min.Y < height;
        }

        static float EdgeDistanceSquared(Vector2 point, Vector2 start, Vector2 end)
        {
            Vector2 edge = end - start;
            float lengthSquared = edge.LengthSquared;
            if (lengthSquared == 0) return (point - start).LengthSquared;
            float fraction = Math.Clamp(Vector2.Dot(point - start, edge) / lengthSquared, 0f, 1f);
            return (point - (start + edge * fraction)).LengthSquared;
        }
    }

    private void CancelDriverMapPointer98()
    {
        _mapDragging = false;
        _mapTapTrain = null;
        _mapTapVehicle = null;
        _mapTapJunction = -1;
    }

    private bool HandleDriverMapPointer(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(!DriverMapVisible&&!ContinuousMapUsesPlanarInput93){CancelDriverMapPointer98();return false;}
        if(!DriverMapVisible&&!ReferenceEquals(_mapAssets,_scene?.Assets))return true;
        if(DriverUiOwnsInput){CancelDriverMapPointer98();return false;}
        if (_mapDragging && !down && (hit is not null ||
            _mapDragTouch98 && DriverWorldPointerBlockedAt96(point)))
        {
            CancelDriverMapPointer98();
            return false;
        }
        if(pressed && hit is null)
        {
            _mapDragTouch98=DriverMapVisible&&_pointerRouter.IsTouch;
            if(_mapDragTouch98&&DriverWorldPointerBlocked96){_mapDragging=false;return false;}
            _mapTapTrain=null;_mapTapVehicle=null;_mapTapJunction=-1;_mapDragMoved=false;
            if(DriverMapVisible&&MapOption(9) && _sim is not null)
            {
                float ppm=MapPixelsPerMetre96();
                var nearest=DriverMapConsists98().SelectMany(consist=>consist.Members.Select(car=>
                {
                    Vector3 centre=MapCarPosition(car);
                    var stroke=MapCarStroke98(centre,MapCarDirection10(car),car.Length,ppm);
                    bool onStroke=MapCarStrokeContains98(point,stroke.Start,stroke.End,stroke.Width);
                    return (Train:consist.Manager,Car:car,OnStroke:onStroke,
                        Distance:(MapProject(centre)-point).Length);
                }))
                    .Where(v=>v.OnStroke||v.Distance<12).OrderByDescending(v=>v.OnStroke)
                    .ThenBy(v=>v.Distance).FirstOrDefault();
                if(nearest.Train is not null){_mapTapTrain=nearest.Train;_mapTapVehicle=nearest.Car.SourceKey;}
            }
            if(DriverMapVisible&&_mapTapTrain is null && MapOption(1) && _mapScale>150 && _junctionOverlay is not null)
            {
                _mapTapJunction=_junctionOverlay.Named.Where(j=>j.MappedVertex>=0 &&
                    _mapJunctionQuads.TryGetValue(j.MappedVertex,out var quad)&&quad.Contains(point))
                    .OrderBy(j=>(MapProject(j.Position)-point).LengthSquared)
                    .FirstOrDefault()?.MappedVertex??-1;
                if(_mapTapJunction<0)
                    _mapTapJunction=PickPaddedMapJunction98(point);
            }
            _mapDragging=true;_mapDragOrigin=point;_mapDragCentre=_mapCentre;
        }
        if(!_mapDragging)return false;
        float tapSlop = PointerRouter.JunctionTapSlopPixels / MathF.Max(.1f, _ui!.Scale);
        if (_mapDragTouch98)
            tapSlop = MathF.Max(tapSlop, 6f * DriverDp);
        _mapDragMoved|=(point-_mapDragOrigin).Length>tapSlop;
        if(DriverMapDragMoves98(_mapDragMoved,down,hit is null))
        {
            Vector2 delta=MapView.Unproject(point)-MapView.Unproject(_mapDragOrigin);
            PanDriverMapByUser98(_mapDragCentre-delta);
        }
        if(!down)
        {
            _mapDragging=false;
            if (!_mapDragMoved && (!_mapDragTouch98 || DriverMapVisible))
            {
                if (_mapTapTrain is not null && _mapTapVehicle is { } vehicleKey)
                    SelectDriverMapVehicle10(vehicleKey, _mapTapTrain);
                else if(_mapTapJunction>=0 && _network is not null &&
                    (!_mapDragTouch98 || (MapOption(1) && _mapScale>150 && _mapJunctionQuads.ContainsKey(_mapTapJunction))))
                {
                    int incoming=_network.IncidentEdges(_mapTapJunction).ToArray()
                        .FirstOrDefault(e=>_network.Branches(_mapTapJunction,e).Count>0,-1);
                    if(incoming>=0)
                    {
                        bool accepted=ToggleJunctionSwitch(_mapTapJunction,incoming,out string reason);
                        _driverNotice=reason;_sessionDirty|=accepted;
                    }
                }
            }
            CancelDriverMapPointer98();
        }
        _shellClickConsumed=true;return true;
    }

    private static bool DriverMapDragMoves98(bool moved,bool down,bool bareMap)
        =>moved&&(down||bareMap);
    private void UpdateDriverMapInput()
    {
        if((!DriverMapVisible&&!ContinuousMapUsesPlanarInput93)||DriverUiOwnsInput)return;
        if(!DriverMapVisible&&!ReferenceEquals(_mapAssets,_scene?.Assets))return;
        EnsureDriverMap();float scroll=MouseState.ScrollDelta.Y;
        if(scroll!=0&&!DriverWorldPointerBlocked96)
        {
            if(_continuousMap93 is{Active:true})
            {RequestContinuousMapScale93(NativeMapProjection.Zoom(_mapScale,scroll),UiPointer);_shellClickConsumed=true;return;}
            Vector2 at=UiPointer;
            Vector2 before=MapView.Unproject(at);
            _mapScale=NativeMapProjection.Zoom(_mapScale,scroll);
            if(!MapZoomFollowsTrain98)_mapCentre+=before-MapView.Unproject(at);
        }
    }

    private TrackNetwork? _mapRailNetwork925;
    private readonly Dictionary<(int,int),List<int>> _mapRailGrid925=[];
    private readonly Dictionary<(int,int),List<int>> _mapTerrainObjects925=[];
    private int _mapQueryMinX925,_mapQueryMaxX925,_mapQueryMinZ925,_mapQueryMaxZ925;
    private readonly HashSet<int> _mapRailSeen925=[];
    private readonly List<int> _mapRailVisible925=[];
    private int _mapRailMinX925,_mapRailMaxX925,_mapRailMinZ925,_mapRailMaxZ925;
    private IReadOnlyList<int> MapRailEdges925()
    {
        if(_network is null)return Array.Empty<int>();
        // TrackNetwork vertices/edges are immutable; changed/editor topology
        // has a different network owner. Branch choices do not change endpoints.
        if(!ReferenceEquals(_mapRailNetwork925,_network))
        {
            _mapRailNetwork925=_network;_mapRailGrid925.Clear();_mapTerrainObjects925.Clear();
            _mapRailMinX925=_mapRailMinZ925=int.MaxValue;_mapRailMaxX925=_mapRailMaxZ925=int.MinValue;
            for(int e=0;e<_network.EdgeCount;e++)
            {if(!_network.MapShowsRail98(e))continue;var info=_network.Edge(e);var a=_network.Vertex(info.A);var b=_network.Vertex(info.B);
             int x0=(int)MathF.Floor(MathF.Min(a.X,b.X)/128),x1=(int)MathF.Floor(MathF.Max(a.X,b.X)/128),z0=(int)MathF.Floor(MathF.Min(a.Z,b.Z)/128),z1=(int)MathF.Floor(MathF.Max(a.Z,b.Z)/128);
             _mapRailMinX925=Math.Min(_mapRailMinX925,x0);_mapRailMaxX925=Math.Max(_mapRailMaxX925,x1);_mapRailMinZ925=Math.Min(_mapRailMinZ925,z0);_mapRailMaxZ925=Math.Max(_mapRailMaxZ925,z1);
             for(int x=x0;x<=x1;x++)for(int z=z0;z<=z1;z++){if(!_mapRailGrid925.TryGetValue((x,z),out var list))_mapRailGrid925[(x,z)]=list=[];list.Add(e);}}
        }
        // Scene placement positions are immutable source placements; live
        // trains, signal aspects and junction controls remain on their paths.
        if(_mapTerrainObjects925.Count==0&&_mapAssets is not null)
        for(int i=0;i<_mapAssets.Placements.Count;i++)
        {var point=_mapAssets.Placements[i].Position;int x=(int)MathF.Floor(point.X/128),z=(int)MathF.Floor(point.Z/128);
         if(!_mapTerrainObjects925.TryGetValue((x,z),out var list))_mapTerrainObjects925[(x,z)]=list=[];list.Add(i);
         _mapRailMinX925=Math.Min(_mapRailMinX925,x);_mapRailMaxX925=Math.Max(_mapRailMaxX925,x);_mapRailMinZ925=Math.Min(_mapRailMinZ925,z);_mapRailMaxZ925=Math.Max(_mapRailMaxZ925,z);}
        // Large padding also keeps a gradient label whose anchor is outside
        // the viewport but whose text still extends into it. Exact line/clip
        // geometry is retained after this conservative source-domain query.
        var view=MapView;Vector2 lo=new(float.PositiveInfinity),hi=new(float.NegativeInfinity);
        foreach(var screen in new[]{new Vector2(-256,-256),new Vector2(ShellUiW+256,-256),new Vector2(-256,ShellUiH+256),new Vector2(ShellUiW+256,ShellUiH+256)}){var point=view.Unproject(screen);lo=Vector2.ComponentMin(lo,point);hi=Vector2.ComponentMax(hi,point);}
        int minX=Math.Max(_mapRailMinX925,(int)MathF.Floor(lo.X/128)),maxX=Math.Min(_mapRailMaxX925,(int)MathF.Floor(hi.X/128)),minZ=Math.Max(_mapRailMinZ925,(int)MathF.Floor(lo.Y/128)),maxZ=Math.Min(_mapRailMaxZ925,(int)MathF.Floor(hi.Y/128));
        _mapQueryMinX925=minX;_mapQueryMaxX925=maxX;_mapQueryMinZ925=minZ;_mapQueryMaxZ925=maxZ;
        _mapRailSeen925.Clear();_mapRailVisible925.Clear();
        for(int x=minX;x<=maxX;x++)for(int z=minZ;z<=maxZ;z++)if(_mapRailGrid925.TryGetValue((x,z),out var edges))foreach(int e in edges)if(_mapRailSeen925.Add(e))_mapRailVisible925.Add(e);
        _mapRailVisible925.Sort();return _mapRailVisible925;
    }
    private IEnumerable<int> VisibleMapTerrainObjects925()
    {for(int x=_mapQueryMinX925;x<=_mapQueryMaxX925;x++)for(int z=_mapQueryMinZ925;z<=_mapQueryMaxZ925;z++)if(_mapTerrainObjects925.TryGetValue((x,z),out var rows))foreach(int row in rows)yield return row;}
    private void DrawDriverMap(float w,float h)
    {
        if(!DriverMapVisible||_ui is null)return;
        EnsureDriverMap();
        _mapJunctionQuads.Clear();
        DrawDriverMapLayer93(w,h,1);
        // Only the ordinary full-Map owner binds pointer geometry. The blend
        // layer below can be painted before that owner is enabled, without hits.
        RebuildMapJunctionHits93();
    }
    /// <summary>Paint an already prepared actual map at the root's published
    /// centre/scale/heading. Does not enter Map, initialize/recenter its camera,
    /// register controls/hits or choose transition/input eligibility.</summary>
    private void DrawDriverMapLayer93(float w,float h,float opacity)
    {
        if(_ui is null||_scene is null||!ReferenceEquals(_mapAssets,_scene.Assets))return;
        using var opacityScope93=_ui.PushOpacity93(opacity);
        _mapSourceJunctionGlyphs=0;_mapSourceSignalGlyphs=0;_mapTracksideLabelCount=0;
        _mapLabelCount=0;_mapUnverifiedNames=0;
        Vector4 mapTop=new(60/255f,96/255f,114/255f,1),mapBottom=new(55/255f,88/255f,104/255f,1);
        _ui.RectGradient(0,0,w,h,mapTop,mapTop,mapBottom,mapBottom);
        _ui.BeginClip(0,36.25f*DriverBaseDp*DriverToolbarScale,w,h);
        try
        {
        // ANG1 0x3c7e50 supplies the map-background bit to the tile painter;
        // its independent rail and object passes still run beneath the UI.
        bool showTerrain = !_shellSettings.MapDisplayOptions.TryGetValue("Map Background", out bool terrain) || terrain;
        if(showTerrain)foreach(var tile in _mapTiles)
        {
            _ui.ImageQuad(tile.Image,MapProject(new(tile.X,0,tile.Z)),MapProject(new(tile.X+tile.W,0,tile.Z)),
                MapProject(new(tile.X+tile.W,0,tile.Z+tile.H)),MapProject(new(tile.X,0,tile.Z+tile.H)),Vector4.One,
                NativeMapTerrainSource.UvInset);
        }
        float ppm96=MapPixelsPerMetre96(); // build96
        MapBoardBorders96(ppm96);
        if(_network is not null)foreach(int edge in MapRailEdges925())
        {
            var info=_network.Edge(edge);if(info.Class!=0)continue;
            Vector3 a=_network.Vertex(info.A),b=_network.Vertex(info.B);
            // Reference purple-pixel median [71,43,136] in the original
            // 19:58:34 map's [500,160..2800,1200] ROI. Reduce saturation/
            // dominance through that measured presentation target, not by
            // dropping tracks or blindly thinning every line family.
            MapTrackLine96(MapProject(a),MapProject(b),ppm96); // build96: original blue, gauge wide (purple look when sub-pixel)
            if(MapOption(0) && _mapScale>450 && edge%18==0 && MathF.Abs(b.Y-a.Y)>.02f)
            {
                Vector2 pos=MapProject((a+b)*.5f);
                _ui.Text(pos.X,pos.Y,$"{100*(b.Y-a.Y)/MathF.Max(.01f,info.Length):0.0}%",Vector4.One,.5f*h/763);
            }
        }
        if(MapOption(6) && _mapAssets is not null)foreach(int placementIndex925 in VisibleMapTerrainObjects925())
        {
            var placement=_mapAssets.Placements[placementIndex925];
            Vector2 p=MapProject(placement.Position);float size=Math.Clamp(3*MapPixelsPerMetre,1,5);
            _ui.Rect(p.X-size*.5f,p.Y-size*.5f,size,size,new(.31f,.34f,.28f,.7f));
        }
        if(_gslHost is not null)
        {
            // First-index-wins like FirstOrDefault, refreshed from the actual
            // live state array on every paint; no cached aspect or cadence cut.
            _mapSignalStates925.Clear();foreach(var state925 in _gslHost.States)_mapSignalStates925.TryAdd(state925.Index,state925);
            if(MapOption(2)&&_mapScale>150)foreach(var signal in _gslHost.Signals)
            {
                _mapSignalStates925.TryGetValue(signal.Index,out var state);
                uint policy=state?.HasLamp==true?NativeSignalPolicy.FromState(unchecked((uint)state.State)):0;
                if(Art(NativeMapSymbol.SignalSprite(policy)) is {} image)
                {
                    Vector2 p=MapProject(signal.Position);
                    float half=NativeMapProjection.SignalHalfSize(_mapScale);
                    Vector2 extent=MapView.ToPixels(new Vector2(half,half));
                    _ui.Image(image,p.X-extent.X,p.Y-extent.Y,extent.X*2,extent.Y*2,Vector4.One);
                    _mapSourceSignalGlyphs++;
                }
                if(NativeMapSymbol.TracksideLabelVisible(_mapScale,MapOption(2),MapOption(5)))
                    DrawMapInstanceName(MapProject(signal.Position),MapSignalName(signal),true);
            }
            foreach(var obj in _gslHost.RouteObjects)
            {
                int filter=obj.Kind switch{"junction_lever"=>1,"trigger"=>3,"trackmark"=>4,"industry"=>7,_=>8};
                bool glyphEnabled=MapOption(filter);
                int labelOption=MapMarkerLabelOption98(filter,obj.Kuid=="-3:10124");
                bool trackside=labelOption is 1 or 3 or 4;
                bool showLabel=trackside
                    ?NativeMapSymbol.TracksideLabelVisible(_mapScale,MapOption(labelOption),MapOption(5))
                    :_mapScale>50&&(labelOption is 7 or 8)&&MapOption(labelOption);
                if(!glyphEnabled&&!showLabel)continue;
                Vector2 p=MapProject(obj.Position);
                if(glyphEnabled&&filter==1&&_mapScale>150)DrawMapJunction(obj,p);
                // Both marker categories have their own strict zoom gate
                // at ANG1 0x3c70dc independently of the trackside label bit.
                else if(glyphEnabled&&filter==3&&_mapScale>250)
                    DrawMapTrigger98(p,_mapScale,DriverDp);
                else if(glyphEnabled&&filter==4&&_mapScale>250)
                    DrawDriverMapTrackmark98(obj,p,h/1440*9);
                if(showLabel)DrawMapInstanceName(p,MapObjectName(obj),trackside);
            }
        }
        if(MapOption(9))foreach(var consist in DriverMapConsists98())
        {
            foreach(var car in consist.Members)
            {
                Vector3 world=MapCarPosition(car);
                Vector3 tangent = MapCarDirection10(car);
                MapCar96(world,tangent,car.Length,ppm96); // build96: original light-grey individual cars
            }
            // One label per consist, sourced from its actual assigned driver.
            // No invented actor for unassigned trains; label the real train.
            var lead=consist.Members.FirstOrDefault();
            if(lead is not null)
            {
                string label=consist.Manager is Train train ? train.Driver?.Name??train.Name :
                    DriverMapCloneLabel98((NativeManagerClone)consist.Manager);
                DrawMapDriverLabel93(MapProject(MapCarPosition(lead)),label,w,h);
            }
        }
        }
        finally {_ui.EndClip();}
        DrawDriverMapOptions(w,h);
    }

    private string? MapObjectName(GslRouteObject obj)
    {
        NativeMapNameRecord record;
        if(_mapNames is{} actorNames&&actorNames.TryActor(obj.VmKey,out record))
            return (record with{AuthoredName=obj.MapName??record.AuthoredName}).Name;
        if(obj.Kind=="junction_lever"&&_junctionOverlay?.Named.FirstOrDefault(j=>j.MappedVertex==obj.Node)is{} junction&&
            junction.SourceHandle is uint handle&&junction.SourceDistance is float distance&&
            _mapNames is{} junctionNames&&junctionNames.TryTrack(junction.Kuid,handle,distance,out record))
            return (record with{AuthoredName=obj.MapName??record.AuthoredName}).Name;
        if(_mapAssets?.AuthoredObjects.FirstOrDefault(s=>"route:"+s.RouteObjectId==obj.VmKey)is{} source)
        {
            string name=obj.MapName??source.Name;
            if(name.Length>0)return name;
            if(_nativeSession is{} session&&session.ObjectIdentities.TryFor(source.RouteObjectId,out uint identity))
                return NativeMapSymbol.FallbackName(NativeMapNameFamily.Trackside,NativeProfileObjects.Classification(source),identity);
            return null;
        }
        // A proven dynamic instance name may outlive an old static wire record.
        // Unknown legacy captions cannot establish an original placed name.
        return obj.MapName;
    }

    private string? MapSignalName(GslSignalInfo signal)
    {
        if(signal.MapName is{} live)return live;
        var names=new HashSet<string>(StringComparer.Ordinal);
        foreach(string id in signal.RecordIds)
            if(_mapNames is{} source&&source.TryActor("route:"+id,out var record))names.Add(record.Name);
        if(names.Count>1)throw new InvalidDataException("Grouped Map signal has conflicting source names.");
        return names.Count==1?names.Single():null;
    }

    private void DrawMapInstanceName(Vector2 point,string? name,bool trackside)
    {
        if(name is null){_mapUnverifiedNames++;return;}
        if(name.Length==0)return;
        // 3c5a24 uses10*sourceDensity as anchor offset; 28a154 and the
        // text painter use threefold glyph units. Transform through the same
        // unequal640/480 context as the source labels and map geometry.
        float scale=NativeMapSymbol.LabelScale(_mapScale,640);
        Vector2 glyph=MapView.ToPixels(new Vector2(scale))*3f;
        Vector2 offset=MapView.ToPixels(new Vector2(6400,0));
        // Original map-label context is not joined to the screen-text pixel law yet.
        _ui!.AndroidText(point.X+offset.X,point.Y,name,Vector4.One,1,glyph.X,glyph.Y,0x80u,snapNativeRaster:false);
        _mapLabelCount++;if(trackside)_mapTracksideLabelCount++;
    }

    private void MapLine(Vector2 a,Vector2 b,float width,Vector4 colour)
    {
        // Conservative screen-space rejection only. Crossing segments and
        // their half-width remain, including at viewport/toolbar boundaries.
        float pad=width*.5f+1;
        if(MathF.Max(a.X,b.X)<-pad||MathF.Min(a.X,b.X)>ShellUiW+pad||
           MathF.Max(a.Y,b.Y)<-pad||MathF.Min(a.Y,b.Y)>ShellUiH+pad)return;
        Vector2 direction=b-a;if(direction.LengthSquared<.0001f)return;
        Vector2 n=new(-direction.Y,direction.X);n=n.Normalized()*width*.5f;
        _ui!.Triangle(a+n,b+n,b-n,colour);_ui.Triangle(a+n,b-n,a-n,colour);
    }
    // ANG1 0x3c70dc admits a search-limit glyph through Markers. The
    // independent 0x3c5a24 name branch uses Named Objects for its spec word.
    private static int MapMarkerLabelOption98(int glyphOption,bool searchLimit)
        => glyphOption==4&&searchLimit ? NativeMapSymbol.LabelOption(0x08000000) : glyphOption;

    // ANG1 0x3c77bc selects the native float4 by TracksideSpec bit
    // 0x08000000 (the admitted search-limit config property).
    private static Vector4 NativeMapTrackmarkTint98(bool searchLimit)
        => searchLimit ? new(0,1,1,1) : new(1,1.2f,.2f,1);

    private void DrawDriverMapTrackmark98(GslRouteObject actor,Vector2 point,float fallbackSize)
    {
        Vector4 tint=actor.Kuid switch
        {
            "-1:6131" => NativeMapTrackmarkTint98(false),
            "-3:10124" => NativeMapTrackmarkTint98(true),
            _ => new(1,.75f,.1f,1)
        };
        string id=actor.VmKey.StartsWith("route:",StringComparison.Ordinal) ? actor.VmKey[6..] : actor.VmKey;
        if(_nativeSession?.AuthoredFacing?.CoordinateForMap98(id) is { Edge: >= 0 } coordinate)
        {
            Vector3 tangent=_nativeSession.Route.Route.Tangent(coordinate);
            DrawMapTrackmark98(point,tangent,_mapHeading+1.57079637f,_mapScale,DriverDp,tint);
        }
        else MapMarker(point,tint,fallbackSize);
    }

    // ANG1 0x3c70dc selects different geometry for trigger and trackmark.
    // The icon textures own the silhouette, including the transparent corners.
    private static float MapMarkerRelativeScale98(float zoom)
    {
        float scale=(zoom-250f)/3590f;
        return scale>.25f ? 1.5f+scale : 1.5f;
    }

    private void DrawMapTrigger98(Vector2 point,float zoom,float density)
    {
        float size=2400f*MapMarkerRelativeScale98(zoom)*density;
        var half=new Vector2(size*(1f/640f),size*(1f/480f));
        var colour=new Vector4(0,1,0,1);
        if(Art("hud_map_trigger.png") is { } icon)
            _ui!.Image(icon,point.X-half.X,point.Y-half.Y,2*half.X,2*half.Y,colour);
        else MapMarker(point,colour,half.Y);
    }

    private void DrawMapTrackmark98(Vector2 point,Vector3 tangent,float rotation,float zoom,float density,Vector4 tint)
    {
        if(tangent.LengthSquared<=0)return;
        tangent=tangent.Normalized();
        float c=MathF.Cos(rotation),s=MathF.Sin(rotation);
        var direction=new Vector2(-tangent.X*c-tangent.Y*s,-tangent.X*s+tangent.Y*c);
        float scale=MapMarkerRelativeScale98(zoom);
        var length=direction*(1800f*scale);
        var width=new Vector2(direction.Y,-direction.X)*(1200f*scale);
        Vector2 Place(Vector2 offset) => point + new Vector2(offset.X*(1f/640f),offset.Y*(1f/480f))*density;
        if(Art("hud_map_trackmark.png") is { } icon)
        {
            _ui!.ImageQuadUv97f10(icon,Place(-length+width),Place(-length-width),
                Place(length-width),Place(length+width),0,0,1,1,tint);
        }
        else MapMarker(point,tint,1800f*scale*density/480f);
    }

    private void MapMarker(Vector2 p,Vector4 colour,float size)
    {
        _ui!.Triangle(new(p.X,p.Y-size),new(p.X-size*.45f,p.Y),new(p.X+size*.45f,p.Y),colour);
        _ui.Rect(p.X-size*.14f,p.Y,size*.28f,size*.8f,colour);
    }
    private void DrawMapJunction(GslRouteObject obj,Vector2 at)
    {
        if(!TryMapJunctionPaint93(obj,out var image,out var quad))return;
        _ui!.ImageQuad(image,quad.TopLeft,quad.TopRight,quad.BottomRight,quad.BottomLeft,Vector4.One);
        _mapSourceJunctionGlyphs++;
    }
    private void RebuildMapJunctionHits93()
    {
        if(!DriverMapVisible||!MapOption(1)||_mapScale<=150||_gslHost is null)return;
        foreach(var obj in _gslHost.RouteObjects)
            if(obj.Kind=="junction_lever"&&TryMapJunctionPaint93(obj,out _,out var quad))
                _mapJunctionQuads[obj.Node]=quad;
    }
    private bool TryMapJunctionPaint93(GslRouteObject obj,out UiImage image,out MapSymbolQuad quad)
    {
        image=null!;quad=default;
        if(_network?.JunctionController is not {} owner || obj.Node<0 ||
           !owner.TryGetPointControl(obj.Node,out var point,out _) ||
           _mapAssets?.AuthoredRoute is not {} authored || _nativeSession is null ||
           _junctionOverlay?.Named.FirstOrDefault(j=>j.MappedVertex==obj.Node) is not {} named ||
           named.SourceHandle is not uint handle || named.SourceDistance is not float distance ||
           named.SourceForward is not bool forward ||
            !NativeJunctionDisplay.TryCode(authored,point.Knot,handle,forward,owner.Branch(point.Knot),out int code))return false;
        var native=_nativeSession.Route.Route.Tangent(new NativeTrackCoordinate(unchecked((int)handle),distance,forward));
        Vector3 tangent=new(native.X,native.Z,-native.Y);
        Vector2 direction=MapView.NativeDirection(new(tangent.X,tangent.Z));
        if(direction.LengthSquared<=0)return false;
        string sprite=NativeMapSymbol.JunctionSprite(point.Positions.Count,code);
        if(Art(sprite) is not {} art)return false;
        image=art;
        // Normalize in the original pre-context domain, form the source quad,
        // then apply the original unequal640/480 scales and outer UI density.
        var nativeCentre=MapView.NativeProject(new(obj.Position.X,obj.Position.Z));
        quad=MapView.ToPixels(NativeMapSymbol.OrientedQuad(nativeCentre,direction,
            NativeMapProjection.JunctionHalfSize(_mapScale)));
        return true;
    }
    private void DrawDriverMapOptions(float w,float h)
    {
        float sx=w/3020f,sy=h/1440f,density=2.4f*sy;
        if(_shellReferenceSize is null&&_mapOptionsIndicatorFrame!=(int)_debugTotalFrames)
        {
            UiControl? control=_shellControls.FirstOrDefault(c=>c.Id=="map-options");
            bool pointerActive=control is not null&&(UiHover(control)||UiDown(control));
            _mapOptionsIndicatorArtFrame=_mapOptionsIndicator.Paint(_mapOptionsUiFrameDelta,pointerActive);
            _mapOptionsIndicatorFrame=(int)_debugTotalFrames;
        }
        var indicator=MapOptionsIndicatorRect(w,h);
        DriverImage(_mapOptionsIndicatorArtFrame==0?"hud_map_options_dot.png":"hud_map_options_flare.png",
            indicator.X,indicator.Y,indicator.W,indicator.H);
        // Caption is the separate IButton at owner+3e38, not an HTML row.
        // Its font21 binding,3x control scale and distinct font-paint path are
        // native-proven. The fixed14 Android glyphs are retained; these local
        // desktop axis adapters target original ink[58,92,378,135]. They do not
        // establish bit-identical native glyph placement for every caption.
        _ui!.AndroidText(53*sx,(256f/3)*sy,"Map Display Options",Vector4.One,density,
            320f/317,1.4f);
        if(!_mapOptionsOpen)return;
        var body=DriverMapOptionsBody98(sx,sy);
        _ui.Rect(body.X,body.Y,body.W,body.H,new(190/255f,206/255f,213/255f,1));
        _ui.Rect(30*sx,142*sy,404*sx,743*sy,new(50/255f,82/255f,98/255f,1));
        for(int i=0;i<MapOptionLabels.Length;i++)
        {
            bool on=MapOption(i);
            // Exact Data.ja Interface/menu-{tick,cross}.tga. Native menu painter
            // 0x33a56c uses a 24-unit quad: 57.6 pixels at reference density 2.4.
            DriverImage(on?"hud_map_option_tick.png":"hud_map_option_cross.png",
                43.2f*sx,(153.6f+i*72)*sy,57.6f*sx,57.6f*sy);
            _ui.AndroidText(129.5f*sx,(163.3f+i*72)*sy,MapOptionLabels[i],Vector4.One,density);
        }
    }

    /// <summary>Original3ba9b8 caption IButton rect[3,39,20.4,57], mapped
    /// through the same desktop axes as the existing Map caption. Extra
    /// reference FBOs observe the last committed frame without ticking time.</summary>
    internal (float X,float Y,float W,float H) MapOptionsIndicatorRect(float w,float h)
        =>(3f*2.4f*(w/3020f),39f*2.4f*(h/1440f),
            (20.4f-3f)*2.4f*(w/3020f),18f*2.4f*(h/1440f));
}
