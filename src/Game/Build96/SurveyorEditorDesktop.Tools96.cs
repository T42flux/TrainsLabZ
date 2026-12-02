#if TRAINZLAB_SURVEYOR_90S1
using System.Text;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;
using TrainzLab.Engine.Surveyor.TerrainIntegration;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>build96: every remaining original Surveyor command (Data.ja Surveyor/Groups.txt) mapped to a real editor
/// action: Topology (adjust/get/use height, plateau, water height, add/delete ground, displacement), Paint (get
/// texture, fill grid, select/fill/cancel area, direction/scale), Objects (object/spline modes, adjust height,
/// properties, spline height/insert/delete/smooth/vertex height/gradient), Tracks (split, junction direction, names,
/// properties, spline tools, gradients, curve radius, trigger radius), Tools (rulers, cameras, select/copy/paste),
/// Layers (visible/locked) and Trains (rotate, get, decouple, properties, rename/delete consist templates).</summary>
public sealed partial class SurveyorEditorDesktop
{
    // ---- window services (bound by TrainzLabWindow) -------------------------------------------------------------------
    public Func<SurveyorWorldRay?>? CentreRay96 { get; set; }
    public Func<Vector3, Vector2?>? ProjectUi96 { get; set; }
    public Func<(Vector3 Eye, float Yaw, float Pitch)>? CameraPose96 { get; set; }
    public Action<string, object?>? OpenDialog96 { get; set; }
    public Func<string?>? StateRoot96 { get; set; }
    public SurveyorExtras96 Extras96 { get; set; } = new();

    // ---- tool state ----------------------------------------------------------------------------------------------------
    private string? _tool96;
    public string? Tool96 => _tool96;
    private bool _pointer96, _stroke96Terrain, _stroke96Track, _stroke96Pose;
    private float _downX96, _downY96, _lastX96, _lastY96;
    private Vector3 _anchor96;
    private float _strokeTarget96;
    private uint? _strokePoint96; private SurveyorNativeCoordinate _strokePointStart96;
    private SurveyorEditorActor? _strokeActor96; private SurveyorNativeCoordinate _strokeActorStart96;
    private Dictionary<(int BX, int BY, short X, short Y), float?>? _waterBody96;
    private float _waterStart96, _waterHeightBeforeMove98;
    private Vector2? _boxStart96;
    private int _rulerDrag96 = -1, _rulerEnd96, _cameraDrag96 = -1;
    public float HeightValue96 { get; set; }
    private float _objectVertexHeight98;
    private float _trackVertexHeight98;
    public float Gradient96 { get; set; }
    public float TriggerRadius96 { get; set; } = 20;
    public float TextureDirection96 { get; set; }          // TROT 0..16 (22.5 degree steps)
    public float TextureScale96 { get; set; }              // TSCA 0..14 (original scale index)
    public float PasteRotation96 { get; set; }             // PROT 0..4 (90 degree steps)
    public float DisplacementDirection96 { get; set; } = 4; // DROT 0..16
    public float DisplacementScale96 { get; set; } = 1;    // DSCA 0..2.5
    public bool PasteHeight96 { get; set; } = true;
    public bool PasteTextures96 { get; set; } = true;
    public bool PasteObjects96 { get; set; } = true;
    public bool PasteTrack96 { get; set; } = true;
    public bool PasteAbsolute96 { get; set; } = true;
    public int CameraType96 { get; set; }
    public bool SplineMode96 { get; private set; }
    public int TrackMode96 { get; private set; }           // 0 track, 1 trackside, 2 trackmark
    public bool FilterApplied96 { get; private set; } = true;
    public int GroundExtendMode96 { get; set; }            // 0 Grid ground, 1 current paint texture
    public (Vector2 A, Vector2 B)? Selection96 { get; private set; }
    public string SelectionKind96 { get; private set; } = "";
    public Vector2? BoxDrag96 => _pointer96 && _boxStart96 is { } start ? start : null;
    public Vector2 BoxDragEnd96 { get; private set; }
    public (Vector3 Point, float Radius)? CurveRadius96 { get; private set; }
    private SurveyorClipboard96? _clipboard96;
    public bool HasClipboard96 => _clipboard96 is { Empty: false };
    private List<SurveyorDisplacement96>? _displacements96; private int _displacement96;
    private SurveyorDisplacement96? _pickedDisplacement09;
    internal string? InstalledDisplacementAssets98 { get; set; }
    public IReadOnlyList<SurveyorDisplacement96> Displacements96 => _displacements96 ??=
        SurveyorDisplacement96.LoadAll(StateRoot96?.Invoke() ?? Path.GetTempPath(), InstalledDisplacementAssets98);
    public SurveyorDisplacement96? CurrentDisplacement96 => Displacements96.Count == 0 ? null : Displacements96[Math.Clamp(_displacement96, 0, Displacements96.Count - 1)];
    public uint? SelectedStretch96 { get; private set; }
    // ANG1 Paint Draw advances the dial direction by a quarter turn before writing the low nibble.
    public byte PaintRotation96 => (byte)(((int)MathF.Round(TextureScale96) & 15) << 4 |
        (((int)MathF.Round(TextureDirection96) + 4) & 15));

    private void SetObjectSplineMode98(bool spline)
    {
        if (SplineMode96 != spline) ClearTrackDraft90();
        SplineMode96 = spline;
        ClearTool96();
        SetTool(spline ? SurveyorEditorTool.TrackAdd : SurveyorEditorTool.Add);
    }

    private void ClearTool96() { CancelPointer96(); _tool96 = null; CurveRadius96 = null; }
    private void SelectTool96(string com) { Cancel(); ClearTrackDraft90(); _tool96 = com; Status = ""; }

    internal bool WorldOriginToolArmed98 => _tool96 == "WOAD";
    internal void ArmWorldOriginTool98()
    {
        SelectTool96("WOAD");
        Status = "Point at the terrain to position World Origin.";
    }
    private (Action? Run, bool Enabled, bool On) Tool96Command(string com, bool enabled = true) => (() =>
    {
        if (_tool96 == com) DeactivateWorldTool98();
        else SelectTool96(com);
    }, enabled, _tool96 == com);

    // ---- original command -> build96 action ----------------------------------------------------------------------------
    private (Action? Run, bool Enabled, bool On) Command96(string com)
    {
        bool terrain = TerrainAllowed93, selection = Selection96 is not null;
        switch (com)
        {
            // Topology
            case "HTAD": case "HTGT": case "HTUS": case "HTPL": case "WMOV": case "DSEC": case "DSBX": case "DGET":
                return Tool96Command(com, terrain || com == "HTGT");
            case "ESEC":
                return (() => { if (_tool96 == "ESEC") OpenDialog96?.Invoke("GroundExtendOptions", null); else SelectTool96("ESEC"); }, terrain, _tool96 == "ESEC");
            case "DCLR": return (() => ResetDisplacement96(), terrain && selection && SelectionKind96 == "disp", false);
            case "DSAV": return (() => OpenDialog96?.Invoke("SaveDisplacement", null), selection && SelectionKind96 == "disp", false);
            case "DAPP": return (() => ApplyDisplacement96(), terrain && selection && SelectionKind96 == "disp" && CurrentDisplacement96 is not null, false);
            case "DSCA": return (() => { Selection96 = null; SelectionKind96 = ""; }, selection && SelectionKind96 == "disp", false);
            // Paint
            case "PGET": return (() =>
                {
                    if (_tool96 != "PGET") SelectTool96("PGET");
                    else if (TerrainAllowed93) SetTool(SurveyorEditorTool.Paint);
                    else DeactivateWorldTool98();
                }, true, _tool96 == "PGET");
            case "FLGD": return (() => FillGrid96(), terrain && _paintAsset18 is not null, false);
            case "SLBX": return Tool96Command(com, terrain);
            case "SLFI": return (() => FillSelection96(), terrain && selection && SelectionKind96 == "paint" && _paintAsset18 is not null, false);
            case "SLCA": return (() => { Selection96 = null; SelectionKind96 = ""; }, selection && SelectionKind96 == "paint", false);
            case "TINF": return (() => Status = _paintAsset18 is { } p ? "Current texture: " + GroundName96(p) + "  <kuid:" + p.User + ":" + p.Content + ">" : "No texture selected.", true, false);
            case "GSRC": case "OSRC": case "TSRC": case "XSRC":
                return (() => {
                    if (Search.Length == 0 && _advancedCriteria98.Count == 0) KeywordPane98 = true;
                    else FilterApplied96 = !FilterApplied96;
                    _listScroll93 = _paintScroll94 = 0;
                }, true, FilterApplied96 && (Search.Length > 0 || _advancedCriteria98.Count > 0));
            // Objects
            case "MOBJ": return (() => SetObjectSplineMode98(false), true, !SplineMode96);
            case "MSPL": return (() => SetObjectSplineMode98(true), true, SplineMode96);
            case "OSPS": case "TSPS": return (() =>
                {
                    if (_tool96 is null && Tool == SurveyorEditorTool.TrackDisconnect) DeactivateWorldTool98();
                    else { ClearTool96(); ClearTrackDraft90(); SetTool(SurveyorEditorTool.TrackDisconnect); }
                }, true, _tool96 is null && Tool == SurveyorEditorTool.TrackDisconnect);
            case "AUTO": return Tool96Command(com, true);
            case "OAHT": case "OPRO": case "SPRO": case "TPRO": case "TMPR": case "TOGJ": case "GECU":
            case "OSHT": case "TSHT": case "OSPD": case "TSPD": case "OSPI": case "TSPI": case "OSPF": case "TSPF":
            case "OGVH": case "GEVH": case "OAVH": case "APVH": case "ORGR": case "CGRA": case "GEGR": case "APGR":
            case "TRGT": case "TRST": case "TMAD": case "TRAD":
                return Tool96Command(com, true);
            // Tracks: list modes
            case "TSPL": return (() => { TrackMode96 = 0; ClearTool96(); SetTool(SurveyorEditorTool.TrackAdd); }, true, TrackMode96 == 0);
            case "TOBJ": return (() => { TrackMode96 = 1; ClearTool96(); SelectTool96("TPLC"); }, true, TrackMode96 == 1); // build97: real trackside placement
            case "TMMD": return (() => { TrackMode96 = 2; ClearTool96(); SelectTool96("TPLC"); }, true, TrackMode96 == 2);
            // Tools
            case "ARUL": case "MRUL": case "DRUL": case "ACAM": case "MCAM": case "DCAM": case "TLBX":
                return Tool96Command(com, true);
            case "COPY": return Tool96Command(com, HasClipboard96);
            case "P_HE": return (() => PasteHeight96 = !PasteHeight96, terrain, PasteHeight96);
            case "P_TE": return (() => PasteTextures96 = !PasteTextures96, terrain, PasteTextures96);
            case "P_OB": return (() => PasteObjects96 = !PasteObjects96, true, PasteObjects96);
            case "P_TK": return (() => PasteTrack96 = !PasteTrack96, true, PasteTrack96);
            case "PHAB": return (() => PasteAbsolute96 = true, true, PasteAbsolute96);
            case "PHEM": return (() => PasteAbsolute96 = false, true, !PasteAbsolute96);
            // Layers
            case "LVIS": return (() => { Cancel(); _editor.ToggleEffectiveLayerVisibility28(ActiveLayer); }, true, (_editor.EffectiveLayerFlags(ActiveLayer) & 4) == 0);
            case "LLOK": return (() => { Cancel(); _editor.SetLayerLocked(ActiveLayer, (_editor.EffectiveLayerFlags(ActiveLayer) & 2) == 0); }, true, (_editor.EffectiveLayerFlags(ActiveLayer) & 2) != 0);
            // Trains
            case "XROT": case "XGET": case "XDCP": case "XPRO": return Tool96Command(com, true);
            case "XCRN": return (() => OpenDialog96?.Invoke("RenameConsist", _trainTemplate93),
                _trainTemplate93 is { } rename && IsRetainedConsistVisible98(rename), false);
            case "XCDL": return (() => OpenDialog96?.Invoke("DeleteConsist", _trainTemplate93),
                _trainTemplate93 is { } delete && IsRetainedConsistVisible98(delete), false);
        }
        return (null, false, false);
    }

