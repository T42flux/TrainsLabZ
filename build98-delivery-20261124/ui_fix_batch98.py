"""Build 98 UI fix batch (Claude, 1 December 2026; user report of the same day). Compose over r98-606:

1. Script Exceptions (bug icon) dialog: original Driver/exception.txt client layout inside the measured inset frame at
   the original dialog density, list and text clipped to their wells, a scroll column, ellipsised rows.
2. Click effects: QuickDrive season arrows, Surveyor camera/displacement selector arrows, the port's Connect/Split/
   Curve/Finish track buttons, the World time arrows and the Imported Content tabs show their pressed/hover art.
3. QuickDrive World time popup: the original PropEditValue value popup (hour and minute rows).
4. Surveyor: numeric value fields draw the original background-well 4 units outside the field, behind the Get/Use
   buttons; panel static labels are not clipped (Paint "direction"); port button labels fit their face.
5. Imported Content: the original Extra Content window pieces and colours (frame, tabs, list and row colours).
"""

add("TrainzLabWindow.UiFixBatch98.cs")

# ---- 1. Script Exceptions ----------------------------------------------------------------------------------------
SX = "TrainzLabWindow.ScriptExceptions98.cs"
edit(SX, '''    private (ExceptionBox98 Dialog, float Scale) ExceptionDialogBox98(float w, float h)
    {
        float s = MathF.Min(1f, MathF.Min(w / 500, h / 350));
        return (new((w - 500 * s) / 2, (h - 350 * s) / 2, 500 * s, 350 * s), s);
    }

    private const int ExceptionVisibleRows98 = 16;
    private static ExceptionBox98 ExceptionBody98(ExceptionBox98 box, float s, bool details)
        => new(box.X + 6 * s, box.Y + (details ? 12 : 6) * s, 488 * s, (details ? 276 : 260) * s);

    private string? HitScriptExceptions98(Vector2 point)
    {
        if (!ExceptionModal98)
            return ExceptionIconBox98(ShellUiW, ShellUiH).Contains(point) ? "EXCP" : null;
        var (box, s) = ExceptionDialogBox98(ShellUiW, ShellUiH);
        bool Button(float x) => new ExceptionBox98(box.X + x * s, box.Y + 290 * s, 80 * s, 28 * s).Contains(point);
        if (Button(410)) return "CLOS";
        if (_exceptionDetails98) return Button(210) ? "BACK" : null;
        if (Button(300)) return "MORE";
        var body = ExceptionBody98(box, s, false);
        if (!body.Contains(point)) return null;
        int row = (int)((point.Y - body.Y) / (16 * s));
''', '''    // Original Data.ja Driver/exception.txt: dialogdims 500,350 with dialog-grow 500,350..1600,1200 and ismodal. Its
    // LIST droplist (pos 0,6,488 with listinfo 260,16), TEXT editbox (0,12,488,276) and BACK/MORE/CLOS buttons (x 210,
    // 300, 410; y 290; 80 x 28) are client-area positions. The measured modal Data.ja dialogs (Properties, Mini Map,
    // Delete Layer) draw the inset frame around the client: frame = client + (67, 66), client origin (36.5, 47.5), at
    // the original dialog density (2.4 per unit on the 3020-unit reference). The dialog opens at its dialogdims.
    private const float ExceptionClientW98 = 500, ExceptionClientH98 = 350, ExceptionRow98 = 16;
    private const int ExceptionVisibleRows98 = 16, ExceptionDetailRows98 = 16;
    private int _exceptionDetailsMax98;

    private (ExceptionBox98 Frame, ExceptionBox98 Client, float Scale) ExceptionDialogBox98(float w, float h)
    {
        float density = 2.4f * MobileUiMetricWidth87(w) / 3020f;
        float outerW = ExceptionClientW98 + 67, outerH = ExceptionClientH98 + 66;
        float s = MathF.Max(.5f, MathF.Min(density, MathF.Min((w - 24) / outerW, (h - 24) / outerH)));
        var frame = new ExceptionBox98((w - outerW * s) / 2, (h - outerH * s) / 2, outerW * s, outerH * s);
        return (frame, new(frame.X + 36.5f * s, frame.Y + 47.5f * s, ExceptionClientW98 * s, ExceptionClientH98 * s), s);
    }

    private static ExceptionBox98 ExceptionBody98(ExceptionBox98 client, float s, bool details)
        => new(client.X, client.Y + (details ? 12 : 6) * s, 488 * s, (details ? 276 : 260) * s);
    private static ExceptionBox98 ExceptionButton98(ExceptionBox98 client, float s, float left)
        => new(client.X + left * s, client.Y + 290 * s, 80 * s, 28 * s);
    private static ExceptionBox98 ExceptionScrollArrow98(ExceptionBox98 body, float s, bool up)
        => new(body.X + body.W - 17 * s, up ? body.Y + s : body.Y + body.H - 17 * s, 16 * s, 16 * s);
    private bool ExceptionScrollable98 => _exceptionDetails98
        ? _exceptionDetailsMax98 > 0 : ExceptionHistory98.Reports.Count > ExceptionVisibleRows98;

    private string? HitScriptExceptions98(Vector2 point)
    {
        if (!ExceptionModal98)
            return ExceptionIconBox98(ShellUiW, ShellUiH).Contains(point) ? "EXCP" : null;
        var (_, client, s) = ExceptionDialogBox98(ShellUiW, ShellUiH);
        if (ExceptionButton98(client, s, 410).Contains(point)) return "CLOS";
        var body = ExceptionBody98(client, s, _exceptionDetails98);
        if (ExceptionScrollable98)
        {
            if (ExceptionScrollArrow98(body, s, true).Contains(point)) return "LSUP";
            if (ExceptionScrollArrow98(body, s, false).Contains(point)) return "LSDN";
        }
        if (_exceptionDetails98) return ExceptionButton98(client, s, 210).Contains(point) ? "BACK" : null;
        if (ExceptionButton98(client, s, 300).Contains(point)) return "MORE";
        if (!body.Contains(point)) return null;
        int row = (int)((point.Y - body.Y) / (ExceptionRow98 * s));
''')
edit(SX, '''            case "MORE":
                _exceptionDetails98 = true;
                _exceptionDetailsOffset98 = 0;
                break;
            default:''', '''            case "MORE":
                _exceptionDetails98 = true;
                _exceptionDetailsOffset98 = 0;
                break;
            case "LSUP":
                ScrollScriptExceptions98(-1);
                break;
            case "LSDN":
                ScrollScriptExceptions98(1);
                break;
            default:''')
