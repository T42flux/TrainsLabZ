#if TRAINZLAB_SURVEYOR_90S1
using System.Text;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal readonly record struct SurveyorContextDispatch98(int SplineMode,bool JunctionWorldFlag,bool ConsistEndSceneFlag)
{
    internal static int Group(string? command)=>command switch
    {
        "M_TP"=>1, "M_PT"=>2, "M_OB"=>3, "M_TK"=>4,
        "M_TL"=>5, "M_WO"=>6, "M_LY"=>7, "M_TN"=>8,
        _=>0
    };
    internal static int ObjectTool(bool spline)=>spline?0x27:0x26;
    internal static int TrackTool(int mode)=>mode switch {0=>0x4b,1=>0x4a,2=>0x4c,_=>0};
    // 0x46fbd0..0x46fcf8 writes UI+0x2e0, World+0x491, and Scene+0x5d.
    internal static SurveyorContextDispatch98 Evaluate(bool filtered,int group,int objectTool,int trackTool)
    {
        if(!filtered)return new(3,true,true);
        int spline=group==3&&objectTool==0x27?1:group==4&&trackTool==0x4b?2:0;
        return new(spline,group==4&&trackTool==0x4a,group==8);
    }
}

/// <summary>One painted piece of the original Surveyor layout, in UI pixels.
/// Kind: panel, image, text, textc (centred), rect, list.</summary>
public sealed record SurveyorOriginalVisual93(string Kind,float X,float Y,float W,float H,string? Image,string Text,bool On,bool Enabled,float Angle,uint Rgba);

/// <summary>build93 Surveyor layout rebuild: the original mobile tool panels
/// (Data.ja Surveyor/Groups.txt, generated into SurveyorOriginalLayout93) with
/// the original art and labels. Every original command maps onto the existing
/// real editor action; commands the port does not implement are shown disabled
/// (never faked). Files, baseboards and session authoring stay reachable as the
/// port's legacy panels from the Main menu.</summary>
public sealed partial class SurveyorEditorDesktop
{
    private delegate void Visual93(string kind,float x,float y,float w,float h,string? image=null,string text="",bool on=false,bool enabled=true,float angle=0,uint rgba=0xffffffff);
    private delegate void Hit93(string id,float x,float y,float w,float h,Action? action,bool enabled=true,bool on=false);
    private bool _legacyPanel93;
    private int _group93=-1;              // index into SurveyorOriginalLayout93.Groups, -1 = all tabs closed
    private bool _advanced93;
    private int _listScroll93;
    private bool _trainConsistMode93=false; // build97-fix10: original opens in traincar (single vehicle) mode
    private sealed record DialDrag98(SurveyorOriginalElement93 Element, float CenterX, float CenterY,
        float DeadX, float DeadY, float[] Profile)
    {
        public float Angle { get; set; }
    }
    private DialDrag98? _dialDrag93;
    internal (float X, float Y, float Radians)? HeldDialFeedback98 { get; private set; }
    private readonly List<SurveyorOriginalVisual93> _visuals93=new();
    public float UiDensity93 {get;set;}=1;
    public bool OriginalMode93=>!_legacyPanel93;

    private int ContextGroup98=>SurveyorContextDispatch98.Group(ActiveGroup93?.Com);
    private int ContextTrackTool98=>SurveyorContextDispatch98.TrackTool(TrackMode96);
    internal SurveyorContextDispatch98 ContextHelperFlags98=>SurveyorContextDispatch98.Evaluate(
        Preferences93.Values.LimitContextualInformation,ContextGroup98,
        SurveyorContextDispatch98.ObjectTool(SplineMode96),ContextTrackTool98);
    internal bool JunctionHelpersVisible98=>!OriginalMode93||ContextHelperFlags98.JunctionWorldFlag;
    // Scene+0x5c is set by 0x46fba8/0x470748 before the contextual preference.
    internal bool TrackmarkNamesVisible98=>OriginalMode93&&ContextGroup98==4&&ContextTrackTool98==0x4c;
    internal bool ConsistEndHelpersVisible98 =>
        OriginalMode93 && ActiveGroup93?.Com == "M_TN" && _tool96 is "XROT" or "XRHD";

    private float _trackmarkFade98;
    private double _trackmarkClock98 = -1;
    internal float AdvanceTrackmarkNames98(double now)
    {
        float elapsed = _trackmarkClock98 < 0 ? 0 : (float)Math.Clamp(now - _trackmarkClock98, 0, .2);
        _trackmarkClock98 = now;
        // 0x4d9260 advances the helper by three alpha units per second in either direction.
        float step = (TrackmarkNamesVisible98 ? elapsed : -elapsed) * JunctionOverlay.FadeRate97f9;
        return _trackmarkFade98 = Math.Clamp(_trackmarkFade98 + step, 0, 1);
    }

    [Flags]
    internal enum SplineHelpers98 { None = 0, Objects = 1, Track = 2, All = Objects | Track }

    internal SplineHelpers98 VisibleSplineHelpers98
    {
        get
        {
            if (_authoringOpen93) return SplineHelpers98.None;
            if (!OriginalMode93) return SplineControlsActive93 ? SplineHelpers98.All : SplineHelpers98.None;
            return (SplineHelpers98)ContextHelperFlags98.SplineMode;
        }
    }
    public IReadOnlyList<SurveyorOriginalVisual93> OriginalVisuals93=>_visuals93;
    public float OriginalPanelLeft93 {get;private set;}
    public string LegacyPanelTitle93=>_authoringOpen93?"Session / route properties":_panel90.ToString();

    public void OpenLegacyPanel93(string panel)
    {
        Cancel();EndTextEntry90();ClearTrackDraft90();
        _authoringOpen93=false;
        _panel90=panel switch{"Files"=>Panel90.Files,"Boards"=>Panel90.Boards,"Layers"=>Panel90.Layers,"Trains"=>Panel90.Trains,"Track"=>Panel90.Track,_=>Panel90.Objects};
        if(panel=="Authoring")_authoringOpen93=true;
        _legacyPanel93=true;
    }
    public void CloseLegacyPanel93(){Cancel();EndTextEntry90();_authoringOpen93=false;_legacyPanel93=false;SelectGroup93(_group93);}
    internal bool KeywordPane98 { get; private set; }
    internal void ToggleKeywordPane98()
    {
        EndTextEntry90();
        if (KeywordPane98)
        {
            RememberAdvancedFilter98();
            _filterMenu98 = null;
            _filterNaming98 = _filterReplacePrompt98 = false;
            CancelAdvancedFilterPointer98();
        }
        else SeedAdvancedFilters98();
        KeywordPane98 = !KeywordPane98;
    }


