#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;
using TrainzLab.Engine.Surveyor.LayerIntegration;

namespace TrainzLab.Engine;

/// <summary>build96: the original Surveyor dialogs (New Route, Edit Route, Save As, Properties, Find Object, Mini Map,
/// Environment, layers, warnings, ground options, save displacement, world origin, help) drawn from their generated
/// original definitions inside the standard dialog frame, with phone text entry.</summary>
public sealed partial class TrainzLabWindow
{
    private sealed class SvDialog96 : DatePicker96
    {
        public required SurveyorDialogDefinition96 Def;
        public string Title = "";
        public readonly Dictionary<string, NativeSettingsEditor> Edit = new(StringComparer.Ordinal);
        public readonly Dictionary<string, string[]> Options = new(StringComparer.Ordinal);
        public readonly Dictionary<string, int> Choice = new(StringComparer.Ordinal);
        public readonly HashSet<string> On = new(StringComparer.Ordinal);
        public readonly Dictionary<string, Func<string>> Dynamic = new(StringComparer.Ordinal);
        public readonly Dictionary<string, Action> Commands = new(StringComparer.Ordinal);
        public readonly Dictionary<string, float> Values = new(StringComparer.Ordinal);
        public readonly HashSet<string> Hidden = new(StringComparer.Ordinal);
        public Action? Ok, Cancel;
        public byte[]? RouteThumbnail97f11;
        public UiImage? RouteThumbnailView97f11;
        public bool CaptureThumbnail97f11;
        public Action<float, float, float, float, float>? Custom; // minimap / preview painter (x,y,w,h,scale)
        public Action<string, Vector2>? CustomTap;
        public int Pane = 1, ListScroll, EnvironmentDropScroll350;
        public string? OpenEnvironmentDrop350;
        public RuleRow98[] RuleRows98 = [];
        public RuleText98[][]? RuleParagraphs98;
        public readonly Dictionary<System.Text.Json.Nodes.JsonObject,NativeDriverOrderScroll> OrderMotion98 =
            new(ReferenceEqualityComparer.Instance);
        public SvDialog96? RuleBehind98;
        public DriverRuleDocument98? DriverRule98;
        public bool RulePicker98, RuleBlackText98, ProfileMaximized98, RuleScroll98;
        public float ProfileResizeFrom98, ProfileSizeFraction98, ProfileNormalDensity98, ProfileMaxDensity98;
        public double ProfileResizeStarted98;
        public Vector4 ProfileNormalBounds98, ProfileMaxBounds98;
        public string? Focus;
        public char? DatePreviousDigit98;
        public (string Original,string Projected)? AuthoringName98,AuthoringDescription98;
        public bool RevealRuleSelection98;
        public string Status = "";
        public LightingEdit97f11? Lighting97f11;
        public float Width = -1, Height = -1;
        public bool OkEnabled = true;
        // laid out each frame
        public float X, Y, W, H, K;
    }
    private SvDialog96? _svDialog96;
    // EditWorld is marked modeless in the original Data.ja definition.
    private bool SurveyorDialogBlocksWorld97f11 => _svDialog96 is { Def.Name: not ("EditWorld" or "MiniMap") }; // Build 98: MiniMap.txt is modeless too
    private bool SurveyorDialogTextOwns96 => _svDialog96?.Focus is not null;
    private readonly Dictionary<string, (Vector4 Box, Action Run)> _svDialogHits96 = new(StringComparer.Ordinal);
    private string? _svDialogDrag96;
    private readonly Dictionary<string, (Vector4 List, int Last)> _svDialogScroll97f12 = new();
    private float _svDialogScrollGrab97f12;