edit(SX, '''                    if (ExceptionModal98 && _pointerRouter.IsTouch)
                    {
                        var (box, s) = ExceptionDialogBox98(ShellUiW, ShellUiH);
                        if (ExceptionBody98(box, s, _exceptionDetails98).Contains(point)) _exceptionDragY98 = point.Y;
                    }''', '''                    if (ExceptionModal98 && _pointerRouter.IsTouch && target is not ("LSUP" or "LSDN"))
                    {
                        var (_, client, s) = ExceptionDialogBox98(ShellUiW, ShellUiH);
                        if (ExceptionBody98(client, s, _exceptionDetails98).Contains(point)) _exceptionDragY98 = point.Y;
                    }''')
edit(SX, '''        if (_exceptionDetails98) _exceptionDetailsOffset98 = Math.Max(0, _exceptionDetailsOffset98 + rows);''',
     '''        if (_exceptionDetails98) _exceptionDetailsOffset98 = Math.Clamp(_exceptionDetailsOffset98 + rows, 0, _exceptionDetailsMax98);''')
edit(SX, '''        var (box, s) = ExceptionDialogBox98(w, h);
        var body = ExceptionBody98(box, s, _exceptionDetails98);
        NativeDialogFrame(box.X, box.Y, box.W, box.H, s);
        NativeWell(body.X, body.Y, body.W, body.H, s);
        var reports = ExceptionHistory98.Reports;
        if (_exceptionDetails98)
        {
            var details = reports[_exceptionSelected98].Details.Replace("\\r\\n", "\\n", StringComparison.Ordinal);
            var lines = WrapNativeDriverDialog(details, body.W - 12 * s, s);
            _exceptionDetailsOffset98 = Math.Min(_exceptionDetailsOffset98, Math.Max(0, lines.Count - 17));
            for (int row = 0; row < 17 && row + _exceptionDetailsOffset98 < lines.Count; row++)
                _ui!.AndroidText(body.X + 6 * s, body.Y + (4 + row * 16) * s,
                    lines[row + _exceptionDetailsOffset98], Vector4.One, s);
            DrawButton("BACK", "Back", 210);
        }
        else
        {
            for (int row = 0; row < ExceptionVisibleRows98 && row + _exceptionOffset98 < reports.Count; row++)
            {
                int index = row + _exceptionOffset98;
                float y = body.Y + (row * 16) * s;
                if (index == _exceptionSelected98)
                    _ui!.Rect(body.X, y, body.W, 16 * s, new(.23f, .40f, .48f, 1));
                string label = reports[index].Label;
                while (label.Length > 1 && _ui!.AndroidTextWidth(label, s) > body.W - 12 * s)
                    label = label[..^1];
                _ui!.AndroidText(body.X + 6 * s, y, label, Vector4.One, s);
            }
            DrawButton("MORE", "More", 300);
        }
        DrawButton("CLOS", "Close", 410);

        void DrawButton(string id, string title, float left)
        {
            float x = box.X + left * s, y = box.Y + 290 * s;
            NativePill(x, y, 80 * s, 28 * s, s, _exceptionPressed98 == id ? 2 : 1);
            _ui!.AndroidText(x + (80 * s - _ui.AndroidTextWidth(title, s)) / 2, y + 6 * s, title, Vector4.One, s);
        }''', '''        var (frame, client, s) = ExceptionDialogBox98(w, h);
        var body = ExceptionBody98(client, s, _exceptionDetails98);
        var ui = _ui!;
        ui.Rect(0, 0, w, h, new Vector4(0, 0, 0, .35f)); // ismodal: the port's modal Data.ja dialog tint
        NativeInsetDialogFrame(frame.X, frame.Y, frame.W, frame.H, s);
        NativeWell(body.X, body.Y, body.W, body.H, s);
        var reports = ExceptionHistory98.Reports;
        var yellow = new Vector4(.95f, .87f, .35f, 1);
        float textWidth = body.W - 20 * s; // the right column holds the scroll arrows, as on the original lists
        if (_exceptionDetails98)
        {
            int selected = Math.Clamp(_exceptionSelected98, 0, reports.Count - 1);
            var details = reports[selected].Details.Replace("\\r\\n", "\\n", StringComparison.Ordinal);
            var lines = WrapNativeDriverDialog(details, textWidth - 6 * s, s);
            _exceptionDetailsMax98 = Math.Max(0, lines.Count - ExceptionDetailRows98);
            _exceptionDetailsOffset98 = Math.Clamp(_exceptionDetailsOffset98, 0, _exceptionDetailsMax98);
            ui.BeginClip(body.X + 2 * s, body.Y + 2 * s, textWidth, body.H - 4 * s);
            try
            {
                for (int row = 0; row < ExceptionDetailRows98 && row + _exceptionDetailsOffset98 < lines.Count; row++)
                    ui.AndroidText(body.X + 6 * s, body.Y + (4 + row * ExceptionRow98) * s,
                        lines[row + _exceptionDetailsOffset98], Vector4.One, s);
            }
            finally { ui.EndClip(); }
            if (_exceptionDetailsMax98 > 0) DrawExceptionScroll98(body, s, _exceptionDetailsOffset98, _exceptionDetailsMax98);
            DrawButton("BACK", "Back", 210);
        }
        else
        {
            int last = Math.Max(0, reports.Count - ExceptionVisibleRows98);
            _exceptionOffset98 = Math.Clamp(_exceptionOffset98, 0, last);
            for (int row = 0; row < ExceptionVisibleRows98 && row + _exceptionOffset98 < reports.Count; row++)
            {
                int index = row + _exceptionOffset98;
                float y = body.Y + row * ExceptionRow98 * s;
                bool chosen = index == _exceptionSelected98;
                if (chosen) ui.Rect(body.X + 2 * s, y, textWidth, ExceptionRow98 * s, new Vector4(.17f, .35f, .43f, 1));
                ui.BeginClip(body.X + 4 * s, y, textWidth - 2 * s, ExceptionRow98 * s);
                try
                {
                    ui.AndroidText(body.X + 6 * s, y + s, ExceptionEllipsis98(reports[index].Label, textWidth - 6 * s, s),
                        chosen ? yellow : Vector4.One, s);
                }
                finally { ui.EndClip(); }
            }
            if (last > 0) DrawExceptionScroll98(body, s, _exceptionOffset98, last);
            DrawButton("MORE", "More", 300);
        }
        DrawButton("CLOS", "Close", 410);

        void DrawButton(string id, string title, float left)
        {
            var button = ExceptionButton98(client, s, left);
            // Texture 6291 (norm_but off/on): the on art while held, or under the desktop pointer.
            bool lit = _exceptionPressed98 == id || !_pointerRouter.IsTouch && button.Contains(UiPointer);
            NativePill(button.X, button.Y, button.W, button.H, s, lit ? 2 : 1);
            float labelWidth = ui.AndroidTextWidth(title, s);
            ui.AndroidText(button.X + (button.W - labelWidth) / 2, button.Y + (button.H - 14 * s) / 2, title, Vector4.One, s);
        }''')