    private static readonly SurveyorOriginalGroup93[] Groups93=SurveyorOriginalLayout93.Groups;
    private SurveyorOriginalGroup93? ActiveGroup93=>_group93>=0&&_group93<Groups93.Length?Groups93[_group93]:null;
    internal (int Group, int TrackMode, bool SplineMode, bool LegacyPanel) PointerLayoutOwner98
        => (_group93, TrackMode96, SplineMode96, _legacyPanel93);
    private void SelectGroup93(int index)
    {
        ChangeDrawer98(index);
        Cancel();EndTextEntry90();ClearTrackDraft90();_listScroll93=0;
        ClearTool96(); // build97-fix10: a group opens with its own tool only (original "Tools" title)
        if(index<0||index>=Groups93.Length){_group93=-1;Tool=SurveyorEditorTool.None;return;}
        _group93=index;var group=Groups93[index];
        _panel90=group.Com switch{"M_TP"=>Panel90.Ground,"M_PT"=>Panel90.Ground,"M_OB"=>Panel90.Objects,"M_TK"=>Panel90.Track,"M_LY"=>Panel90.Layers,"M_TN"=>Panel90.Trains,_=>Panel90.Boards};
        _authoringOpen93=false;
        // A group opens on its original first tool.
        switch(group.Com)
        {
            case "M_TP":SetTool(TerrainAllowed93 ? SurveyorEditorTool.Raise : SurveyorEditorTool.None);break;
            case "M_PT":SetTool(TerrainAllowed93 ? SurveyorEditorTool.Paint : SurveyorEditorTool.None);break;
            case "M_OB":SetTool(SplineMode96?SurveyorEditorTool.TrackAdd:SurveyorEditorTool.Add);break; // build97-fix10: keep the mode
            case "M_TK":if(TrackMode96==0)SetTool(SurveyorEditorTool.TrackAdd);else SelectTool96("TPLC");break;
            case "M_TN":SetTool(SurveyorEditorTool.Select);ArmTrainAdd97f5();break; // build97-fix5: original opens on "Add train"
            default:SetTool(SurveyorEditorTool.Select);break;
        }
    }
    private bool TerrainAllowed93=>_editor.AllowsTerrainEditing&&!SessionScope;

    // ---- original command -> real editor action --------------------------------------------
    private (Action? Run,bool Enabled,bool On) Command93(string com)
    {
        (Action?,bool,bool) T93(SurveyorEditorTool tool,bool allowed=true)
        {
            bool selected = Tool == tool && _tool96 is null;
            return (() =>
            {
                if (Tool == tool && _tool96 is null) DeactivateWorldTool98();
                else { ClearTrackDraft90(); SetTool(tool); }
            }, allowed, selected);
        }
        bool terrain=TerrainAllowed93;
        // build96: Objects in spline mode use the spline (track graph) tools.
        if(SplineMode96&&com is "OADD" or "OMOV" or "ODEL" or "OGET")return com switch{"OADD"=>T93(SurveyorEditorTool.TrackAdd),"OMOV"=>T93(SurveyorEditorTool.TrackMove),"ODEL"=>T93(SurveyorEditorTool.TrackDelete),_=>T93(SurveyorEditorTool.TrackSelect)};
        switch(com)
        {
            case "HTUP":return T93(SurveyorEditorTool.Raise,terrain);
            case "HTDN":return T93(SurveyorEditorTool.Lower,terrain);
            case "WADD":return T93(SurveyorEditorTool.Water,terrain);
            case "WDEL":return T93(SurveyorEditorTool.RemoveWater,terrain);
            case "OADD":return T93(SurveyorEditorTool.Add);
            case "OMOV":return T93(SurveyorEditorTool.Move);
            case "OROT":return T93(SurveyorEditorTool.Rotate);
            case "ODEL":return T93(SurveyorEditorTool.Delete);
            case "OGET":return T93(SurveyorEditorTool.Select);
            case "COPY":return (TogglePasteMode98,true,_tool96=="COPY"||_tool96 is null&&Tool==SurveyorEditorTool.Duplicate);
            case "TROT":return TrackMode96 != 0 ? Tool96Command("TracksideRotate") : T93(SurveyorEditorTool.Rotate);
            case "TADD":return TrackMode96 != 0 ? Tool96Command("TPLC") : T93(SurveyorEditorTool.TrackAdd);
            case "TMOV":return TrackMode96 != 0 ? Tool96Command("TracksideMove") : T93(SurveyorEditorTool.TrackMove);
            case "TDEL":return TrackMode96 != 0 ? Tool96Command("TracksideDelete") : T93(SurveyorEditorTool.TrackDelete);
            case "TGET":return TrackMode96 != 0 ? Tool96Command("TracksideGet") : T93(SurveyorEditorTool.TrackSelect);
            case "STRA":return T93(SurveyorEditorTool.TrackStraighten);
            case "LADD":return (()=>{if(OpenDialog96 is{}open96)open96("DlgAddLayer",null);else NewLayer90();},true,false);
            case "LDEL":return (()=>{if(OpenDialog96 is{}open96)open96("DlgDeleteLayer",null);else DeleteLayer90();},true,false);
            case "LMRG":return (MergeActiveLayer96,true,false);
            case "XOBJ":return (()=>SetTrainMode98(false),true,!_trainConsistMode93);
            case "XCON":return (()=>SetTrainMode98(true),true,_trainConsistMode93);
            case "XADD":return (() =>
                {
                    if (_trainPlacementArmed93 && !_trainMove93) DeactivateWorldTool98();
                    else SelectTrainAdd98();
                }, _trainConsistMode93 ? HasConsistTemplate98 : _trainStock93.HasValue,
                _trainPlacementArmed93 && !_trainMove93);
            case "XMOV":case "XDEL":case "XRHD":return Tool96Command(com,true);
            default:return Command96(com);
        }
    }
    // Tool names the original title strip shows (native names; no tooltip string exists).
    private static string ToolTitle93(string com)=>com switch
    {
        "OADD"=>"Add object","OMOV"=>"Move object","OROT"=>"Rotate object","ODEL"=>"Delete object","OGET"=>"Get object",
        "TADD"=>"Add track","TMOV"=>"Move track","TROT"=>"Rotate object","TDEL"=>"Delete track","TGET"=>"Get track","STRA"=>"Straighten track",
        "COPY"=>"Paste mode","XADD"=>"Add train","XMOV"=>"Move train","XROT"=>"Rotate train","XDEL"=>"Delete train","XRHD"=>"Change heading",
        "LADD"=>"Add layer","LDEL"=>"Delete layer","LMRG"=>"Merge layers",_=>ToolTitle96(com)
    };
    internal void MergeSelectedLayer98(byte source, byte target, bool confirmed, byte[]? routeDefault, byte[]? sessionDefault)
    {
        if (source != ActiveLayer) throw new InvalidOperationException("The selected layer changed.");
        Cancel();
        byte destination = _editor.MergeLayerBanks98(source, target, confirmed, routeDefault, sessionDefault);
        SetScope(destination >= 128, destination);
    }
    private float DialValue93(string com)=>com switch{"CURS"=>BrushRadius,"HEIG"=>HeightStrength,_=>DialValue96(com)};
    private bool DialSupported93(string com)=>com is "CURS" or "HEIG"&&TerrainAllowed93||DialSupported96(com);
    private void SetDial93(string com,float value)
    {
        if(com=="CURS")BrushRadius=Math.Clamp(value,5,80);
        else if(com=="HEIG")HeightStrength=Math.Clamp(value,.01f,5);
        else SetDial96(com,value);
    }
    private float NumberValue93(string com)=>com switch{"WTHT"=>WaterHeight,_=>NumberValue96(com)};