    private SvDialog96 NewSurveyorDialog96(string name, string? title = null)
    {
        var def = SurveyorDialogs96.All[name];
        var dialog = new SvDialog96 { Def = def, Title = title ?? def.Title };
        foreach (var e in def.Elements)
        {
            if (e.Kind == "editbox" && e.Val.Length > 0) dialog.Edit.TryAdd(e.Val, SurveyorDialogEditor98(name,e.Val));
            if (e.Kind == "droplist" && e.Has("numeric") && e.Val.Length > 0) dialog.Edit.TryAdd(e.Val, new NativeSettingsEditor(false, 64));
        }
        return dialog;
    }
    private static NativeSettingsEditor SurveyorDialogEditor98(string dialog,string key)
    {
        // The authoring bank limits text in UTF-16 code units. Permit up to
        // three UTF-8 bytes per unit so previously valid text can round-trip.
        bool authoring=dialog is "EditMap" or "ProfileEdit";
        return new NativeSettingsEditor(false,authoring?(key=="DESC"?3u*32768:3u*1024):1024)
        {AllowLineBreaks=authoring&&key=="DESC"};
    }
    private static void SetText96(SvDialog96 d, string key, string text)
    {
        if (!d.Edit.TryGetValue(key, out var editor)) d.Edit[key] = editor = SurveyorDialogEditor98(d.Def.Name,key);
        editor.Clear(); editor.InsertText(text);
        if(d.Def.Name is "EditMap" or "ProfileEdit")
        {
            if(key=="NAME")d.AuthoringName98=(text,editor.Text);
            if(key=="DESC")d.AuthoringDescription98=(text,editor.Text);
        }
    }
    private static string AuthoringText98(SvDialog96 dialog,string key)
    {
        string current=Text96(dialog,key);
        var baseline=key=="DESC"?dialog.AuthoringDescription98:dialog.AuthoringName98;
        return baseline is { } original&&current==original.Projected?original.Original:current;
    }
    private static string Text96(SvDialog96 d, string key) => d.Edit.TryGetValue(key, out var e) ? e.Text : "";
    private static float Number96(SvDialog96 d, string key, float fallback)
        => float.TryParse(Text96(d, key).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && float.IsFinite(v) ? v : fallback;
    private void ShowSurveyorDialog96(SvDialog96 dialog, bool environmentChild = false)
    {
        if (!ReferenceEquals(_svDialog96, dialog))
        {
            if (!environmentChild && _svDialog96 is { Def.Name: "EditWorld" }) MinimizeSurveyorEnvironment97f4();
            else if (_svDialog96 is { Def.Name: "MiniMap" }) MinimizeSurveyorMiniMap98();
        }
        _svDialog96 = dialog; _svDialogDrag96 = null;
        try { _surveyorDesktop90?.EndTextEntry90(); _surveyorDesktop90?.SetModal(SurveyorDialogBlocksWorld97f11); } catch (Exception error) when (SurveyorInputFailure90(error)) { _shellMessage = error.Message; }
        if (dialog.Focus is null) foreach (var e in dialog.Def.Elements) if (e.Kind == "editbox" && e.Has("setfocus") && !_pointerRouter.IsTouch) { dialog.Focus = e.Val; break; }
    }
    private void CloseSurveyorDialog96(bool ok)
    {
        var dialog = _svDialog96; if (dialog is null) return;
        if (ok && !dialog.OkEnabled) return;
        _svDialog96 = null; _svDialogDrag96 = null;
        try { _surveyorDesktop90?.SetModal(false); } catch (Exception error) when (SurveyorInputFailure90(error)) { _shellMessage = error.Message; }
        try { if (ok) dialog.Ok?.Invoke(); else dialog.Cancel?.Invoke(); }
        catch (Exception error) when (SurveyorInputFailure90(error)) { _shellMessage = (ok ? "Refused: " : "") + error.Message; }
        finally
        {
            if (!ReferenceEquals(dialog, _svDialog96))
            {
                dialog.RouteThumbnailView97f11?.Dispose();
                dialog.RouteThumbnailView97f11 = null;
            }
        }
    }

    // ---- text routing (desktop keyboard / Android soft keyboard) -----------------------------------------------------
    private const string SurveyorDateFocus98 = "DATE";

    private void BeginSurveyorDateEdit98(SvDialog96 dialog, float x, float scale)
    {
        if (dialog.Focus != SurveyorDateFocus98)
            SetText96(dialog, SurveyorDateFocus98, dialog.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
        dialog.Focus = SurveyorDateFocus98;
        dialog.DatePreviousDigit98 = null;
        var editor = dialog.Edit[SurveyorDateFocus98];
        editor.SetCaret(SurveyorDialogCaretIndex98(editor, UiPointer.X - x - 6 * scale,
            text => _ui!.AndroidTextWidth(text, scale * .85f)));
    }

    private bool HandleSurveyorDialogText96(string text)
    {
        if (_svDialog96 is not { Focus: { } field } dialog || !dialog.Edit.TryGetValue(field, out var editor)) return false;
        if (field == SurveyorDateFocus98 && dialog.KeepOpen98)
        {
            EditDatePickerText98(dialog, editor, text, ref dialog.DatePreviousDigit98);
            return true;
        }
        editor.InsertText(text);
        if (dialog.Commands.TryGetValue(field + ":change", out var change)) change();
        return true;
    }
    private bool HandleSurveyorDialogKey96(Keys key, bool control, bool shift)
    {
        if (_svDialog96 is not { Focus: { } field } dialog || !dialog.Edit.TryGetValue(field, out var editor)) return false;
        if (field == SurveyorDateFocus98 && dialog.KeepOpen98)
        {
            if (key == Keys.Escape || EditDatePickerKey98(dialog, editor, key, control, shift, ref dialog.DatePreviousDigit98))
                dialog.Focus = null;
            return true;
        }
        if (key is Keys.Enter or Keys.KeyPadEnter)
        {
            if (dialog.Def.Name == "DlgAddLayer" && field == "NAME")
                CloseSurveyorDialog96(true);
            else if (editor.AllowLineBreaks) editor.InsertText("\n");
            else dialog.Focus = null;
            return true;
        }
        if (key == Keys.Escape) { dialog.Focus = null; return true; }
        var mapped = SettingsEditorDesktopKey(key, control, shift);
        if (mapped.Mapped)
        {
            editor.ApplySourceKey(mapped.Code, mapped.Flags);
            if (dialog.Commands.TryGetValue(field + ":change", out var change)) change();
        }
        return true;
    }

    private bool HandleSurveyorDialogShortcut98(Keys key, bool repeat)
    {
        // Origin.txt binds std_ok to OKAY. Its numeric edits have noreturn.
        if (repeat || key is not (Keys.Enter or Keys.KeyPadEnter) ||
            _shellState != ShellStateKind.Surveyor || SurveyorOverlayOwnsInput98 || _surveyorDiscard90 || SurveyorDriverLoading98 ||
            _svDialog96 is not { Def.Name: "Origin", Focus: null } dialog ||
            !dialog.Commands.TryGetValue("OKAY", out var confirm)) return false;
        confirm();
        return true;
    }

    // ---- layout + input (called from LayoutSurveyorOriginalHost93) ---------------------------------------------------
    private static int SurveyorDialogCaretIndex98(NativeSettingsEditor editor,float local,Func<string,float> measure)
    {
        var boundaries=editor.Boundaries();
        float previous=0;
        for(int i=1;i<boundaries.Count;i++)
        {
            float next=measure(editor.PrefixAt(boundaries[i]));
            if(local<(previous+next)*.5f)return boundaries[i-1];
            previous=next;
        }
        return editor.ByteLength;
    }
    private float SurveyorSingleLineOffset98(NativeSettingsEditor editor, float available, float textScale)
    {
        float caret = _ui!.AndroidTextWidth(editor.PrefixAt(editor.Cursor), textScale);
        return Math.Max(0, caret - Math.Max(0, available - _ui.AndroidTextWidth("|", textScale)));
    }

    private void PlaceSurveyorDialog98(SvDialog96 dialog,float width,float height,float d)
    {
        if(dialog.RuleBehind98 is { } behind)PlaceSurveyorDialog98(behind,width,height,d);
        var def = dialog.Def;
        float dw = dialog.Width > 0 ? dialog.Width : def.W, dh = dialog.Height > 0 ? dialog.Height : def.H;
        bool ok = SurveyorHasGeneratedFooter98(dialog);
        bool rulePicker = dialog.RulePicker98;
        float outerWidth = dw + (rulePicker || def.Name is "EditWorld" or "ProfileEdit" ? 64 : 28);
        float outerHeight = dh + (rulePicker || def.Name == "ProfileEdit" ? 66 : 44 + (ok && def.Name != "EditWorld" ? 56 : 12));
        // Build 98: the original inset frame (measured): dialogdims + (67, 66).
        if (SurveyorInsetDialog98(dialog)) { outerWidth = dw + SurveyorInsetWidth98; outerHeight = dh + SurveyorInsetHeight98; }
        float k = MathF.Max(.5f, MathF.Min(d, MathF.Min((width - 24) / outerWidth, (height - 24) / outerHeight)));
        float fw = outerWidth * k, fh = outerHeight * k;
        var normal = new Vector4((width - fw) / 2, (height - fh) / 2, fw, fh);
        var bounds = normal;
        if (def.Name == "ProfileEdit")
        {
            // ANG1 IDialog 0x6feec4 / 0x6fed84 save the current edges and use
            // the linear 0.2-second interpolation at 0x703318..0x7033ec.
            const double duration = .2;
            float target = dialog.ProfileMaximized98 ? 1 : 0;
            float elapsed = (float)Math.Clamp((_shellWall.Elapsed.TotalSeconds - dialog.ProfileResizeStarted98) / duration, 0, 1);
            float fraction = dialog.ProfileResizeFrom98 + (target - dialog.ProfileResizeFrom98) * elapsed;
            dialog.ProfileSizeFraction98 = fraction;
            dialog.ProfileNormalDensity98 = k;
            dialog.ProfileMaxDensity98 = d;
            dialog.ProfileNormalBounds98 = normal;
            dialog.ProfileMaxBounds98 = new(0, 36 * d, width, height - 36 * d);
            bounds = fraction == 1 ? dialog.ProfileMaxBounds98 : Vector4.Lerp(normal, dialog.ProfileMaxBounds98, fraction);
            k = fraction == 1 ? d : k + (d - k) * fraction;
        }
        (dialog.X, dialog.Y, dialog.W, dialog.H, dialog.K) = (bounds.X, bounds.Y, bounds.Z, bounds.W, k);
    }

    private void LayoutSurveyorDialog96(float width,float height,float d)
    {
        _svDialogHits96.Clear();
        _surveyorOrderSlots98.Clear();
        _surveyorOrderBars98.Clear();
        _surveyorOrderScrollHits98.Clear();
        _svDialogScroll97f12.Clear();
        if (_svDialog96 is not { } dialog) return;
        PlaceSurveyorDialog98(dialog,width,height,d);
        var def=dialog.Def;
        float k=dialog.K,fw=dialog.W,fh=dialog.H;
        bool ok = SurveyorHasGeneratedFooter98(dialog);
        // Draw order and hit order agree. The modeless Environment
        // window captures its own frame and leaves the world outside open.
        bool modal = SurveyorDialogBlocksWorld97f11;
        AddControl(new UiControl { Id = "editor-host:sv96dlg-block", Text = "",
            X = modal ? 0 : dialog.X, Y = modal ? 0 : dialog.Y, W = modal ? width : fw, H = modal ? height : fh,
            HitOnly = true, Enabled = true, OnClick = () => { dialog.Focus = null; dialog.OpenEnvironmentDrop350 = null; } });
        void Hit(string id, float x, float y, float w, float h, Action run, bool enabled = true)
        {
            _svDialogHits96[id] = (new(x, y, w, h), run);
            AddControl(new UiControl { Id = "editor-host:sv96dlg:" + id, Text = "", X = x, Y = y, W = w, H = h, HitOnly = true, Enabled = enabled, OnClick = run });
        }
        Vector2 origin = SurveyorDialogOrigin97f11(dialog);
        float ox = origin.X, oy = origin.Y;
        if(def.Name=="ProfileEdit")
        {
            var size=SurveyorProfileSizeButton98(dialog);
            Hit("profile-size", size.X, size.Y, size.Z, size.W, () =>
            {
                dialog.ProfileResizeFrom98 = dialog.ProfileSizeFraction98;
                dialog.ProfileResizeStarted98 = _shellWall.Elapsed.TotalSeconds;
                dialog.ProfileMaximized98 = !dialog.ProfileMaximized98;
            });
        }
        else if (def.Name != "EditMap")
        {
            var close = SurveyorCloseButton350(dialog);
            Hit("close", close.X, close.Y, close.Z, close.W, () => CloseSurveyorDialog96(def.Name == "EditWorld"));
        }
        if (def.Name is "EditWorld" or "MiniMap") // Build 98: the original Mini Map has a minimize button too
            Hit("minimize97f4", dialog.X + fw - 64 * k, dialog.Y + 2 * k, 30 * k, 30 * k,
                def.Name == "EditWorld" ? (Action)MinimizeSurveyorEnvironment97f4 : MinimizeSurveyorMiniMap98);
        if (def.Name == "MiniMap") LayoutSurveyorMiniMapResize98(dialog); // Build 98: dialog-grow 320,200,1280,960
        if (ok)
        {
            var footer = SurveyorDialogFooter97f12(dialog);
            var confirm = footer.First;
            Hit("ok", confirm.X, confirm.Y, confirm.Z, confirm.W, () => CloseSurveyorDialog96(true), dialog.OkEnabled);
            if (footer.Pair)
            {
                var cancel = footer.Second;
                Hit(SurveyorDialogFooterCancel97f12(def), cancel.X, cancel.Y, cancel.Z, cancel.W, () => CloseSurveyorDialog96(false));
            }
        }
        for (int i = 0; i < def.Elements.Length; i++)
        {
            var e = def.Elements[i];
            if (e.Pane != 0 && e.Pane != dialog.Pane) continue;
            if (dialog.Hidden.Contains(e.Key)) continue;
            var pane97f10 = PaneOffset97f10(def, e); // build97-fix10: pane-relative positions
            float x = ox + (e.X + pane97f10.X) * k, y = oy + (e.Y + pane97f10.Y) * k, w = MathF.Max(e.W, 8) * k, h = MathF.Max(e.H, 16) * k;
            if (def.Name == "ProfileEdit") SurveyorResizingProfileElement98(dialog, e, ref x, ref y, ref w, ref h);
            if (def.Name == "Origin") ApplySurveyorOriginButtonAnchors98(def, e.Com, origin, k, ref x, ref y);
            string key = e.Key; int index = i;
            if(key=="NAME" && (dialog.RuleParagraphs98 is not null||dialog.DriverRule98 is not null)) w=485*k;
            if(key=="HTML" && dialog.DriverRule98 is not null)
                LayoutDriverRule98(dialog,new(x,y,w,h),(id,box,run)=>Hit(id,box.X,box.Y,box.Z,box.W,run));
            if (key == "HTML" && dialog.RuleParagraphs98 is not null)
            {
                if(dialog.RuleScroll98) LayoutQuickDriveRuleScroll98(dialog,new(x,y,w,h),
                    (id,box,run)=>Hit(id,box.X,box.Y,box.Z,box.W,run));
                VisitRuleDocument98(dialog,x,y,w-(dialog.RuleScroll98?20*k:0),h,(part,box)=>
                {
                    if (part.Orders is { } orders)
                        LayoutSurveyorOrderBar98(dialog,orders,box,(id,b,run)=>Hit(id,b.X,b.Y,b.Z,b.W,run));
                    else if (part.Field is { } field)
                    {
                        string id="property:"+field.Key;
                        Hit(id,box.X,box.Y,part.RadioValue.HasValue||part.SourceCheckbox?
                            RuleRadioSize98*k:RuleDocumentLinkWidth98(part,box.Z,k),
                            box.W,dialog.Commands[field.Key]);
                    }
                });
            }
            if (key == "HTML" && dialog.Commands.TryGetValue("running-number98", out var numberEdit))
                Hit("running-number98", x + 6 * k, y + 4 * k, w - 12 * k, 18 * k, numberEdit);
            if (key == "PWEA" && dialog.Commands.TryGetValue(key, out var weatherOptions))
                Hit("weather-options", x, y, w, h, weatherOptions);
            switch (e.Kind)
            {
                case "editbox":
                    Hit("e" + i, x, y, w, MathF.Max(h, 22 * k), () =>
                    {
                        bool alreadyFocused = dialog.Focus == key;
                        dialog.Focus=key;
                        if(e.H<=40&&dialog.Edit.TryGetValue(key,out var editor))
                        {
                            float local = UiPointer.X - x - 6 * k;
                            if (alreadyFocused)
                                local += SurveyorSingleLineOffset98(editor, w - 12 * k, k);
                            editor.SetCaret(SurveyorDialogCaretIndex98(editor, local,
                                text => _ui!.AndroidTextWidth(text, k)));
                        }
                    });
                    break;
                case "rulelist":
                case "droplist":
                    if (e.Kind=="rulelist" || e.Has("listalways") || e.Has("noeditdisplay") && dialog.Options.ContainsKey(key) && e.H == 0)
                    {
                        var rows = dialog.Options.TryGetValue(key, out var list) ? list : Array.Empty<string>();
                        float rowH = (dialog.RulePicker98?16:e.Kind=="rulelist"?52:20) * k;
                        float top = y + (dialog.RulePicker98?20*k:0);
                        float bottom = e.Kind=="rulelist"?y+h:dialog.Y+fh-(ok?60:14)*k;
                        int visible = Math.Max(1, (int)((bottom - top) / rowH));
                        if(e.Kind=="rulelist"&&dialog.RevealRuleSelection98)
                        {
                            dialog.ListScroll=RevealSurveyorRuleSelection98(dialog.ListScroll,dialog.Choice.GetValueOrDefault(key,-1),visible);
                            dialog.RevealRuleSelection98=false;
                        }
                        float listHeight=e.Kind=="rulelist"?h:visible*rowH;
                        int visibleRows=e.Kind=="rulelist"?(int)MathF.Ceiling(h/rowH):visible;
                        dialog.ListScroll = Math.Clamp(dialog.ListScroll, 0, Math.Max(0, rows.Length - visible));
                        for (int r = 0; r < visibleRows && dialog.ListScroll + r < rows.Length; r++)
                        {
                            int row = dialog.ListScroll + r;
                            Hit("l" + i + ":" + row,x,top+r*rowH,w-18*k,MathF.Min(rowH,listHeight-r*rowH),()=>
                            {
                                bool again = dialog.Choice.GetValueOrDefault(key, -1) == row;
                                dialog.Choice[key] = row;
                                if (dialog.Commands.TryGetValue(key + ":select", out var select)) select();
                                if (again && e.Has("noreturn") && dialog.Ok is not null && dialog.Commands.ContainsKey(key + ":double")) dialog.Commands[key + ":double"]();
                            });
                        }
                        int last=rows.Length-visible;
                        if(e.Kind!="rulelist" || last>0)
                        {
                            Hit("lu"+i,x+w-18*k,top,18*k,18*k,()=>dialog.ListScroll=Math.Max(0,dialog.ListScroll-Math.Max(1,visible-1)));
                            Hit("ld"+i,x+w-18*k,top+listHeight-18*k,18*k,18*k,
                                ()=>dialog.ListScroll=Math.Min(Math.Max(0,last),dialog.ListScroll+Math.Max(1,visible-1)));
                            if(last>0&&listHeight>50*k)
                            {
                                string scroll="list-scroll:"+i;
                                _svDialogScroll97f12.Add(scroll,(new(x,top,w,listHeight),last));
                                Hit(scroll,x+w-17*k,top+17*k,16*k,listHeight-34*k,()=>{});
                            }
                        }
                    }
                    else if (dialog.Options.TryGetValue(key, out var options) && options.Length > 0)
                    {
                        void Cycle(int delta)
                        {
                            int c = dialog.Choice.GetValueOrDefault(key, 0);
                            dialog.Choice[key] = ((c + delta) % options.Length + options.Length) % options.Length;
                            if (dialog.Commands.TryGetValue(key + ":select", out var select)) select();
                            if (dialog.Commands.TryGetValue(key + ":change", out var change)) change();
                        }
                        Hit("dl" + i, x - 16 * k, y - 2 * k, 20 * k, h + 4 * k, () => Cycle(-1));
                        Hit("dr" + i, x + w - 4 * k, y - 2 * k, 20 * k, h + 4 * k, () => Cycle(1));
                        if (EnvironmentDropField350(dialog, key))
                            Hit("dm" + i, x + 4 * k, y - 2 * k, w - 18 * k, h + 4 * k, () => ToggleEnvironmentDrop350(dialog, key));
                        else
                            Hit("dm" + i, x + 4 * k, y - 2 * k, w - 8 * k, h + 4 * k,
                                dialog.Commands.TryGetValue(key + ":open", out var open) ? open : () => Cycle(1));
                    }
                    else if (dialog.Edit.ContainsKey(key)) Hit("e" + i, x, y - 2 * k, w, h + 4 * k, () => dialog.Focus = key);
                    break;
                case "radio":
                case "button":
                case "checkbox":
                {
                    if (e.Has("disable")) break;
                    float bw = w, bh = h;
                    if (e.Texture == 6366) { bw = MathF.Max(w, 16 * k) + _ui!.AndroidTextWidth(e.Label, k) + 10 * k; bh = MathF.Max(h, 18 * k); } // Build 98: text 1.0 x k
                    if (e.Texture == 6411) { bw = MathF.Max(w, 24 * k) + _ui!.AndroidTextWidth(e.Label, k) + 10 * k; } // Build 98: text 1.0 x k
                    Hit("b" + i, x, y, bw, bh, () => PressSurveyorDialogButton96(dialog, e));
                    break;
                }
                case "slider":
                    Hit("s" + i, x, y - 4 * k, w, h + 8 * k, () => { });
                    _svDialogHits96["slider:" + key] = (new(x, y - 4 * k, w, h + 8 * k), () => { });
                    break;
                case "dial":
                case "clock":
                    Hit("k" + i, x, y, w, h, () => { });
                    if (dialog.Lighting97f11 is not { } lighting || key == "TIME" || lighting.DialsEnabled)
                        _svDialogHits96["knob:" + key] = (new(x, y, w, h), () => { });
                    break;
                case "colors" when dialog.Lighting97f11 is { } colors && dialog.Pane == 1:
                    void SelectSwatch(int selection, float sx, float sy, float sw, float sh)
                        => Hit("swatch:" + selection, x + sx * k, y + sy * k, sw * k, sh * k, () => colors.Choose(dialog, selection));
                    SelectSwatch(1, 0, 0, 100, 50);
                    SelectSwatch(2, 0, 50, 100, 40);
                    SelectSwatch(3, 0, 90, 100, 10);
                    SelectSwatch(4, 110, 0, 40, 18);
                    SelectSwatch(5, 110, 27, 40, 18);
                    SelectSwatch(6, 110, 55, 40, 45);
                    break;
                case "datepicker":
                    if (e.Has("keepopen") && !dialog.CalendarOpen) { dialog.CalendarOpen = true; dialog.CalendarMonth = dialog.Date.Month; dialog.CalendarYear = dialog.Date.Year; } // build97-fix10
                    dialog.KeepOpen98 = e.Has("keepopen");
                    dialog.Changed ??= () => { if (dialog.Commands.TryGetValue("DATE:change", out var change)) change(); };
                    LayoutDatePicker96(dialog, x, y, w, h, k, (id, bx, by, bw, bh, run) =>
                    {
                        if (!dialog.KeepOpen98) Hit(id, bx, by, bw, bh, run);
                        else if (id == "date-field") Hit(id, bx, by, bw, bh, () => BeginSurveyorDateEdit98(dialog, bx, k));
                        else Hit(id, bx, by, bw, bh, () =>
                        {
                            if (dialog.Focus == SurveyorDateFocus98) dialog.Focus = null;
                            run();
                        });
                    });
                    break;
                case "minimap":
                case "obox":
                    if (def.Name == "MiniMap") // Build 98: the minimap widget covers the client area (attach rb)
                    {
                        var client98 = SurveyorMiniMapClient98(dialog);
                        // The map owns this surface even when a plain ground tap
                        // leaves both the camera and local map offset unchanged.
                        Hit("c" + i, client98.X, client98.Y, client98.Z, client98.W, () => { });
                    }
                    else if (dialog.CustomTap is { } tap) Hit("c" + i, x, y, w, h, () => tap(key, (UiPointer - new Vector2(x, y)) / k));
                    break;
            }
        }
        LayoutEnvironmentDrop350(dialog, Hit);
        if (def.Name == "MiniMap") LayoutSurveyorMapOptions98(dialog, Hit);
    }
    private static int RevealSurveyorRuleSelection98(int scroll,int selected,int visible)
        => selected<0?scroll:selected<scroll?selected:Math.Max(scroll,selected-visible+1);
    private bool ScrollSurveyorDialog97f12(Vector2 pointer, float delta)
    {
        if (_svDialog96 is not { } dialog || delta == 0 || !float.IsFinite(delta)) return false;
        if (dialog.Def.Name == "MiniMap" && InsideSurveyorArrow97f11(pointer, SurveyorMiniMapClient98(dialog)))
        {
            if (!HandleSurveyorMapOptionsWheel98(dialog, pointer, delta))
                _svMiniMapScale350 = ScrollSurveyorMiniMapScale350(_svMiniMapScale350, delta);
            return true;
        }
        if (EnvironmentDropBounds350(dialog, out var environment, out _, out var choices) &&
            InsideSurveyorArrow97f11(pointer, environment))
        {
            int last = EnvironmentDropLast350(choices.Length);
            dialog.EnvironmentDropScroll350 = Math.Clamp(
                dialog.EnvironmentDropScroll350 - Math.Sign(delta), 0, last);
            return true;
        }
        foreach (var scroll in _svDialogScroll97f12.Values)
        {
            if (!InsideSurveyorArrow97f11(pointer, scroll.List)) continue;
            int rows = Math.Max(1, (int)MathF.Round(Math.Clamp(MathF.Abs(delta), 0, scroll.Last)));
            dialog.ListScroll = Math.Clamp(dialog.ListScroll - Math.Sign(delta) * rows, 0, scroll.Last);
            return true;
        }
        return false;
    }

    private void PressSurveyorDialogButton96(SvDialog96 dialog, SurveyorDialogElement96 e)
    {
        string key = e.Key;
        if (e.Has("toggle")) { if (!dialog.On.Remove(key)) dialog.On.Add(key); }
        else if (key is "CL_A" or "CL_M" or "CL_D" && dialog.On.Remove(key)) { }
        else if (dialog.Def.Name == "Origin" && key is ("NRTH" or "SOTH" or "EAST" or "WEST"))
        {
            // Origin.txt declares two independent merges that both use bookmarks 0 and 1.
            dialog.On.Remove(key switch { "NRTH" => "SOTH", "SOTH" => "NRTH", "EAST" => "WEST", _ => "EAST" });
            dialog.On.Add(key);
        }
        else if (e.Bookmark >= 0 && dialog.Def.Merges.FirstOrDefault(m => m.Contains(e.Bookmark)) is { } group)
        {
            foreach (var other in dialog.Def.Elements.Where(o => o.Bookmark >= 0 && group.Contains(o.Bookmark) && o.Pane == e.Pane)) dialog.On.Remove(other.Key);
            dialog.On.Add(key);
        }
        if (dialog.Commands.TryGetValue(e.Com.Length > 0 ? e.Com : key, out var run)) run();
        else if (dialog.Commands.TryGetValue(key, out run)) run();
    }
    /// <summary>Slider/knob drags (desktop mouse or touch) while the dialog is open.</summary>
    private void UpdateSurveyorDialogDrag96(Vector2 p,bool pressed)
    {
        if (_svDialog96 is not { } dialog) { _svDialogDrag96 = null; return; }
        if (_svDialogDrag96 is null && pressed && !_pointerRouter.IsTouch && dialog.Def.Name == "MiniMap" &&
            UiControlAt(p)?.Id == SurveyorMiniMapBody98)
            _svDialogDrag96 = SurveyorMiniMapMousePan98;
        if (_svDialogDrag96 == SurveyorMiniMapMousePan98 && dialog.Def.Name == "MiniMap")
        {
            DragSurveyorMiniMapMouse98(dialog, p, pressed);
            return;
        }
        if (_svDialogDrag96 is null && pressed &&
            EnvironmentDropBounds350(dialog,out var drop,out _,out _) && InsideSurveyorArrow97f11(p,drop))
        {
            if(UiControlAt(p)?.Id!="editor-host:sv96dlg:"+EnvironmentDropScrollHit350)return;
            _svDialogDrag96=EnvironmentDropScrollHit350;
        }
        if (_svDialogDrag96 is null && pressed && dialog.Lighting97f11 is not null &&
            _svDialogHits96.TryGetValue("knob:TIME", out var clock))
        {
            var centre = new Vector2(clock.Box.X + clock.Box.Z / 2, clock.Box.Y + clock.Box.W / 2);
            if ((p - centre).Length <= MathF.Min(clock.Box.Z, clock.Box.W) * .60f + 4 * dialog.K)
                _svDialogDrag96 = "knob:TIME";
        }
        if (_svDialogDrag96 is null && pressed)
            foreach (var pair in _svDialogHits96)
                if ((pair.Key.StartsWith("slider:", StringComparison.Ordinal) || pair.Key.StartsWith("knob:", StringComparison.Ordinal) ||
                    pair.Key.StartsWith("list-scroll:", StringComparison.Ordinal) ||
                    pair.Key.StartsWith("resize98:", StringComparison.Ordinal)) && // Build 98: the Mini Map grow corner
                    p.X >= pair.Value.Box.X && p.Y >= pair.Value.Box.Y && p.X < pair.Value.Box.X + pair.Value.Box.Z && p.Y < pair.Value.Box.Y + pair.Value.Box.W) _svDialogDrag96 = pair.Key;
        if (_svDialogDrag96 is not { } drag || !_svDialogHits96.TryGetValue(drag, out var hit)) return;
        if (drag.StartsWith("resize98:", StringComparison.Ordinal)) // Build 98: MiniMap.txt dialog-grow
        {
            DragSurveyorMiniMapResize98(dialog, p, pressed);
            return;
        }
        if (_svDialogScroll97f12.TryGetValue(drag, out var scroll))
        {
            float thumbSize = 16 * dialog.K, travel = hit.Box.W - thumbSize;
            bool environment = drag==EnvironmentDropScrollHit350;
            int current = environment ? dialog.EnvironmentDropScroll350 : dialog.ListScroll;
            if (pressed)
            {
                float thumbY = hit.Box.Y + travel * current / scroll.Last;
                float offset = p.Y - thumbY;
                _svDialogScrollGrab97f12 = offset >= 0 && offset < thumbSize ? offset : thumbSize / 2;
            }
            float fraction = Math.Clamp((p.Y - hit.Box.Y - _svDialogScrollGrab97f12) / travel, 0f, 1f);
            int next = (int)MathF.Round(scroll.Last * fraction);
            if(environment)dialog.EnvironmentDropScroll350=next;
            else dialog.ListScroll=next;
            return;
        }
        string key = drag[(drag.IndexOf(':') + 1)..];
        if (key == "TIME" && dialog.Lighting97f11 is { } lighting)
        {
            lighting.UpdateClock(dialog, p, hit.Box, pressed);
            return;
        }
        float value;
        if (drag.StartsWith("slider:", StringComparison.Ordinal))
            value = key is "RAIN" or "WIND"
                ? OriginalSurveyorSlider97f11.Value(0f, hit.Box.Z / dialog.K, (p.X - hit.Box.X) / dialog.K)
                : Math.Clamp((p.X - hit.Box.X) / MathF.Max(1, hit.Box.Z), 0, 1);
        else
        {
            var centre = new Vector2(hit.Box.X + hit.Box.Z / 2, hit.Box.Y + hit.Box.W / 2); var v = p - centre;
            float angle = MathF.Atan2(v.X, -v.Y); if (angle < 0) angle += MathF.Tau;
            value = angle / MathF.Tau;
            if (dialog.Lighting97f11 is not null && Array.IndexOf(LightingDials97f11, key) >= 0)
                value = Math.Clamp(((value + .5f) % 1f - .1f) / .8f, 0f, 1f);
        }
        if (dialog.Values.TryGetValue(key, out float prior) && prior == value) return;
        dialog.Values[key] = value;
        if (dialog.Commands.TryGetValue(key + ":change", out var change))
        {
            try { change(); }
            catch (Exception error) when (SurveyorInputFailure90(error)) { dialog.Status = error.Message; }
        }
    }

    // ---- drawing ------------------------------------------------------------------------------------------------------
    private static readonly Dictionary<int, string> DialogTextures96 = new()
    {
        [6287] = "hud_sv93_diurnal_but", [6304] = "hud_sv93_diurnalreset_but", [6209] = "hud_sv93_add_but", [6230] = "hud_sv93_move_but",
        [6232] = "hud_sv93_delete_but", [6226] = "hud_sv93_merge", [6355] = "hud_sv93_add_but", [6356] = "hud_sv93_get_but", [6357] = "hud_sv93_properties_but",
        [6224] = "hud_sv93_tab_topology", [6225] = "hud_sv93_tab_layers",
        [6368] = "hud_sv96_tab_time", [6211] = "hud_sv96_tab_world", [6369] = "hud_sv96_tab_environment",
    };
    private static bool InsideSurveyorArrow97f11(Vector2 point, Vector4 box) =>
        point.X >= box.X && point.X < box.X + box.Z && point.Y >= box.Y && point.Y < box.Y + box.W;

    // The measured original EditWorld content begins 174 x 120 screen pixels
    // into its frame at 2.4x. Its pane adds a further authored (38, 3) units.
    // Build 98: the inset dialogs use the measured original content origin (TrainzLabWindow.SurveyorUiReview98.cs).
    private static Vector2 SurveyorDialogOrigin97f11(SvDialog96 dialog) => SurveyorInsetDialog98(dialog)
        ? new Vector2(dialog.X + SurveyorInsetLeft98 * dialog.K, dialog.Y + SurveyorInsetTop98 * dialog.K)
        : dialog.RulePicker98 || dialog.Def.Name is "ProfileEdit"
        ? new Vector2(dialog.X + 34 * dialog.K, dialog.Y + 46 * dialog.K)
        : new Vector2(dialog.X + 14 * dialog.K, dialog.Y + 30 * dialog.K);

    private static Vector4 SurveyorProfileSizeButton98(SvDialog96 dialog)
    {
        float k=dialog.K;
        var normal = new Vector4(dialog.ProfileNormalBounds98.X + dialog.ProfileNormalBounds98.Z -
            34 * dialog.ProfileNormalDensity98, dialog.ProfileNormalBounds98.Y + 2 * dialog.ProfileNormalDensity98, 0, 0);
        var maximized = new Vector4(dialog.ProfileMaxBounds98.X + dialog.ProfileMaxBounds98.Z -
            37 * dialog.ProfileMaxDensity98, dialog.ProfileMaxBounds98.Y + 2 * dialog.ProfileMaxDensity98, 0, 0);
        var origin = Vector4.Lerp(normal, maximized, dialog.ProfileSizeFraction98);
        return new(origin.X, origin.Y, 30 * k, 30 * k);
    }

    private static void SurveyorResizingProfileElement98(SvDialog96 dialog, SurveyorDialogElement96 element,
        ref float x, ref float y, ref float w, ref float h)
    {
        float fraction = dialog.ProfileSizeFraction98;
        if (fraction == 0) return;
        var normal = dialog.ProfileNormalBounds98;
        float k = dialog.ProfileNormalDensity98;
        var from = new Vector4(normal.X + (34 + element.X) * k, normal.Y + (46 + element.Y) * k,
            MathF.Max(element.W, 8) * k, MathF.Max(element.H, 16) * k);
        k = dialog.ProfileMaxDensity98;
        float maxX = 0, maxY = 0, maxW = MathF.Max(element.W, 8) * k, maxH = MathF.Max(element.H, 16) * k;
        SurveyorMaximizedProfileElement98(dialog.ProfileMaxBounds98, k, element, ref maxX, ref maxY, ref maxW, ref maxH);
        var box = Vector4.Lerp(from, new(maxX, maxY, maxW, maxH), fraction);
        (x, y, w, h) = (box.X, box.Y, box.Z, box.W);
    }

    // ProfileEdit's fixed, right, bottom and right-bottom attachments in the
    // maximized original. Margins use the 3020x1440 capture at 2.4 pixels per unit.
    private static void SurveyorMaximizedProfileElement98(Vector4 frame, float k, SurveyorDialogElement96 e,
        ref float x,ref float y,ref float w,ref float h)
    {
        float right = frame.X + frame.Z, bottom = frame.Y + frame.W;
        x = frame.X + (e.X + 3) * k;
        y = frame.Y + (e.Y + 32) * k;
        switch(e.Key)
        {
            case "NAME":
                x=frame.X+58*k;
                w=right-x-11*k;
                break;
            case "DESC":
                x=frame.X+8*k;
                y=frame.Y+74*k;
                w=right-x-11*k;
                h=65*k;
                break;
            case "LIST":
                y=frame.Y+164*k;
                w=right-x-15*k;
                h=bottom-y-55*k;
                break;
            case "BADD": case "BEDT": case "BDEL":
                y=bottom-42*k;
                break;
            case "BMLT": case "BMRT": case "BMUP": case "BMDN":
                x=right-(282-(e.X-310))*k;
                y=bottom-42*k;
                break;
        }
    }

    private static bool SurveyorHasGeneratedFooter98(SvDialog96 dialog)
        => dialog.Ok is not null && dialog.Def.Name is not ("Origin" or "EditWorld"); // Build 98: EditWorld.txt has no tick

    private static void ApplySurveyorOriginButtonAnchors98(SurveyorDialogDefinition96 definition,
        string command, Vector2 origin, float scale, ref float x, ref float y)
    {
        // Original Surveyor/Origin.txt: xpos is a fraction of the content
        // width plus an offset, and all three buttons use ypos 1,-50.
        float? authoredX = command switch
        {
            "OKAY" => 20f,
            "RSET" => definition.W * .5f - 42f,
            "CNCL" => definition.W - 55f,
            _ => null
        };
        if (authoredX is not float left) return;
        x = origin.X + left * scale;
        y = origin.Y + (definition.H - 50f) * scale;
    }

    private static NativeDialogFooter926.Plan SurveyorDialogFooter97f12(SvDialog96 dialog)
    {
        if (dialog.Def.Name != "ProfileEdit")
            return NativeDialogFooter926.AtFrame(new(dialog.X, dialog.Y, dialog.W, dialog.H), dialog.K,
                dialog.RulePicker98 || dialog.Def.Name is "Properties" or "Warning" || // Build 98: original Warning has tick and cross
                (" " + dialog.Def.Overlay + " ").Contains(" cancel ", StringComparison.Ordinal));
        var normal = NativeDialogFooter926.AtFrame(dialog.ProfileNormalBounds98, dialog.ProfileNormalDensity98, true);
        var bounds = dialog.ProfileMaxBounds98;
        float k = dialog.ProfileMaxDensity98;
        var maximized = NativeDialogFooter926.AtPlate(bounds.X + bounds.Z - 126 * k, bounds.Y + bounds.W - 50 * k, k, true);
        float t = dialog.ProfileSizeFraction98;
        return new(Vector4.Lerp(normal.Plate, maximized.Plate, t), Vector4.Lerp(normal.First, maximized.First, t),
            Vector4.Lerp(normal.Second, maximized.Second, t), dialog.K, true);
    }

    private static string SurveyorDialogFooterCancel97f12(SurveyorDialogDefinition96 definition)
        => definition.Name == "EditMap" ? "close" : "footer-cancel";

    private void DrawSurveyorDialog96(float width, float height)
    {
        if (_svDialog96 is { } dialog && _ui is not null)
        {
            DrawSurveyorDialogFrame98(dialog,width,height);
            DrawSurveyorOrderDrag98();
        }
    }

    private void DrawSurveyorDialogFrame98(SvDialog96 dialog,float width,float height)
    {
        if (dialog.RuleBehind98 is { K: >0 } behind) DrawSurveyorDialogFrame98(behind,width,height);
        bool foreground=ReferenceEquals(dialog,_svDialog96);
        string controls=foreground?"editor-host:sv96dlg:":"editor-host:sv96dlg:backdrop:";
        var ui = _ui!; float k = dialog.K; var def = dialog.Def;
        if (def.Name == "EditWorld")
        {
            // EditWorld is authored as a modeless window. Use the inset skin
            // without the full-screen tint so live colour and sky edits are visible.
            NativeInsetDialogFrame(dialog.X, dialog.Y, dialog.W, dialog.H, k);
            if (Art("hud_standard-dialog.png") is UiImage frame)
                ui.ImageRegion(frame, dialog.X + (dialog.W - 117 * k) / 2, dialog.Y + 3 * k,
                    117 * k, 17 * k, 96, 156, 127, 18, Vector4.One);
            ui.AndroidText(dialog.X + (dialog.W - ui.AndroidTextWidth(dialog.Title, k)) / 2,
                dialog.Y + 3 * k, dialog.Title, Vector4.One, k);
        }
        else
        {
            if(!dialog.ProfileMaximized98 && def.Name != "MiniMap") ui.Rect(0,0,width,height,new Vector4(0,0,0,.35f)); // Build 98: modeless Mini Map
            if(def.Name=="ProfileEdit")
            {
                if(dialog.ProfileMaximized98)
                {
                    // The maximized original shows the opaque profile surface
                    // sampled in the reference outside its wells (RGB 41,72,90).
                    ui.Rect(dialog.X,dialog.Y,dialog.W,dialog.H,new Vector4(41f/255,72f/255,90f/255,1));
                    // The maximized reference uses the flat, full-width header
                    // from the same atlas, without the inset window's corners.
                    SkinSlice("hud_standard-dialog.png",dialog.X,dialog.Y,dialog.W,32*k,
                        0,176,256,32,90,16,90,16,k);
                }
                else NativeInsetDialogFrame(dialog.X,dialog.Y,dialog.W,dialog.H,k);
                if(Art("hud_standard-dialog.png") is UiImage profileFrame)
                    ui.ImageRegion(profileFrame,dialog.X+(dialog.W-117*k)/2,dialog.Y+3*k,
                        117*k,17*k,96,156,127,18,Vector4.One);
                ui.AndroidText(dialog.X+(dialog.W-ui.AndroidTextWidth(dialog.Title,k))/2,
                    dialog.Y+3*k,dialog.Title,Vector4.One,k);
            }
            else if(dialog.RulePicker98)NativeInsetDialogFrame(dialog.X,dialog.Y,dialog.W,dialog.H,k);
            else if(SurveyorInsetDialog98(dialog))DrawSurveyorInsetDialog98(dialog,k); // Build 98: original inset frame
            else NativeDialog(dialog.X, dialog.Y, dialog.W, dialog.H, dialog.Title, k);
        }
        // Title X
        if(def.Name=="ProfileEdit")
        {
            var size=SurveyorProfileSizeButton98(dialog);
            if(Art("hud_standard-dialog.png") is UiImage atlas)
            {
                var button=foreground?_shellControls.FirstOrDefault(c=>c.Id==controls+"profile-size"):null;
                var state=button is null?new NativeUiButtonFeedback(true,0,false):UiButtonFeedback(button);
                int sx=3+state.StandardColumn;
                ui.ImageRegion(atlas,size.X+2.5f*k,size.Y+2.5f*k,24*k,25*k,sx,151,24,25,Vector4.One);
                RecordUiButtonPaint(button,state,"hud_standard-dialog.png",sx,151);
            }
        }
        else if (def.Name != "EditMap")
        {
            var close = SurveyorCloseButton350(dialog);
            NativeStandardDialogButton(controls+"close", close.X, close.Y, close.Z, 96);
        }
        if (foreground && _svDialogHits96.TryGetValue("minimize97f4", out var minimize97f4)) DrawUiAtlasButton("editor-host:sv96dlg:minimize97f4", minimize97f4.Box.X + 2.5f * k, minimize97f4.Box.Y + 2.5f * k, 25 * k, 125); // build97-fix4
        Vector2 origin = SurveyorDialogOrigin97f11(dialog);
        float ox = origin.X, oy = origin.Y;
        var white = Vector4.One; var yellow = new Vector4(.95f, .87f, .35f, 1); var grey = new Vector4(.6f, .65f, .7f, 1);
        float ts = k; // Build 98: the original dialog text is 1.0 x k (r259 measured 1.166-1.185 x the port)
        for (int i = 0; i < def.Elements.Length; i++)
        {
            var e = def.Elements[i];
            if (e.Pane != 0 && e.Pane != dialog.Pane) continue;
            if (dialog.Hidden.Contains(e.Key)) continue;
            var pane97f10 = PaneOffset97f10(def, e); // build97-fix10: pane-relative positions
            float x = ox + (e.X + pane97f10.X) * k, y = oy + (e.Y + pane97f10.Y) * k, w = MathF.Max(e.W, 8) * k, h = MathF.Max(e.H, 16) * k;
            if (def.Name == "ProfileEdit") SurveyorResizingProfileElement98(dialog, e, ref x, ref y, ref w, ref h);
            if (def.Name == "Origin") ApplySurveyorOriginButtonAnchors98(def, e.Com, origin, k, ref x, ref y);
            string key = e.Key;
            if(key=="NAME" && (dialog.RuleParagraphs98 is not null||dialog.DriverRule98 is not null)) w=485*k;
            switch (e.Kind)
            {
                case "static":
                {
                    if (key == "THMB")
                    {
                        NativeWell(x, y, w, h, k);
                        if (dialog.RouteThumbnailView97f11 is { } thumbnail) ui.Image(thumbnail, x, y, w, h, Vector4.One);
                        else if (Art("hud_sv93_details_nopreview.png") is { } unavailable)
                            ui.Image(unavailable, x, y, w, h, Vector4.One);
                        break;
                    }
                    if (e.Texture == 6271) { NativeNoEntryIcon(x, y, MathF.Min(w, h)); break; }
                    if (e.Texture == 7000) { var fc97f10 = new Vector4(.66f, .66f, .66f, 1); float t97f10 = 1.5f * k; ui.Rect(x, y, w, t97f10, fc97f10); ui.Rect(x, y + h - t97f10, w, t97f10, fc97f10); ui.Rect(x, y, t97f10, h, fc97f10); ui.Rect(x + w - t97f10, y, t97f10, h, fc97f10); break; } // build97-fix10: pane frame
                    string text = dialog.Dynamic.TryGetValue(key, out var f) ? f() : e.Label;
                    if (text.Length == 0) break;
                    DialogTextBlock96(text, x, y, w, MathF.Max(h, 18 * k), ts, e.Justify, white);
                    break;
                }
                case "textbox":
                case "htmlbox":
                {
                    if(key=="HTML" && dialog.DriverRule98 is not null)
                    {
                        DrawDriverRule98(dialog,new(x,y,w,h));
                        break;
                    }
                    if (key == "HTML" && dialog.RuleParagraphs98 is not null)
                    {
                        DrawRuleDocument98(dialog, x, y, w, h);
                        break;
                    }
                    NativeWell(x, y, w, h, k);
                    string text = dialog.Dynamic.TryGetValue(key, out var f) ? f() : "";
                    ui.BeginClip(x + 3 * k, y + 3 * k, w - 6 * k, h - 6 * k);
                    try
                    {
                        float top = y + 4 * k;
                        if (dialog.Dynamic.TryGetValue("running-number98", out var number))
                        {
                            ui.AndroidText(x + 6 * k, top, number(), yellow, ts);
                            top += 18 * k;
                        }
                        DialogTextBlock96(text, x + 6 * k, top, w - 12 * k, h - (top - y) - 4 * k, ts, "l", white, true);
                    }
                    finally { ui.EndClip(); }
                    break;
                }
                case "editbox":
                {
                    float bh = MathF.Max(h, 22 * k);
                    NativeWell(x, y, w, bh, k);
                    string text = Text96(dialog, key); bool focus = dialog.Focus == key;
                    if (e.H > 40)
                    {
                        ui.BeginClip(x + 3 * k, y + 3 * k, w - 6 * k, bh - 6 * k);
                        try { DialogTextBlock96(text + (focus && NativeSettingsEditor.CaretVisible((float)_shellWall.Elapsed.TotalSeconds) ? "|" : ""), x + 6 * k, y + 4 * k, w - 12 * k, bh - 8 * k, ts, "l", white, true); } finally { ui.EndClip(); }
                    }
                    else
                    {
                        ui.BeginClip(x + 3 * k, y, w - 6 * k, bh);
                        try
                        {
                            dialog.Edit.TryGetValue(key, out var field);
                            float offset = focus && field is not null ? SurveyorSingleLineOffset98(field, w - 12 * k, ts) : 0;
                            float tx=x+6*k-offset,ty=y+(bh-14*ts)/2;
                            ui.AndroidText(tx,ty,text,white,ts);
                            if(focus&&NativeSettingsEditor.CaretVisible((float)_shellWall.Elapsed.TotalSeconds)&&field is not null)
                                ui.AndroidText(tx+ui.AndroidTextWidth(field.PrefixAt(field.Cursor),ts),ty,"|",white,ts);
                        }
                        finally { ui.EndClip(); }
                    }
                    break;
                }
                case "rulelist":
                case "droplist":
                {
                    if (e.Kind=="rulelist" || e.Has("listalways") || e.Has("noeditdisplay") && dialog.Options.ContainsKey(key) && e.H == 0)
                    {
                        var rows = dialog.Options.TryGetValue(key, out var list) ? list : Array.Empty<string>();
                        int chosen = dialog.Choice.GetValueOrDefault(key, -1);
                        if(dialog.RulePicker98)
                        {
                            NativeWell(x,y,w,20*k,k);
                            if((uint)chosen<(uint)rows.Length)
                            {
                                string selection=rows[chosen];
                                float selectionWidth=MathF.Min(w-12*k,ui.AndroidTextWidth(selection,ts)+3*k);
                                ui.BeginClip(x+5*k,y,w-10*k,20*k);
                                try
                                {
                                    ui.Rect(x+6*k,y+3*k,selectionWidth,14*k,new Vector4(.27f,.56f,.9f,1));
                                    ui.AndroidText(x+8*k,y+2*k,selection,white,ts);
                                }
                                finally { ui.EndClip(); }
                            }
                            y+=20*k;
                        }
                        float rowH = (dialog.RulePicker98?16:e.Kind=="rulelist"?52:20) * k;
                        float bottom = e.Kind=="rulelist"?y+h:dialog.Y+dialog.H-(dialog.Ok is not null?60:14)*k;
                        int visible = Math.Max(1, (int)((bottom - y) / rowH));
                        float listHeight=e.Kind=="rulelist"?h:visible*rowH;
                        int visibleRows=e.Kind=="rulelist"?(int)MathF.Ceiling(h/rowH):visible;
                        NativeWell(x,y,w,listHeight,k);
                        for (int r = 0; r < visibleRows && dialog.ListScroll + r < rows.Length; r++)
                        {
                            int row = dialog.ListScroll + r; float ry = y + r * rowH;
                            if(e.Kind=="rulelist" && row<dialog.RuleRows98.Length)
                            {
                                DrawSessionRuleRow98(ui,dialog.RuleRows98[row],x+2*k,ry,w-(rows.Length>visible?20:4)*k,
                                    MathF.Min(rowH,listHeight-r*rowH),k,ts,row==chosen,row);
                                continue;
                            }
                            if (row == chosen && !dialog.RulePicker98) ui.Rect(x + 2 * k, ry, w - 20 * k, rowH, new Vector4(.17f, .35f, .43f, 1));
                            ui.BeginClip(x + 4 * k, ry, w - 26 * k, rowH);
                            try { ui.AndroidText(x + 6 * k, ry + 3 * k, rows[row], row == chosen && e.Kind!="rulelist" && !dialog.RulePicker98 ? yellow : white, ts); } finally { ui.EndClip(); }
                        }
                        int last=rows.Length-visible;
                        if(last>0&&listHeight>50*k)
                        {
                            float railX=x+w-17*k,railY=y+17*k,railH=listHeight-34*k;
                            ui.Rect(railX,y+5*k,16*k,listHeight-10*k,new Vector4(.2f,.2f,.2f,.65f));
                            float thumbY = railY + (railH - 16 * k) * dialog.ListScroll / last;
                            DriverImage("hud_sv93_scrollbar.png", railX, thumbY, 16 * k, 16 * k);
                        }
                        if(e.Kind!="rulelist"||last>0)
                        {
                            DrawSurveyorScrollArrow350(controls + "lu" + i, x+w-17*k, y+k, 16*k, 16*k, true, !foreground);
                            DrawSurveyorScrollArrow350(controls + "ld" + i, x+w-17*k, y+listHeight-17*k, 16*k, 16*k, false, !foreground);
                        }
                        break;
                    }
                    NativeWell(x, y - 2 * k, w, h + 4 * k, k);
                    string text = dialog.Options.TryGetValue(key, out var options) && options.Length > 0 ? options[Math.Clamp(dialog.Choice.GetValueOrDefault(key, 0), 0, options.Length - 1)]
                        : Text96(dialog, key) + (dialog.Focus == key && NativeSettingsEditor.CaretVisible((float)_shellWall.Elapsed.TotalSeconds) ? "|" : "");
                    bool numeric97f10 = e.Has("numeric") && dialog.Focus != key; // build97-fix10: original yellow 0.00 values
                    if (numeric97f10 && def.Name!="PropEditValue" &&
                        double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out var n97f10))
                        text=n97f10.ToString("0.00",CultureInfo.InvariantCulture);
                    float tw = ui.AndroidTextWidth(text, ts);
                    ui.BeginClip(x, y - 2 * k, w, h + 4 * k);
                    try { ui.AndroidText(x + (w - tw) / 2, y + (h - 14 * ts) / 2, text, options is { Length: > 0 } || numeric97f10 ? yellow : white, ts); } finally { ui.EndClip(); }
                    if (options is { Length: > 0 }) // Build 98: every option list uses the original listbuttons art
                    {
                        bool active = _pointerRouter.Down;
                        bool overLess = foreground && _svDialogHits96.TryGetValue("dl" + i, out var less) && InsideSurveyorArrow97f11(UiPointer, less.Box);
                        bool overMore = foreground && _svDialogHits96.TryGetValue("dr" + i, out var more) && InsideSurveyorArrow97f11(UiPointer, more.Box);
                        float arrowY = y + h / 2 - 8 * k;
                        DriverImage(active && overLess ? "hud_settings_slider_arrowup_on_horizontal.png" :
                            "hud_settings_slider_arrowup_off_horizontal.png", x - 16 * k, arrowY, 16 * k, 16 * k);
                        DriverImage(active && overMore ? "hud_settings_slider_arrowdown_on_horizontal.png" :
                            "hud_settings_slider_arrowdown_off_horizontal.png", x + w, arrowY, 16 * k, 16 * k);
                    }
                    else if (options is { Length: > 0 })
                    {
                        Vector4 arrow = new(.85f, .85f, .85f, 1); float cy = y + h / 2, s = 5 * k;
                        ui.Triangle(new(x - 12 * k, cy), new(x - 4 * k, cy - s), new(x - 4 * k, cy + s), arrow);
                        ui.Triangle(new(x + w + 12 * k, cy), new(x + w + 4 * k, cy + s), new(x + w + 4 * k, cy - s), arrow);
                    }
                    break;
                }
                case "radio":
                case "button":
                case "checkbox":
                {
                    bool on = dialog.On.Contains(key); bool disabled = e.Has("disable");
                    var tint = disabled ? new Vector4(.5f, .5f, .55f, 1) : Vector4.One;
                    if (e.Texture == 6291 || e.Texture == 6367 || e.Texture == 0 && e.Label.Length > 0)
                    {
                        DriverImage(on ? "hud_sv93_wide_but_on.png" : "hud_sv93_wide_but_off.png", x, y, w, h, tint);
                        // Build 98: a dialog may relabel a button ("label:<key>"); a selected radio has yellow text (original).
                        string label98 = dialog.Dynamic.TryGetValue("label:" + key, out var relabel98) ? relabel98() : e.Label;
                        float tw = ui.AndroidTextWidth(label98, ts);
                        ui.AndroidText(x + (w - tw) / 2, y + (h - 14 * ts) / 2, label98, disabled ? grey : on && e.Kind == "radio" ? yellow : white, ts);
                    }
                    else if (e.Texture == 6366)
                    {
                        bool held = _pointerRouter.Down && _surveyorHostCapture90 == "editor-host:sv96dlg:b" + i;
                        string image = held ? "railyard_bookmark_down.png"
                            : on ? "railyard_bookmark_on.png" : "railyard_bookmark_off.png";
                        DriverImage(image, x, y, e.W * k, e.H * k, tint);
                        ui.AndroidText(x + e.W * k, y + e.H * k / 2 - 7 * ts, e.Label, disabled ? grey : white, ts);
                    }
                    else if (e.Texture == 6411)
                    {
                        float s = MathF.Min(h, 22 * k);
                        ui.Rect(x, y, s, s, new Vector4(.1f, .16f, .2f, 1)); ui.Rect(x + k, y + k, s - 2 * k, s - 2 * k, new Vector4(.75f, .78f, .8f, 1));
                        if (on) { ui.Triangle(new(x + s * .2f, y + s * .5f), new(x + s * .42f, y + s * .78f), new(x + s * .42f, y + s * .6f), new(.1f, .5f, .1f, 1)); ui.Triangle(new(x + s * .42f, y + s * .78f), new(x + s * .85f, y + s * .25f), new(x + s * .42f, y + s * .6f), new(.1f, .5f, .1f, 1)); }
                        ui.AndroidText(x + s + 6 * k, y + (s - 14 * ts) / 2, e.Label.Trim(), white, ts);
                    }
                    else if (e.Texture is 6292 or 6293)
                        NativeStandardDialogButton("editor-host:sv96dlg:b" + i, x, y, MathF.Min(w, h), e.Texture == 6292 ? 64 : 96);
                    else if (e.Texture is 6358 or 6359 or 6360 or 6361)
                    {
                        string icon=e.Texture switch {6358=>"indent",6359=>"outdent",6360=>"movedn",_=>"moveup"};
                        bool held=foreground&&_pointerRouter.Down&&_surveyorHostCapture90==controls+"b"+i;
                        bool hover=foreground&&!_pointerRouter.IsTouch&&InsideSurveyorArrow97f11(UiPointer,new(x,y,w,h));
                        DriverImage("profile-rules/"+icon+"_"+(held?"on":hover?"glo":"off")+".png",x,y,w,h,tint);
                    }
                    else if (e.Texture is 6241 or 6302 or 6303)
                    {
                        Vector4 c = new(.9f, .9f, .9f, 1); float cx = x + w / 2, cy = y + h / 2, s = MathF.Min(w, h) * .35f;
                        if (e.Texture == 6302 || e.Texture == 6361) ui.Triangle(new(cx, cy - s), new(cx + s, cy + s), new(cx - s, cy + s), c);
                        else if (e.Texture == 6303 || e.Texture == 6360) ui.Triangle(new(cx, cy + s), new(cx - s, cy - s), new(cx + s, cy - s), c);
                        else if (e.Has("horizontal") || e.Texture == 6358) ui.Triangle(new(cx + s, cy), new(cx - s, cy + s), new(cx - s, cy - s), c);
                        else ui.Triangle(new(cx - s, cy), new(cx + s, cy - s), new(cx + s, cy + s), c);
                    }
                    else if (WorldOriginArt97f10(e.Texture, on) is { } worldO97f10) ui.Image(worldO97f10, x, y, w, h, tint); // build97-fix10: world_O*.tga
                    else if (DialogTextures96.TryGetValue(e.Texture, out var art))
                    {
                        bool tab = art.Contains("tab_"); bool active = !e.Com.StartsWith("TAB", StringComparison.Ordinal) || e.Com == "TABT" && dialog.Pane == 1 || e.Com == "TABE" && dialog.Pane == 2 || e.Com == "TABL" && dialog.Pane == 3;
                        DriverImage(art + (tab ? (active ? ".png" : "_off.png") : on ? "_on.png" : "_off.png"), x, y, w, h, tint);
                    }
                    else
                    {
                        DriverImage(on ? "hud_sv93_null_but_on.png" : "hud_sv93_null_but_off.png", x, y, w, h, tint);
                        if (e.Label.Length > 0) ui.AndroidText(x + w + 4 * k, y + (h - 14 * ts) / 2, e.Label, white, ts);
                    }
                    break;
                }
                case "slider":
                {
                    float v = dialog.Values.GetValueOrDefault(key, 0);
                    if (key is "RAIN" or "WIND")
                    {
                        DrawOriginalSurveyorSlider97f11(key, x, y, w, h, k, v, e.Numbers is { Length: 3 } range ? range[2] : 0f);
                        break;
                    }
                    ui.Rect(x, y + h / 2 - 2 * k, w, 4 * k, new Vector4(.1f, .15f, .2f, 1));
                    ui.Rect(x, y + h / 2 - 2 * k, w * v, 4 * k, new Vector4(.55f, .75f, .85f, 1));
                    ui.Rect(x + w * v - 5 * k, y + 1 * k, 10 * k, h - 2 * k, new Vector4(.85f, .88f, .9f, 1));
                    break;
                }
                case "dial":
                case "clock":
                {
                    float v = dialog.Values.GetValueOrDefault(key, 0);
                    if (e.Kind == "clock") DrawEnvironmentClock97f10(dialog, x, y, w, h, v, k, ts); // build97-fix10: original 24-hour clock
                    else
                    {
                        bool lightingDial = dialog.Lighting97f11 is not null && Array.IndexOf(LightingDials97f11, key) >= 0;
                        if (lightingDial) DrawOriginalLightingDial97f11(key, x, y, w, h, v);
                        else if (Art("hud_sv93_dial_knob.png") is { } knob)
                            ui.ImageRotated(knob, x, y, w, h, v * MathF.Tau + MathF.PI, Vector4.One);
                    }
                    break;
                }
                case "colors":
                {
                    if (DrawEnvironmentColors97f10(dialog, x, y, w, h, k)) break; // build97-fix10: route sky + lighting swatches
                    // Lighting through the day (night, dawn, noon, dusk) tinted by the colour dials, with the time marked.
                    var c = dialog.Values; var tint3 = new Vector3(c.GetValueOrDefault("FRED", 1f), c.GetValueOrDefault("FGRE", 1f), c.GetValueOrDefault("FBLU", 1f));
                    Vector3 Sky(float t) { float day = MathF.Max(0, -MathF.Cos(t * MathF.Tau)); var night = new Vector3(.05f, .07f, .16f); var noon = new Vector3(.62f, .78f, .95f); var dawn = new Vector3(.95f, .55f, .35f); float edge = MathF.Max(0, 1 - MathF.Abs(day - .25f) * 4); return Vector3.Lerp(Vector3.Lerp(night, noon, day), dawn, edge * .6f) * tint3; }
                    int steps = 48; for (int s = 0; s < steps; s++) { var a = Sky(s / (float)steps); ui.Rect(x + w * s / steps, y, w / steps + 1, h, new Vector4(a, 1)); }
                    float now = c.GetValueOrDefault("TIME", .5f); ui.Rect(x + w * now - 1.5f * k, y, 3 * k, h, new Vector4(1, .9f, .3f, 1));
                    break;
                }
                case "datepicker":
                    if (e.Has("keepopen") && !dialog.CalendarOpen) { dialog.CalendarOpen = true; dialog.CalendarMonth = dialog.Date.Month; dialog.CalendarYear = dialog.Date.Year; } // build97-fix10
                    dialog.KeepOpen98 = e.Has("keepopen");
                    DateShort97f10 = e.Has("keepopen");
                    try
                    {
                        var dateEditor = foreground && SurveyorTextOwnsInput90 && dialog.Focus == SurveyorDateFocus98
                            ? dialog.Edit.GetValueOrDefault(SurveyorDateFocus98) : null;
                        DrawDatePicker98(dialog, x, y, w, h, k, dateEditor);
                    }
                    finally { DateShort97f10 = false; }
                    break;
                case "minimap":
                case "obox":
                    if (def.Name != "MiniMap") NativeWell(x, y, w, h, k); // Build 98: the original minimap draws on the panel
                    dialog.Custom?.Invoke(x, y, w, h, k);
                    break;
            }
        }
        if (foreground) DrawEnvironmentDrop350(dialog);
        if (SurveyorHasGeneratedFooter98(dialog))
            DrawNativeDialogFooter926(SurveyorDialogFooter97f12(dialog),
                controls+"ok", controls+SurveyorDialogFooterCancel97f12(def));
        if (dialog.Status.Length > 0) ui.AndroidText(dialog.X + 16 * k, dialog.Y + dialog.H - 24 * k, dialog.Status, yellow, ts);
    }
    private void DialogTextBlock96(string text, float x, float y, float w, float h, float scale, string justify, Vector4 colour, bool wrap = false)
    {
        var ui = _ui!; float line = 16 * scale;
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r", "").Split('\n'))
        {
            if (!wrap) { lines.Add(paragraph); continue; }
            string current = "";
            foreach (var word in paragraph.Split(' '))
            {
                string next = current.Length == 0 ? word : current + " " + word;
                if (ui.AndroidTextWidth(next, scale) > w && current.Length > 0) { lines.Add(current); current = word; } else current = next;
            }
            lines.Add(current);
        }
        float total = lines.Count * line, ty = wrap ? y : y + MathF.Max(0, (h - total) / 2);
        foreach (var l in lines)
        {
            float tw = ui.AndroidTextWidth(l, scale);
            float tx = justify == "r" ? x + w - tw : justify == "c" ? x + (w - tw) / 2 : x;
            ui.AndroidText(tx, ty, l, colour, scale); ty += line;
            if (ty > y + h + line) break;
        }
    }

    private static string AvailableDisplacementName98(IEnumerable<SurveyorDisplacement96> maps)
    {
        var names = maps.Where(map => map.Original98 is null).Select(map => map.Name).ToHashSet(StringComparer.Ordinal);
        int suffix = names.Count + 1;
        string name;
        do { name = "Displacement " + suffix++; } while (names.Contains(name));
        return name;
    }

    // ---- opening dialogs ---------------------------------------------------------------------------------------------
    private void OpenSurveyorDialog96(string name, object? context)
    {
        if (_surveyorDesktop90 is not { } desktop || _surveyorEditor90 is not { } editor) return;
        try
        {
            switch (name)
            {
                case "Warning":
                {
                    var (message, run) = ((string, Action))context!;
                    var d = NewSurveyorDialog96("Warning"); d.Hidden.Add("DONT");
                    d.Dynamic["MESS"] = () => message; d.Ok = run; d.Width = SurveyorWarningWidth98(message); d.Height = 90; // Build 98: grows to its message
                    ShowSurveyorDialog96(d); return;
                }
                case "GroundExtendOptions":
                {
                    var d = NewSurveyorDialog96(name);
                    d.Options["GEXM"] = new[] { "Grid", "Current texture" }; d.Choice["GEXM"] = desktop.GroundExtendMode96;
                    d.Ok = () => desktop.GroundExtendMode96 = d.Choice.GetValueOrDefault("GEXM", 0);
                    ShowSurveyorDialog96(d); return;
                }
                case "SaveDisplacement":
                {
                    var d = NewSurveyorDialog96(name);
                    SetText96(d, "NAME", AvailableDisplacementName98(desktop.Displacements96));
                    d.Dynamic["THMB"] = () => desktop.Selection96 is { } s ? $"{(s.B.X - s.A.X):0} x {(s.B.Y - s.A.Y):0} m" : "";
                    d.Ok = () =>
                    {
                        if (desktop.TrySaveDisplacement98(Text96(d, "NAME"), Text96(d, "DESC"))) return;
                        d.Status = desktop.Status;
                        ShowSurveyorDialog96(d);
                    };
                    ShowSurveyorDialog96(d); return;
                }
                case "Properties": OpenSurveyorProperties96(desktop, editor, context); return;
                case "TracksideProperties" when context is SurveyorEditorActor actor:
                    OpenSurveyorTracksideProperties98(editor,actor); return;
                case "TrainProperties" when context is ValueTuple<NativeEditorTrainKey93, int> vehicle:
                    OpenSurveyorTrainProperties96(editor, vehicle.Item1, vehicle.Item2); return;
                case "RenameConsist":
                {
                    if (context is not NativeEditorTrainKey93 key) return;
                    var d = NewSurveyorDialog96("PropEditString", "Rename consist template");
                    string current = desktop.Extras96.Names.GetValueOrDefault("tpl:" + key, editor.NativeTrainTemplates93.FirstOrDefault(t => t.Key == key)?.Vehicles.FirstOrDefault()?.Name ?? "");
                    SetText96(d, "EDIT", current); d.Focus = _pointerRouter.IsTouch ? null : "EDIT";
                    d.Ok = () => desktop.CommitToolNames98(names =>
                    {
                        string name = Text96(d, "EDIT").Trim();
                        if (name.Length == 0) names.Remove("tpl:" + key);
                        else names["tpl:" + key] = name;
                    });
                    ShowSurveyorDialog96(d); return;
                }
                case "DeleteConsist":
                {
                    if (context is not NativeEditorTrainKey93 key) return;
                    OpenSurveyorDialog96("Warning", ("Remove this consist template from the list?",
                        (Action)(() => desktop.CommitToolNames98(names => names["tpl-hidden:" + key] = "1"))));
                    return;
                }
                case "FindObject": OpenSurveyorFind96(desktop, editor); return;
                case "MiniMap": OpenSurveyorMiniMap98(editor); return; // Build 98: the original Mini Map window
                case "EditWorld": OpenSurveyorEnvironment96(desktop, editor); return;
                case "EditMap": OpenSurveyorEditRoute96(desktop, editor); return;
                case "SaveAs": OpenSurveyorSaveAs96(desktop, editor); return;
                case "NewMap": OpenSurveyorNewRoute96(); return;
                case "DlgAddLayer": OpenSurveyorAddLayer96(desktop, editor); return;
                case "DlgDeleteLayer": OpenSurveyorDeleteLayer96(desktop, editor); return;
                case "MergeLayer": OpenSurveyorMergeLayer98(desktop, editor); return;
                case "Origin": OpenSurveyorOrigin96(desktop); return;
                case "HelpDlg":
                {
                    var d = NewSurveyorDialog96(name, "Surveyor help");
                    d.Dynamic["HELP"] = () => SurveyorHelpText96(desktop);
                    d.Commands["OKAY"] = () => CloseSurveyorDialog96(false);
                    ShowSurveyorDialog96(d); return;
                }
            }
        }
        catch (Exception error) when (SurveyorInputFailure90(error) || error is InvalidCastException or NullReferenceException) { _shellMessage = name + " refused: " + error.Message; }
    }

    private static string SurveyorLayerName96(SurveyorLayerRow row) => System.Text.Encoding.UTF8.GetString(row.NameBytes).TrimEnd('\0');
    private void OpenSurveyorProperties96(SurveyorEditorDesktop desktop, SurveyorEditorSession editor, object? context)
    {
        var d = NewSurveyorDialog96("Properties"); d.Hidden.Add("EDGS");
        string nameKey; string info; byte currentLayer; bool session; Action<byte>? moveLayer = null;
        SurveyorEditorActor? sceneryNameActor = null;
        if (context is SurveyorEditorActor actor)
        {
            var record = editor.ReadActor(actor); session = actor.Session; currentLayer = record.Layer;
            nameKey = (actor.Session ? "s:" : "r:") + actor.Id;
            if (record.Tag == TrainzLab.Assets.ClassicSceneryActorNames98.MapObject &&
                _scene?.Assets.LocalAddons98.SceneryNames98.ContainsKey(record.Asset) == true)
                sceneryNameActor = actor;
            info = "<b>" + editor.ResourceName96(record.Asset) + "</b>\nAsset: <kuid:" + record.Asset.User + ":" + record.Asset.Content + ">\n" +
                   $"Position: board {record.Position.SectorX},{record.Position.SectorY}  x {record.Position.X:0.0} m  y {record.Position.Y:0.0} m\nHeight: {record.Position.Z:0.00} m\n" +
                   $"Direction: {BitConverter.UInt32BitsToSingle(record.YawBits) * 180 / MathF.PI:0.0} degrees\nLayer: {SurveyorLayerNameOf96(editor, record.Layer)}";
            moveLayer = layer => { editor.Select(actor); desktop.MoveSelectionToLayer(layer); };
        }
        else if (context is uint stretch)
        {
            var view = editor.TrackView96(); var link = view.Links[stretch]; session = false; currentLayer = desktop.ActiveLayer; nameKey = "t:" + stretch;
            var a = SurveyorSourcePacketView96.World(view.Points[link.Start]); var b = SurveyorSourcePacketView96.World(view.Points[link.End]);
            float run = new Vector2(b.X - a.X, b.Z - a.Z).Length;
            info = "<b>" + (desktop.TrackNames93 is { } names && names.TryGetValue(link.Kuid, out var n) && n.Length > 0 ? n : link.Kuid) + "</b>\nSpline: <kuid:" + link.Kuid + ">\n" +
                   $"Length: {(b - a).Length:0.0} m\nGradient: {(run > .01f ? (b.Y - a.Y) / run * 100 : 0):0.00}%\nEnd heights: {a.Y:0.00} m / {b.Y:0.00} m";
        }
        else return;
        SetText96(d, "NAME", sceneryNameActor is { } named
            ? editor.SceneryActorName98(named) : desktop.Extras96.Names.GetValueOrDefault(nameKey, ""));
        d.Dynamic["LYRL"] = () => "Layer:";
        var rows = editor.Layers(session ? 2 : 1).ToArray();
        d.Options["LYRS"] = rows.Select(SurveyorLayerName96).ToArray();
        d.Choice["LYRS"] = Math.Max(0, Array.FindIndex(rows, r => r.Slot == currentLayer));
        d.Dynamic["HTML"] = () => info.Replace("<b>", "").Replace("</b>", "");
        d.Ok = () =>
        {
            int chosen = d.Choice.GetValueOrDefault("LYRS", 0);
            if (sceneryNameActor is { } scenery)
            {
                byte layer = (uint)chosen < (uint)rows.Length ? rows[chosen].Slot : currentLayer;
                ApplySurveyorPropertiesEdit98(d, editor, () => editor.SetSceneryActorProperties98(scenery, Text96(d, "NAME"), layer));
                return;
            }
            string name = Text96(d, "NAME").Trim();
            if (moveLayer is { } applyLayer && chosen >= 0 && chosen < rows.Length && rows[chosen].Slot != currentLayer &&
                !ApplySurveyorPropertiesEdit98(d, editor, () => applyLayer(rows[chosen].Slot)))
                return;
            desktop.CommitToolNames98(names =>
            {
                if (name.Length > 0) names[nameKey] = name;
                else names.Remove(nameKey);
            });
        };
        if (moveLayer is null) d.Hidden.Add("LYRS");
        ShowSurveyorDialog96(d);
    }
    private bool ApplySurveyorPropertiesEdit98(SvDialog96 dialog, SurveyorEditorSession editor, Action apply)
    {
        try { apply(); return true; }
        catch (Exception error) when (!editor.HasFault && SurveyorInputFailure90(error))
        {
            dialog.Status = error.Message;
            ShowSurveyorDialog96(dialog);
            return false;
        }
    }

    private void OpenSurveyorTracksideProperties98(SurveyorEditorSession editor, SurveyorEditorActor actor)
    {
        var current = editor.TracksideProperties98(actor);
        var d = NewSurveyorDialog96("Properties");
        if (TrackPriorityMarkerState98.IsPriorityMarker(current.Record.Asset))
            d.Commands["EDGS"] = () => OpenTrackPriority98(editor, actor, d);
        else d.Hidden.Add("EDGS");
        SetText96(d,"NAME",current.Name);
        var layers = editor.Layers(actor.Session ? 2 : 1).ToArray();
        d.Options["LYRS"] = layers.Select(SurveyorLayerName96).ToArray();
        d.Choice["LYRS"] = Math.Max(0,Array.FindIndex(layers,row=>row.Slot==current.Record.Layer));
        d.Dynamic["LYRL"] = () => "Layer:";
        d.Ok = () =>
        {
            int choice = d.Choice.GetValueOrDefault("LYRS");
            byte selected = (uint)choice < (uint)layers.Length ? layers[choice].Slot : current.Record.Layer;
            string name = Text96(d,"NAME");
            if (editor.TracksideLayerConflict98(actor,selected) is { } trackLayer)
            {
                string source = NativeDriverMessageText.Load(_options.AssetsDir).InterfaceText98("$prop_tside_layer_error");
                d.Choice["LYRS"] = Math.Max(0,Array.FindIndex(layers,row=>row.Slot==current.Record.Layer));
                ShowTracksideWarning98(d,source.Replace("$(LAYER_NAME)",SurveyorLayerNameOf96(editor,trackLayer),
                    StringComparison.Ordinal),() => ShowSurveyorDialog96(d));
                return;
            }
            void Apply() => ApplySurveyorPropertiesEdit98(d, editor, () => editor.SetTracksideProperties98(actor,name,selected));
            if (editor.TracksideNameConflict98(actor,name))
            {
                string source = NativeDriverMessageText.Load(_options.AssetsDir).InterfaceText98("$svyr_warn_dup_object_name");
                ShowTracksideWarning98(d,source,Apply);
                return;
            }
            Apply();
        };
        ShowSurveyorDialog96(d);
    }

    private void OpenTrackPriority98(SurveyorEditorSession editor, SurveyorEditorActor actor, SvDialog96 properties)
    {
        var picker = NewSurveyorDialog96("PropEditList", TrackPriorityMarkerState98.Title);
        picker.Dynamic["NAME"] = () => TrackPriorityMarkerState98.Prompt;
        picker.Options["EDIT"] = TrackPriorityMarkerState98.Options;
        picker.Choice["EDIT"] = checked((int)editor.TrackPriority98(actor) - 1);
        picker.Commands["EDIT:double"] = () => CloseSurveyorDialog96(true);
        picker.Cancel = () => ShowSurveyorDialog96(properties);
        picker.Ok = () =>
        {
            int selected = picker.Choice.GetValueOrDefault("EDIT", -1);
            if ((uint)selected < (uint)TrackPriorityMarkerState98.Options.Length)
                editor.SetTrackPriority98(actor, checked((uint)selected + 1));
            ShowSurveyorDialog96(properties);
        };
        ShowSurveyorDialog96(picker);
    }

    private void ShowTracksideWarning98(SvDialog96 previous,string message,Action accept)
    {
        OpenSurveyorDialog96("Warning",(message,accept));
        if (_svDialog96 is { } warning) warning.Cancel = () => ShowSurveyorDialog96(previous);
    }

    private static string SurveyorLayerNameOf96(SurveyorEditorSession editor, byte slot)
    {
        foreach (var bank in new[] { 1, 2 }) foreach (var row in editor.Layers(bank)) if (row.Slot == slot) return SurveyorLayerName96(row);
        return slot.ToString(CultureInfo.InvariantCulture);
    }
    private void OpenSurveyorTrainProperties96(SurveyorEditorSession editor, NativeEditorTrainKey93 key, int ordinal)
    {
        var train = editor.NativeTrains93.FirstOrDefault(t => t.Key == key);
        if (train is null || (uint)ordinal >= (uint)train.Vehicles.Count) return;
        string original = train.Vehicles[ordinal].Name;
        var d = NewSurveyorDialog96("Properties", "Train properties"); d.Hidden.Add("EDGS"); d.Hidden.Add("LYRS");
        SetText96(d, "NAME", original);
        d.Dynamic["LYRL"] = () => "";
        d.Dynamic["HTML"] = () => string.Join("\n", train.Vehicles.Select((v, i) => (i + 1) + ". " + (v.Name.Length > 0 ? v.Name : "<kuid:" + v.Resource.User + ":" + v.Resource.Content + ">") + (v.Reversed ? "  (reversed)" : "")));
        var frame = train.Vehicles[ordinal];
        if (frame.RunningNumber98 is not null && _scene?.Assets.PreparedVehicles98.Any(vehicle =>
                vehicle.Resource == frame.Resource && vehicle.AlphaNumbers98 is not null) == true)
        {
            string Current() => editor.NativeTrains93.First(t => t.Key == key).Vehicles[ordinal].RunningNumber98!;
            d.Dynamic["running-number98"] = () => SurveyorDialogs96.All["EditRN"].Title + "  " + Current();
            d.Commands["running-number98"] = () => OpenSurveyorRunningNumber98(d, editor, key, ordinal, Current());
        }
        d.Ok = () =>
        {
            string name = Text96(d, "NAME").Trim();
            if (name != original) editor.RenameNativeTrainVehicle93(key, ordinal, name);
        };
        ShowSurveyorDialog96(d);
    }

    private void OpenSurveyorRunningNumber98(SvDialog96 properties, SurveyorEditorSession editor,
        NativeEditorTrainKey93 key, int ordinal, string original)
    {
        var dialog = NewSurveyorDialog96("EditRN");
        SetText96(dialog, "NAME", original);
        if (!_pointerRouter.IsTouch) dialog.Focus = "NAME";
        dialog.Commands["CNCL"] = () => CloseSurveyorDialog96(false);
        dialog.Commands["OKAY"] = () =>
        {
            string number = Text96(dialog, "NAME");
            if (number != original && (number.Length > 6 || number.Any(digit => !char.IsAsciiDigit(digit))))
            {
                dialog.Status = "Enter up to six digits.";
                return;
            }
            CloseSurveyorDialog96(true);
        };
        dialog.Cancel = () => ShowSurveyorDialog96(properties);
        dialog.Ok = () =>
        {
            string number = Text96(dialog, "NAME");
            if (number != original) editor.SetNativeTrainRunningNumber98(key, ordinal, number);
            ShowSurveyorDialog96(properties);
        };
        ShowSurveyorDialog96(dialog);
    }

    private void OpenSurveyorFind96(SurveyorEditorDesktop desktop, SurveyorEditorSession editor)
    {
        var d = NewSurveyorDialog96("FindObject");
        string[] types = { SurveyorDialogs96.Strings["$fobj_type_all"], SurveyorDialogs96.Strings["$fobj_type_scenery"],
            SurveyorDialogs96.Strings["$fobj_type_industry"], SurveyorDialogs96.Strings["$fobj_type_trackside"],
            SurveyorDialogs96.Strings["$fobj_type_vehicles"] };
        d.Options["TYPE"] = types; d.Choice["TYPE"] = 0;
        var entries = new List<(int Type, string Name, Vector3 Where, Action? Select)>();
        void Rebuild()
        {
            entries.Clear();
            foreach (bool session in new[] { false, true })
            {
                foreach (var (actor, name, where, selectable) in editor.FindTracksideRows98(session))
                    entries.Add((3, name, where, selectable ? () => editor.Select(actor) : null));
                var editable = editor.Actors96(session);
                var selectableIndustries = editable.Where(item => item.Record.Tag == DriverIndustryRuntimeSource98.Tag)
                    .Select(item => item.Actor).ToHashSet();
                foreach (var (actor, name, world) in editor.FindIndustryRows98(session))
                {
                    string label = desktop.Extras96.Names.GetValueOrDefault((session ? "s:" : "r:") + actor.Id, name);
                    entries.Add((2, label, world, selectableIndustries.Contains(actor) ? () => editor.Select(actor) : null));
                }
                foreach (var (actor, record) in editable)
                {
                    if(record.Tag == DriverIndustryRuntimeSource98.Tag ||
                        global::TrainzLab.Engine.Surveyor.ManagedS1.SurveyorTrackside97.IsTrackside(record.Tag))continue;
                    string label = desktop.Extras96.Names.GetValueOrDefault((session ? "s:" : "r:") + actor.Id, "");
                    if (label.Length == 0) label = editor.ResourceName96(record.Asset);
                    var where = new Vector3((float)(record.Position.SectorX * 720d + record.Position.X), record.Position.Z, -(float)(record.Position.SectorY * 720d + record.Position.Y));
                    var captured = actor; entries.Add((1, label, where, () => editor.Select(captured)));
                }
            }
            var view = editor.TrackView96();
            foreach (var junction in editor.JunctionActors28)
                if (view.Points.TryGetValue(junction.Knot, out var knot)) entries.Add((3, "Junction " + junction.Key.Id, SurveyorSourcePacketView96.World(knot), null));
            foreach (var (name, where) in editor.FindVehicleRows98())
                entries.Add((4, name, where, null));
            int type = d.Choice.GetValueOrDefault("TYPE", 0);
            var shown = entries.Where(e => type == 0 || e.Type == type).OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
            d.Options["LIST"] = shown.Select(e => e.Name).ToArray(); d.Choice["LIST"] = -1; d.ListScroll = 0;
            d.Commands["LIST:select"] = () =>
            {
                int index = d.Choice.GetValueOrDefault("LIST", -1); if (index < 0 || index >= shown.Count) return;
                var entry = shown[index]; entry.Select?.Invoke();
                if (SurveyorRoamAdopt96()) { var target = entry.Where; if (TerrainHeightAt(target.X, target.Z) is float h) target.Y = h; _svRoam96.SetTarget(target); PlaceFreeRoamCompassAt(target); }
            };
        }
        d.Commands["TYPE:select"] = Rebuild; Rebuild();
        ShowSurveyorDialog96(d);
    }

    // ---- mini map (original MiniMap dialog: the per-board 64x64 minimap tiles of the ground file) --------------------
    private readonly Dictionary<(int X, int Y), (string Hash, UiImage Image)> _svMinimapTiles96 = new();
    private UiImage? SurveyorMinimapTile96(byte[] rgba, int boardX, int boardY, string hash)
    {
        if (_svMinimapTiles96.TryGetValue((boardX, boardY), out var cached) && cached.Hash == hash) return cached.Image;
        if (cached.Image is not null) cached.Image.Dispose();
        int tex = GL.GenTexture(); GL.BindTexture(TextureTarget.Texture2D, tex);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, 64, 64, 0, PixelFormat.Rgba, PixelType.UnsignedByte, rgba);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        var image = new UiImage(tex, 64, 64, "memory:minimap96:" + boardX + "," + boardY);
        _svMinimapTiles96[(boardX, boardY)] = (hash, image); return image;
    }
    private void OpenSurveyorMiniMap96(SurveyorEditorDesktop desktop, SurveyorEditorSession editor)
    {
        var d = NewSurveyorDialog96("MiniMap"); d.Width = 500; d.Height = 500;
        float zoom = 1; Vector2? centre = null;
        d.Custom = (x, y, w, h, k) =>
        {
            var tiles = editor.MinimapTiles06();
            if (tiles.Count == 0) return;
            int minX = tiles.Min(b => b.X), maxX = tiles.Max(b => b.X), minY = tiles.Min(b => b.Y), maxY = tiles.Max(b => b.Y);
            var c = centre ?? new Vector2((minX + maxX + 1) * 360f, (minY + maxY + 1) * 360f); centre = c;
            float span = MathF.Max(maxX - minX + 1, maxY - minY + 1) * 720f / zoom, scale = MathF.Min(w, h) / span;
            _ui!.BeginClip(x + 2 * k, y + 2 * k, w - 4 * k, h - 4 * k);
            try
            {
                foreach (var board in tiles)
                {
                    float east = board.X * 720f, north = board.Y * 720f;
                    float px = x + w / 2 + (east - c.X) * scale, py = y + h / 2 - (north + 720 - c.Y) * scale;
                    if (SurveyorMinimapTile96(board.Pixels, board.X, board.Y, board.Hash) is { } tile) _ui.Image(tile, px, py, 720 * scale, 720 * scale, Vector4.One);
                    var edge = new Vector4(1, 1, 1, .7f); _ui.Rect(px, py, 720 * scale, 1, edge); _ui.Rect(px, py, 1, 720 * scale, edge);
                }
                if (_camera is not null)
                {
                    float cx = x + w / 2 + (_camera.Position.X - c.X) * scale, cy = y + h / 2 - (-_camera.Position.Z - c.Y) * scale;
                    var f = new Vector2(_camera.Forward.X, _camera.Forward.Z); if (f.LengthSquared > 1e-6f) f.Normalize();
                    var tip = new Vector2(cx, cy) + new Vector2(f.X, f.Y) * 12 * k; var side = new Vector2(-f.Y, f.X) * 6 * k;
                    _ui.Triangle(tip, new Vector2(cx, cy) + side, new Vector2(cx, cy) - side, new Vector4(1, .25f, .2f, 1));
                }
            }
            finally { _ui.EndClip(); }
            _ui.AndroidText(x + 6 * k, y + h - 18 * k, "Tap to move there.  Zoom: " + zoom.ToString("0.#", CultureInfo.InvariantCulture) + "x", Vector4.One, k * .75f);
        };
        d.CustomTap = (key, local) =>
        {
            var tiles = editor.MinimapTiles06();
            if (tiles.Count == 0 || centre is not { } c) return;
            float w = d.Def.Elements.First(e => e.Kind == "minimap").W, h = d.Def.Elements.First(e => e.Kind == "minimap").H;
            int minX = tiles.Min(b => b.X), maxX = tiles.Max(b => b.X), minY = tiles.Min(b => b.Y), maxY = tiles.Max(b => b.Y);
            float span = MathF.Max(maxX - minX + 1, maxY - minY + 1) * 720f / zoom, scale = MathF.Min(w, h) / span;
            float east = c.X + (local.X - w / 2) / scale, north = c.Y - (local.Y - h / 2) / scale;
            var target = new Vector3(east, TerrainHeightAt(east, -north) ?? 0, -north);
            if (SurveyorRoamAdopt96()) { _svRoam96.SetTarget(target); PlaceFreeRoamCompassAt(target); }
            CloseSurveyorDialog96(false);
        };
        d.Commands["zoom-in"] = () => zoom = MathF.Min(16, zoom * 1.5f);
        d.Commands["zoom-out"] = () => zoom = MathF.Max(1, zoom / 1.5f);
        ShowSurveyorDialog96(d);
    }

