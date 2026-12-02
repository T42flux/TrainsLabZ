#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TrainzLab.Engine.Surveyor.SceneIntegration;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>build97-fix10 Surveyor panels vs the original (user: "the ui for surveyor needs completing in full").
///
/// Layers: the original ILayerList (Groups.txt "layerlist", 180x190 lists; class ILayerList : DisplayList&lt;LayerEntry&gt;,
/// libtrainz_ang1gs.so). Decoded: row height 32 (ctor 0x6ef23c, param[0x3d]=32.0); the row draw (vtable slot 0xf8,
/// native 0x6edb38) paints a black border quad (0xf1e564, inset 4, rowTop..rowTop+33), then the fill (inset 5,
/// rowTop+1..rowTop+32): #52889f, or #294a5b when the row is disabled (locked), red #e15064 / #783040 when two layers share
/// a name (static init 0x6fab04); the eye (texture 6223 = sl_view_off/on) and lock (6222 = sl_locked_off/on) buttons are
/// 24x24 at row x+8 and x+36, centred ((rowH-24)/2); the name is white (font colour 1,1,1,1) at x+67, centred vertically.
/// The original has no "Route layers"/"Session layers" headings. The port keeps its active-layer mark (yellow name).
///
/// Lists, name fields and value fields: the original inset well, fill #294a5b (the same decoded constant as a disabled
/// layer row; recorded 40,72,90 in the true screenshots), dark top/left edge with a short inner shadow, light bottom
/// edge (recorded 136,150,151). Unselected list names are grey (recorded 161,170,174 where white text records as
/// 230,238,243), the selected one white (no highlight bar); name/value fields use the original yellow 255,255,102
/// (Groups.txt col_normal of the "section" label; the same colour is recorded on the name and value fields). Lists get the
/// original round scroll knob (Surveyor/GUI/scrollbar.tga) between the arrows.
///
/// Mode-specific buttons share positions in Groups.txt (bookmark sets): Objects object mode = Rotate, Object height,
/// Name objects; spline mode = Split spline, Auto-autos (traffic), Spline properties (Objects-and-Splines 20-12-56 /
/// 20-16-11). Tracks track mode = Split track, Straighten, Track properties; trackside/trackmark = Rotate, Toggle
/// junction, Define name (Track-and-Junctions 20-10-26, Trackside-Objects 20-12-16). The port drew both of each pair
/// (the later one on top), hiding Rotate in object mode, Straighten in track mode and Traffic in spline mode.
/// The "Advanced" light/label is shown only when the current mode has advanced options (Objects: spline mode; Tracks:
/// track mode = spline options, trackmark mode = marker options, egroups 7/8), as in every original recording; the
/// black strip stays. Topology keeps its Advanced (the port's displacement tools).</summary>
public sealed partial class SurveyorEditorDesktop
{
    internal const uint WellFill97f10 = 0x294a5bffu;
    internal const uint LayerRowFill97f10 = 0x52889fffu, LayerRowDisabled97f10 = 0x294a5bffu;
    internal const uint LayerRowDuplicate97f10 = 0xe15064ffu, LayerRowDuplicateDisabled97f10 = 0x783040ffu;
    internal const uint LayerRowBorder97f10 = 0x000000ffu;
    internal const uint FieldYellow97f10 = 0xffff66ffu;
    internal const uint ListGrey97f10 = 0xb2bbbfffu;
    private readonly int[] _layerScroll97f10 = new int[2];
    private float _layoutHu97f10;

    /// <summary>Window service: the original list icon file for a traincar KUID ("user:content"), as the Driver roster.</summary>
    public Func<string, string?>? TrainIcon97f10 { get; set; }
    private IReadOnlyList<(NativeTrainStock93 Stock, string Name)>? _iconTypes97f10;
    private readonly Dictionary<string, string?> _iconByRow97f10 = new(StringComparer.Ordinal);
    /// <summary>The icon of a Trains-list row (vehicle mode rows are keyed by the native stock key).</summary>
    private string? TrainIconFor97f10(string rowKey)
    {
        if (TrainIcon97f10 is null) return null;
        var types = _editor.NativeStockTypes97f10();
        if (!ReferenceEquals(types, _iconTypes97f10))
        {
            _iconTypes97f10 = types; _iconByRow97f10.Clear();
            foreach (var t in types)
                _iconByRow97f10[t.Stock.Key.ToString()] = TrainIcon97f10($"{t.Stock.Vehicle.Resource.User}:{t.Stock.Vehicle.Resource.Content}");
        }
        return _iconByRow97f10.TryGetValue(rowKey, out var icon) ? icon : null;
    }