    // ---- layout -----------------------------------------------------------------------------
    private IReadOnlyList<SurveyorS1Control> LayoutOriginal93(float width,float height)
    {
        bool dialPaint = _sampleDialPaint365;
        _sampleDialPaint365 = false;
        HeldDialFeedback98 = null;
        _actions.Clear();_visuals93.Clear();PreviewBox97f11=null;_drawerVisualRange98=default;
        if(!float.IsFinite(width)||!float.IsFinite(height)||width<1||height<1)return _controls=Array.Empty<SurveyorS1Control>();
        float originalDensity=UiDensity93>0?UiDensity93:1;
        float d=originalDensity;
        var group = ActiveGroup93;
        bool hasAdvanced = group is { AdvancedY: > 0 };
        bool advancedAvailable = hasAdvanced && AdvancedAvailable97f10(group!);
        float advancedHeight = advancedAvailable && (_advanced93 || _advancedPhase350 > 0)
            ? AdvancedFrameHeight98(group!) : 0;
        if (advancedHeight > 0)
        {
            float tabExtent = 8 + 64 * Groups93.Length;
            float panelExtent = MathF.Max(tabExtent, group!.H + advancedHeight);
            d = MathF.Min(d, (height - 36 * originalDensity) / panelExtent);
        }
        d=MathF.Max(d, .05f);
        UiDensity93=d;
        float wu=width/d,hu=height/d;
        var controls=new List<SurveyorS1Control>();
        float? hitFloor350 = null;
        _scrollAreas97f11.Clear();
        BeginAdvancedFilterLayout98(d);
        void Visual(string kind,float x,float y,float w,float h,string? image=null,string text="",bool on=false,bool enabled=true,float angle=0,uint rgba=0xffffffff)
            =>_visuals93.Add(new(kind,x*d,y*d,w*d,h*d,image,text,on,enabled,angle,rgba));
        void Hit(string id,float x,float y,float w,float h,Action? action,bool enabled=true,bool on=false)
        {
            if (hitFloor350 is { } floor && y < floor)
            {
                h -= floor - y;
                y = floor;
                if (h <= 0) return;
            }
            controls.Add(new(id,"",x*d,y*d,w*d,h*d,enabled&&!_modal,on));
            if(action is not null&&enabled&&!_modal)_actions[id]=()=>{EndTextEntry90();action();};
        }
        if(_editor.HasFault)
        {
            Status=_editor.PublicationOrSourceFailure?.Message??"Editor source/publication failed.";
            Visual("panel",wu/2-160,hu/2-40,320,80);
            Visual("textc",wu/2-160,hu/2-30,320,20,null,_editor.CanRetryPublication?"Retry real publication":"Reopen required");
            Hit("editor-repair",wu/2-160,hu/2-40,320,80,()=>_editor.RetryPublication(),_editor.CanRetryPublication);
            OriginalPanelLeft93=0;_panelLeft=0;return _controls=controls.AsReadOnly();
        }
        // Right-edge tab strip (original taby 44, 64-unit tabs). build97-fix11: the original anchors the group's right
        // edge at the screen edge and its top at the group pos y 36; the tabs are drawn (and hit) over the panel's right
        // 32 units, the open group's tab just left of the panel (measured on the 3200x1440 reference captures).
        float tabX=wu-32,panelTop=36*originalDensity/d,tabTop=panelTop+8;
        LayoutClosingDrawer98();
        int firstDrawerVisual = _visuals93.Count;
        float panelLeft=group is null?tabX:wu-group.W+_drawerOffset98;
        void Tabs97f11()
        {
            for(int i=0;i<Groups93.Length;i++)
            {
                int index=i;var g=Groups93[i];bool active=i==_group93;
                float x=DrawerTabLeft98(i,active,panelLeft,tabX,d),y=tabTop+i*64;
                Visual("image",x,y,32,64,g.Tab,"",active);
                Hit("sv93-tab:"+g.Com,x,y,32,64,()=>
                {
                    if (_group93 == index) PointerUp();
                    SelectGroup93(_group93 == index ? -1 : index);
                });
            }
        }
        OriginalPanelLeft93=panelLeft*d;_panelLeft=panelLeft*d;
        if(group is null){LayoutAdvancedFilter98(Visual,Hit,wu,hu,panelTop);Tabs97f11();return _controls=controls.AsReadOnly();}
        _layoutHu97f10 = hu;
        float bodyHeight = MathF.Max(group.H, PanelBottom94(group, hu));
        Visual("panel", panelLeft, panelTop, group.W, bodyHeight);
        Hit("sv93-panel-block", panelLeft, panelTop, group.W, bodyHeight, null);
        float advancedFloor350 = panelTop + bodyHeight - 1;
        float advancedVisible350 = advancedHeight * _advancedPhase350;
        float advancedTop350 = advancedFloor350 - (advancedHeight - advancedVisible350);
        if (advancedVisible350 > 0)
        {
            Visual("list-clip", panelLeft, advancedFloor350, group.W, advancedVisible350);
            Visual("panel", panelLeft, advancedTop350, group.W, advancedHeight);
            Visual("list-clip-end", 0, 0, 0, 0);
            Hit("sv93-advanced-panel-block", panelLeft, advancedFloor350, group.W, advancedVisible350, null);
        }
        // Title strip: "<Group> - <current tool>" on the original black title art.
        var toolElement=group.Elements.FirstOrDefault(e=>e.Section==0&&e.Kind=="radio"&&Command93(e.Com).On&&!e.Toggle&&!ElementHidden96(e)&&e.Com is not("MOBJ" or "MSPL" or "TSPL" or "TOBJ" or "TMMD" or "XOBJ" or "XCON" or "PHAB" or "PHEM")); // build97-fix10: toggles/paste modes are options
        string tool=_tool96 is{}active96?ToolTitle96(active96):toolElement is null?"":toolElement.Tip.Length>0?toolElement.Tip:ToolTitle93(toolElement.Com);
        if (_tool96 == "XMOV") tool = _trainConsistMode93 ? "Move consist" : "Move train";
        if(SplineMode96&&group.Com=="M_OB"&&tool.EndsWith(" object",StringComparison.Ordinal))tool=tool[..^" object".Length]+" spline"; // build97-fix10: "Add spline"
        if(_tool96=="TPLC")tool="Add object"; // build97-fix10: original trackside title
        if(_tool96=="TracksideMove")tool="Move object";
        if(_tool96=="TracksideRotate")tool="Rotate object";
        if(_tool96=="TracksideDelete")tool="Delete object";
        if(_tool96=="TracksideGet")tool="Get object";
        if(group.Com=="M_TN"&&tool.Length==0&&_tool96 is null)tool="Add train"; // Build 98: original title on opening
        // build97-fix11: the original 16-unit title art (texturefile 7, title_*_16.tga) centred on the label box 12,5,120,20.
        string titleArt = group.Com is "M_TL" or "M_LY"
            ? "profile-rules/surveyor-title-tools-16.png" : "hud_sv93_title_topology.png";
        Visual("image",panelLeft+8,panelTop+7,group.W-16,16,titleArt);
        Visual("text",panelLeft+12,panelTop+5,group.W-24,20,null,tool.Length>0?group.Label+" - "+tool:group.Label);
        // Build 98 (Claude, 1 Dec): the original numeric value fields draw the background-well skin 4 units outside
        // the field, behind the Get/Use buttons beside them (Groups.txt: "Insert after get and set to ensure it's
        // behind"). Measured: Topology TOHT on Screenshot_2026-10-20-20-19-01-932 spans y 513-569 px around its
        // 522-560 px field at 2.4 px per unit; the well's ends are under the buttons.
        foreach(var e in group.Elements)
        {
            if(e.Kind!="droplist"||!NumericDroplist96(e.Com)||ElementHidden96(e)||_textFocus90=="value96:"+e.Com)continue;
            bool advancedWell=e.Section>0;
            if(advancedWell&&advancedVisible350<=0)continue;
            if(advancedWell)Visual("list-clip",panelLeft,advancedFloor350,group.W,advancedVisible350);
            Visual("well98",panelLeft+e.X-4,(advancedWell?advancedTop350:panelTop)+ElementY94(group,e,hu)-4,e.W+8,e.H+8);
            if(advancedWell)Visual("list-clip-end",0,0,0,0);
        }
        foreach(var e in group.Elements)
        {
            bool advancedEntry = e.Section > 0;
            if (advancedEntry && advancedVisible350 <= 0) continue;
            if(ElementHidden96(e))continue;
            if (advancedEntry)
            {
                hitFloor350 = advancedFloor350;
                Visual("list-clip", panelLeft, advancedFloor350, group.W, advancedVisible350);
            }
            float ox = panelLeft, oy = advancedEntry ? advancedTop350 : panelTop;
            float x=ox+e.X,y=oy+ElementY94(group,e,hu);
            switch(e.Kind)
            {
                case "radio":
                case "button":
                {
                    if(e.W<=0||e.H<=0)break;
                    var c=Command93(e.Com);
                    string id = "sv93:"+e.Com+":"+e.X+","+e.Y;
                    if (e.Com is "GSRC" or "OSRC" or "TSRC" or "XSRC")
                        Visual("sv98-filter-indicator", x, y, e.W, e.H, e.Off, id, c.On, c.Enabled);
                    else if (e.Kind == "radio" && e.Off is not null && e.On is not null)
                        Visual("sv98-radio", x, y, e.W, e.H, e.Off + "|" + e.On, id, c.On, c.Enabled);
                    else if (e.Kind == "radio" && !c.Enabled)
                        Visual("disabled-radio", x, y, e.W, e.H, e.Off, e.Label, false, false);
                    else
                        Visual("image", x, y, e.W, e.H, c.On && e.On is not null ? e.On : e.Off, e.Label, c.On, c.Enabled);
                    if(e.Kind=="button"&&e.Label.Length>0)Visual("textc",x,y+e.H/2-8,e.W,16,null,e.Label,false,c.Enabled);
                    Hit(id,x,y,e.W,e.H,c.Run,c.Enabled,c.On);
                    break;
                }
                case "dial":
                {
                    bool supported=DialSupported93(e.Com);var p=e.Dial;
                    float value=DialValue93(e.Com),min=p?.Length>3?p[2]:0,max=p?.Length>3?p[3]:1;
                    float t=max>min?Math.Clamp((value-min)/(max-min),0,1):0,a0=p?.Length>1?p[0]:.1f,a1=p?.Length>1?p[1]:.9f;
                    bool originalGroup = e.Off == "hud_sv93_dial_knob.png";
                    bool compass = e.Off == "hud_sv93_compass_dial.png";
                    float sweep = originalGroup || compass ? 6.28f : MathF.Tau;
                    float dial = a0 + (a1 - a0) * t;
                    bool hasMarks = originalGroup && e.Marks is { Length: >= 4 } && e.Marks[0] > 0 && max > min;
                    var dialFrame = hasMarks ? SurveyorMarkedDial365(e, dial, dialPaint) : new SurveyorMarkedDialFrame365(dial, dial);
                    // The pointer receiver's zero phase faces the bottom edge.
                    float angle = MathF.PI + dialFrame.KnobPhase * sweep;
                    if (originalGroup) Visual("image", x, y, e.W, e.H, "sv97dial:surround", "", false, supported);
                    if (compass) Visual("image", x, y, e.W, e.H, e.Off, "", false, supported);
                    // -1:6249 supplies a fixed face (layer 1) and the
                    // actual rotating needle (layer 0) in its texture-group.
                    Visual("rotimage", x, y, e.W, e.H,
                        compass ? "sv97dial:compass-needle" : originalGroup ? "sv97dial:knob" : e.Off,
                        "", false, supported, angle);
                    if (originalGroup) Visual("image", x, y, e.W, e.H, "sv97dial:shine", "", false, supported);
                    if (hasMarks && e.Marks is { } marks)
                    {
                        // ANG1 IDial::Draw 0x68bcd0. Marks use their authored
                        // outer radius and rotate their entire rectangular quad.
                        float cx = x + e.W / 2, cy = y + e.H / 2;
                        float radius = marks[1] - marks[3] / 2;
                        for (float mv = min; mv <= max; mv += marks[0])
                        {
                            float mark = a0 + ((mv - min) / (max - min)) * (a1 - a0);
                            float rotation = mark * 6.28f;
                            bool lit = dialFrame.Lights(mark);
                            Visual("rotimage", cx - MathF.Sin(rotation) * radius - marks[2] / 2,
                                cy + MathF.Cos(rotation) * radius - marks[3] / 2, marks[2], marks[3],
                                lit ? "sv97dial:mark-on" : "sv97dial:mark-off", "", lit, supported, rotation);
                        }
                    }
                    if (originalGroup) Visual("rotimage", x, y, e.W, e.H, "sv97dial:notch", "", false, supported, angle);
                    if (supported && !_modal && ReferenceEquals(_dialDrag93?.Element, e))
                        HeldDialFeedback98 = ((x + e.W / 2) * d, (y + e.H / 2) * d, angle);
                    string id="sv93-dial:"+e.Com;
                    controls.Add(new(id,"",x*d,y*d,e.W*d,e.H*d,supported&&!_modal,false));
                    if (supported && !_modal && p is { Length: >= 5 } profile)
                        _actions[id] = () =>
                        {
                            _dialDrag93 = new(e, (x + e.W / 2) * d, (y + e.H / 2) * d,
                                e.W * d / 6, e.H * d / 6, profile) { Angle = dial };
                            MoveSurveyorDial98(_pointerX97f11, _pointerY97f11, held: false);
                        };
                    break;
                }
                case "frame" when group.Com == "M_PT":
                    // The original 50-unit current-texture frame is a dark well.
                    // Fill sampled at its center in Paint capture IMG_20261020_203125.
                    Visual("rect", x, y, e.W, e.H, null, "", false, true, 0, 0x1a2832ffu);
                    if (_paintAsset18 is { } current && ThumbnailAvailable94?.Invoke("sv94g:" + current) == true)
                        Visual("image", x + 5, y + 5, e.W - 10, e.H - 10, "sv94g:" + current);
                    break;
                case "frame":
                    {uint fc=0xa8a8a8ffu;Visual("rect",x,y,e.W,1.5f,null,"",false,true,0,fc);Visual("rect",x,y+e.H-1.5f,e.W,1.5f,null,"",false,true,0,fc);Visual("rect",x,y,1.5f,e.H,null,"",false,true,0,fc);Visual("rect",x+e.W-1.5f,y,1.5f,e.H,null,"",false,true,0,fc);}
                    break;
                case "displacement-preview":
                    if (CurrentDisplacement96?.Original98 is not null)
                        Visual("displacement-preview", x, y, e.W, e.H);
                    break;
                case "static":
                    if(e.Label.Length>0)Visual("labelc98",x,y,e.W,e.H,null,e.Label,false,true,0,group.Com=="M_TP"&&e.X==50f&&e.Y==260f?FieldYellow97f10:0xffffffffu); // build97-fix10; Build 98: unclipped original static
                    break;
                case "droplist":
                    if(e.Com is "OBJS" or "TRKS" or "TXTF" or "XLST")LayoutAssetList93(e,x,y,new Visual93(Visual),new Hit93(Hit));
                    else if(LayoutCycleList96(e,x,y,new Visual93(Visual),new Hit93(Hit))){}
                    else
                    {
                        bool value=NumericDroplist96(e.Com);
                        if(_textFocus90=="value96:"+e.Com)Visual("rect",x,y,e.W,e.H,null,"",false,true,0,0x2b5a6effu);else if(!value)Well97f10(new Visual93(Visual),x,y,e.W,e.H); // build97-fix10; Build 98: numeric wells drawn first
                        Visual("textc",x,y,e.W,e.H,null,value?NumberDisplay96(e.Com):"",false,value,0,_textFocus90=="value96:"+e.Com?0xffffffffu:FieldYellow97f10);
                        // build96: touch a value box to type a new value (Enter / tap elsewhere applies).
                        if(value){string com96=e.Com;Hit("sv96-value:"+com96,x,y,e.W,e.H,()=>BeginNumber96(com96));}
                    }
                    break;
                case "obox":
                {
                    // build97-fix11: original IView3D (0x66cc9c): 1-unit border, the live viewer over the whole box, and the
                    // port's loading / no-preview art over the backdrop while no model is shown.
                    PreviewBox97f11=(x*d,y*d,e.W*d,e.H*d);
                    Visual("rect",x-1,y-1,e.W+2,e.H+2,null,"",false,true,0,PreviewBorder97f11);
                    string preview97f11=PreviewImage96?.Invoke(e.Com)??"hud_sv93_details_nopreview.png";
                    int bar97f11=preview97f11.IndexOf('|');
                    string live97f11=bar97f11>=0?preview97f11[..bar97f11]:preview97f11,overlay97f11=bar97f11>=0?preview97f11[(bar97f11+1)..]:"";
                    if(live97f11.StartsWith("sv96p:",StringComparison.Ordinal))Visual("image",x,y,e.W,e.H,live97f11);
                    else{Visual("rect",x,y,e.W,e.H,null,"",false,true,0,0x22404eff);overlay97f11=live97f11;}
                    if(overlay97f11.Length>0)Visual("image",x+(e.W-112)/2,y,112,e.H,overlay97f11);
                    Hit("sv97f11-preview",x,y,e.W,e.H,BeginPreviewDrag97f11);
                    break;
                }
                case "layerlist":LayoutLayerList97f10(e.Com=="RLYL",x,y,e.W,e.H,new Visual93(Visual),new Hit93(Hit));break; // build97-fix10: original rows
                case "tbox" when e.Com=="TXTL":LayoutPaintGrid94(e,x,y,new Visual93(Visual),new Hit93(Hit));break;
            }
            if (advancedEntry)
            {
                Visual("list-clip-end", 0, 0, 0, 0);
                hitFloor350 = null;
            }
        }
        if(hasAdvanced)
        {
            float y = panelTop + bodyHeight - 18;
            Visual("image",panelLeft,y,group.W,16,group.AdvancedStrip); // build97-fix11: original strip from the panel edge
            if (advancedAvailable) // original col_normal 248,234,192
            {
            Visual("text",panelLeft+18,y,100,16,null,"Advanced",false,true,0,0xf8eac0ffu);
            Visual("image",panelLeft+1,y,16,16,_advanced93?"hud_sv93_subtitle_advancedtopology_lighton.png":"hud_sv93_subtitle_advancedtopology_lightoff.png");
            Hit("sv93-advanced",panelLeft,y,group.W-32,16,()=>_advanced93=!_advanced93);
            }
        }
        if (group.Com == "M_TK" && advancedHeight > 0)
            LayoutAdditionalTrackTools98(panelLeft, panelTop + bodyHeight - 1, group.W - 32, Visual, Hit); // Build 98
        _drawerVisualRange98 = (firstDrawerVisual, _visuals93.Count - firstDrawerVisual);
        LayoutAdvancedFilter98(Visual,Hit,wu,hu,panelTop);
        Tabs97f11(); // build97-fix11: the original tabs lie over the panel's right edge
        return _controls=controls.AsReadOnly();
    }