    // ---- Environment (original EditWorld: Time / Environment / Location panes) ---------------------------------------
    private void OpenSurveyorEnvironment96(SurveyorEditorDesktop desktop, SurveyorEditorSession editor)
    {
        var authoring = editor.Authoring93;
        var env = authoring.EffectiveEnvironment ?? new SurveyorEnvironment93(12, 1, 0, 0, null, null);
        var d = NewSurveyorDialog96("EditWorld", "Environment"); d.Pane = 1;
        string map = _scene!.Assets.MapId;
        var ownedKeys = _renderer?.PreparedWorldEnvironment98?.Keys;
        var sourceKeys = ownedKeys?.Select(row => (float[])row.Clone()).ToArray() ?? NativeWorldEnvironment111.CloneAuthoredKeys97f11(map);
        var lighting = new LightingEdit97f11(sourceKeys, env.LightingKeys97f11,
            env.WaterColour97f11, _scene.Assets.Water?.Color.Xyz ?? Vector3.Zero);
        d.Lighting97f11 = lighting;
        d.Values["TIME"] = (float)(env.Hours / 24.0);
        bool changedDiurnal = false;
        bool changedDate = false;
        bool changedClock = false;
        var choices = new EnvironmentChoice97f11();
        float? precipitation = env.Precipitation97f11;
        if (precipitation is null && desktop.Extras96.Names.TryGetValue("env:rain", out var rain) &&
            float.TryParse(rain, NumberStyles.Float, CultureInfo.InvariantCulture, out var recovered) &&
            float.IsFinite(recovered) && recovered is >= 0 and <= 1)
            precipitation = recovered;
        d.Values["RAIN"] = precipitation ?? .5f;
        float? LegacyClimate(string key, float min, float max)
            => desktop.Extras96.Names.TryGetValue(key, out var raw) &&
               float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) &&
               float.IsFinite(value) && value >= min && value <= max ? value : null;
        float? wind = env.WindStrength97f11 ?? LegacyClimate("env:wind", 0, 1);
        float? snowLine = env.SnowLine97f11 ?? LegacyClimate("env:snowline", -3000, 3000);
        d.Values["WIND"] = wind ?? NativeWorldSettings.DefaultWind97f11;
        SetText96(d, "SLHT", (snowLine ?? NativeWorldSettings.DefaultSnowLine97f11).ToString("0.00", CultureInfo.InvariantCulture));
        if (env.IsoDate is { } iso && DateTime.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) d.Date = date.AddHours(env.Hours);
        lighting.SyncDials(d);
        void ShowPane(int pane)
        {
            if(d.Pane==pane)return;
            d.Focus=null;
            d.OpenEnvironmentDrop350=null;
            d.Pane=pane;
        }
        d.Commands["TABT"] = () => ShowPane(1);
        d.Commands["TABE"] = () => ShowPane(2);
        d.Commands["TABL"] = () => ShowPane(3);
        d.Commands["RDIU"] = () =>
        {
            var warning = NewSurveyorDialog96("Warning"); warning.Hidden.Add("DONT");
            warning.Width = 420; warning.Height = 90;
            warning.Dynamic["MESS"] = () => "Reset the lighting colours to their defaults?";
            warning.Cancel = () => ShowSurveyorDialog96(d);
            warning.Ok = () =>
            {
                lighting.Keys = NativeWorldEnvironment111.ResetKeys97f11();
                lighting.KeysChanged = true;
                lighting.Selected = -1;
                lighting.Swatch = 0;
                lighting.SyncDials(d);
                d.Values["TIME"] = (float)(NativeWorldEnvironment111.ResetClockHours97f11 / 24d);
                d.Commands["TIME:change"]();
                ShowSurveyorDialog96(d);
            };
            ShowSurveyorDialog96(warning, environmentChild: true);
        };
        d.Commands["WOAD"] = () => { CloseSurveyorDialog96(false); desktop.ArmWorldOriginTool98(); };
        d.Commands["WOED"] = () => { CloseSurveyorDialog96(false); OpenSurveyorDialog96("Origin", null); };
        d.Commands["WOFD"] = () => { CloseSurveyorDialog96(false); FindSurveyorWorldOrigin98(); };
        foreach (string tool in new[] { "CL_A", "CL_M", "CL_D" })
            d.Commands[tool] = () => { lighting.Moving = false; };
        SurveyorEnvironment93 PreviewValue()
        {
            double hours = changedClock || lighting.DiurnalPhase.HasValue
                ? Math.Clamp(d.Values["TIME"] * 24.0, 0, Math.BitDecrement(24d)) : env.Hours;
            string? date = changedDate ? d.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : env.IsoDate;
            return new SurveyorEnvironment93(hours, changedDiurnal ? (d.On.Contains("DIUR") ? Math.Max(1, env.RateIndex) : 0) : env.RateIndex, choices.WeatherKind, choices.WeatherMode,
                date, env.DerailLevel,
                lighting.KeysChanged ? lighting.Keys : null, lighting.Water, choices.Sky, choices.Water, precipitation, wind, snowLine);
        }
        var scope = desktop.SessionScope || !editor.AllowsRouteEditing ? SurveyorScope93.Session : SurveyorScope93.Route;
        bool ownsPreview = false;
        void Preview()
        {
            var value = PreviewValue();
            if (ownsPreview && authoring.PreviewActive) authoring.UpdateEnvironmentPreview(value);
            else
            {
                authoring.BeginEnvironmentPreview(scope, value);
                ownsPreview = true;
            }
            _surveyorEnvironment28?.ApplyPreviewImmediately97f11();
        }
        void ChangePreset()
        {
            precipitation = null;
            d.Values["RAIN"] = .5f;
            Preview();
        }
        BindEnvironmentChoices97f11(d, choices, env, _scene.Assets.Water?.SourceKuid97f11, Preview, ChangePreset);
        d.Commands["RAIN:change"] = () =>
        {
            precipitation = d.Values["RAIN"];
            Preview();
        };
        d.Commands["WIND:change"] = () =>
        {
            wind = d.Values["WIND"];
            Preview();
        };
        d.Commands["SLHT:change"] = () =>
        {
            if (!float.TryParse(Text96(d, "SLHT"), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ||
                !float.IsFinite(value) || value is < -3000 or > 3000) return;
            snowLine = value;
            Preview();
        };
        d.Commands["DATE:change"] = () => { changedDate = true; Preview(); };
        d.Commands["ENVI:change"] = Preview;
        d.Commands["WTER:change"] = Preview;
        d.Commands["TIME:change"] = () =>
        {
            changedClock = true;
            lighting.DiurnalPhase = null;
            Preview();
        };
        d.Commands["DIUR"] = () => { changedDiurnal = true; lighting.DiurnalPhase = null; Preview(); };
        for (int i = 0; i < LightingDials97f11.Length; i++)
        {
            int component = i;
            string dial = LightingDials97f11[i];
            d.Commands[dial + ":change"] = () => { lighting.ChangeDial(component, d.Values[dial]); Preview(); };
        }
        d.Cancel = () =>
        {
            if (!ownsPreview) return;
            authoring.CancelEnvironmentPreview();
            _surveyorEnvironment28?.ApplyPreviewImmediately97f11();
        };
        d.Ok = () =>
        {
            try
            {
                Preview();
                desktop.ApplyEnvironmentTools98(names =>
                {
                    if (precipitation is { } stored)
                        names["env:rain"] = stored.ToString(CultureInfo.InvariantCulture);
                    else names.Remove("env:rain");
                    if (wind is { } selectedWind)
                        names["env:wind"] = selectedWind.ToString(CultureInfo.InvariantCulture);
                    if (snowLine is { } selectedSnowLine)
                        names["env:snowline"] = selectedSnowLine.ToString(CultureInfo.InvariantCulture);
                });
            }
            catch
            {
                // The dialog closes before invoking OK. Release its preview
                // even when the authoring transaction rolled back.
                if (ownsPreview) authoring.CancelEnvironmentPreview();
                _surveyorEnvironment28?.ApplyPreviewImmediately97f11();
                throw;
            }
        };
        ShowSurveyorDialog96(d);
    }