# ---- 2/3. QuickDrive Environment ---------------------------------------------------------------------------------
EV = "TrainzLabWindow.Environment92.cs"
edit(EV, '''        if (!_quickDriveOpen || _quickDriveMinimized || _quickDriveTab!=5 || _environmentEditor921 is null)
            return false;
        _environmentEditor921=_environmentSlider921=null;''', '''        if (!_quickDriveOpen || _quickDriveMinimized || _quickDriveTab!=5 || _environmentEditor921 is null)
            return false;
        if(_environmentEditor921=="time")CloseEnvironmentTime98(false); // Build 98: the value popup's cancel
        _environmentEditor921=_environmentSlider921=null;''')
edit(EV, '''        if(_environmentEditor921 is {} editor)
        {
            // Native-theme picker overlay; no flat white +/- boxes on the page.''', '''        if(_environmentEditor921=="time"){LayoutEnvironmentTime98(d);return;} // Build 98: original value popup
        if(_environmentEditor921 is {} editor)
        {
            // Native-theme picker overlay; no flat white +/- boxes on the page.''')
edit(EV, '''        Button("time","World time",460,484,240,80,()=>_environmentEditor921="time");''',
     '''        Button("time","World time",460,484,240,80,()=>OpenEnvironmentTime98(d));''')
