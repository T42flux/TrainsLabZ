#if TRAINZLAB_SURVEYOR_90S1
using System.Text;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.CoreOperations18;
using TrainzLab.Engine.Surveyor.Backend19;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorDesktop
{
    private enum Panel90 { Objects, Track, Ground, Boards, Layers, Files, Trains }
    private Panel90 _panel90;
    private int _assetPage90,_layerPage90;
    private readonly Dictionary<string,NativeSettingsEditor> _text90=new(StringComparer.Ordinal);
    private string? _textFocus90;
    private Camera? _viewCamera90;
    private Vector2 _viewPixel90,_viewSize90;
    private uint? _connectFirst90,_connectSecond90;
    private readonly Dictionary<uint,byte> _connectSides90=new();
    private byte _startSide90,_endSide90=1;
    private SurveyorLocalSaveAs19? _localContent90;
    public string? RequestedOpenBundle90 {get;private set;}
    public void ClearRequestedOpenBundle90()=>RequestedOpenBundle90=null;
    public bool TextEntryActive90=>_textFocus90 is not null;
    public string FocusedText90=>_textFocus90??"";
    public SurveyorLocalSaveAs19.Registration? LastRegistration90 {get;private set;}

    public void BindActualPointerView90(Camera camera,Vector2 physicalPixel,Vector2 physicalViewport)
    {
        ArgumentNullException.ThrowIfNull(camera);
        if(!float.IsFinite(physicalPixel.X)||!float.IsFinite(physicalPixel.Y)||physicalViewport.X<=0||physicalViewport.Y<=0)
            throw new ArgumentException("Actual editor pointer viewport required.");
        _viewCamera90=camera;_viewPixel90=physicalPixel;_viewSize90=physicalViewport;
    }
    public void BindLocalContent90(SurveyorLocalSaveAs19 actualRegistry)
        =>_localContent90=actualRegistry??throw new ArgumentNullException(nameof(actualRegistry));
    private NativeSettingsEditor Text90(string name,string initial="")
    {
        if(!_text90.TryGetValue(name,out var text))
        {text=new(false,1024);text.InsertText(initial);_text90.Add(name,text);}
        return text;
    }
    public bool TextInput90(string actualComposedText)
    {
        if(_textFocus90 is not {} field)return false;
        if (Text90(field).InsertText(actualComposedText))
        {
            if (field.StartsWith("value96:", StringComparison.Ordinal)) _numberEdited96 = true;
            UpdatePaletteTypeahead98(field);
        }
        UpdateAdvancedFilterText98(field);
        if(field=="search"){Search=Text90(field).Text;_assetPage90=_listScroll93=_paintScroll94=0;FilterApplied96=true;}
        return true;
    }
    public bool TextKey90(byte sourceKey,byte sourceFlags)
    {
        if(_textFocus90 is not {} field)return false;
        var text = Text90(field);
        int previousLength = text.ByteLength;
        text.ApplySourceKey(sourceKey,sourceFlags);
        if (text.ByteLength != previousLength && field.StartsWith("value96:", StringComparison.Ordinal))
            _numberEdited96 = true;
        if (text.LastNotification == 0x6c) UpdatePaletteTypeahead98(field);
        UpdateAdvancedFilterText98(field);
        if(field=="search"){Search=Text90(field).Text;_assetPage90=_listScroll93=_paintScroll94=0;FilterApplied96=true;}
        return true;
    }
    public void EndTextEntry90(){EndTextEntry96Number();_textFocus90=null;}
    private void ClearTrackDraft90()
    {_editor.ClearHeldBridgeDraft98();_chain97f10.Clear();_trackDrag97f10=false;_splineDraft98=null;_splineDraftSplit98=null;_trackStart18=null;_trackPoint18=null;_trackStretch18=null;_connectFirst90=_connectSecond90=null;_connectSides90.Clear();}
    private void SelectPanel90(Panel90 panel)
    {Cancel();EndTextEntry90();_authoringOpen93=false;_navigationPlaceArmed93=false;_panel90=panel;_assetPage90=0;}
    private byte[] LayerName90()=>Encoding.UTF8.GetBytes(Text90("layer-name","New layer").Text.TrimEnd('\0')+'\0');
    private void NewLayer90()
    {
        Cancel();var occupied=_editor.Layers(SessionScope?2:1).Select(l=>l.Slot).ToHashSet();
        int start=SessionScope?128:0;
        int slot=Enumerable.Range(start,64).FirstOrDefault(n=>!occupied.Contains((byte)n),-1);
        if(slot<0)throw new InvalidOperationException("This actual layer bank has no vacant slot.");
        _editor.CreateLayer18((byte)slot,LayerName90(),0);SetScope(SessionScope,(byte)slot);
    }
    private void ReorderLayer90(int delta)
    {
        Cancel();var rows=_editor.Layers(SessionScope?2:1);int index=rows.ToList().FindIndex(l=>l.Slot==ActiveLayer);
        int next=index+delta;if(index<0||next<0||next>=rows.Count)return;
        _editor.ReorderLayer18(ActiveLayer,next);
    }
    private void DeleteLayer90()
    {
        Cancel();var remaining=_editor.Layers(SessionScope?2:1).Where(l=>l.Slot!=ActiveLayer).ToArray();
        var next=remaining.FirstOrDefault(l=>(_editor.EffectiveLayerFlags(l.Slot)&6)==0)??remaining.FirstOrDefault()
            ??throw new InvalidOperationException("Create another actual layer before deleting the bank's last layer.");
        _editor.DeleteEmptyLayer18(ActiveLayer);SetScope(SessionScope,next.Slot);
    }
    private void MergeLayer90()
    {
        Cancel();if(!byte.TryParse(Text90("merge-slot").Text,out byte destination))
            throw new ArgumentException("Enter an actual destination layer slot.");
        MergeSelectedLayer98(ActiveLayer,destination,false,null,null);
    }
    private static SurveyorNativeKuid ParseKey90(string text)
    {
        string value=text.Trim().Trim('<','>');if(value.StartsWith("kuid2:",StringComparison.OrdinalIgnoreCase))value=value[6..];
        else if(value.StartsWith("kuid:",StringComparison.OrdinalIgnoreCase))value=value[5..];
        string[] words=value.Split(':');
        if(words.Length is not(2 or 3)||!int.TryParse(words[0],out int user)||!uint.TryParse(words[1],out uint content)||
            (words.Length==3&&(!byte.TryParse(words[2],out byte version)||version>127)))
            throw new ArgumentException("Enter a real allocated kuid:user:content or kuid2:user:content:version.");
        if(user!=-2&&(user<=0||user>=0x1000000))throw new ArgumentException("Use the actual allocated original user identity, including offline user -2.");
        uint revision=words.Length==3?uint.Parse(words[2],System.Globalization.CultureInfo.InvariantCulture):0;
        return new(content,(unchecked((uint)user)&0x1ffffff)|(revision<<25));
    }
    public void SaveAsFromFields90()
    {
        Cancel();var registry=_localContent90??throw new InvalidOperationException("The actual local content registry is not bound.");
        var route=ParseKey90(Text90("route-key").Text);var profile=ParseKey90(Text90("profile-key").Text);
        LastRegistration90=_editor.LocalSaveAs19(registry,new(route.User,route,profile),Text90("route-name").Text,Text90("profile-name").Text);
        Status="Registered original-format content: "+LastRegistration90.Entry.Directory;
    }
    private void ApplyBrushFields90()
    {
        float Number(string field,string initial)
            =>float.TryParse(Text90(field,initial).Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float n)&&float.IsFinite(n)
                ?n:throw new ArgumentException("Finite numeric "+field+" required.");
        float radius=Number("radius","20"),strength=Number("strength","0.2"),water=Number("water","0");
        if(radius<=0||radius>80||strength<=0)throw new ArgumentException("Use brush radius0..80 and positive strength.");
        BrushRadius=radius;HeightStrength=strength;WaterHeight=water;
    }
    public IReadOnlyList<SurveyorS1Control> Layout(float width,float height)=>_legacyPanel93?LayoutCoreEditor90(width,height):LayoutOriginal93(width,height);
    private bool DispatchCorePointer90(float x,float y,SurveyorWorldRay ray,out bool handled)
    {
        _=DispatchAuthoringPointer93(ray,out handled);
        // An armed authoring tool owns a miss too: never let a failed marker
        // terrain hit fall through into the previously selected scenery tool.
        if(handled)return true;
        handled=true;
        if(Tool==SurveyorEditorTool.BoardSelect){PickDonorBoard20(ray);return true;}
        if(Tool==SurveyorEditorTool.Paint){BeginPaint18(ray);return true;}
        if(Tool is not(SurveyorEditorTool.TrackAdd or SurveyorEditorTool.TrackSelect or SurveyorEditorTool.TrackMove or
            SurveyorEditorTool.TrackDelete or SurveyorEditorTool.TrackStraighten or SurveyorEditorTool.TrackCurve or
            SurveyorEditorTool.TrackConnect or SurveyorEditorTool.TrackDisconnect))return false;
        // R20 binds one real graph/journal for BOTH original banks; active layer supplies allocation scope.
        if(Tool==SurveyorEditorTool.TrackAdd){TrackAddDown97f10(ray);return true;} // build97-fix10: drag from the chain end
        if(Tool==SurveyorEditorTool.TrackDelete){DeleteTrackAtRay18(ray);return true;}
        if(Tool is SurveyorEditorTool.TrackStraighten or SurveyorEditorTool.TrackCurve)
        {StraightenTrackAtRay18(ray,Tool==SurveyorEditorTool.TrackStraighten);return true;}
        var camera=_viewCamera90??throw new InvalidOperationException("No actual editor camera pointer context.");
        if(!OriginalMode93&&Tool==SurveyorEditorTool.TrackMove&&_trackPoint18 is not null)
        {MoveTrackPointAtRay18(ray);_trackPoint18=null;return true;}
        uint? picked = OriginalMode93
            ? PickPlacementKnot98(camera, _viewPixel90, _viewSize90)
            : _editor.PickTrackPoint20(camera, _viewPixel90, _viewSize90, 12);
        if(picked is not {} id){_trackPoint18=null;Status="No current native track point under the pointer.";return true;}
        _trackPoint18=id;Status="Selected native point "+id;
        if(Tool==SurveyorEditorTool.TrackMove)
            _trackMoveDown98=_viewPixel90;
            _splineMoveSamplePixel98=null;
        if(Tool==SurveyorEditorTool.TrackConnect)
        {
            if(_connectFirst90 is null){_connectFirst90=id;Status="Select the second native point.";}
            else{_connectSecond90=id;ReadConnectionPorts90();Status="Choose actual port sides and confirm connection.";}
        }
        if(Tool==SurveyorEditorTool.TrackDisconnect)
        {
            uint? stretch=PickSplineToolStretch98(ray);
            if(stretch is null)throw new InvalidOperationException("Select an actual endpoint and its visible stretch.");
            DisconnectSelectedTrack18(stretch.Value);
        }
        return true;
    }
    private void ReadConnectionPorts90()
    {
        _connectSides90.Clear();
        foreach(uint point in new[]{_connectFirst90!.Value,_connectSecond90!.Value})
        foreach(var port in _editor.PointPorts20(point))
        {if(port.Handle!=uint.MaxValue&&!_connectSides90.TryAdd(port.Handle,port.Side))throw new InvalidOperationException("These points already share a native stretch; do not collapse it into a self-loop.");}
    }
    private int BoardField20(string name)
    {
        if(!int.TryParse(Text90(name,"0").Text,System.Globalization.NumberStyles.Integer,System.Globalization.CultureInfo.InvariantCulture,out int value)||value<short.MinValue||value>short.MaxValue)
            throw new ArgumentException("Use an actual signed native board sector coordinate: "+name);
        return value;
    }
    private void PickDonorBoard20(SurveyorWorldRay ray)
    {
        var hit=Ground(ray)??throw new InvalidOperationException("Pick a currently rendered original terrain board.");
        foreach(var field in new[]{("board-source-x",hit.SectorX),("board-source-y",hit.SectorY)})
        {var editor=Text90(field.Item1);editor.ApplySourceKey(0x1f,0x82);editor.InsertText(field.Item2.ToString(System.Globalization.CultureInfo.InvariantCulture));}
        Status="Actual donor board "+hit.SectorX+","+hit.SectorY;
    }
    private IReadOnlyList<SurveyorS1Control> LayoutCoreEditor90(float width,float height)
    {
        _actions.Clear();if(!float.IsFinite(width)||!float.IsFinite(height)||width<1||height<1)return _controls=Array.Empty<SurveyorS1Control>();
        float scale=MathF.Min(width/1258,height/720),left=width-330*scale;_panelLeft=left;
        var controls=new List<SurveyorS1Control>();
        void Button(string id,string label,float x,float y,float w,Action action,bool enabled=true,bool selected=false)
        {controls.Add(new(id,label,x*scale,y*scale,w*scale,30*scale,enabled&&!_modal,selected));if(enabled&&!_modal)_actions[id]=()=>{EndTextEntry90();action();};}
        void Side(string id,string label,float y,Action action,bool enabled=true)=>Button(id,label,left/scale+8,y,310,action,enabled);
        void Field(string name,string label,float y,string initial="")
        {var text=Text90(name,initial);string shown=label+": "+text.DisplayText+(_textFocus90==name?" |":"");Button("editor-field:"+name,shown,left/scale+8,y,310,()=>_textFocus90=name);}
        Button("editor-undo","Undo",12,54,82,()=>{ClearTrackDraft90();Undo();},_editor.CanUndo);
        Button("editor-redo","Redo",102,54,82,()=>{ClearTrackDraft90();Redo();},_editor.CanRedo);
        Button("editor-cancel","Cancel stroke",192,54,130,()=>{Cancel();ClearTrackDraft90();});
        int tab=0;foreach(var panel in Enum.GetValues<Panel90>())
        {var captured=panel;Button("editor-panel:"+panel,panel.ToString(),12+tab++*116,92,110,()=>SelectPanel90(captured),true,_panel90==panel);}
        if(_editor.HasFault)
        {controls.Clear();_actions.Clear();Status=_editor.PublicationOrSourceFailure?.Message??"Editor source/publication failed.";Side("editor-repair",_editor.CanRetryPublication?"Retry real publication":"Reopen required",54,()=>_editor.RetryPublication(),_editor.CanRetryPublication);return _controls=controls.AsReadOnly();}
        void Scope(bool session){var rows=_editor.Layers(session?2:1);var layer=rows.FirstOrDefault(l=>(_editor.EffectiveLayerFlags(l.Slot)&6)==0)??rows.FirstOrDefault()??throw new InvalidOperationException("No actual layer in this bank.");SetScope(session,layer.Slot);ClearTrackDraft90();}
        Button("editor-route-scope","Route",left/scale+8,54,150,()=>Scope(false),_editor.AllowsRouteEditing,!SessionScope);
        Button("editor-session-scope","Session",left/scale+168,54,150,()=>Scope(true),_editor.AllowsSessionEditing,SessionScope);
        var tools=_panel90 switch{
            Panel90.Objects=>new[]{SurveyorEditorTool.Select,SurveyorEditorTool.Add,SurveyorEditorTool.Move,SurveyorEditorTool.Rotate,SurveyorEditorTool.Duplicate,SurveyorEditorTool.Delete},
            Panel90.Track=>new[]{SurveyorEditorTool.TrackAdd,SurveyorEditorTool.TrackSelect,SurveyorEditorTool.TrackMove,SurveyorEditorTool.TrackDelete,SurveyorEditorTool.TrackStraighten,SurveyorEditorTool.TrackCurve,SurveyorEditorTool.TrackConnect,SurveyorEditorTool.TrackDisconnect},
            Panel90.Ground=>new[]{SurveyorEditorTool.Raise,SurveyorEditorTool.Lower,SurveyorEditorTool.Water,SurveyorEditorTool.RemoveWater,SurveyorEditorTool.Paint},
            _=>Array.Empty<SurveyorEditorTool>()};
        int index=0;foreach(var tool in tools){var captured=tool;Button("editor-tool-"+tool,tool.ToString(),left/scale+8+(index%2)*158,138+(index/2)*34,152,()=>{ClearTrackDraft90();SetTool(captured);},_panel90!=Panel90.Ground||_editor.AllowsTerrainEditing&&!SessionScope,Tool==tool);index++;}
        if(_panel90 is Panel90.Objects or Panel90.Track or Panel90.Ground)
        {
            Field("search","Filter",288);
            var palette=_panel90==Panel90.Objects?_editor.Palette.Select(a=>(Key:a.Key,Name:a.Name)).ToArray():
                (_panel90==Panel90.Track?_editor.TrackPalette18:_editor.GroundPalette18).Select(k=>(Key:k,Name:k.ToString())).ToArray();
            palette=palette.Where(a=>a.Name.Contains(Search,StringComparison.OrdinalIgnoreCase)||a.Key.ToString().Contains(Search,StringComparison.OrdinalIgnoreCase)).ToArray();
            int pages=Math.Max(1,(palette.Length+7)/8);_assetPage90=Math.Clamp(_assetPage90,0,pages-1);
            for(int i=0;i<8&&_assetPage90*8+i<palette.Length;i++){var asset=palette[_assetPage90*8+i];Side("editor-asset:"+asset.Key,asset.Name,326+i*34,()=>{if(_panel90==Panel90.Objects)SelectAsset(asset.Key);else if(_panel90==Panel90.Track)SelectTrackAsset18(asset.Key);else SelectPaintAsset18(asset.Key);});}
            Button("editor-asset-prev","Previous",left/scale+8,604,150,()=>_assetPage90--,_assetPage90>0);Button("editor-asset-next","Next",left/scale+168,604,150,()=>_assetPage90++,_assetPage90+1<pages);
        }
        if(_panel90==Panel90.Track)
        {
            Button("editor-track-start-side","Start side "+_startSide90,12,138,150,()=>_startSide90=(byte)(1-_startSide90));
            Button("editor-track-end-side","End side "+_endSide90,170,138,150,()=>_endSide90=(byte)(1-_endSide90));
            Button("editor-track-finish","Finish chain",328,138,150,()=>_trackStart18=null);
            Button("editor-track-delete-point","Delete selected point / owning assemblies",12,384,440,()=>{_editor.DeleteTrackPoint20(_trackPoint18!.Value,true,true,ActiveLayer);ClearTrackDraft90();},_trackPoint18.HasValue);
            int row=0;foreach(var port in _connectSides90.ToArray()){uint handle=port.Key;Button("editor-port:"+handle,"Port "+handle+" side "+port.Value,12,178+row++*34,260,()=>_connectSides90[handle]=_connectSides90[handle]==0?(byte)1:(byte)0);}
            Button("editor-track-connect","Connect selected points",12,340,260,()=>{_editor.ConnectTrackPoints20(_connectFirst90!.Value,_connectSecond90!.Value,_connectSides90,ActiveLayer);ClearTrackDraft90();},_connectFirst90.HasValue&&_connectSecond90.HasValue);
        }
        if(_panel90==Panel90.Ground)
        {Field("radius","Brush radius",646,"20");Field("strength","Height strength",680,"0.2");Button("editor-brush-apply","Apply brush values",12,138,220,ApplyBrushFields90);Field("water","Water height",250,"0");}
        if(_panel90==Panel90.Boards)
        {
            Field("board-source-x","Source board X",138,"0");Field("board-source-y","Source board Y",172,"0");
            Field("board-destination-x","Destination board X",206,"0");Field("board-destination-y","Destination board Y",240,"0");
            Side("editor-board-pick","Pick actual donor board",278,()=>SetTool(SurveyorEditorTool.BoardSelect),_editor.AllowsTerrainEditing&&!SessionScope);
            Side("editor-board-copy","Duplicate donor board",312,()=>_editor.DuplicateBoard20(BoardField20("board-source-x"),BoardField20("board-source-y"),BoardField20("board-destination-x"),BoardField20("board-destination-y"),ActiveLayer),_editor.AllowsTerrainEditing&&!SessionScope);
            Side("editor-board-remove","Remove unused source board",346,()=>_editor.RemoveBoard20(BoardField20("board-source-x"),BoardField20("board-source-y"),ActiveLayer),_editor.AllowsTerrainEditing&&!SessionScope);
        }
        if(_panel90==Panel90.Layers)
        {
            Button("editor-selection-layer","Move selected object to this layer",12,138,360,()=>MoveSelectionToLayer(ActiveLayer),Selection is not null);
            Field("layer-name","Layer name",138,"New layer");Side("editor-layer-create","Create layer",176,NewLayer90);
            Side("editor-layer-rename","Rename selected",210,()=>_editor.RenameLayer(ActiveLayer,LayerName90()));
            Button("editor-layer-up","Up",left/scale+8,244,150,()=>ReorderLayer90(-1));Button("editor-layer-down","Down",left/scale+168,244,150,()=>ReorderLayer90(1));
            Side("editor-layer-delete","Remove empty layer",278,DeleteLayer90);Field("merge-slot","Merge into slot",314);Side("editor-layer-merge","Merge selected layer",348,MergeLayer90);
            var layers=_editor.Layers(SessionScope?2:1);int pages=Math.Max(1,(layers.Count+5)/6);_layerPage90=Math.Clamp(_layerPage90,0,pages-1);
            for(int i=0;i<6&&_layerPage90*6+i<layers.Count;i++){var layer=layers[_layerPage90*6+i];string name=Encoding.UTF8.GetString(layer.NameBytes).TrimEnd('\0');float y=390+i*34;Button("editor-layer:"+layer.Slot,layer.Slot+" "+name,left/scale+8,y,180,()=>SetScope(SessionScope,layer.Slot),true,ActiveLayer==layer.Slot);Button("editor-layer-visible:"+layer.Slot,"View",left/scale+192,y,58,()=>_editor.ToggleEffectiveLayerVisibility28(layer.Slot));Button("editor-layer-lock:"+layer.Slot,"Lock",left/scale+254,y,64,()=>_editor.SetLayerLocked(layer.Slot,(_editor.EffectiveLayerFlags(layer.Slot)&2)==0));}
            Button("editor-layer-prev","Previous",left/scale+8,610,150,()=>_layerPage90--,_layerPage90>0);Button("editor-layer-next","Next",left/scale+168,610,150,()=>_layerPage90++,_layerPage90+1<pages);
        }
        if(_panel90==Panel90.Files)
        {
            Field("route-name","Route name",138);Field("profile-name","Session name",172);Field("route-key","Allocated map KUID",206);Field("profile-key","Allocated profile KUID",240);
            Side("editor-save-as","Save As / register",280,SaveAsFromFields90,_localContent90 is not null);
            Field("output-directory","Fresh bundle directory",330);Side("editor-save-directory","Save original bundle",366,()=>{var receipt=SaveNewDirectory(Text90("output-directory").Text);Status="Original bundle written: "+receipt.Destination;});
            Field("open-directory","Existing original bundle",414);
            Side("editor-open-directory","Open original bundle",450,()=>RequestedOpenBundle90=Text90("open-directory").Text);
            int savedRow=0;
            if(_localContent90 is{}registry)foreach(var entry in registry.Entries.Take(4))
            {var saved=entry;Side("editor-open-registered:"+entry.Profile,entry.Name,492+savedRow++*34,()=>RequestedOpenBundle90=registry.Resolve(saved.Profile).Entry.Directory);}
        }
        AppendRecoveryControls93(controls,width,height);
        AppendAuthoringPresentation93(controls,width,height);
        AppendNativeTrainControls93(controls,width,height);
        foreach(var control93 in controls)
            if(control93.Id.StartsWith("editor-authoring93-page-",StringComparison.Ordinal))_panelLeft=MathF.Min(_panelLeft,control93.X);
        return _controls=controls.AsReadOnly();
    }
}
#endif