    /// <summary>Original Paint: the texture box reaches down to just above the dials (3 rows on a 600-unit screen;
    /// recorded IMG_20261020_203125: well 206-745 px = 225 units at density 2.4, cells ~70 units).</summary>
    private float PaintGridHeight97f10(SurveyorOriginalElement93 e)
    {
        var group = ActiveGroup93;
        if (group?.Com != "M_PT" || _layoutHu97f10 <= 0) return e.H;
        float below = float.MaxValue;
        foreach (var o in group.Elements)
            if (o.Kind == "dial" && o.Section == 0) below = MathF.Min(below, ElementY94(group, o, _layoutHu97f10));
        return below == float.MaxValue ? e.H : MathF.Max(e.H, below - e.Y - 4);
    }

    /// <summary>The original inset well (lists, name and value fields).</summary>
    private static void Well97f10(Visual93 visual, float x, float y, float w, float h, uint fill = WellFill97f10)
    {
        visual("rect", x, y, w, h, null, "", false, true, 0, fill);
        visual("rect", x, y + 1, w, 1.5f, null, "", false, true, 0, 0x0000004cu);   // inner shadow under the top edge
        visual("rect", x, y + 2.5f, w, 1.5f, null, "", false, true, 0, 0x00000024u);
        visual("rect", x + 1, y + 1, 1.5f, h - 2, null, "", false, true, 0, 0x0000002eu);
        visual("rect", x, y, w, 1, null, "", false, true, 0, 0x0f202cffu);          // dark top edge
        visual("rect", x, y, 1, h, null, "", false, true, 0, 0x132f3bffu);          // dark left edge
        visual("rect", x + w - 1, y, 1, h, null, "", false, true, 0, 0x1a3644ffu);  // right edge
        visual("rect", x, y + h - 1, w, 1, null, "", false, true, 0, 0x88969bffu);  // light bottom edge
    }

    /// <summary>The original round scroll knob between a list's arrows (t = 0 top .. 1 bottom).</summary>
    private static void ScrollKnob97f10(Visual93 visual, float x, float top, float bottom, int first, int visible, int total)
    {
        if (total <= visible || bottom - top < 48) return;
        float t = Math.Clamp(first / (float)Math.Max(1, total - visible), 0f, 1f);
        float y = top + 16 + t * (bottom - top - 48);
        visual("image", x, y, 16, 16, "hud_sv93_scrollbar.png");
    }

    /// <summary>Mode-specific buttons that share a position with another mode's button (see the class summary).</summary>
    private bool ModeHidden97f10(SurveyorOriginalElement93 e) => ActiveGroup93?.Com switch
    {
        "M_OB" => SplineMode96 ? e.Com is "OROT" or "OAHT" or "OPRO" : e.Com is "OSPS" or "AUTO" or "SPRO",
        "M_TK" => TrackMode96 == 0 ? e.Com is "TROT" or "TOGJ" or "TMPR" : e.Com is "TSPS" or "STRA" or "TPRO",
        _ => false
    };

    /// <summary>Whether the current mode has advanced options (the "Advanced" light and label).</summary>
    private bool AdvancedAvailable97f10(SurveyorOriginalGroup93 group) => group.Com switch
    {
        "M_OB" => SplineMode96,
        "M_TK" => TrackMode96 != 1,
        "M_TP" => false, // Build 98 (user, 28 Nov): the original Topology strip has no Advanced label or box
        _ => true
    };