edit(EV, '''        Text(985,671,season);DriverImage("hud_settings_slider_arrowup_off.png",x+1188*s,y+630*s,52*s,52*s);DriverImage("hud_settings_slider_arrowdown_off.png",x+1188*s,y+688*s,52*s,52*s);''',
     '''        Text(985,671,season);
        // Build 98: the season arrows use their on art while hovered or held, as the slider arrows above do.
        UiControl? seasonLess=_shellControls.FirstOrDefault(c=>c.Id=="env-season-less"),seasonMore=_shellControls.FirstOrDefault(c=>c.Id=="env-season-more");
        bool seasonUp=seasonLess is not null&&(UiDown(seasonLess)||UiHover(seasonLess)),seasonDown=seasonMore is not null&&(UiDown(seasonMore)||UiHover(seasonMore));
        DriverImage(seasonUp?"hud_settings_slider_arrowup_on.png":"hud_settings_slider_arrowup_off.png",x+1188*s,y+630*s,52*s,52*s);
        DriverImage(seasonDown?"hud_settings_slider_arrowdown_on.png":"hud_settings_slider_arrowdown_off.png",x+1188*s,y+688*s,52*s,52*s);''')
edit(EV, '''        if(_environmentEditor921 is {} editor)
        {
            float px=x+460*s,py=y+510*s;''', '''        if(_environmentEditor921=="time"){DrawEnvironmentTime98(d);return;} // Build 98: original value popup
        if(_environmentEditor921 is {} editor)
        {
            float px=x+460*s,py=y+510*s;''')