    private static string ToolTitle96(string com) => com switch
    {
        "HTAD" => "Adjust height", "HTGT" => "Get height", "HTUS" => "Use height", "HTPL" => "Plateau", "WMOV" => "Adjust water height",
        "ESEC" => "Add section", "DSEC" => "Delete section", "DSBX" => "Select area", "DGET" => "Get displacement",
        "PGET" => "Get texture", "SLBX" => "Select area", "AUTO" => "Toggle traffic", "OAHT" => "Adjust height", "OPRO" => "Edit properties",
        "SPRO" => "Spline properties", "TPRO" => "Track properties", "TMPR" => "Define name", "TOGJ" => "Junction direction", "GECU" => "Show curve radius",
        "WOAD" => "Add/Move World Origin",
        "OSHT" or "TSHT" => "Adjust spline height", "OSPD" or "TSPD" => "Delete spline point", "OSPI" or "TSPI" => "Insert spline point",
        "OSPF" or "TSPF" => "Smooth spline height", "OGVH" or "GEVH" => "Get vertex height", "OAVH" or "APVH" => "Apply vertex height",
        "ORGR" or "CGRA" => "Remove gradient", "GEGR" => "Get gradient", "APGR" => "Apply gradient", "TRGT" => "Get trigger radius",
        "TRST" => "Set trigger radius", "TMAD" or "TRAD" => "Adjust trigger radius", "ARUL" => "Add ruler", "MRUL" => "Move ruler", "DRUL" => "Delete ruler",
        "ACAM" => "Place camera", "MCAM" => "Move camera", "DCAM" => "Delete camera", "TLBX" => "Select area", "COPY" => "Paste mode",
        "XMOV" => "Move train", "XDEL" => "Delete train", "XROT" => "Rotate train", "XRHD" => "Reverse train", "XGET" => "Get train", "XDCP" => "Decouple carriage", "XPRO" => "Edit properties",
        _ => ""
    };