    private void OpenSurveyorOrigin96(SurveyorEditorDesktop desktop)
    {
        var d = NewSurveyorDialog96("Origin");
        string Get(string k, string f) => desktop.Extras96.Names.GetValueOrDefault("origin:" + k, f);
        var origin = _surveyorEditor90!.NativeWorldOrigin98;
        var latitude = SurveyorWorldOrigin98.Split(origin.Latitude);
        var longitude = SurveyorWorldOrigin98.Split(origin.Longitude);
        (string Field, string Stored, string NativeValue)[] fields =
        [
            ("LATD", "latd", latitude.Degrees.ToString(CultureInfo.InvariantCulture)),
            ("LATM", "latm", latitude.Minutes.ToString(CultureInfo.InvariantCulture)),
            ("LNGD", "lngd", longitude.Degrees.ToString(CultureInfo.InvariantCulture)),
            ("LNGM", "lngm", longitude.Minutes.ToString(CultureInfo.InvariantCulture)),
            ("ALTD", "alt", origin.Altitude.ToString(CultureInfo.InvariantCulture)),
        ];
        var original = fields.Select(field => Get(field.Stored, field.NativeValue)).ToArray();
        for (int i = 0; i < fields.Length; i++) SetText96(d, fields[i].Field, original[i]);
        var displayed = fields.Select(field => Text96(d, field.Field)).ToArray();
        string oldNorthSouth = Get("ns", origin.Latitude >= 0d ? "N" : "S");
        string oldEastWest = Get("ew", origin.Longitude > 0d ? "E" : "W");
        d.On.Add(oldNorthSouth == "N" ? "NRTH" : "SOTH");
        d.On.Add(oldEastWest == "E" ? "EAST" : "WEST");
        d.Commands["RSET"] = () =>
        {
            foreach (var field in fields) SetText96(d, field.Field, "0");
            d.On.Remove("SOTH");
            d.On.Remove("WEST");
            d.On.Add("NRTH");
            d.On.Add("EAST");
        };
        d.Commands["OKAY"] = () => CloseSurveyorDialog96(true);
        d.Commands["CNCL"] = () => CloseSurveyorDialog96(false);
        d.Ok = () =>
        {
            string[] values;
            try
            {
                // A legacy value can be outside the original widget's range. Preserve it until edited.
                values = fields.Select((field, i) => Text96(d, field.Field) == displayed[i]
                    ? original[i] : SurveyorOriginCoordinate98(d, field.Field)).ToArray();
            }
            catch (FormatException error)
            {
                d.Status = error.Message;
                ShowSurveyorDialog96(d);
                return;
            }
            string northSouth = d.On.Contains("SOTH") ? "S" : "N";
            string eastWest = d.On.Contains("WEST") ? "W" : "E";
            if (values.SequenceEqual(original) && northSouth == oldNorthSouth && eastWest == oldEastWest) return;
            desktop.CommitToolNames98(names =>
            {
                for (int i = 0; i < fields.Length; i++) names["origin:" + fields[i].Stored] = values[i];
                names["origin:ns"] = northSouth;
                names["origin:ew"] = eastWest;
            });
        };
        ShowSurveyorDialog96(d);
    }