# ---- 5. Imported Content -----------------------------------------------------------------------------------------
IC = "TrainzLabWindow.ImportedContent98.cs"
edit(IC, '''        var panel = new Vector4(.20f, .33f, .40f, 1f);
        var muted = new Vector4(.80f, .86f, .90f, 1f);
        var header = new Vector4(.32f, .48f, .56f, .50f);
        var line = new Vector4(.58f, .72f, .78f, .32f);
        var edge = new Vector4(.37f, .52f, .59f, 1f);
        ui.Rect(frame.X, frame.Y, frame.W, frame.H, panel);
        ui.Rect(frame.X, frame.Y, frame.W, d, edge);
        ui.Rect(frame.X, frame.Y + frame.H - d, frame.W, d, edge);
        ui.Rect(frame.X, frame.Y + d, d, frame.H - 2 * d, edge);
        ui.Rect(frame.X + frame.W - d, frame.Y + d, d, frame.H - 2 * d, edge);

        float paneWidth = _importedSelected98 is null ? list.W : details.X + details.W - list.X;
        ui.Rect(list.X, list.Y, paneWidth, list.H, new(.11f, .22f, .28f, .56f));
        ui.Rect(list.X, list.Y, paneWidth, row, header);
        ui.Rect(list.X, list.Y + row, paneWidth, d, line);
        if (_importedSelected98 is not null)''', '''        // Build 98: the original Extra Content window pieces and colours (TrainzLabWindow.UiFixBatch98.cs).
        var muted = new Vector4(.80f, .86f, .90f, 1f);
        var line = new Vector4(.58f, .72f, .78f, .32f);
        DrawImportedFrame98(frame.X, frame.Y, frame.W, frame.H,
            tabs.X + ImportedSections98.Length * ImportedSectionWidth98(tabs.W, d), d);
        if (_importedSelected98 is not null)''')
edit(IC, '''                bool hover = interactive && UiHover(control);
                var tab = control.Selected ? panel : down ? new Vector4(.14f, .26f, .33f, 1f)
                    : hover ? new Vector4(.22f, .36f, .44f, 1f) : new Vector4(.16f, .27f, .34f, 1f);
                float corner = 3 * d;
                float join = control.Selected ? d : 0;
                ui.Rect(control.X + corner, control.Y, control.W - 2 * corner, corner, tab);
                ui.Rect(control.X, control.Y + corner, control.W, control.H - corner + join, tab);
                ui.Rect(control.X + corner, control.Y, control.W - 2 * corner, d, edge);
                ui.Rect(control.X, control.Y + corner, d, control.H - corner, edge);
                ui.Rect(control.X + control.W - d, control.Y + corner, d, control.H - corner, edge);''', '''                bool hover = interactive && UiHover(control);
                int section98 = int.Parse(id.AsSpan("section-".Length), System.Globalization.CultureInfo.InvariantCulture);
                DrawImportedTab98(section98, control.Selected, hover || down, tabs.X, tabs.Y, tabs.W, frame.Y, d);''')
edit(IC, '''                entry == _importedSelected98 ? new(.27f, .48f, .59f, 1) : new(1f, 1f, 1f, i % 2 == 0 ? .055f : .015f));''',
     '''                entry == _importedSelected98 ? ImportedSelectedRow98 : ImportedStripe98(i + _importedScroll98));''')

# ---- 2/4. Surveyor panels ----------------------------------------------------------------------------------------
OR = "SurveyorEditorDesktop.Original93.cs"
edit(OR, '''        Visual("text",panelLeft+12,panelTop+5,group.W-24,20,null,tool.Length>0?group.Label+" - "+tool:group.Label);
        foreach(var e in group.Elements)
        {''', '''        Visual("text",panelLeft+12,panelTop+5,group.W-24,20,null,tool.Length>0?group.Label+" - "+tool:group.Label);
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
        {''')
edit(OR, '''if(_textFocus90=="value96:"+e.Com)Visual("rect",x,y,e.W,e.H,null,"",false,true,0,0x2b5a6effu);else Well97f10(new Visual93(Visual),x,y,e.W,e.H); // build97-fix10''',
     '''if(_textFocus90=="value96:"+e.Com)Visual("rect",x,y,e.W,e.H,null,"",false,true,0,0x2b5a6effu);else if(!value)Well97f10(new Visual93(Visual),x,y,e.W,e.H); // build97-fix10; Build 98: numeric wells drawn first''')
edit(OR, '''if(e.Label.Length>0)Visual("textc",x,y,e.W,e.H,null,e.Label,false,true,0,group.Com=="M_TP"&&e.X==50f&&e.Y==260f?FieldYellow97f10:0xffffffffu); // build97-fix10''',
     '''if(e.Label.Length>0)Visual("labelc98",x,y,e.W,e.H,null,e.Label,false,true,0,group.Com=="M_TP"&&e.X==50f&&e.Y==260f?FieldYellow97f10:0xffffffffu); // build97-fix10; Build 98: unclipped original static''')