    // ---- dials / values (Groups.txt dial ranges) -----------------------------------------------------------------------
    private bool DialSupported96(string com) => com switch
    {
        "TROT" or "TSCA" => TerrainAllowed93, "DROT" or "DSCA" => TerrainAllowed93, "PROT" => true, _ => false
    };
    private float DialValue96(string com) => com switch
    {
        "TROT" => TextureDirection96, "TSCA" => TextureScale96, "DROT" => DisplacementDirection96, "DSCA" => DisplacementScale96, "PROT" => PasteRotation96, _ => 0
    };
    private void SetDial96(string com, float value)
    {
        switch (com)
        {
            case "TROT": TextureDirection96 = Wrap96(value, 16); break;
            case "TSCA": TextureScale96 = Math.Clamp(MathF.Round(value), 0, 14); break;
            case "DROT": DisplacementDirection96 = Wrap96(value, 16); break;
            case "DSCA": DisplacementScale96 = Math.Clamp(value, 0, 2.5f); break;
            case "PROT": PasteRotation96 = Wrap96(MathF.Round(value), 4); break;
        }
    }
    private static float Wrap96(float value, float range) { value %= range; if (value < 0) value += range; return value; }
    private float NumberValue96(string com) => com switch
    {
        "TOHT" => HeightValue96, "OVHE" => _objectVertexHeight98, "VHED" => _trackVertexHeight98,
        "GRAD" => Gradient96, "TRED" => TriggerRadius96, _ => 0
    };
    private static bool NumericDroplist96(string com) => com is "WTHT" or "TOHT" or "OVHE" or "VHED" or "GRAD" or "TRED";
    private void SetNumber96(string com, float value)
    {
        if (!float.IsFinite(value)) return;
        switch (com)
        {
            case "WTHT": WaterHeight = Math.Clamp(value, -3000, 3000); break;
            case "TOHT": HeightValue96 = Math.Clamp(value, -3000, 3000); break;
            case "OVHE": _objectVertexHeight98 = Math.Clamp(value, -3000, 3000); break;
            case "VHED": _trackVertexHeight98 = Math.Clamp(value, -3000, 3000); break;
            case "GRAD": Gradient96 = Math.Clamp(value, -100, 100); break;
            case "TRED": TriggerRadius96 = Math.Clamp(value, 0, 500); break;
        }
    }
    private string NumberText96(string com) => com == "GRAD" ? Gradient96.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) // build97-fix10: original shows no %
        : (com == "WTHT" ? WaterHeight : NumberValue96(com)).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>Tap on a numeric value box: type a new value (Enter applies).</summary>
    private bool _numberEdited96;

    private void BeginNumber96(string com)
    {
        EndTextEntry96Number();
        string field = "value96:" + com;
        var text = Text90(field);
        text.Clear();
        text.InsertText(NumberText96(com).TrimEnd('%'));
        _textFocus90 = field;
        _numberEdited96 = false;
    }

    private void EndTextEntry96Number()
    {
        // Formatting the value for display must preserve the exact tool setting
        // when the player opens and closes the well without editing it.
        if (!_numberEdited96 || _textFocus90 is not { } field ||
            !field.StartsWith("value96:", StringComparison.Ordinal)) return;
        string com = field[8..];
        if (float.TryParse(Text90(field).Text.Trim().TrimEnd('%'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) SetNumber96(com, v);
    }

    // ---- pointer --------------------------------------------------------------------------------------------------------
    public void PointerMove96(float x, float y, SurveyorWorldRay ray)
    {
        if (PreviewDragMove97f11(x, y)) return; // build97-fix11: original viewer drag
        if (MoveScroll97f11(y)) return;
        if (MoveSurveyorDial98(x, y)) return;
        if (OriginalMode93 && _trackMoveDown98.HasValue)
        {
            try { MoveSplineGesture98(ray); }
            catch (Exception error) when (InputError(error)) { Status=error.Message;CancelSplineMove98(); }
            return;
        }
        if (_pointer96) { try { DispatchPointerMove96(x, y, ray); } catch (Exception error) when (InputError(error)) { Status = error.Message; CancelPointer96(); } return; }
        PointerMove(x, ray);
    }
    private bool PointerUp96()
    {
        if (!_pointer96) return false;
        try { FinishPointer96(); } catch (Exception error) when (InputError(error)) { Status = error.Message; }
        finally { ClearNativeCameraMove98(); _rulerDraft96 = null; _cameraDraftPosition96 = null; _pointer96 = false; _stroke96Terrain = _stroke96Track = _stroke96Pose = false; _boxStart96 = null; _rulerDrag96 = -1; _cameraDrag96 = -1; _waterBody96 = null; }
        return true;
    }
    private void CancelPointer96()
    {
        if (!_pointer96) return;
        try
        {
            if (_tool96 == "XMOV") CancelTrainMove98();
            if (_tool96 == "TracksideMove") _editor.FinishTracksideMove98(false);
            if (_radiusActor98.HasValue) FinishTracksideRadius98(false);
            if ((_stroke96Terrain || _stroke96Track || _stroke96Pose) && _editor.InStroke) _editor.CancelStroke();
        }
        catch (Exception error) when (InputError(error)) { Status = error.Message; }
        finally
        {
            if (_waterBody96 is not null) WaterHeight = _waterHeightBeforeMove98;
            ClearNativeCameraMove98();
            _rulerDraft96 = null; _cameraDraftPosition96 = null; _pointer96 = false; _stroke96Terrain = _stroke96Track = _stroke96Pose = false; _boxStart96 = null; _rulerDrag96 = -1; _cameraDrag96 = -1; _waterBody96 = null;
        }
    }

    private SurveyorTerrainHit? Hit96(SurveyorWorldRay ray) => _editor.PickTerrain96(ray);
    private static (float East, float North) EN96(Vector3 p) => (p.X, -p.Z);

    private bool DispatchPointerDown96(float x, float y, SurveyorWorldRay ray)
    {
        string tool = _tool96!;
        _downX96 = _lastX96 = x; _downY96 = _lastY96 = y;
        if (tool is "TracksideMove" or "TracksideDelete" or "TracksideGet" or "TracksideRotate" ||
            tool == "TMPR" && TrackMode96 != 0)
        {
            EditTrackside98(tool);
            return true;
        }
        var hit = tool switch
        {
            "HTGT" or "HTAD" or "HTUS" or "HTPL" or "WMOV" or "DSEC" or
            "DSBX" or "SLBX" or "TLBX" or "DGET" or "PGET" or "COPY" or
            "ARUL" or "ACAM" or "GECU" or "OSPI" or "TSPI" or
            "GEGR" or "APGR" or "ORGR" or "CGRA" => Hit96(ray),
            _ => null
        };
        switch (tool)
        {
            case "TPLC": PlaceTrackside97Tool(ray); return true; // build97
            case "WOAD":
                if (Ground(ray) is not { } origin) { Status = "No current terrain triangle under pointer."; return true; }
                _pointer96 = _stroke96Pose = true;
                try { _editor.BeginWorldOriginStroke98(SessionScope,ActiveLayer,origin); }
                catch (Exception error) when (InputError(error)) { CancelPointer96(); throw; }
                return true;
            case "HTGT":
                if (hit is null) { Status = "No terrain under the pointer."; return true; }
                HeightValue96 = hit.Position.Y; Status = "Height: " + HeightValue96.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m"; return true;
            case "HTAD": case "HTUS": case "HTPL":
                if (hit is null) { Status = "No terrain under the pointer."; return true; }
                _anchor96 = hit.Position; _strokeTarget96 = tool == "HTPL" ? hit.Position.Y : HeightValue96;
                _editor.BeginTerrainStroke(ActiveLayer); _pointer96 = true; _stroke96Terrain = true;
                if (tool != "HTAD") BrushToward96(hit.Position);
                return true;
            case "WMOV":
                if (hit is null) { Status = "No terrain under the pointer."; return true; }
                var body = WaterBody96(hit.Position);
                if (body is null) { Status = "No water under the pointer."; return true; }
                _editor.BeginTerrainStroke(ActiveLayer);
                _waterHeightBeforeMove98 = WaterHeight;
                _waterBody96 = body.Value.Cells; _waterStart96 = body.Value.Height; WaterHeight = _waterStart96;
                _pointer96 = true; _stroke96Terrain = true; return true;
            case "ESEC": AddSection96(ray); return true;
            case "DSEC":
                if (hit is null) { Status = "No ground under the pointer."; return true; }
                DeleteSection96(hit); return true;
            case "DSBX": case "SLBX": case "TLBX":
                if (hit is null) { Status = "No terrain under the pointer."; return true; }
                var en = EN96(hit.Position); _boxStart96 = new(en.East, en.North); BoxDragEnd96 = _boxStart96.Value; _pointer96 = true; return true;
            case "DGET": GetDisplacement96(hit); return true;
            case "PGET":
                if (hit is null) { Status = "No terrain under the pointer."; return true; }
                GetTexture96(hit); return true;
            case "COPY":
                if (hit is null) { Status = "No terrain under the pointer."; return true; }
                if (HasClipboard96) { Paste96(hit.Position); return true; }
                // Nothing copied with Select area: duplicate the selected object here (build 94 Copy object).
                if (_editor.Selection is not { } original)
                {
                    Status=SelectVisibleObject98(ray) is null?"Select an area or point at an object to copy.":"Choose where to place the copy.";
                    return true;
                }
                if (Ground(ray) is not { } spot) { Status = "No current terrain triangle under pointer."; return true; }
                _editor.Duplicate(original, spot, original.Session == SessionScope ? ActiveLayer : _editor.ReadActor(original).Layer); return true;
            case "ARUL":
                if (hit is null) { Status = "No terrain under the pointer."; return true; }
                _rulerDraft96 = new() { A = SurveyorExtras96.A(hit.Position), B = SurveyorExtras96.A(hit.Position) };
                _rulerDraftRevision96++;
                _rulerDrag96 = Extras96.Rulers.Count; _rulerEnd96 = 1; _pointer96 = true; return true;
            case "MRUL":
            {
                _rulerDrag96 = NearestRulerEnd96(x, y, out _rulerEnd96);
                if (_rulerDrag96 < 0) { Status = "Touch a ruler end to move it."; return true; }
                var ruler = Extras96.Rulers[_rulerDrag96];
                _rulerDraft96 = new() { A = ruler.A, B = ruler.B };
                _rulerDraftRevision96++;
                _pointer96 = true;
                return true;
            }
            case "DRUL":
            {
                int r = NearestRuler96(x, y); if (r < 0) { Status = "Touch a ruler to delete it."; return true; }
                CommitCameraRulerEdit96(candidate => candidate.Rulers.RemoveAt(r));
                return true;
            }
            case "ACAM":
            {
                if (hit is null) { Status = "No terrain under the pointer."; return true; }
                PlaceCamera98(hit.Position);
                return true;
            }
            case "MCAM": BeginCameraMove98(NearestCamera96(x, y)); return true;
            case "DCAM":
            {
                int c = NearestCamera96(x, y); if (c < 0) { Status = "Touch a camera to delete it."; return true; }
                DeleteCamera98(CameraPoints98[c]);
                return true;
            }
            case "OAHT":
            {
                var selected = SelectVisibleObject98(ray); if (selected is null) { Status = "Touch an object to adjust its height."; return true; }
                var actor = _editor.ReadActor(selected.Actor); _strokeActor96 = selected.Actor; _strokeActorStart96 = actor.Position;
                _editor.BeginPoseStroke(selected.Actor); _pointer96 = true; _stroke96Pose = true; return true;
            }
            case "OPRO":
            {
                var selected = SelectVisibleObject98(ray); if (selected is null) { Status = "Touch an object to edit its properties."; return true; }
                OpenDialog96?.Invoke("Properties", selected.Actor); return true;
            }
            case "SPRO": case "TPRO":
            {
                bool track = tool == "TPRO";
                var stretch = _editor.PickPropertiesSpline98(ray, track);
                if (stretch is null)
                {
                    Status = track ? "Touch a track to edit its properties." : "Touch a scenery spline to edit its properties.";
                    return true;
                }
                SelectedStretch96 = stretch;
                OpenDialog96?.Invoke("Properties", stretch.Value);
                return true;
            }
            case "AUTO":
            {
                var stretch = PickSplineToolStretch98(ray); if (stretch is null) { Status = "Touch a road."; return true; }
                ToggleTraffic96(stretch.Value); return true;
            }
            case "TOGJ": ToggleJunction96(ray); return true;
            case "GECU":
            {
                var stretch = PickSplineToolStretch98(ray); if (stretch is null || hit is null) { Status = "Touch a track."; CurveRadius96 = null; return true; }
                float? radius = _editor.CurveRadius96(stretch.Value, hit.Position);
                CurveRadius96 = radius is { } rr ? (hit.Position, rr) : null;
                Status = radius is { } r0 ? (r0 >= 100000 ? "Curve radius: straight" : "Curve radius: " + r0.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " m") : "No curve information for this spline.";
                return true;
            }
            case "OSHT": case "TSHT":
            {
                var point = PickPoint96(); if (point is null) { Status = "Touch a spline point."; return true; }
                _editor.RequireSplineHeightKnot98(point.Value);
                _strokePoint96 = point; _strokePointStart96 = _editor.PointPosition20(point.Value);
                _editor.BeginSplineMoveStroke98(ActiveLayer); _pointer96 = true; _stroke96Track = true; return true;
            }
            case "OSPD": case "TSPD": DeleteSplinePoint96(); return true;
            case "OSPI": case "TSPI": InsertSplinePoint96(ray, hit?.Position); return true;
            case "OSPF": case "TSPF": SmoothSpline96(ray); return true;
            case "OGVH": case "GEVH":
            {
                var point = PickPoint96(); if (point is null) { Status = "Touch a spline point."; return true; }
                float height = _editor.PointPosition20(point.Value).Z;
                if (tool == "OGVH") _objectVertexHeight98 = height;
                else _trackVertexHeight98 = height;
                Status = "Vertex height: " + height.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m";
                return true;
            }
            case "OAVH": case "APVH":
            {
                var point = PickPoint96(); if (point is null) { Status = "Touch a spline point."; return true; }
                float height = tool == "OAVH" ? _objectVertexHeight98 : _trackVertexHeight98;
                _editor.EditSplineElevation98("Apply vertex height", ActiveLayer, point.Value, null, height);
                return true;
            }
            case "GEGR": case "APGR": case "ORGR": case "CGRA": GradeSpline98(tool, ray, hit); return true;
            case "TRGT": case "TRST": case "TMAD": case "TRAD": TriggerRadius96Tool(tool, ray, x, y); return true;
            case "XGET":
                GetSurveyorTrain98(ray);
                return true;
            case "XMOV": case "XROT": case "XDEL": case "XRHD":
                return DispatchTrainEdit98(tool, ray);
            case "XDCP": return DispatchSurveyorCoupler98(x, y, ray);
            case "XPRO":
            {
                if (PickTrainVehicle96(ray) is not { } picked)
                {
                    Status = "Touch a vehicle to edit its properties.";
                    return true;
                }
                _trainSelection93 = picked.Train;
                _trainVehicle93 = picked.Ordinal;
                OpenDialog96?.Invoke("TrainProperties", picked);
                return true;
            }
        }
        return true;
    }

    private void DispatchPointerMove96(float x, float y, SurveyorWorldRay ray)
    {
        bool moved = x != _lastX96 || y != _lastY96;
        float dy = y - _lastY96; _lastX96 = x; _lastY96 = y;
        float d = UiDensity93 > 0 ? UiDensity93 : 1;
        switch (_tool96)
        {
            case "XMOV": PreviewTrainMove98(ray); return;
            case "WOAD":
                if (moved && Ground(ray) is { } origin) _editor.PreviewPose(origin);
                return;
            case "TracksideMove":
                if (moved) _editor.PreviewTracksideMove98(ray,_viewCamera90,_viewSize90);
                return;
            case "TRAD" when _radiusActor98.HasValue: MoveTracksideRadius98(dy); return;
            case "HTAD":
            {
                if (dy == 0) return;
                float metres = -dy / d * .05f * MathF.Max(.2f, HeightStrength);
                var anchor = EN96(_anchor96); float radius = BrushRadius;
                _editor.TerrainStroke96(t => t.SetHeights96(Brush96(anchor.East, anchor.North, radius, (h, w) => h + metres * w)));
                return;
            }
            case "HTUS": case "HTPL":
            {
                var hit = Hit96(ray); if (hit is not null) BrushToward96(hit.Position); return;
            }
            case "WMOV":
            {
                if (_waterBody96 is not { } cells) return;
                float h = Math.Clamp(_waterStart96 - (y - _downY96) / d * .05f, -3000, 3000);
                if (BitConverter.SingleToUInt32Bits(h)==BitConverter.SingleToUInt32Bits(WaterHeight))
                {
                    _editor.RefreshHeldWaterPreview05();
                    return;
                }
                var map = cells.Keys.ToDictionary(k => k, _ => (float?)h);
                _editor.TerrainWaterStroke05(t => t.SetWater96(map));
                WaterHeight = h;
                return;
            }
            case "DSBX": case "SLBX": case "TLBX":
            {
                var hit = Hit96(ray); if (hit is null) return; var en = EN96(hit.Position); BoxDragEnd96 = new(en.East, en.North); return;
            }
            case "ARUL": case "MRUL":
            {
                if (!moved && _tool96 == "MRUL") return;
                var hit = Hit96(ray); if (hit is null || _rulerDraft96 is not { } ruler) return;
                if (_tool96 == "MRUL" && !SurveyorExtras96.CanMoveRulerEnd96(
                    SurveyorExtras96.V(_rulerEnd96 == 0 ? ruler.B : ruler.A), hit.Position)) return;
                if (_rulerEnd96 == 0) ruler.A = SurveyorExtras96.A(hit.Position);
                else ruler.B = SurveyorExtras96.A(hit.Position);
                _rulerDraftRevision96++;
                return;
            }
            case "MCAM":
            {
                if (!moved && !_cameraDraftNativePose98.HasValue) return;
                var hit = Hit96(ray); if (hit is null || _cameraDrag96 < 0 || _cameraDrag96 >= CameraPoints98.Count) return;
                if (NativeCameraMoveActive98) RetargetNativeCameraMove98?.Invoke(hit.Position);
                else _cameraDraftPosition96 = SurveyorExtras96.A(hit.Position + Vector3.UnitY * 3f);
                return;
            }
            case "OAHT":
            {
                if (_strokeActor96 is null) return;
                float metres = -(y - _downY96) / d * .05f;
                _editor.PreviewPose(_strokeActorStart96 with { ZBits = BitConverter.SingleToUInt32Bits(_strokeActorStart96.Z + metres) }); return;
            }
            case "OSHT": case "TSHT":
            {
                if (_strokePoint96 is not { } point) return;
                float metres = -(y - _downY96) / d * .05f;
                var position = _strokePointStart96 with { ZBits = BitConverter.SingleToUInt32Bits(_strokePointStart96.Z + metres) };
                if (position != _editor.PointPosition20(point)) _editor.MoveHeightPointInStroke98(point, position);
                return;
            }
        }
    }

    private SurveyorExtras96.Ruler? _rulerDraft96;
    private float[]? _cameraDraftPosition96;
    private long _rulerDraftRevision96;
    internal long RulerDraftRevision96 => _rulerDraft96 is null ? -1 : _rulerDraftRevision96;

    internal IEnumerable<SurveyorExtras96.Ruler> DisplayRulers96()
    {
        for (int i = 0; i < Extras96.Rulers.Count; i++)
            yield return i == _rulerDrag96 && _rulerDraft96 is { } draft ? draft : Extras96.Rulers[i];
        if (_rulerDrag96 == Extras96.Rulers.Count && _rulerDraft96 is { } added)
            yield return added;
    }

    internal float[] DisplayCameraPosition96(int index) =>
        index == _cameraDrag96 && _cameraDraftPosition96 is { } draft ? draft : CameraPoints98[index].Position;

    private void FinishPointer96()
    {
        if (_rulerDraft96 is { } ruler)
        {
            if (_rulerDrag96 == Extras96.Rulers.Count)
            {
                // ANG1 0x483f08 removes new rulers shorter than a metre.
                if (SurveyorExtras96.RulerRun96(SurveyorExtras96.V(ruler.A), SurveyorExtras96.V(ruler.B)).LengthSquared >= 1f)
                    CommitCameraRulerEdit96(candidate => candidate.Rulers.Add(ruler));
            }
            else
            {
                var original = Extras96.Rulers[_rulerDrag96];
                if (!ruler.A.AsSpan().SequenceEqual(original.A) || !ruler.B.AsSpan().SequenceEqual(original.B))
                {
                    CommitCameraRulerEdit96(candidate => candidate.Rulers[_rulerDrag96] = ruler);
                }
            }
            return;
        }
        if (_cameraDraftPosition96 is { } position)
        {
            var camera = CameraPoints98[_cameraDrag96];
            if (_cameraDraftNativePose98 is { } nativePose && camera.NativeId is uint id)
                _editor.MoveCameraFromTerrain98(camera.NativeSession, id, nativePose.Eye, nativePose.Target);
            else if (!position.AsSpan().SequenceEqual(camera.Position)) MoveCamera98(camera, position);
            return;
        }
        if (_tool96 == "XMOV") { FinishTrainMove98(); return; }
        if (_tool96 == "TracksideMove") { _editor.FinishTracksideMove98(true); return; }
        if (_radiusActor98.HasValue) { FinishTracksideRadius98(true); return; }
        if (_stroke96Terrain || _stroke96Track || _stroke96Pose) { if (_editor.InStroke) _editor.EndStroke(); }
        if (_tool96 is "DSBX" or "SLBX" or "TLBX" && _boxStart96 is { } a)
        {
            var b = BoxDragEnd96;
            if (MathF.Abs(a.X - b.X) < 2 || MathF.Abs(a.Y - b.Y) < 2) { Status = "Drag a larger area."; return; }
            Selection96 = (new(MathF.Min(a.X, b.X), MathF.Min(a.Y, b.Y)), new(MathF.Max(a.X, b.X), MathF.Max(a.Y, b.Y)));
            SelectionKind96 = _tool96 == "DSBX" ? "disp" : _tool96 == "SLBX" ? "paint" : "tools";
            if (_tool96 == "TLBX") Copy96();
        }
    }

    // ---- terrain helpers ---------------------------------------------------------------------------------------------
    private Dictionary<(long, long), float> Brush96(float east, float north, float radius, Func<float, float, float> next)
    {
        var map = new Dictionary<(long, long), float>();
        foreach (var v in _editor.GroundOwner06().HeightDisc13(east, north, radius))
        {
            float w = 1 - v.Distance / radius;
            float h = next(v.Height, w);
            if (h != v.Height) map[(v.X, v.Y)] = h;
        }
        return map;
    }
    private void BrushToward96(Vector3 at)
    {
        var en = EN96(at); float target = _strokeTarget96, rate = Math.Clamp(.25f + HeightStrength * .15f, .05f, 1f);
        _editor.TerrainStroke96(t => t.SetHeights96(Brush96(en.East, en.North, BrushRadius, (h, w) => h + (target - h) * Math.Clamp(w * 1.6f * rate, 0, 1))));
    }
    private static readonly (int X, int Y)[] WaterNeighbors06 = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private (Dictionary<(int BX, int BY, short X, short Y), float?> Cells, float Height)? WaterBody96(Vector3 at)
    {
        var ground = _editor.GroundOwner06();
        var sectors = new Dictionary<(int, int), Dictionary<(short, short), float>?>();
        bool TryHeight((int BX, int BY, short X, short Y) cell, out float height)
        {
            var sector = (cell.BX, cell.BY);
            if (!sectors.TryGetValue(sector, out var water))
                sectors[sector] = water = ground.WaterLookup06(sector.BX, sector.BY);
            height = 0;
            return water is not null && water.TryGetValue((cell.X, cell.Y), out height);
        }

        var en = EN96(at);
        int bx = (int)MathF.Floor(en.East / 720), by = (int)MathF.Floor(en.North / 720);
        var start = (bx, by, (short)MathF.Floor((en.East - bx * 720f) / 20), (short)MathF.Floor((en.North - by * 720f) / 20));
        if (!TryHeight(start, out float height)) return null;
        var result = new Dictionary<(int BX, int BY, short X, short Y), float?>(); var queue = new Queue<(int, int, short, short)>(); queue.Enqueue(start); result[start] = height;
        while (queue.Count > 0)
        {
            var (cbx, cby, cx, cy) = queue.Dequeue();
            foreach (var (dx, dy) in WaterNeighbors06)
            {
                int gx = cbx * 36 + cx + dx, gy = cby * 36 + cy + dy;
                int nbx = (int)Math.Floor(gx / 36d), nby = (int)Math.Floor(gy / 36d);
                var next = (nbx, nby, (short)(gx - nbx * 36), (short)(gy - nby * 36));
                if (result.ContainsKey(next) || !TryHeight(next, out float h) || h != height) continue;
                if (result.Count >= 200000)
                    throw new InvalidOperationException("This connected water body exceeds the editor's adjustment limit.");
                result[next] = h; queue.Enqueue(next);
            }
        }
        return (result, height);
    }
    private void AddSection96(SurveyorWorldRay ray)
    {
        var ground = _editor.GroundOwner06();
        var boards = ground.Sections;
        if (boards.Count == 0) { Status = "No ground loaded."; return; }
        // Intersect with the ground plane at the mean height of the nearest board.
        var r = ray.Normalized();
        if (MathF.Abs(r.Direction.Y) < 1e-4f) { Status = "Point at the ground where the new section should go."; return; }
        SurveyorNativeGroundSection? nearest = null;
        float bestDistance = float.MaxValue;
        foreach (var b in boards)
        {
            var centre = new Vector3(b.X * 720f + 360, 0, -(b.Y * 720f + 360));
            float dist = (new Vector2(centre.X, centre.Z) - new Vector2(r.Origin.X, r.Origin.Z)).LengthSquared;
            if (dist < bestDistance) { bestDistance = dist; nearest = b; }
        }
        float planeY = nearest is null ? 0 : ground.BoardHeights08(nearest.X, nearest.Y).Average();
        float t = (planeY - r.Origin.Y) / r.Direction.Y; if (t <= 0) { Status = "Point at the ground where the new section should go."; return; }
        var p = r.Origin + r.Direction * t; float east = p.X, north = -p.Z;
        int x = (int)MathF.Floor(east / 720), y = (int)MathF.Floor(north / 720);
        if (boards.Any(b => b.X == x && b.Y == y)) { Status = "There is already ground here."; return; }
        var source = boards.FirstOrDefault(b => (Math.Abs(b.X - x) + Math.Abs(b.Y - y)) == 1);
        if (source is null) { Status = "New ground must join existing ground."; return; }
        // Height: the mean of the neighbour's facing edge, so the new section joins without a step.
        var edge = new List<float>();
        for (int i = 2; i <= 74; i++)
        {
            int px = x > source.X ? 74 : x < source.X ? 2 : i, py = y > source.Y ? 74 : y < source.Y ? 2 : i;
            edge.Add(BitConverter.UInt32BitsToSingle(ground.HeightBitsAt97f11(source.X, source.Y, px, py)));
        }
        SurveyorNativeKuid? material = GroundExtendMode96 == 1 && _paintAsset18 is { } paint ? paint : GridGround96();
        _editor.AddGround96(x, y, source.X, source.Y, edge.Count > 0 ? edge.Average() : 0, material, ActiveLayer);
        Status = "Section added.";
    }
    public SurveyorNativeKuid? GridGround96()
    {
        foreach (var key in _editor.GroundPalette18) if (key.User == -1 && key.Content == 6270) return key;
        return null;
    }
    private void DeleteSection96(SurveyorTerrainHit hit)
    {
        if (_editor.GroundOwner06().Sections.Count <= 1)
        { Status = SurveyorDialogs96.Strings.GetValueOrDefault("$svyr_warn_delete_last_section", "You can not delete the last section!"); return; }
        int x = hit.SectorX, y = hit.SectorY; byte layer = ActiveLayer;
        OpenDialog96?.Invoke("Warning", ((string)SurveyorDialogs96.Strings.GetValueOrDefault("$svyr_warn_delete_section", "Delete this section?"), (Action)(() =>
        {
            try { _editor.RemoveBoard20(x, y, layer); Status = "Section deleted."; }
            catch (Exception error) when (InputError(error)) { Status = "Delete refused: " + error.Message; }
        })));
    }
    private IEnumerable<(long X, long Y)> BoardPoints96(int x, int y)
    {
        for (int py = 0; py < 72; py++) for (int px = 0; px < 72; px++) yield return ((long)x * 72 + px, (long)y * 72 + py);
    }
    private void FillGrid96()
    {
        if (_paintAsset18 is not { } material) { Status = "Choose a texture first."; return; }
        var ray = CentreRay96?.Invoke(); var hit = ray is { } r ? Hit96(r) : null;
        if (hit is null) { Status = SurveyorDialogs96.Strings.GetValueOrDefault("$svyr_warn_no_section", "Please move to the section you wish to fill!"); return; }
        int x = hit.SectorX, y = hit.SectorY; byte rotation = PaintRotation96;
        _editor.TerrainEdit96("Fill grid", ActiveLayer, t => t.PaintLogical96(BoardPoints96(x, y), material, rotation));
        Status = "Section filled.";
    }
    private void FillSelection96()
    {
        if (_paintAsset18 is not { } material || Selection96 is not { } selection) return;
        byte rotation = PaintRotation96;
        long x0 = (long)MathF.Ceiling(selection.A.X / 10), y0 = (long)MathF.Ceiling(selection.A.Y / 10);
        long x1 = (long)MathF.Floor(selection.B.X / 10), y1 = (long)MathF.Floor(selection.B.Y / 10);
        _editor.TerrainEdit96("Fill area", ActiveLayer, t => t.PaintBox11(x0, y0, x1, y1, material, rotation));
    }
    private void GetTexture96(SurveyorTerrainHit hit)
    {
        var en = EN96(hit.Position);
        long lx = (long)MathF.Round(en.East / 10), ly = (long)MathF.Round(en.North / 10);
        var (loaded, resource, rotation) = _editor.GroundOwner06().DominantTexture10(lx, ly, hit.SectorX, hit.SectorY);
        if (!loaded) { Status = "No ground under the pointer."; return; }
        if (resource is not { } key) { Status = "No texture here."; return; }
        if (!_editor.GroundPalette18.Contains(key)) { Status = "This texture (" + key + ") is not in the loaded texture palette."; return; }
        SelectPaintAsset18(key);
        TextureDirection96 = ((rotation & 15) - 4) & 15;
        TextureScale96 = Math.Min(14, rotation >> 4);
        SetTool(TerrainAllowed93 ? SurveyorEditorTool.Paint : SurveyorEditorTool.None);
        _catalogueGetReveal98 = ("TXTL", key.ToString());
        Status = "Texture: " + GroundName96(key);
    }
    public Func<SurveyorNativeKuid, string>? GroundNames96 { get; set; }
    private string GroundName96(SurveyorNativeKuid key) => GroundNames96?.Invoke(key) ?? key.ToString();

    // ---- displacement --------------------------------------------------------------------------------------------------
    private static float Plane96((Vector2 A, Vector2 B) box, float a, float b, float c, float d, float east, float north)
    {
        float u = box.B.X > box.A.X ? (east - box.A.X) / (box.B.X - box.A.X) : 0, v = box.B.Y > box.A.Y ? (north - box.A.Y) / (box.B.Y - box.A.Y) : 0;
        return (a * (1 - u) + b * u) * (1 - v) + (c * (1 - u) + d * u) * v;
    }
    private (float A, float B, float C, float D) Corners96(List<SurveyorGndFast96.Board> boards, (Vector2 A, Vector2 B) s)
    {
        float H(float e, float n) => SurveyorGndFast96.HeightOf(boards, (long)MathF.Round(e / 10), (long)MathF.Round(n / 10)) ?? 0;
        return (H(s.A.X, s.A.Y), H(s.B.X, s.A.Y), H(s.A.X, s.B.Y), H(s.B.X, s.B.Y));
    }
    private static IEnumerable<(long X, long Y, float Height)> DisplacementPoints07(
        List<SurveyorGndFast96.Board> boards, (Vector2 A, Vector2 B) s)
        => SurveyorGndFast96.LoadedBox04(boards, (long)MathF.Ceiling(s.A.X / 10), (long)MathF.Ceiling(s.A.Y / 10),
            (long)MathF.Floor(s.B.X / 10), (long)MathF.Floor(s.B.Y / 10));

    private void ResetDisplacement96()
    {
        if (Selection96 is not { } s) return;
        var boards = _editor.Boards96(); var c = Corners96(boards, s); var map = new Dictionary<(long, long), float>();
        foreach (var (x, y, _) in DisplacementPoints07(boards, s))
            map[(x, y)] = Plane96(s, c.A, c.B, c.C, c.D, x * 10f, y * 10f);
        _editor.TerrainEdit96("Reset displacement", ActiveLayer, t => t.SetHeights96(map));
    }
    internal SurveyorDisplacement96 CaptureDisplacement96((Vector2 A, Vector2 B) s, string name, string description)
    {
        var boards = _editor.Boards96(); var c = Corners96(boards, s);
        long x0 = (long)MathF.Ceiling(s.A.X / 10), x1 = (long)MathF.Floor(s.B.X / 10), y0 = (long)MathF.Ceiling(s.A.Y / 10), y1 = (long)MathF.Floor(s.B.Y / 10);
        int w = (int)Math.Max(1, x1 - x0 + 1), h = (int)Math.Max(1, y1 - y0 + 1); var values = new float[w * h];
        // When a narrow selection contains no grid vertex on one axis, the original output still has one sample.
        foreach (var (x, y, height) in SurveyorGndFast96.LoadedBox04(boards, x0, y0, x0 + w - 1, y0 + h - 1))
            values[(int)(y - y0) * w + (int)(x - x0)] =
                height - Plane96(s, c.A, c.B, c.C, c.D, x * 10f, y * 10f);
        return new() { Name = name, Description = description, Width = w, Height = h, Values = values };
    }
    public void SaveDisplacement96(string name, string description)
        => TrySaveDisplacement98(name, description);

    internal bool TrySaveDisplacement98(string name, string description)
    {
        if (Selection96 is not { } s || SelectionKind96 != "disp") { Status = "Select a displacement area first."; return false; }
        var map = CaptureDisplacement96(s, name.Trim().Length > 0 ? name.Trim() : "Displacement", description);
        try { map.Save(StateRoot96?.Invoke() ?? Path.GetTempPath()); } catch (Exception error) when (error is IOException or UnauthorizedAccessException) { Status = "Save refused: " + error.Message; return false; }
        _displacements96 = null;
        var refreshed = Displacements96.ToList();
        _displacement96 = Math.Max(0, refreshed.FindIndex(m => m.Original98 is null && m.Name == map.Name));
        if (_pickedDisplacement09 is { } picked) refreshed.Add(picked);
        _displacements96 = refreshed;
        Status = "Displacement saved: " + map.Name;
        return true;
    }
    private void GetDisplacement96(SurveyorTerrainHit? hit)
    {
        (Vector2 A, Vector2 B) area;
        if (Selection96 is { } s && SelectionKind96 == "disp") area = s;
        else if (hit is not null) { var en = EN96(hit.Position); float r = BrushRadius; area = (new(en.East - r, en.North - r), new(en.East + r, en.North + r)); }
        else { Status = "Touch the ground to take its displacement."; return; }
        var map = CaptureDisplacement96(area, "Picked displacement", "");
        _displacements96 = Displacements96.Where(m => !ReferenceEquals(m, _pickedDisplacement09)).Append(map).ToList();
        _pickedDisplacement09 = map;
        _displacement96 = _displacements96.Count - 1;
        Status = "Displacement picked (" + map.Width + " x " + map.Height + ").";
    }
    private void ApplyDisplacement96()
    {
        if (Selection96 is not { } s || CurrentDisplacement96 is not { } map) return;
        var boards = _editor.Boards96(); var result = new Dictionary<(long, long), float>();
        float angle = DisplacementDirection96 / 16f * MathF.Tau, cos = MathF.Cos(angle), sin = MathF.Sin(angle), scale = DisplacementScale96;
        var centre = (s.A + s.B) * .5f; var half = (s.B - s.A) * .5f;
        var span = s.B - s.A;
        byte[]? original = map.Original98?.ReadIntensity();
        if (original is not null && (span.X <= 0 || span.Y <= 0)) return;
        foreach (var (x, y, h) in DisplacementPoints07(boards, s))
        {
            if (original is not null)
            {
                float east = (x * 10f - s.A.X) / span.X, north = (y * 10f - s.A.Y) / span.Y;
                if (east >= 0 && east <= 1 && north >= 0 && north <= 1)
                    result[(x, y)] = OriginalSurveyorDisplacement98.HeightAt(original, east, north, DisplacementDirection96, scale);
                continue;
            }
            float dx = x * 10f - centre.X, dy = y * 10f - centre.Y;
            float rx = dx * cos + dy * sin, ry = -dx * sin + dy * cos;
            float u = half.X > 0 ? rx / half.X * .5f + .5f : .5f, v = half.Y > 0 ? ry / half.Y * .5f + .5f : .5f;
            if (u < 0 || u > 1 || v < 0 || v > 1) continue;
            result[(x, y)] = h + map.Sample(u, v) * scale;
        }
        _editor.TerrainEdit96("Fill displacement", ActiveLayer, t => t.SetHeights96(result));
    }
    public void CycleDisplacement96(int delta)
    {
        if (Displacements96.Count == 0) return;
        _displacement96 = ((_displacement96 + delta) % Displacements96.Count + Displacements96.Count) % Displacements96.Count;
    }

    // ---- rulers / cameras (screen-space picking) --------------------------------------------------------------------
    private int NearestRulerEnd96(float x, float y, out int end)
    {
        end = 0; int best = -1; float bestD = 28 * (UiDensity93 > 0 ? UiDensity93 : 1);
        for (int i = 0; i < Extras96.Rulers.Count; i++)
            for (int e = 0; e < 2; e++)
            {
                var p = ProjectUi96?.Invoke(SurveyorExtras96.V(e == 0 ? Extras96.Rulers[i].A : Extras96.Rulers[i].B)); if (p is not { } s) continue;
                float dd = (s - new Vector2(x, y)).Length; if (dd < bestD) { bestD = dd; best = i; end = e; }
            }
        return best;
    }
    private int NearestRuler96(float x, float y)
    {
        int best = -1; float bestD = 24 * (UiDensity93 > 0 ? UiDensity93 : 1); var q = new Vector2(x, y);
        for (int i = 0; i < Extras96.Rulers.Count; i++)
        {
            if (ProjectUi96?.Invoke(SurveyorExtras96.V(Extras96.Rulers[i].A)) is not { } a || ProjectUi96?.Invoke(SurveyorExtras96.V(Extras96.Rulers[i].B)) is not { } b) continue;
            var ab = b - a; float t = ab.LengthSquared > 0 ? Math.Clamp(Vector2.Dot(q - a, ab) / ab.LengthSquared, 0, 1) : 0;
            float dd = (a + ab * t - q).Length; if (dd < bestD) { bestD = dd; best = i; }
        }
        return best;
    }
    private int NearestCamera96(float x, float y)
    {
        int best = -1; float bestD = 32 * (UiDensity93 > 0 ? UiDensity93 : 1);
        var cameras = CameraPoints98;
        for (int i = 0; i < cameras.Count; i++)
        {
            if (ProjectUi96?.Invoke(SurveyorExtras96.V(cameras[i].Position)) is not { } s) continue;
            float dd = (s - new Vector2(x, y)).Length; if (dd < bestD) { bestD = dd; best = i; }
        }
        return best;
    }

    // ---- copy / paste (Tools) ----------------------------------------------------------------------------------------
    private void Copy96()
    {
        if (Selection96 is not { } s) return;
        var boards = _editor.Boards96(); byte[] bytes = _editor.GroundBytes96;
        var clip = new SurveyorClipboard96 { CentreEast = (s.A.X + s.B.X) * .5f, CentreNorth = (s.A.Y + s.B.Y) * .5f };
        long cx = (long)MathF.Round(clip.CentreEast / 10), cy = (long)MathF.Round(clip.CentreNorth / 10);
        float baseHeight = float.MaxValue;
        var boardBySector = boards.ToDictionary(board => (board.X,board.Y));
        foreach (var (x,y,h,source) in SurveyorGndFast96.LoadedBoxWithBoards15(boards,
            (long)MathF.Ceiling(s.A.X/10),(long)MathF.Ceiling(s.A.Y/10),
            (long)MathF.Floor(s.B.X/10),(long)MathF.Floor(s.B.Y/10)))
        {
            baseHeight = MathF.Min(baseHeight, h); clip.Heights.Add(((int)(x - cx), (int)(y - cy), h));
            var board = boardBySector.GetValueOrDefault(((int)Math.Floor(x/72d),(int)Math.Floor(y/72d))) ?? source;
            int px = (int)(x - (long)board.X * 72 + 2), py = (int)(y - (long)board.Y * 72 + 2);
            int vertex = py * 76 + px;
            var layers = SurveyorGndFast96.CopiedMaterials09(bytes, board, vertex);
            if (layers.Length != 0) clip.Textures.Add(((int)(x - cx), (int)(y - cy), layers));
        }
        clip.BaseHeight = baseHeight == float.MaxValue ? 0 : baseHeight;
        for (int i = 0; i < clip.Heights.Count; i++) clip.Heights[i] = (clip.Heights[i].Dx, clip.Heights[i].Dy, clip.Heights[i].Height - clip.BaseHeight);
        foreach (var (actor, record) in _editor.Actors96(SessionScope))
        {
            if ((_editor.EffectiveLayerFlags(record.Layer) & 4) != 0) continue;
            float east = (float)(record.Position.SectorX * 720d + record.Position.X), north = (float)(record.Position.SectorY * 720d + record.Position.Y);
            if (east < s.A.X || east > s.B.X || north < s.A.Y || north > s.B.Y) continue;
            var (carried,knots)=_editor.ClipboardCompoundProof04(actor,record);
            clip.Objects.Add((record.Asset, east - clip.CentreEast, north - clip.CentreNorth,
                record.Position.Z - clip.BaseHeight, record.YawBits, carried, knots));
        }
        var view = _editor.TrackView96();
        var inside = view.Points.Where(p => { var w = SurveyorSourcePacketView96.World(p.Value); return w.X >= s.A.X && w.X <= s.B.X && -w.Z >= s.A.Y && -w.Z <= s.B.Y; }).Select(p => p.Key).ToHashSet();
        var copiedEndpoints = new HashSet<uint>();
        var bridgeMembers = new HashSet<uint>();
        foreach (var link in view.Links.Values)
        {
            if (link.Kind != "rBkt" || !_editor.TrackHandleVisible96(link.Id) ||
                !inside.Contains(link.Start) || !inside.Contains(link.End) ||
                ParseKuid96(link.Kuid) is not { } asset || !_editor.CanCopyStandaloneBridge98(link,asset)) continue;
            clip.TrackStretches.Add((link.Id,link.Start,link.End,asset,Side96(link.Start,link.Id),Side96(link.End,link.Id),
                (link.Flags&0x20u)!=0));
            copiedEndpoints.Add(link.Start);
            copiedEndpoints.Add(link.End);
            foreach (var child in link.Children) bridgeMembers.Add(child.Link);
        }
        foreach (var link in view.Links.Values)
        {
            if (link.Kind != "tSkt" || bridgeMembers.Contains(link.Id) || !_editor.TrackHandleVisible96(link.Id) ||
                !inside.Contains(link.Start) || !inside.Contains(link.End)) continue;
            if (ParseKuid96(link.Kuid) is not { } resource) continue;
            byte ss = Side96(link.Start, link.Id), es = Side96(link.End, link.Id);
            clip.TrackStretches.Add((link.Id, link.Start, link.End, resource, ss, es, (link.Flags & 0x20u) != 0));
            if ((link.Flags & 0x10u) != 0) clip.ElevatedTrack98.Add(link.Id);
            copiedEndpoints.Add(link.Start);
            copiedEndpoints.Add(link.End);
        }
        foreach (var id in inside)
        {
            if (!copiedEndpoints.Contains(id)) continue;
            var w = SurveyorSourcePacketView96.World(view.Points[id]);
            clip.TrackPoints.Add((id, w.X - clip.CentreEast, -w.Z - clip.CentreNorth, w.Y - clip.BaseHeight));
        }
        _clipboard96 = clip;
        _clipboardBounds98 = s;
        Status = "Copied: " + clip.Heights.Count + " ground points, " + clip.Objects.Count + " objects, " + clip.TrackStretches.Count + " track pieces.";
    }
    private void Paste96(Vector3 at)
    {
        if (_clipboard96 is not { } clip) { Status = "Select an area to copy first."; return; }
        if (!CanPasteClipboardChannels98(clip)) { Status = "Enable a paste option with copied content."; return; }
        Status = "";
        var en = EN96(at); long cx = (long)MathF.Round(en.East / 10), cy = (long)MathF.Round(en.North / 10);
        int turns = PasteQuarterTurns98;
        (int, int) Rot(int dx, int dy) => turns switch { 1 => (-dy, dx), 2 => (-dx, -dy), 3 => (dy, -dx), _ => (dx, dy) };
        (float, float) RotF(float dx, float dy) => turns switch { 1 => (-dy, dx), 2 => (-dx, -dy), 3 => (dy, -dx), _ => (dx, dy) };
        float targetBase = PasteAbsolute96 ? clip.BaseHeight : (_editor.GroundOwner06().FirstPaddedHeight12(cx, cy) ?? at.Y);
        if (TerrainAllowed93 && PasteHeight96 && clip.Heights.Count > 0)
        {
            var map = new Dictionary<(long, long), float>();
            foreach (var (dx, dy, h) in clip.Heights) { var (rx, ry) = Rot(dx, dy); map[(cx + rx, cy + ry)] = targetBase + h; }
            _editor.TerrainEdit96("Paste height", ActiveLayer, t => t.SetHeights96(map));
        }
        if (TerrainAllowed93 && PasteTextures96 && clip.Textures.Count > 0)
        {
            var palette = _editor.GroundPalette18.ToHashSet();
            var paint = new List<(long X, long Y, (SurveyorNativeKuid Resource, byte Weight, byte Rotation)[] Layers)>();
            foreach (var (dx, dy, layers) in clip.Textures)
            {
                if (layers.Any(layer => !palette.Contains(layer.Resource))) continue;
                var (rx, ry) = Rot(dx, dy);
                paint.Add((cx + rx, cy + ry, layers.Select(layer => (layer.Resource, layer.Weight,
                    (byte)((layer.Rotation & 0xf0) | ((layer.Rotation + turns * 4) & 15)))).ToArray()));
            }
            if (paint.Count != 0)
                _editor.TerrainEdit96("Paste textures", ActiveLayer, t => t.PastePaint09(paint));
        }
        var factorySpans = new HashSet<uint>();
        var factoryKnots = new Dictionary<uint,(uint Knot,byte Side)>();
        if (PasteObjects96)
            foreach (var o in clip.Objects)
            {
                var (rx, ry) = RotF(o.Dx, o.Dy); float east = en.East + rx, north = en.North + ry;
                int sx = (int)MathF.Floor(east / 720), sy = (int)MathF.Floor(north / 720);
                float yaw = BitConverter.UInt32BitsToSingle(o.Yaw) + turns * MathF.PI * .5f;
                try
                {
                    var created=_editor.Create(SessionScope, o.Asset, SurveyorNativeCoordinate.FromLocal((short)sx, (short)sy, east - sx * 720f, north - sy * 720f, targetBase + o.Height), BitConverter.SingleToUInt32Bits(yaw), ActiveLayer);
                    if (!PasteTrack96 || o.CarriedSpans.Length == 0) continue;
                    if (!clip.HasExternalJoin98(o.CarriedSpans))
                    {
                        factorySpans.UnionWith(o.CarriedSpans);
                        continue;
                    }
                    if (o.CarriedKnots is not { } originalKnots ||
                        clip.Objects.Any(other=>!ReferenceEquals(other.CarriedKnots,originalKnots) &&
                            other.CarriedKnots is { } knots && knots.Any(knot=>originalKnots.Any(original=>original.Knot==knot.Knot))))
                        continue;
                    var (_,newKnots)=_editor.ClipboardCompoundProof04(created,_editor.ReadActor(created));
                    if (newKnots is null || clip.MatchFactorySockets04(o.CarriedSpans,originalKnots,newKnots,
                        _editor.CanReuseCompoundSocket04) is not { Count: > 0 } sockets) continue;
                    foreach (var (oldKnot,newKnot) in sockets) factoryKnots.Add(oldKnot,newKnot);
                    factorySpans.UnionWith(o.CarriedSpans);
                }
                catch (Exception error) when (InputError(error)) { Status = "Some objects were not pasted: " + error.Message; }
            }
        if (PasteTrack96 && clip.TrackStretches.Where(stretch => !factorySpans.Contains(stretch.Id)).ToArray() is { Length: > 0 } stretches)
        {
            var endpoints = stretches.SelectMany(stretch => new[] { stretch.Start, stretch.End }).ToHashSet();
            try
            {
                _editor.TrackBatch96("Paste track", ActiveLayer, () =>
                {
                    var created = factoryKnots.ToDictionary(pair=>pair.Key,pair=>pair.Value.Knot);
                    foreach (var p in clip.TrackPoints)
                    {
                        if (!endpoints.Contains(p.Id) || created.ContainsKey(p.Id)) continue;
                        var (rx, ry) = RotF(p.Dx, p.Dy); float east = en.East + rx, north = en.North + ry;
                        int sx = (int)MathF.Floor(east / 720), sy = (int)MathF.Floor(north / 720);
                        created[p.Id] = _editor.CreateTrackPoint20(SurveyorNativeCoordinate.FromLocal((short)sx, (short)sy, east - sx * 720f, north - sy * 720f, targetBase + p.Height), ActiveLayer);
                    }
                    var elevated = new List<uint>();
                    foreach (var s in stretches)
                    {
                        if (!created.TryGetValue(s.Start, out uint a) || !created.TryGetValue(s.End, out uint b)) continue;
                        uint copy = _editor.CreateTrackStretch20(a,b,s.Resource,ActiveLayer,s.Straight,
                            factoryKnots.TryGetValue(s.Start,out var startSocket)?startSocket.Side:s.StartSide,
                            factoryKnots.TryGetValue(s.End,out var endSocket)?endSocket.Side:s.EndSide);
                        if (clip.ElevatedTrack98.Contains(s.Id)) elevated.Add(copy);
                    }
                    if (elevated.Count != 0) _editor.RetainPastedElevation98(elevated);
                });
            }
            catch (Exception error) when (InputError(error)) { Status = "Track was not pasted: " + error.Message; }
        }
        if (Status.Length == 0) Status = "Pasted.";
    }

    // ---- splines -------------------------------------------------------------------------------------------------------
    internal static SurveyorNativeKuid? ParseKuid96(string text)
    {
        var words = text.Trim().Trim('<', '>').Split(':');
        var numbers = words.Where(w => int.TryParse(w, out _)).ToArray();
        if (numbers.Length < 2) return null;
        int user = int.Parse(numbers[0], System.Globalization.CultureInfo.InvariantCulture); uint content = uint.Parse(numbers[1], System.Globalization.CultureInfo.InvariantCulture);
        return new SurveyorNativeKuid(content, unchecked((uint)user));
    }
    private byte Side96(uint point, uint handle)
    {
        foreach (var port in _editor.PointPorts20(point)) if (port.Handle == handle) return port.Side;
        return 0;
    }
    private uint? PickPoint96()
    {
        if (_viewCamera90 is not { } camera) return null;
        float fallbackRadius = 40 * (UiDensity93 > 0 ? UiDensity93 : 1);
        return OriginalMode93
            ? PickSplineEditKnot98(camera, _viewPixel90, _viewSize90, fallbackRadius)
            : _editor.PickTrackPoint20(camera, _viewPixel90, _viewSize90, fallbackRadius);
    }
    private void InsertSplinePoint96(SurveyorWorldRay ray,Vector3? ground)
    {
        Status=_editor.TryInsertSplineFromView98(ray,ground,_viewCamera90,_viewSize90,SplineToolTrackScope98)?"Spline point inserted.":"Touch a spline away from its endpoints.";
    }
    private void DeleteSplinePoint96()
    {
        var point = PickPoint96(); if (point is null) { Status = "Touch a spline point."; return; }
        var view = _editor.TrackView96(); var links = view.Links.Values.Where(l => l.Kind == "tSkt" && (l.Start == point || l.End == point)).ToArray();
        if (links.Length != 2 || _editor.IsJunctionPoint96(point.Value)) { Status = links.Length < 2 ? "Use Delete to remove a spline end." : "This point joins more than two splines."; return; }
        uint c = point.Value;
        var h1 = links[0]; var h2 = links[1];
        uint x = h1.Start == c ? h1.End : h1.Start, y = h2.Start == c ? h2.End : h2.Start;
        if (x == y) { Status = "This would close a loop of one spline."; return; }
        if (_editor.TryRemovePlainSplinePoint12(c, ActiveLayer))
        {
            Status = "Spline point deleted.";
            return;
        }
        // Keep the existing specialized path for authored assembly or junction ownership.
        (var keep, var drop, uint survivor) = !_editor.IsJunctionPoint96(y) ? (h1, h2, y) : !_editor.IsJunctionPoint96(x) ? (h2, h1, x) : (h1, h1, uint.MaxValue);
        if (survivor == uint.MaxValue) { Status = "Both neighbours are junctions; delete the point with the junction tools."; return; }
        _editor.CheckStretchEditable96(keep.Id); _editor.CheckStretchEditable96(drop.Id);
        _editor.CheckSplineSplice09(drop.Id);
        byte sideAtSurvivor = Side96(survivor, drop.Id); uint keepId = keep.Id, dropId = drop.Id; byte layer = ActiveLayer;
        _editor.SplineTransaction96("Delete spline point", layer, () =>
        {
            var g = _editor.Graph96;
            g.DeleteStretch(dropId, false);
            // Every port of the merged point needs its explicit side: the survivor's remaining ports keep theirs,
            // the kept stretch takes the side the removed stretch used at the survivor.
            var sides = new Dictionary<uint, byte>();
            foreach (var port in g.PointPorts20(survivor)) sides[port.Handle] = port.Side;
            sides[keepId] = sideAtSurvivor;
            g.ConnectPoints(survivor, c, sides);
        }, survivor);
        Status = "Spline point deleted.";
    }
    private void MovePoints96(string label, IReadOnlyList<(uint Point, SurveyorNativeCoordinate Position)> moves)
    {
        if (moves.Count == 0) return;
        foreach (var m in moves)
        {
            _editor.CheckPointMovable96(m.Point);
            _editor.RequireUnoccupiedSplinePoint98(m.Point);
        }
        _editor.SplineTransaction96(label, ActiveLayer, () => { foreach (var m in moves) _editor.MoveSplineKnotSource98(m.Point, m.Position); }, moves.Select(m => m.Point).ToArray());
    }
    /// <summary>The chain of points through 2-way spline points that contains a stretch.</summary>
    private List<uint> Chain96(uint stretch)
    {
        var view = _editor.TrackView96(); if (!view.Links.TryGetValue(stretch, out var first)) return new();
        var chain = new LinkedList<uint>(); chain.AddFirst(first.Start); chain.AddLast(first.End);
        var used = new HashSet<uint> { stretch };
        var points = new HashSet<uint> { first.Start, first.End };
        void Walk(bool forward)
        {
            for (int guard = 0; guard < 10000; guard++)
            {
                uint end = forward ? chain.Last!.Value : chain.First!.Value;
                int degree = 0, available = 0;
                uint next = 0, other = 0;
                foreach (var port in _editor.PointPorts20(end))
                {
                    if (!view.Links.TryGetValue(port.Handle, out var link) || link.Kind != "tSkt" ||
                        (link.Start != end && link.End != end)) continue;
                    degree++;
                    if (used.Contains(link.Id)) continue;
                    available++;
                    next = link.Id;
                    other = link.Start == end ? link.End : link.Start;
                }
                if (available != 1 || degree != 2) return;
                used.Add(next);
                if (!points.Add(other)) return;
                if (forward) chain.AddLast(other); else chain.AddFirst(other);
            }
        }
        Walk(true); Walk(false); return chain.ToList();
    }
    private void SmoothSpline96(SurveyorWorldRay ray)
    {
        var stretch = PickSplineToolStretch98(ray); if (stretch is null) { Status = "Touch a spline."; return; }
        var chain = Chain96(stretch.Value); if (chain.Count < 3) { Status = "Nothing to smooth: this spline has no inner points."; return; }
        var view = _editor.TrackView96(); var points = chain.Select(id => (id, view.Points[id])).ToList();
        var lengths = new float[points.Count]; for (int i = 1; i < points.Count; i++) { var a = SurveyorSourcePacketView96.World(points[i - 1].Item2); var b = SurveyorSourcePacketView96.World(points[i].Item2); lengths[i] = lengths[i - 1] + new Vector2(b.X - a.X, b.Z - a.Z).Length; }
        float total = lengths[^1]; if (total <= 0) return;
        float h0 = points[0].Item2.Z, h1 = points[^1].Item2.Z;
        var moves = new List<(uint, SurveyorNativeCoordinate)>();
        for (int i = 1; i < points.Count - 1; i++) moves.Add((points[i].id, points[i].Item2 with { ZBits = BitConverter.SingleToUInt32Bits(h0 + (h1 - h0) * lengths[i] / total) }));
        MovePoints96("Smooth spline height", moves);
        Status = "Spline height smoothed over " + (points.Count - 2) + " points.";
    }
    private void Gradient96Tool(string tool, SurveyorWorldRay ray, SurveyorTerrainHit? hit)
    {
        var stretch = PickSplineToolStretch98(ray); if (stretch is null || hit is null) { Status = "Touch a spline."; return; }
        var view = _editor.TrackView96(); var link = view.Links[stretch.Value];
        var a = view.Points[link.Start]; var b = view.Points[link.End]; var wa = SurveyorSourcePacketView96.World(a); var wb = SurveyorSourcePacketView96.World(b);
        bool startNear = (new Vector2(hit.Position.X - wa.X, hit.Position.Z - wa.Z)).LengthSquared <= (new Vector2(hit.Position.X - wb.X, hit.Position.Z - wb.Z)).LengthSquared;
        var near = startNear ? (link.Start, a, wa) : (link.End, b, wb); var far = startNear ? (link.End, b, wb) : (link.Start, a, wa);
        float run = new Vector2(far.Item3.X - near.Item3.X, far.Item3.Z - near.Item3.Z).Length; if (run <= .01f) { Status = "Spline is vertical."; return; }
        switch (tool)
        {
            case "GEGR": Gradient96 = (far.Item3.Y - near.Item3.Y) / run * 100; Status = "Gradient: " + Gradient96.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "%"; return;
            case "APGR":
            {
                float h = near.Item3.Y + Gradient96 / 100 * run; uint id = far.Item1; var pos = far.Item2;
                MovePoints96("Apply gradient", new[] { (id, pos with { ZBits = BitConverter.SingleToUInt32Bits(h) }) }); return;
            }
            default:
            {
                float h = near.Item3.Y; uint id = far.Item1; var pos = far.Item2;
                MovePoints96("Remove gradient", new[] { (id, pos with { ZBits = BitConverter.SingleToUInt32Bits(h) }) }); return;
            }
        }
    }
    private void ToggleTraffic96(uint stretch)
    {
        string key = "traffic:" + stretch;
        bool on = !Extras96.Names.ContainsKey(key);
        if (on) Extras96.Names[key] = "on"; else Extras96.Names.Remove(key);
        Extras96.Touch(); Status = on ? "Traffic enabled on this road." : "Traffic disabled on this road.";
    }
    private void ToggleJunction96(SurveyorWorldRay ray)
    {
        if (_viewCamera90 is not { } camera) return;
        var matrix = camera.ViewMatrix * camera.ProjectionMatrix(_viewSize90.X / MathF.Max(1, _viewSize90.Y));
        var view = _editor.TrackView96();
        SurveyorActorKey? best = null;
        float bestD = MathF.Pow(48 * (UiDensity93 > 0 ? UiDensity93 : 1), 2);
        float bestDepth = float.PositiveInfinity;
        void Consider(SurveyorActorKey key,Vector3 world)
        {
            var clip = Vector4.TransformRow(new Vector4(world,1),matrix);
            if (clip.W <= 0) return;
            var ndc = clip.Xyz / clip.W;
            if (ndc.Z is < -1 or > 1) return;
            var screen = new Vector2((ndc.X + 1) * .5f * _viewSize90.X,(1 - ndc.Y) * .5f * _viewSize90.Y);
            float distance = (screen - _viewPixel90).LengthSquared;
            if (distance < bestD || best.HasValue && distance == bestD && clip.W < bestDepth)
            {
                bestD = distance;
                bestDepth = clip.W;
                best = key;
            }
        }
        foreach (var junction in _editor.JunctionToggleTargets98())
        {
            if (!_editor.MayToggleJunction98(junction.Key,junction.Layer) ||
                !view.Points.TryGetValue(junction.Knot, out var knot)) continue;
            Consider(junction.Key,_editor.JunctionToggleBody98(junction.Key));
            Consider(junction.Key,SurveyorSourcePacketView96.World(knot));
        }
        if (best is not { } key) { Status = "Touch a junction."; return; }
        Status = _editor.CycleJunctionBranch28(key) ? "Junction direction changed." : "This junction has only one direction.";
    }
    private void TriggerRadius96Tool(string tool, SurveyorWorldRay ray, float x, float y)
    {
        if (TriggerRadius97Tool(tool, x, y)) return; // build97: the real track mark / trigger range
        var hit = _editor.Select(ray);
        if (hit is null) { Status = "Touch a trigger."; return; }
        string key = (hit.Actor.Session ? "s:" : "r:") + hit.Actor.Id + ":radius";
        // Retain an existing legacy radius, but a missed native marker must
        // not author a radius on whichever scenery mesh happened to be hit.
        if (!Extras96.Names.TryGetValue(key, out var text) ||
            !float.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float current) ||
            !float.IsFinite(current))
        {
            Status = "Touch a trigger.";
            return;
        }
        switch (tool)
        {
            case "TRGT": TriggerRadius96 = current; Status = "Trigger radius: " + current.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " m"; break;
            case "TRST": Extras96.Names[key] = TriggerRadius96.ToString(System.Globalization.CultureInfo.InvariantCulture); Extras96.Touch(); Status = "Trigger radius set."; break;
            default:
                TriggerRadius96 = Math.Clamp(current + (y < _downY96 ? 5 : -5), 1, 500); Extras96.Names[key] = TriggerRadius96.ToString(System.Globalization.CultureInfo.InvariantCulture); Extras96.Touch();
                Status = "Trigger radius: " + TriggerRadius96.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " m"; break;
        }
    }

    // ---- trains ------------------------------------------------------------------------------------------------------
    private (NativeEditorTrainKey93 Train, int Ordinal)? PickTrainVehicle96(SurveyorWorldRay ray) => _editor.PickNativeVehicle96(ray);

    // ---- layers / panels -----------------------------------------------------------------------------------------------
    public bool PanelOpen96 => _group93 >= 0 && !_legacyPanel93;
    public void AddLayer96(string name, bool session)
    {
        Cancel();
        var occupied = _editor.Layers(session ? 2 : 1).Select(l => l.Slot).ToHashSet();
        int start = session ? 128 : 0;
        int slot = Enumerable.Range(start, 64).FirstOrDefault(n => !occupied.Contains((byte)n), -1);
        if (slot < 0) throw new InvalidOperationException("This layer bank has no free slot.");
        _editor.CreateLayer18((byte)slot, Encoding.UTF8.GetBytes((name.Length > 0 ? name : "New layer") + " "), 0);
        SetScope(session, (byte)slot);
    }
    public void DeleteActiveLayer96() => DeleteLayer90();
    public void MergeActiveLayer96() => OpenDialog96?.Invoke("MergeLayer", null);

    // ---- panel widgets the build 93 layout drew as placeholders -----------------------------------------------------
    /// <summary>Window hook: name of a 3D preview image for the current object/track/train choice (or null).</summary>
    public Func<string, string?>? PreviewImage96 { get; set; }
    public SurveyorNativeKuid? PreviewAsset96(string com) => com switch
    {
        "VOBJ" => SplineMode96 ? _trackAsset18 : Asset,
        "VTRK" => TrackMode96 != 0 ? _trackside97 : _trackAsset18, // build97-fix10: trackside modes preview the chosen object
        "VTRN" => _trainConsistMode93 ? null : _editor.NativeStockPalette93.FirstOrDefault(s => s.Key == _trainStock93)?.Vehicle.Resource,
        _ => null
    };
    private bool ElementHidden96(SurveyorOriginalElement93 e) => e.Com switch
    {
        "XCRN" or "XCDL" => !_trainConsistMode93,
        "VTRN" => _trainConsistMode93,
        "XRHD" => !_trainConsistMode93, // build97-fix11: consist heading only beside the consist buttons (original)
        _ when TrackSectionHidden97f10(e) => true, // build97-fix10
        _ when ModeHidden97f10(e) => true, // build97-fix10: per-mode buttons sharing a position
        _ => false
    };
    /// <summary>Camera type (CMTP) and displacement map (DMAP): the original small arrow selectors.</summary>
    private bool LayoutCycleList96(SurveyorOriginalElement93 e, float x, float y, Visual93 visual, Hit93 hit)
    {
        string text; Action left, right; bool enabled = true;
        switch (e.Com)
        {
            case "CMTP":
                text = SurveyorExtras96.CameraTypes[Math.Clamp(CameraType96, 0, SurveyorExtras96.CameraTypes.Length - 1)];
                left = () => CameraType96 = (CameraType96 + SurveyorExtras96.CameraTypes.Length - 1) % SurveyorExtras96.CameraTypes.Length;
                right = () => CameraType96 = (CameraType96 + 1) % SurveyorExtras96.CameraTypes.Length;
                break;
            case "DMAP":
                text = CurrentDisplacement96?.Name ?? "(none saved)"; enabled = Displacements96.Count > 0;
                left = () => CycleDisplacement96(-1); right = () => CycleDisplacement96(1);
                break;
            default: return false;
        }
        Well97f10(visual, x, y, e.W, e.H); // build97-fix10: original inset field + yellow value
        visual("textc", x, y, e.W, e.H, null, text, false, enabled, 0, FieldYellow97f10);
        // Original small selector arrows (Surveyor/GUI arrow_off.tga, mirrored for the right-hand one).
        visual("image", x - 15, y + (e.H - 15) / 2, 15, 15, "hud_sv96_arrow_off.png", "sv96-cycle-l:" + e.Com, false, enabled, 0, 0xffffffffu);
        visual("image", x + e.W, y + (e.H - 15) / 2, 15, 15, "hud_sv96_arrow_right_off.png", "sv96-cycle-r:" + e.Com, false, enabled, 0, 0xffffffffu);
        hit("sv96-cycle-l:" + e.Com, x - 16, y - 2, 18, e.H + 4, left, enabled, false);
        hit("sv96-cycle-r:" + e.Com, x + e.W - 2, y - 2, 18, e.H + 4, right, enabled, false);
        hit("sv96-cycle-m:" + e.Com, x, y, e.W, e.H, right, enabled, false);
        return true;
    }
    private string NumberDisplay96(string com) => _textFocus90 == "value96:" + com ? Text90("value96:" + com).DisplayText + "|" : NumberText96(com);
}

#endif