    /// <summary>The original layer list (see the class summary).</summary>
    private void LayoutLayerList97f10(bool route, float x, float y, float w, float h, Visual93 visual, Hit93 hit)
    {
        bool bankAllowed = route ? _editor.AllowsRouteEditing : _editor.AllowsSessionEditing;
        Well97f10(visual, x, y, w, h);
        var rows = _editor.Layers(route ? 1 : 2);
        const float rowH = 32f;
        int capacity = Math.Max(1, (int)((h - 5) / rowH));
        bool scroll = rows.Count > capacity;
        float sb = scroll ? 16f : 0f;
        ref int first = ref _layerScroll97f10[route ? 0 : 1];
        first = Math.Clamp(first, 0, Math.Max(0, rows.Count - capacity));
        var names = rows.Select(l => Encoding.UTF8.GetString(l.NameBytes).TrimEnd('\0')).ToArray();
        for (int i = 0; i < capacity && first + i < rows.Count; i++)
        {
            int index = first + i; var layer = rows[index]; string name = names[index];
            float top = y + 4 + i * rowH;
            var flags = _editor.EffectiveLayerFlags(layer.Slot); bool hidden = (flags & 4) != 0, locked = (flags & 2) != 0;
            bool active = (route != SessionScope) && ActiveLayer == layer.Slot;
            bool disabled = locked || !bankAllowed;
            bool duplicate = names.Where((n, k) => k != index && n == name).Any();
            uint fill = duplicate ? (disabled ? LayerRowDuplicateDisabled97f10 : LayerRowDuplicate97f10) : (disabled ? LayerRowDisabled97f10 : LayerRowFill97f10);
            visual("rect", x + 4, top, w - 8 - sb, rowH + 1, null, "", false, true, 0, LayerRowBorder97f10);
            visual("rect", x + 5, top + 1, w - 10 - sb, rowH - 1, null, "", false, true, 0, fill);
            float iy = top + (rowH - 24) / 2;
            visual("image", x + 8, iy, 24, 24, hidden ? "hud_sv93_sl_view_off.png" : "hud_sv93_sl_view_on.png");
            visual("image", x + 36, iy, 24, 24, locked ? "hud_sv93_sl_locked_on.png" : "hud_sv93_sl_locked_off.png");
            // the text scale rides in the visual's Angle field for text kinds (TrainzLabWindow.SurveyorOriginal93)
            visual("text", x + 67, top, w - 67 - 8 - sb, rowH, null, name, active, true, 1.15f, 0xffffffffu); // Build 98: white as the original
            byte slot = layer.Slot;
            hit("sv93-layer-view:" + slot, x + 8, top, 24, rowH, () => _editor.ToggleEffectiveLayerVisibility28(slot), true, !hidden);
            hit("sv93-layer-lock:" + slot, x + 36, top, 24, rowH, () => _editor.SetLayerLocked(slot, (_editor.EffectiveLayerFlags(slot) & 2) == 0), bankAllowed, locked);
            hit("sv93-layer:" + slot, x + 62, top, w - 62 - sb, rowH, () => { SetScope(!route, slot); ClearTrackDraft90(); }, bankAllowed, active);
        }
        if (scroll)
        {
            float sx = x + w - 4 - sb, bottom = y + h - 2;
            int total = rows.Count, cap = capacity; bool r = route;
            ScrollBar97f11(visual, hit, r ? "route-layers" : "session-layers", x + 4, y + 3, sx + 16 - x - 4,
                bottom - 1, first, cap, total, value => _layerScroll97f10[r ? 0 : 1] = value);
            visual("sv350-scroll-up", sx, y + 3, 16, 16, null, "sv97f10-layer-up:" + (route ? "r" : "s"));
            visual("sv350-scroll-down", sx, bottom - 17, 16, 16, null, "sv97f10-layer-down:" + (route ? "r" : "s"));
            hit("sv97f10-layer-up:" + (route ? "r" : "s"), sx - 2, y, 20, 22, () => _layerScroll97f10[r ? 0 : 1] = Math.Max(0, _layerScroll97f10[r ? 0 : 1] - 1), first > 0, false);
            hit("sv97f10-layer-down:" + (route ? "r" : "s"), sx - 2, bottom - 20, 20, 22, () => _layerScroll97f10[r ? 0 : 1]++, first + cap < total, false);
        }
    }

    // ---- spline laying: the original rubber band (drag from the chain end, release places the point) ----------------
    private readonly List<uint> _chain97f10 = new();
    private bool _trackDrag97f10, _trackDragFresh97f10;
    private OpenTK.Mathematics.Vector3? _freshTrackPress98;

    // The original release receiver at 0x48dcb0 uses the full displacement
    // from the saved press coordinate. A distance of exactly one leaves a draft.
    internal static bool CompletesFreshTrack98(OpenTK.Mathematics.Vector3 press, OpenTK.Mathematics.Vector3 release)
    {
        var delta = release - press;
        float square = delta.Z * delta.Z + delta.X * delta.X + delta.Y * delta.Y;
        return square > 0f && square * (1f / MathF.Sqrt(square)) > 1f;
    }
    private SurveyorWorldRay _trackDragRay97f10;