    private static string SurveyorOriginCoordinate98(SvDialog96 dialog, string field)
    {
        var element = dialog.Def.Elements.Single(item => item.Val == field);
        var limits = element.Limit!;
        string value = Text96(dialog, field).Trim();
        if (value.Length == 0) value = "0";
        if (element.Has("integer"))
        {
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int degrees))
                return Math.Clamp(degrees, (int)limits[1], (int)limits[2]).ToString(CultureInfo.InvariantCulture);
            throw new FormatException("Enter whole degrees in World Origin.");
        }
        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float coordinate) && float.IsFinite(coordinate))
            return Math.Clamp(coordinate, limits[1], limits[2]).ToString(CultureInfo.InvariantCulture);
        throw new FormatException("Enter a valid minute or altitude value in World Origin.");
    }

    private void OpenSurveyorEditRoute96(SurveyorEditorDesktop desktop, SurveyorEditorSession editor)
    {
        var d = NewSurveyorDialog96("EditMap");
        string Get(string k, string f) => desktop.Extras96.Names.GetValueOrDefault("route:" + k, f);
        var routeProperties = editor.Authoring93.Snapshot().RouteProperties;
        SetText96(d, "NAME", routeProperties?.Name is { Length: > 0 } rn ? rn : _shellRoute?.Name ?? ""); SetText96(d, "DESC", routeProperties?.Description ?? "");
        string region = Get("region", _shellRoute?.Region97f1 ?? NewRouteRegions96[0]);
        d.Options["RSPC"] = Array.IndexOf(SurveyorRegions96, region) >= 0
            ? SurveyorRegions96
            : SurveyorRegions96.Prepend(region).ToArray();
        d.Choice["RSPC"] = Array.IndexOf(d.Options["RSPC"], region);
        d.Options["SCAL"] = SurveyorScales96;
        d.Choice["SCAL"] = Math.Max(0, Array.IndexOf(d.Options["SCAL"], Get("scale", d.Options["SCAL"][0])));
        if (uint.TryParse(Get("scaleIndex", ""), out uint scaleIndex) && scaleIndex < SurveyorScaleRows97f11.Length)
            d.Choice["SCAL"] = (int)scaleIndex;
        d.On.Add(Get("units", "metric") == "metric" ? "METR" : "EMPI");
        d.Dynamic["THMB"] = () => "No thumbnail";
        if (Get("thumbnail", "") is { Length: 230406 } saved && saved.StartsWith("rgba1:", StringComparison.Ordinal))
        {
            try { SetRouteThumbnail97f11(d, Convert.FromBase64String(saved[6..])); }
            catch (FormatException) { d.Status = "The saved thumbnail could not be read."; }
        }
        d.Commands["SETT"] = () => d.CaptureThumbnail97f11 = editor.AllowsRouteEditing;
        d.OkEnabled = editor.AllowsRouteEditing;
        d.Ok = () =>
        {
            var properties = new SurveyorProperties93(AuthoringText98(d, "NAME").Trim(), AuthoringText98(d, "DESC"));
            try
            {
                desktop.CommitToolNames98(names =>
                {
                    names["route:region"] = d.Options["RSPC"][d.Choice.GetValueOrDefault("RSPC", 0)];
                    int selectedScale = d.Choice.GetValueOrDefault("SCAL", 0);
                    names["route:scale"] = d.Options["SCAL"][selectedScale];
                    names["route:scaleIndex"] = selectedScale.ToString(CultureInfo.InvariantCulture);
                    names["route:units"] = d.On.Contains("EMPI") ? "imperial" : "metric";
                    if (d.RouteThumbnail97f11 is { } thumb)
                        names["route:thumbnail"] = "rgba1:" + Convert.ToBase64String(thumb);
                }, properties);
            }
            catch (Exception error) when (SurveyorInputFailure90(error))
            {
                d.Status = error.Message;
                ShowSurveyorDialog96(d);
            }
        };
        ShowSurveyorDialog96(d);
    }
    private const int RouteThumbWidth97f11 = 240, RouteThumbHeight97f11 = 180;

    private static void SetRouteThumbnail97f11(SvDialog96 dialog, byte[] pixels)
    {
        if (pixels.Length != RouteThumbWidth97f11 * RouteThumbHeight97f11 * 4) return;
        var view = UploadRouteThumbnail97f11(pixels, "surveyor:route-thumbnail");
        dialog.RouteThumbnailView97f11?.Dispose();
        dialog.RouteThumbnailView97f11 = view;
        dialog.RouteThumbnail97f11 = pixels;
    }

    private static UiImage UploadRouteThumbnail97f11(byte[] pixels, string name)
    {
        int handle = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, handle);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, RouteThumbWidth97f11,
            RouteThumbHeight97f11, 0, PixelFormat.Rgba, PixelType.UnsignedByte, pixels);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        return new UiImage(handle, RouteThumbWidth97f11, RouteThumbHeight97f11, name);
    }

    private void CaptureRouteThumbnail97f11()
    {
        if (_svDialog96 is not { CaptureThumbnail97f11: true } dialog) return;
        dialog.CaptureThumbnail97f11 = false;
        int[] viewport = new int[4];
        GL.GetInteger(GetPName.Viewport, viewport);
        int width = Math.Min(viewport[2], viewport[3] * 4 / 3);
        int height = Math.Min(viewport[3], viewport[2] * 3 / 4);
        if (width <= 0 || height <= 0) return;
        int x = viewport[0] + (viewport[2] - width) / 2;
        int y = viewport[1] + (viewport[3] - height) / 2;
        var source = new byte[checked(width * height * 4)];
        GL.ReadPixels(x, y, width, height, PixelFormat.Rgba, PixelType.UnsignedByte, source);
        var resized = new byte[RouteThumbWidth97f11 * RouteThumbHeight97f11 * 4];
        for (int row = 0; row < RouteThumbHeight97f11; row++)
        for (int column = 0; column < RouteThumbWidth97f11; column++)
        {
            int sx = column * width / RouteThumbWidth97f11;
            int sy = (RouteThumbHeight97f11 - 1 - row) * height / RouteThumbHeight97f11;
            int destination = (row * RouteThumbWidth97f11 + column) * 4;
            System.Buffer.BlockCopy(source, (sy * width + sx) * 4, resized, destination, 4);
            resized[destination + 3] = 255;
        }
        SetRouteThumbnail97f11(dialog, resized);
    }
    private static readonly string[] SurveyorRegions96 = { "Default Region", "Australia", "Europe", "Germany", "North America", "United Kingdom", "Japan", "Asia", "Africa", "South America", "Other" };
    // Original EditMap SCAL producer (ELF 0x232dd4, table at 0xe3b488).
    private static readonly (string Label, uint ScaleBits)[] SurveyorScaleRows97f11 =
    [
        ("$conv_scale_real", 0x3f800000), ("$conv_scale_g", 0x41b40000),
        ("$conv_scale_half", 0x41c00000), ("$conv_scale_#1", 0x42000000),
        ("$conv_scale_o", 0x42400000), ("$conv_scale_s", 0x42810000),
        ("$conv_scale_oo", 0x42986666), ("$conv_scale_ho", 0x42ae3333),
        ("$conv_scale_tt", 0x42f00000), ("$conv_scale_n", 0x43200000),
        ("$conv_scale_z", 0x435c0000),
    ];

    private static string[] SurveyorScales96 => SurveyorScaleRows97f11
        .Select(row => SurveyorDialogs96.Strings.GetValueOrDefault(row.Label, row.Label)).ToArray();

    private void OpenSurveyorSaveAs96(SurveyorEditorDesktop desktop, SurveyorEditorSession editor)
    {
        var d = NewSurveyorDialog96("MapSaveMobile", "Save As");
        var snapshot = editor.Authoring93.Snapshot();
        string current = (desktop.SessionScope ? snapshot.SessionProperties : snapshot.RouteProperties)?.Name ?? "";
        SetText96(d, "NAME", current.Length > 0 ? current : (_shellRoute?.Name ?? "Route") + " session");
        d.Options["LIST"] = Array.Empty<string>();
        d.Ok = () =>
        {
            string name = Text96(d, "NAME").Trim();
            if (name.Length > 0) SetSurveyorName96(editor, desktop.SessionScope, name, null);
            SaveSurveyorCopy90();
        };
        ShowSurveyorDialog96(d);
    }

    private static void SetSurveyorName96(SurveyorEditorSession editor, bool session, string name, string? description)
    {
        var snapshot = editor.Authoring93.Snapshot();
        var scope = session && editor.AllowsSessionEditing ? SurveyorScope93.Session : SurveyorScope93.Route;
        var current = scope == SurveyorScope93.Session ? snapshot.SessionProperties : snapshot.RouteProperties;
        editor.Authoring93.SetProperties(scope, new SurveyorProperties93(name, description ?? current?.Description ?? ""));
    }

    // ---- New Route (original NewMap dialog) ------------------------------------------------------------------------------
    private static readonly string[] NewRouteRegions96 = { "Default Region", "Australia", "Europe", "Germany", "North America", "United Kingdom" };
    private static string RegionDescription96(string region) => region == "Default Region"
        ? "The default region is a region with no road traffic, for those creators wishing to add cars to the map config directly."
        : "Road traffic and ground defaults for " + region + ".";
    private void OpenSurveyorNewRoute96()
    {
        var d = NewSurveyorDialog96("NewMap");
        SetText96(d, "NAME", SurveyorDialogs96.Strings.GetValueOrDefault("$nwmp_name_default", "New Route"));
        SetText96(d, "PROF", SurveyorDialogs96.Strings.GetValueOrDefault("$nwmp_profile_default", "Default"));
        d.Options["RSPC"] = NewRouteRegions96; d.Choice["RSPC"] = 0;
        d.Dynamic["RDIS"] = () => RegionDescription96(NewRouteRegions96[Math.Clamp(d.Choice.GetValueOrDefault("RSPC", 0), 0, NewRouteRegions96.Length - 1)]);
        d.Options["SCAL"] = SurveyorScales96; d.Choice["SCAL"] = 0;
        d.On.Add("METR");
        d.Ok = () => CreateBlankRoute96(Text96(d, "NAME").Trim(), Text96(d, "PROF").Trim(), NewRouteRegions96[d.Choice.GetValueOrDefault("RSPC", 0)],
            SurveyorScales96[d.Choice.GetValueOrDefault("SCAL", 0)], d.On.Contains("EMPI") ? "imperial" : "metric");
        ShowSurveyorDialog96(d);
    }

    private void OpenSurveyorAddLayer96(SurveyorEditorDesktop desktop, SurveyorEditorSession editor)
    {
        var d = NewSurveyorDialog96("DlgAddLayer", "Add Layer");
        SetText96(d, "NAME", "New layer");
        var banks = new List<(string Name, bool Session)>();
        if (editor.AllowsRouteEditing) banks.Add((SurveyorDialogs96.Strings["$dlg_addlayer_container_route"], false));
        if (editor.AllowsSessionEditing) banks.Add((SurveyorDialogs96.Strings["$dlg_addlayer_container_sessn"], true));
        d.Options["CONT"] = banks.Select(b => b.Name).ToArray(); d.Choice["CONT"] = Math.Max(0, banks.FindIndex(b => b.Session == desktop.SessionScope));
        string issue = "";
        d.Dynamic["CERR"] = () => issue;
        bool ChosenSession() => banks[d.Choice.GetValueOrDefault("CONT", 0)].Session;
        void RefreshDraft()
        {
            bool full = banks.Count > 0 && editor.Layers(ChosenSession() ? 2 : 1).Count >= 64;
            issue = full
                ? NativeDriverMessageText.Load(_options.AssetsDir).InterfaceText98("$grps_layers_max_error")
                : "";
            d.OkEnabled = banks.Count > 0 && !string.IsNullOrWhiteSpace(Text96(d, "NAME"));
        }
        d.Commands["NAME:change"] = RefreshDraft;
        d.Commands["CONT:select"] = RefreshDraft;
        RefreshDraft();
        d.Ok = () =>
        {
            try { desktop.AddLayer96(Text96(d, "NAME").Trim(), ChosenSession()); }
            catch (Exception error) when (SurveyorInputFailure90(error))
            {
                if (issue.Length == 0) issue = error.Message;
                ShowSurveyorDialog96(d);
            }
        };
        ShowSurveyorDialog96(d);
    }
    private void OpenSurveyorDeleteLayer96(SurveyorEditorDesktop desktop, SurveyorEditorSession editor)
    {
        var d = NewSurveyorDialog96("DlgDeleteLayer", "Delete Layer");
        byte source = desktop.ActiveLayer;
        string name = SurveyorLayerNameOf96(editor, source);
        bool occupied = editor.LayerContainsAssets98(source);
        string prompt = SurveyorDialogs96.Strings[occupied ? "$dlg_deletelayer_assets_prompt" : "$dlg_deletelayer_noassets"];
        // Only empty-layer retirement has a typed delete transaction. For occupied layers, offer Merge.
        if (occupied) prompt = prompt.Split('\n')[0].TrimEnd('\r');
        d.Dynamic["TEXT"] = () => prompt.Replace("$(LAYER_NAME)", name, StringComparison.Ordinal);
        d.Dynamic["ERRT"] = () => d.Status;
        d.Hidden.Add("DELT");
        d.Hidden.Add(occupied ? "_YES" : "MRGE");
        if (!occupied)
        {
            string no = "No";
            try { no = NativeDriverMessageText.Load(_options.AssetsDir).InterfaceText98("$dlg_deletelayer_no"); }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException) { }
            d.Dynamic["label:CNCL"] = () => no;
            d.Commands["_YES"] = () =>
            {
                try { desktop.DeleteActiveLayer96(); CloseSurveyorDialog96(false); }
                catch (Exception error) when (SurveyorInputFailure90(error)) { d.Status = error.Message; }
            };
        }
        d.Commands["MRGE"] = () => OpenSurveyorMergeLayer98(desktop, editor, d);
        d.Commands["CNCL"] = () => CloseSurveyorDialog96(false);
        ShowSurveyorDialog96(d);
    }

    private void OpenSurveyorMergeLayer98(SurveyorEditorDesktop desktop, SurveyorEditorSession editor,
        SvDialog96? previous = null)
    {
        byte source = desktop.ActiveLayer;
        var destinations = editor.Layers(1).Concat(editor.Layers(2))
            .Where(row => row.Slot != source).OrderBy(row => row.Slot).ToArray();
        var nativeText = NativeDriverMessageText.Load(_options.AssetsDir);
        var picker = NewSurveyorDialog96("PropEditList", nativeText.InterfaceText98("$dlg_deletelayer_merge_text"));
        picker.Dynamic["NAME"] = () => nativeText.InterfaceText98("$dlg_deletelayer_merge_desc");
        picker.Options["EDIT"] = destinations.Select(SurveyorLayerName96).ToArray();
        picker.Choice["EDIT"] = -1;
        picker.OkEnabled = false;
        picker.Commands["EDIT:select"] = () =>
        {
            picker.OkEnabled = true;
            picker.Status = "";
        };
        picker.Commands["EDIT:double"] = () => CloseSurveyorDialog96(true);
        if (previous is not null) picker.Cancel = () => ShowSurveyorDialog96(previous);
        byte[] DefaultName(string key) => System.Text.Encoding.UTF8.GetBytes(nativeText.InterfaceText98(key) + "\0");
        void Commit(byte target, bool confirmed)
        {
            try
            {
                desktop.MergeSelectedLayer98(source, target, confirmed,
                    DefaultName("$grps_layers_default_route"), DefaultName("$grps_layers_default_session"));
            }
            catch (Exception error) when (SurveyorInputFailure90(error))
            {
                picker.Status = error.Message;
                ShowSurveyorDialog96(picker);
            }
        }
        picker.Ok = () =>
        {
            byte target = destinations[picker.Choice["EDIT"]].Slot;
            try
            {
                if (editor.LayerMergeAttachmentConflict98(source, target) is { } conflict)
                {
                    string from = SurveyorLayerNameOf96(editor, source);
                    string key = conflict.MovesTrack ? "$grps_layers_move_warn_tside" : "$grps_layers_move_error_tside";
                    string message = nativeText.InterfaceText98(key).Replace("$(FROM_LAYER_NAME)", from);
                    string name = SurveyorLayerNameOf96(editor, conflict.Layer);
                    message = message.Replace(conflict.MovesTrack ? "$(TO_LAYER_NAME)" : "$(MAX_LAYER_NAME)", name);
                    Action acknowledge = conflict.MovesTrack ? () => Commit(target, true) : () => ShowSurveyorDialog96(picker);
                    OpenSurveyorDialog96("Warning", (message, acknowledge));
                    if (_svDialog96 is { } warning) warning.Cancel = () => ShowSurveyorDialog96(picker);
                    return;
                }
                Commit(target, false);
            }
            catch (Exception error) when (SurveyorInputFailure90(error))
            {
                picker.Status = error.Message;
                ShowSurveyorDialog96(picker);
            }
        };
        ShowSurveyorDialog96(picker);
    }

    private string SurveyorHelpText96(SurveyorEditorDesktop desktop)
    {
        var text = new System.Text.StringBuilder();
        text.AppendLine("Moving around (same as free roam):");
        text.AppendLine("  Phone: with no tool panel open, drag with one finger to move the view and touch and hold the ground to travel there. With a panel open, use two fingers: pinch to zoom, twist to turn, drag up/down to tilt.");
        text.AppendLine("  Desktop: right-click or hold the right button on the ground to travel, mouse wheel to zoom, arrow keys to turn, middle button to orbit, W A S D to move.");
        text.AppendLine("  The move and rotate pads at the left also move the view.");
        text.AppendLine();
        text.AppendLine("Tools: open a tab on the right, choose a tool and touch the ground.");
        if (desktop.Status.Length > 0) { text.AppendLine(); text.AppendLine(desktop.Status); }
        return text.ToString();
    }
}
#endif