SO = "TrainzLabWindow.SurveyorOriginal93.cs"
edit(SO, '''            case "image":
                if (v.Image?.StartsWith("profile-rules/", StringComparison.Ordinal) == true)''', '''            case "image" when v.Image is not null && v.Text.StartsWith("sv96-cycle-", StringComparison.Ordinal):
            {
                // Build 98: the selector arrows show their on art (Surveyor/GUI arrow_on.tga) while hovered or held.
                var arrow = SurveyorPanelCovered98 ? null : _shellControls.FirstOrDefault(c => c.Id == v.Text);
                bool lit = arrow is { Enabled: true } && (UiHover(arrow) || UiDown(arrow));
                DriverImage(lit ? v.Image.Replace("_off.png", "_on.png", StringComparison.Ordinal) : v.Image, v.X, v.Y, v.W, v.H, tint);
                break;
            }
            case "image":
                if (v.Image?.StartsWith("profile-rules/", StringComparison.Ordinal) == true)''')
edit(SO, '''            case "rect":ui.Rect(v.X,v.Y,v.W,v.H,Colour(v.Rgba));break;''', '''            case "rect":ui.Rect(v.X,v.Y,v.W,v.H,Colour(v.Rgba));break;
            case "well98":NativeWell(v.X,v.Y,v.W,v.H,d);break; // Build 98: original background-well value field
            case "labelc98": // Build 98: original statics are centred and not clipped (Paint "direction" overflows its box)
            {
                if(v.Text.Length==0)break;
                float scale=v.Angle>0?v.Angle*d:MathF.Min(d*.95f,v.H/16f*.95f);
                var colour=v.Enabled?Colour(v.Rgba):new Vector4(.55f,.6f,.65f,1);
                float width=ui.AndroidTextWidth(v.Text,scale);
                ui.AndroidText(v.X+(v.W-width)/2,v.Y+(v.H-14*scale)/2,v.Text,colour,scale);
                break;
            }
            case "textfit98": // Build 98: port button labels shrink to fit their face instead of running over its rim
            {
                if(v.Text.Length==0)break;
                float scale=MathF.Min(d*.95f,v.H/16f*.95f);
                float width=ui.AndroidTextWidth(v.Text,scale);
                if(width>v.W&&width>0){scale*=v.W/width;width=ui.AndroidTextWidth(v.Text,scale);}
                var colour=v.Enabled?Colour(v.Rgba):new Vector4(.55f,.6f,.65f,1);
                ui.AndroidText(v.X+(v.W-width)/2,v.Y+(v.H-14*scale)/2,v.Text,colour,scale);
                break;
            }''')

TL = "SurveyorEditorDesktop.Tools96.cs"
edit(TL, '''        visual("image", x - 15, y + (e.H - 15) / 2, 15, 15, "hud_sv96_arrow_off.png", "", false, enabled, 0, 0xffffffffu);
        visual("image", x + e.W, y + (e.H - 15) / 2, 15, 15, "hud_sv96_arrow_right_off.png", "", false, enabled, 0, 0xffffffffu);''',
     '''        visual("image", x - 15, y + (e.H - 15) / 2, 15, 15, "hud_sv96_arrow_off.png", "sv96-cycle-l:" + e.Com, false, enabled, 0, 0xffffffffu);
        visual("image", x + e.W, y + (e.H - 15) / 2, 15, 15, "hud_sv96_arrow_right_off.png", "sv96-cycle-r:" + e.Com, false, enabled, 0, 0xffffffffu);''')

AP = "SurveyorAdvancedPanels98.cs"
edit(AP, '''            visual("image", x, y, w, 22, on ? "hud_sv93_wide_but_on.png" : "hud_sv93_wide_but_off.png", "", on);
            visual("textc", x, y + 3, w, 16, null, label);''', '''            // Build 98: the shared texture 6291 wide button (on while selected, hovered or held) and a label fitted
            // inside the button's rim ("Connect" ran over the 58-unit face).
            visual("sv98-text-button", x, y, w, 22, null, id, on);
            visual("textfit98", x + 6, y + 3, w - 12, 16, null, label);''')