    /// <summary>The end of the spline being laid (null when no chain is open in Add track / Add spline).</summary>
    public uint? TrackChainEnd97f10 => Tool == SurveyorEditorTool.TrackAdd && _tool96 is null ? _trackStart18 : null;
    /// <summary>Points of the spline being laid, in order (the original tints them yellow).</summary>
    public IReadOnlyList<uint> TrackChain97f10 => TrackChainEnd97f10 is null ? Array.Empty<uint>() : _chain97f10;
    public bool TrackDragging97f10 => _trackDrag97f10;
    internal OpenTK.Mathematics.Vector3? TrackChainHead98 =>
        TrackChainEnd97f10 is uint point ? PointGl97f10(point) :
        Tool == SurveyorEditorTool.TrackAdd && _tool96 is null && _splineDraft98 is { } draft
            ? new(draft.SectorX*720f+draft.X,draft.Z,-(draft.SectorY*720f+draft.Y))
            : null;
    public SurveyorWorldRay TrackDragRay97f10 => _trackDragRay97f10;
    /// <summary>Ground position under a ray (GL world), for the rubber band; null when no terrain is hit.</summary>
    public OpenTK.Mathematics.Vector3? PickGround97f10(SurveyorWorldRay ray)
    {
        try { return _terrain.Pick(ray)?.Position; }
        catch (Exception error) when (InputError(error)) { return null; }
    }

    private void NoteTrackPoint97f10(bool fresh, uint point)
    {
        if (fresh) _chain97f10.Clear();
        _chain97f10.Add(point);
    }

    /// <summary>Add track / Add spline pointer down: a fresh chain places its first point now; then the finger drags the
    /// rubber band and the release places the next point (a tap = the same point as before).</summary>
    private void TrackAddDown97f10(SurveyorWorldRay ray)
    {
        _trackDragFresh97f10 = _trackStart18 is null && _splineDraft98 is null;
        if (_trackDragFresh97f10)
        {
            var press = PickGround97f10(ray);
            if (!AddTrackAtRay18(ray, _startSide90, _endSide90)) return;
            _freshTrackPress98 = press ?? TrackChainHead98;
        }
        _trackDrag97f10 = true; _trackDragRay97f10 = ray;
    }

    private bool TrackDragMove97f10(SurveyorWorldRay ray)
    {
        if (!_trackDrag97f10) return false;
        _trackDragRay97f10 = ray; return true;
    }

    private void CancelTrackDrag97f10()
    {
        if (_trackDrag97f10 && _trackDragFresh97f10)
            ClearTrackDraft90();
        _trackDrag97f10 = false;
        _trackDragFresh97f10 = false;
        _freshTrackPress98 = null;
    }

    private bool TrackDragUp97f10()
    {
        if (!_trackDrag97f10) return false;
        bool fresh = _trackDragFresh97f10;
        var press = _freshTrackPress98;
        _trackDrag97f10 = false;
        _trackDragFresh97f10 = false;
        _freshTrackPress98 = null;
        try
        {
            if (fresh)
            {
                if (press is not { } start || PickGround97f10(_trackDragRay97f10) is not { } end ||
                    !CompletesFreshTrack98(start, end)) return true;
            }
            AddTrackAtRay18(_trackDragRay97f10, _startSide90, _endSide90);
        }
        catch (Exception error) when (InputError(error)) { Status = error.Message; }
        return true;
    }

    private OpenTK.Mathematics.Vector3? PointGl97f10(uint id)
    {
        foreach (var p in _editor.CaptureSplineControls93()) if (p.Id == id) return new((float)p.X, (float)p.Y, (float)p.Z);
        return null;
    }
    private sealed record ScrollArea97f11(float Left, float Top, float Width, float Height,
        int First, int Last, Action<int> Set);
    private readonly List<ScrollArea97f11> _scrollAreas97f11 = new();
    private (float Top, float Travel, int Last, float ThumbOffset, Action<int> Set)? _scrollDrag97f11;
    private float _pointerX97f11, _pointerY97f11;