    private void LayoutAssetList93(SurveyorOriginalElement93 e,float x,float y,
        Visual93 visual,Hit93 hit)
    {
        string field = "palette-typeahead:" + e.Com;
        bool editing = _textFocus90 == field;
        Well97f10(visual,x,y-4,e.W,e.H+4);
        (string Key,string Name,Action Pick,bool Selected)[] rows=Rows97f10(e.Com,()=>e.Com switch // build97-fix10: cached rows
        {
            "OBJS"=>SplineMode96
                ?_editor.TrackPalette18.Where(k=>!_editor.SplineAssetIsTrack98(k)).Select(k=>(k.ToString(),TrackName93(k),(Action)(()=>{SelectTrackAsset18(k);SetTool(SurveyorEditorTool.TrackAdd);}),_trackAsset18==k)).ToArray()
                :_editor.Palette.Select(a=>(a.Key.ToString(),a.Name,(Action)(()=>SelectAsset(a.Key)),Asset==a.Key)).ToArray(),
            "TRKS" when TrackMode96!=0=>TracksideRows97(), // build97: trackside objects / track marks
            "TRKS"=>_editor.TrackPalette18.Where(_editor.SplineAssetIsTrack98).Select(k=>(k.ToString(),TrackName93(k),(Action)(()=>SelectTrackAsset18(k)),_trackAsset18==k)).ToArray(),
            "TXTF"=>_editor.GroundPalette18.Select(k=>(k.ToString(),k.ToString(),(Action)(()=>{SelectPaintAsset18(k);if(TerrainAllowed93)SetTool(SurveyorEditorTool.Paint);}),_paintAsset18==k)).ToArray(),
            "XLST"=>_trainConsistMode93
                ?_editor.InstalledConsists98.Select(row=>(row.Kuid,row.Name,(Action)(()=>SelectInstalledConsist98(row.Kuid)),_installedConsist98==row.Kuid))
                    .Concat(_editor.NativeTrainTemplates93.Where(t=>!Extras96.Names.ContainsKey("tpl-hidden:"+t.Key)).Select(t=>(t.Key.ToString(),Extras96.Names.TryGetValue("tpl:"+t.Key,out var tn96)&&tn96.Length>0?tn96:t.Vehicles.Count>0?t.Vehicles[0].Name:"Train "+t.Key.Id,(Action)(()=>SelectRetainedConsist98(t.Key)),_trainTemplate93==t.Key))).ToArray()
                :_editor.NativeStockTypes97f10().Select(t=>(t.Stock.Key.ToString(),t.Name,(Action)(()=>SelectTrainStock98(t.Stock.Key)),_trainStock93==t.Stock.Key)).ToArray(), // build97-fix10: vehicle types
            _=>Array.Empty<(string,string,Action,bool)>()
        });
        // build97-fix5 (original lists): entries in name order and one always selected - the first while nothing was chosen -
        // so the name field above the list and the 3D preview show it (SurveyorEditorDesktop.Lists97f5.cs; no tool change).
        // build97-fix10: names and order applied once in Rows97f10
        if(rows.Length>0&&!rows.Any(r=>r.Selected)&&Preselect97f5(e.Com,rows[0].Key))
            rows[0]=(rows[0].Key,rows[0].Name,rows[0].Pick,true);
        string selectedName = rows.FirstOrDefault(r=>r.Selected).Name ?? "";
        string header = editing ? Text90(field).DisplayText + "|" : e.Com == "TXTF" ? _paintCatalogueQuery98 : selectedName;
        visual("text",x+3,y,e.W-20,e.H,null,header,false,header.Length>0,0,FieldYellow97f10);
        hit("sv98-palette-header:" + e.Com,x,y-4,e.W,e.H+4,() => FocusPaletteTypeahead98(field,e.Com,selectedName));
        if(e.Com=="TXTF"&&ActiveGroup93?.Elements.Any(t=>t.Kind=="tbox"&&t.Com=="TXTL")==true)return; // original Paint grid draws the rows
        var stockIdentities98=e.Com=="XLST"&&!_trainConsistMode93&&(KeywordPane98||FilterApplied96&&_advancedCriteria98.Count>0)
            ?FilterStockKeys98()
            :null;
        string FilterIdentity98(string key)=>stockIdentities98?.GetValueOrDefault(key)??key;
        if(Search.Length>0&&FilterApplied96)rows=rows.Where(r=>r.Name.Contains(Search,StringComparison.OrdinalIgnoreCase)||
            r.Key.Contains(Search,StringComparison.OrdinalIgnoreCase)||FilterIdentity98(r.Key).Contains(Search,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(FilterApplied96 && _advancedCriteria98.Count > 0)
            rows=rows.Where(r=>AcceptAdvancedFilter98(FilterIdentity98(r.Key),r.Name)).ToArray();
        _paletteTypeaheadRows98 = rows;
        const float listHeight = 155, rowH = 16;
        float top = y + e.H, bottom = top + listHeight;
        int visible = (int)(listHeight / rowH);
        int drawn = (int)MathF.Ceiling(listHeight / rowH);
        if (e.Com == "XLST" && _revealPickedTrainRow98)
        {
            _revealPickedTrainRow98 = false;
            int selected = Array.FindIndex(rows, row => row.Selected);
            if (selected >= 0) _listScroll93 = selected;
        }
        _listScroll93 = Math.Clamp(_listScroll93, 0, Math.Max(0, rows.Length - visible));
        if (_catalogueGetReveal98 is { } reveal && reveal.Catalogue == e.Com)
        {
            _catalogueGetReveal98 = null;
            int row = Array.FindIndex(rows, item => item.Selected && item.Key == reveal.Key);
            _listScroll93 = RevealCatalogueRow98(_listScroll93, row, visible, rows.Length);
        }
        Well97f10(visual, x, top, e.W, listHeight);
        visual("list-clip", x, top, e.W - 16, listHeight - 1);
        for (int i = 0; i < drawn && _listScroll93 + i < rows.Length; i++)
        {
            var row=rows[_listScroll93+i];float ry=top+i*rowH;
            // build97-fix10: original entries - selected white, others grey, no bar; Trains rows carry the vehicle icon
            float tx97f10=x+3;
            if(e.Com=="XLST"&&!_trainConsistMode93&&TrainIconFor97f10(row.Key) is{}icon97f10){visual("image",x+3,ry+1,28,14,icon97f10);tx97f10=x+34;}
            visual("text-ellipsis98",tx97f10,ry,e.W-20-(tx97f10-x-3),rowH,null,row.Name, // Build 98: "..." as on the original
                row.Selected,true,0,row.Selected?0xffffffffu:ListGrey97f10);
            string id = "sv93-list:" + row.Key;
            RegisterAdvancedPickSource98(id,FilterIdentity98(row.Key),row.Name);
            hit(id, x, ry, e.W - 16, MathF.Min(rowH, bottom - ry), row.Pick, true, row.Selected);
        }
        visual("list-clip-end", 0, 0, 0, 0);
        float sx=x+e.W-16;
        ScrollBar97f11(visual,hit,"assets",x,top,e.W,bottom,_listScroll93,visible,rows.Length,
            value => _listScroll93 = value);
        if (rows.Length <= visible)
            visual("scroll-rail", sx, top + 4, 16, listHeight - 8);
        visual("sv350-scroll-up",sx,top,16,16,null,"sv93-list-up");
        visual("sv350-scroll-down",sx,bottom-16,16,16,null,"sv93-list-down");
        hit("sv93-list-up",sx,top,16,16,()=>_listScroll93=Math.Max(0,_listScroll93-Math.Max(1,visible-1)),_listScroll93>0,false);
        hit("sv93-list-down",sx,bottom-16,16,16,()=>_listScroll93+=Math.Max(1,visible-1),_listScroll93+visible<rows.Length,false);
    }
    private bool _catalogueGetPressed98;
    private (string Catalogue, string Key)? _catalogueGetReveal98;

    private bool CatalogueGetArmed98 => OriginalMode93 && (ActiveGroup93?.Com switch
    {
        "M_OB" => _tool96 is null && Tool == (SplineMode96 ? SurveyorEditorTool.TrackSelect : SurveyorEditorTool.Select),
        "M_TK" => TrackMode96 == 0 ? _tool96 is null && Tool == SurveyorEditorTool.TrackSelect : _tool96 == "TracksideGet",
        _ => false
    });

    private bool FinishCatalogueGet98(float x, SurveyorWorldRay ray)
    {
        if (!_catalogueGetPressed98) return false;
        _catalogueGetPressed98 = false;
        if (_modal || !CatalogueGetArmed98 || _panelLeft > 0 && x >= _panelLeft) return true;
        try
        {
            if (_tool96 == "TracksideGet") EditTrackside98("TracksideGet");
            else if (Tool == SurveyorEditorTool.TrackSelect) GetSplinePalette98(ray);
            else if (SelectVisibleObject98(ray) is { } hit)
            {
                var key = _editor.ReadActor(hit.Actor).Asset;
                var resource = _editor.Palette.FirstOrDefault(row => row.Key == key);
                if (resource is null) { Status = "This asset is unavailable in the Objects palette."; return true; }
                SelectAsset(key);
                _catalogueGetReveal98 = ("OBJS", key.ToString());
                Status = resource.Name;
            }
            else Status = "Touch an object.";
        }
        catch (Exception error) when (InputError(error)) { Status = error.Message; }
        return true;
    }

    private void GetSplinePalette98(SurveyorWorldRay ray)
    {
        bool rails = ActiveGroup93?.Com == "M_TK";
        var key = _editor.PickSplinePaletteResource98(ray, rails);
        if (key is null && PickPlacementKnot98(_viewCamera90, _viewPixel90, _viewSize90) is { } knot)
        {
            _trackPoint18 = knot;
            key = _editor.PickSplineKnotPaletteResource98(knot, rails);
            if (key is null) { Status = "Selected native point " + knot; return; }
        }
        if (key is not { } chosen) { _trackPoint18 = null; Status = rails ? "Touch a track spline." : "Touch a scenery spline."; return; }
        SelectTrackAsset18(chosen);
        SetTool(SurveyorEditorTool.TrackAdd);
        _catalogueGetReveal98 = (rails ? "TRKS" : "OBJS", chosen.ToString());
        Status = TrackName93(chosen);
    }

    private static int RevealCatalogueRow98(int scroll, int index, int visible, int count)
    {
        if (index < 0) return scroll;
        if (index < scroll) scroll = index;
        else if (index >= scroll + visible) scroll = index - visible + 1;
        return Math.Clamp(scroll, 0, Math.Max(0, count - visible));
    }

    public IReadOnlyDictionary<string,string>? TrackNames93 {get;set;}
    // ---- build94: original Paint texture box (2-column thumbnails) and the Surveyor 10 m grid -------------------------
    public Func<string,bool>? ThumbnailAvailable94 {get;set;}
    public bool TerrainGrid94=>!_legacyPanel93&&!_editor.HasFault&&ActiveGroup93 is{Com:"M_TP" or "M_PT"};
    private int _paintScroll94;
    private static readonly Dictionary<(string Kind,string Com,float X),(float Frac,float Off)> PaintYpos94=new()
    {
        [("dial","TROT",20f)]=(.45f,45f),[("static","",20f)]=(.45f,92f),[("dial","TSCA",140f)]=(.45f,45f),[("static","",140f)]=(.45f,92f),
        [("dial","CURS",81f)]=(.45f,105f),[("static","",81f)]=(.447f,152f),[("radio","PGET",28f)]=(.45f,115f),[("radio","FLGD",148f)]=(.45f,115f),
        [("button","TINF",82f)]=(.45f,52f),[("static","SELT",82f)]=(.45f,52f),[("frame","",80f)]=(.45f,50f),
        [("radio","SLBX",50f)]=(.45f,175f),[("radio","SLFI",90f)]=(.45f,175f),[("radio","SLCA",130f)]=(.45f,175f),
    };
    private static float ElementY94(SurveyorOriginalGroup93 group,SurveyorOriginalElement93 e,float screenUnits)
        =>group.Com=="M_PT"&&PaintYpos94.TryGetValue((e.Kind,e.Com,e.X),out var p)?MathF.Max(e.Y,p.Frac*screenUnits+p.Off-36f):e.Y;
    private static float PanelBottom94(SurveyorOriginalGroup93 group,float screenUnits)
    {
        if(group.Com!="M_PT")return 0;float bottom=0;
        foreach(var e in group.Elements)if(e.H>0)bottom=MathF.Max(bottom,ElementY94(group,e,screenUnits)+e.H+8);
        return bottom;
    }
    private bool PaintTextMatches98(SurveyorNativeKuid key, string query) =>
        query.Length == 0 || GroundName96(key).Contains(query, StringComparison.OrdinalIgnoreCase) ||
        _editor.LocalGroundRegion98(key)?.Contains(query, StringComparison.OrdinalIgnoreCase) == true;

    private void LayoutPaintGrid94(SurveyorOriginalElement93 e,float x,float y,Visual93 visual,Hit93 hit)
    {
        var keys=_editor.GroundPalette18.Where(k=>!FilterApplied96||PaintTextMatches98(k, Search)||k.ToString().Contains(Search,StringComparison.OrdinalIgnoreCase))
            .Where(k=>!FilterApplied96||_advancedCriteria98.Count==0||AcceptAdvancedFilter98(k.ToString(),GroundName96(k)))
            .Where(k=>PaintTextMatches98(k, _paintCatalogueQuery98)).ToArray();
        const int cols=2;float cell=e.W/cols;int rowsVisible=Math.Max(1,(int)(PaintGridHeight97f10(e)/cell)); // build97-fix10
        int total=(keys.Length+cols-1)/cols;_paintScroll94=Math.Clamp(_paintScroll94,0,Math.Max(0,total-rowsVisible));
        if (_catalogueGetReveal98 is { Catalogue: "TXTL" } reveal)
        {
            _catalogueGetReveal98 = null;
            int index = Array.FindIndex(keys, key => key == _paintAsset18 && key.ToString() == reveal.Key);
            if (index >= 0) _paintScroll94 = RevealCatalogueRow98(_paintScroll94, index / cols, rowsVisible, total);
        }
        visual("rect",x,y,e.W,rowsVisible*cell,null,"",false,true,0,0x18252effu); // build97-fix10: recorded 24,37,46
        visual("rect",x+e.W,y,20,rowsVisible*cell,null,"",false,true,0,0x374045ffu); // original scroll track
        for(int r=0;r<rowsVisible;r++)for(int c=0;c<cols;c++)
        {
            int index=(_paintScroll94+r)*cols+c;if(index>=keys.Length)break;
            var k=keys[index];string id=k.ToString();bool selected=_paintAsset18==k;float cx=x+c*cell,cy=y+r*cell;
            if(selected)visual("rect",cx,cy,cell,cell,null,"",false,true,0,0xf2c05cff);
            string image="sv94g:"+id;
            if(ThumbnailAvailable94?.Invoke(image)==true)visual("image",cx+3,cy+3,cell-6,cell-6,image);
            else{visual("rect",cx+3,cy+3,cell-6,cell-6,null,"",false,true,0,0x22404eff);visual("textc",cx+3,cy+cell/2-8,cell-6,16,null,id,selected,true);}
            RegisterAdvancedPickSource98("sv94-paint:"+id,id,GroundName96(k));
            hit("sv94-paint:"+id,cx,cy,cell,cell,()=>{SelectPaintAsset18(k);if(TerrainAllowed93)SetTool(SurveyorEditorTool.Paint);},true,selected);
        }
        float sx=x+e.W+2,bottom=y+rowsVisible*cell;
        ScrollBar97f11(visual,hit,"paint",x,y,sx+16-x,bottom,_paintScroll94,rowsVisible,total,
            value => _paintScroll94 = value);
        // Build 98: original arrow positions (IMG_20261020_203125): up 3.75 units higher, down 5 units lower.
        visual("sv350-scroll-up",sx,y-3.75f,16,16,null,"sv94-paint-up");
        visual("sv350-scroll-down",sx,bottom-11,16,16,null,"sv94-paint-down");
        hit("sv94-paint-up",sx-2,y-3.75f,20,20,()=>_paintScroll94=Math.Max(0,_paintScroll94-1),_paintScroll94>0,false);
        hit("sv94-paint-down",sx-2,bottom-15,20,20,()=>_paintScroll94++,_paintScroll94+rowsVisible<total,false);
    }
    private string TrackName93(SurveyorNativeKuid key)
    {
        if (TrackNames93 is { } names)
        {
            string wire = FormattableString.Invariant($"{unchecked((int)key.PackedUser)}:{key.Content}");
            if (names.TryGetValue(wire, out string? exact) && !string.IsNullOrWhiteSpace(exact)) return exact;
            string legacy = FormattableString.Invariant($"{key.User}:{key.Content}");
            if (names.TryGetValue(legacy, out string? unversioned) && !string.IsNullOrWhiteSpace(unversioned)) return unversioned;
        }
        return key.ToString();
    }

    private void LayoutLayerList93(bool route,float x,float y,float w,float h,
        Visual93 visual,Hit93 hit)
    {
        bool bankAllowed=route?_editor.AllowsRouteEditing:_editor.AllowsSessionEditing;
        visual("rect",x,y,w,h,null,"",false,true,0,0x18303cff);
        visual("text",x+4,y+1,w-8,16,null,route?"Route layers":"Session layers",false,true,0,0x9fc4d6ffu);
        var rows=_editor.Layers(route?1:2);float rowH=18;y+=18;h-=18;
        for(int i=0;i<rows.Count&&i*rowH+rowH<=h;i++)
        {
            var layer=rows[i];float ry=y+i*rowH;bool active=(route!=SessionScope)&&ActiveLayer==layer.Slot;
            var flags=_editor.EffectiveLayerFlags(layer.Slot);bool hidden=(flags&4)!=0,locked=(flags&2)!=0;
            string name=Encoding.UTF8.GetString(layer.NameBytes).TrimEnd('\0');
            if(active)visual("rect",x,ry,w,rowH,null,"",false,true,0,0x2b5a6eff);
            visual("image",x+2,ry+1,16,16,hidden?"hud_sv93_sl_view_off.png":"hud_sv93_sl_view_on.png");
            visual("image",x+20,ry+1,16,16,locked?"hud_sv93_sl_locked_on.png":"hud_sv93_sl_locked_off.png");
            visual("text",x+40,ry,w-42,rowH,null,name,active,bankAllowed,0,active?0xf2c05cffu:0xffffffffu);
            byte slot=layer.Slot;
            hit("sv93-layer-view:"+slot,x+2,ry,16,rowH,()=>_editor.ToggleEffectiveLayerVisibility28(slot),true,!hidden);
            hit("sv93-layer-lock:"+slot,x+20,ry,16,rowH,()=>_editor.SetLayerLocked(slot,(_editor.EffectiveLayerFlags(slot)&2)==0),bankAllowed,locked);
            hit("sv93-layer:"+slot,x+38,ry,w-38,rowH,()=>{SetScope(!route,slot);ClearTrackDraft90();},bankAllowed,active);
        }
    }
    private bool MoveSurveyorDial98(float x, float y, bool held = true)
    {
        if (_dialDrag93 is not { } drag) return false;
        // ANG1 IDial pointer receiver, 0x68b924. Its rectangular centre
        // dead zone avoids choosing an angle for a press at the centre.
        float dx = x - drag.CenterX, dy = y - drag.CenterY;
        if (!float.IsFinite(dx) || !float.IsFinite(dy) ||
            (MathF.Abs(dx) < drag.DeadX && MathF.Abs(dy) < drag.DeadY)) return true;

        float[] profile = drag.Profile;
        float minimumAngle = profile[0], maximumAngle = profile[1];
        float minimum = profile[2], maximum = profile[3], step = profile[4];
        float angleRange = maximumAngle - minimumAngle, valueRange = maximum - minimum;
        float angle = .5f + MathF.Atan2(dx, -dy) / MathF.Tau;
        if (angle >= 1f) angle -= 1f;
        if (step > 0f)
        {
            float unrounded = minimum + (angle - minimumAngle) * valueRange / angleRange;
            float snapped = MathF.Truncate((unrounded + step / 2) / step) * step;
            angle = minimumAngle + (snapped - minimum) / valueRange * angleRange;
        }

        // A held pointer crossing the unused part of a limited sweep
        // keeps the previous value instead of jumping to the far stop.
        if (held && ((angle < minimumAngle && drag.Angle >= .5f) ||
                     (angle > maximumAngle && drag.Angle <= .5f))) return true;
        drag.Angle = Math.Clamp(angle, minimumAngle, maximumAngle);
        SetDial93(drag.Element.Com, minimum + (drag.Angle - minimumAngle) / angleRange * valueRange);
        // The real pointer receiver also copies +0x120 into +0x11c at 0x68bb40.
        SnapSurveyorMarkedDial365(drag.Element, drag.Angle);
        return true;
    }
    private bool DialPointerUp93()
    {
        if (_dialDrag93 is null) return false;
        _dialDrag93 = null;
        HeldDialFeedback98 = null;
        return true;
    }
}
#endif