    private void ScrollBar97f11(Visual93 visual, Hit93 hit, string id, float left, float top, float width,
        float bottom, int first, int capacity, int total, Action<int> set)
    {
        int last = total - capacity;
        float travel = bottom - top - 48;
        if (last <= 0 || travel <= 0) return;
        float sx = left + width - 16;
        visual("scroll-rail", sx, top + 4, 16, bottom - top - 8);
        ScrollKnob97f10(visual, sx, top, bottom, first, capacity, total);
        float density = UiDensity93 > 0 ? UiDensity93 : 1f;
        _scrollAreas97f11.Add(new(left * density, top * density, width * density, (bottom-top) * density,
            first, last, set));
        hit("sv11-scroll:" + id, sx, top + 16, 16, bottom - top - 32, () =>
        {
            float thumbTop = (top + 16 + first / (float)last * travel) * density;
            float relative = _pointerY97f11 - thumbTop;
            float offset = relative >= 0 && relative <= 16 * density ? relative : 8 * density;
            _scrollDrag97f11 = ((top + 16) * density, travel * density, last, offset, set);
            MoveScroll97f11(_pointerY97f11);
        });
    }

    internal bool ScrollList97f11(float x, float y, float steps)
    {
        if (_modal || _legacyPanel93 || !float.IsFinite(steps) || steps == 0) return false;
        if (PreviewWheel97f11(x, y, steps)) return true; // build97-fix11: original viewer wheel
        foreach (var area in _scrollAreas97f11)
        {
            if (x < area.Left || y < area.Top || x >= area.Left + area.Width || y >= area.Top + area.Height) continue;
            int rows = Math.Max(1, (int)MathF.Round(Math.Clamp(MathF.Abs(steps), 0, area.Last)));
            area.Set(Math.Clamp(area.First - Math.Sign(steps) * rows, 0, area.Last));
            return true;
        }
        return false;
    }

    private bool MoveScroll97f11(float y)
    {
        if (_scrollDrag97f11 is not { } drag) return false;
        float fraction = Math.Clamp((y - drag.Top - drag.ThumbOffset) / drag.Travel, 0, 1);
        drag.Set((int)MathF.Round(fraction * drag.Last));
        return true;
    }

    private bool EndScroll97f11()
    {
        bool wasDragging = _scrollDrag97f11.HasValue;
        _scrollDrag97f11 = null;
        return wasDragging;
    }

    internal void PointerRelease97f11(float x, float y, SurveyorWorldRay ray)
    {
        if (FinishCatalogueGet98(x, ray)) return;
        if(_trackMoveDown98 is { } press)
        {
            try
            {
                if(OriginalMode93)
                {
                    // The same pointer sample already owns the displayed knot
                    // and its terrain fit. A fresh camera ray can move that knot
                    // even while the physical release position stays still.
                    if(!_editor.HasHighlandEndpointTrack98 && _splineMoveSamplePixel98!=_viewPixel90)
                        MoveSplineGesture98(ray);
                    if(_splineMoveStroke98)
                    {
                        if (!_editor.HasHighlandEndpointTrack98) JoinMovedSpline98();
                        _editor.EndStroke();
                    }
                    _splineMoveStroke98=false;
                    _trackPoint18=null;
                }
                else if((_viewPixel90-press).LengthSquared>=PointerRouter.CameraGestureSlopPixels*PointerRouter.CameraGestureSlopPixels)
                {
                    if(MoveTrackPointAtRay18(ray))_trackPoint18=null;
                }
            }
            catch(Exception error)when(InputError(error)){Status=error.Message;CancelSplineMove98();}
            finally
            {
                _trackMoveDown98=null;
                _splineMoveSamplePixel98=null;
            }
        }
        bool surfaceReleaseMoved=(x!=_lastX96||y!=_lastY96)&&
            (_tool96 is "TracksideMove" or "WMOV" or "HTAD" or "HTUS" or "HTPL" or "OAHT"||_radiusActor98.HasValue);
        if(_pointer96&&(_tool96 is "DSBX" or "SLBX" or "TLBX" or "ARUL" or "MRUL" or "MCAM" or
            "OSHT" or "TSHT" or "XMOV" || surfaceReleaseMoved))
        {
            try { DispatchPointerMove96(x,y,ray); }
            catch(Exception error)when(InputError(error)){Status=error.Message;CancelPointer96();}
        }
        if (_trackDrag97f10) TrackDragMove97f10(ray);
        if (_scrollDrag97f11.HasValue) MoveScroll97f11(y);
        PointerUp();
    }

}
#endif
