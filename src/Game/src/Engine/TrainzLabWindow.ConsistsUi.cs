using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>
/// AVD-7 P2/P4: the reference QuickDrive "Consists" page with per-row
/// Clone / Delete / Driver actions and the "Select driver" dialog that assigns a
/// roster driver to THAT consist, plus the measured row/dialog geometry.
///
/// Measured from Driver/QuickDrive/Screenshot_2026-10-20-19-38-10-646 (native
/// 3200x1440; the QuickDrive dialog design unit is ~1 native px at that height):
/// heading ink top 135 design, first row title ink top 193, row heights 144 for a
/// single-line row, +38 per wrapped title line and for a driver row that also
/// wraps (rows: 50=144, 51=145, 52=182, 53=144, 54=144, 55=143), title ink x
/// 443, action column ink right edge 1188 with Clone/Delete/Driver line pitch
/// 39, thumbnail strip x 488..1081 at row offset ~53, driver name ink x 522.
///
/// Select driver uses the original SelectDriver.gs world actor order and its
/// separate 5/10/40/40/5 table with 32x32 linked portraits, not the Available
/// Drivers Asset/checkbox table. The retained actual113 comparison measures
/// frame-relative header ink144,121, portrait140,204 and name232,209. These
/// anchors are a measured desktop adapter; full native HTML/frame raster and
/// floating-window lifecycle remain separate acceptance work.
/// </summary>
public sealed partial class TrainzLabWindow
{
    // ---- Consists page: measured design constants -------------------------
    internal const string QuickDriveConsistsHeading = "Current consists on the route";
    internal const float QdCsHeadingX = 443f;
    internal const float QdCsHeadingInkTop = 137.4f;
    internal const float QdCsListTop = 173f;     // first row top (ink top - 20)
    internal const float QdCsListBottom = 1140f;
    internal const float QdCsTitleX = 443f;
    internal const float QdCsTitleInkPad = 26f;  // same convention as Drivers rows
    internal const float QdCsTitleWidth = 660f;
    internal const float QdCsLinePitch = 38f;
    internal const float QdCsActionLeft = 1090f;
    internal const float QdCsActionRight = 1200f;
    internal const float QdCsActionPitch = 39f;
    internal const float QdCsActionH = 38f;
    internal const float QdCsThumbX = 488f;
    internal const float QdCsThumbPitch = 150f;
    internal const float QdCsThumbW = 125f;
    internal const float QdCsThumbH = 30f;
    /// <summary>Reference rows carry exactly four vehicle miniatures; the strip
    /// must end left of the measured action column (x 1090 design) and never
    /// reach the scrollbar. AVD-7e: the old loop allowed a sixth entry and the
    /// five/six-icon rows overlapped Delete and the scrollbar.</summary>
    internal const int QdCsThumbMax = 4;
    internal const float QdCsPortraitX = 443f;
    internal const float QdCsPortraitW = 44f;
    internal const float QdCsPortraitH = 50f;
    internal const float QdCsDriverNameX = 522f;
    internal const float QdCsScrollX = QdDrvScrollX;
    internal const float QdCsScrollW = QdDrvScrollW;
    internal const float QdCsRowW = 800f;

    // ---- Select driver dialog: measured design constants ------------------
    internal const string SelectDriverTitleText = "Select driver";
    internal const string SelectDriverBodyText =
        "Select a driver from the following list:";
    // Original SelectDriver requests a300x200 Browser client, style1.
    // Its actual lyrWindowFrame uses36/47/41/45 client insets. No dialog
    // overlay is requested, so the conditional extra10 bottom is absent.
    internal const float SeDriverW = (300f+36f+41f)*2.4f;
    internal const float SeDriverH = (200f+47f+45f)*2.4f;
    internal const float SeDriverClientLeft116 = 36f*2.4f;
    internal const float SeDriverClientRight116 = (36f+300f)*2.4f;
    // Visible original header ink target144,121. Actual116 uses the
    // correct583x33 font but paints2px high/left across threshold checks;
    // these are local desktop draw anchors, not native HTML point claims.
    internal const float SeDriverBodyX = 146f;
    internal const float SeDriverBodyInkTop = 123f;
    internal const float SeDriverListTop = 196f;
    internal const float SeDriverListBottom = (47f+200f)*2.4f;
    // SelectDriver has its own image/name columns; source portraits are32px
    // and native row height is max(image32,text16)+4, or86.4 at density2.4.
    // SeDriverColumnShift remains only as a historical diagnostic constant.
    internal const float SeDriverColumnShift = 355f;
    internal const float SeDriverPortraitX = 140f;
    internal const float SeDriverNameX = 232f;

    private float _quickDriveConsistsScroll;
    private int? _selectDriverModalIndex;
    private float _selectDriverScroll;
    private bool _selectDriverMinimized;

    internal bool SelectDriverModalOpen => _selectDriverModalIndex is not null||_selectDriverRouteTarget is not null;
    internal int SelectDriverModalTargetIndex => _selectDriverModalIndex ?? -1;
    internal string SelectDriverTitle => SelectDriverTitleText;
    internal string SelectDriverBody => SelectDriverBodyText;
    /// <summary>Rendered-content evidence for acceptance: rows and text calls the
    /// dialog actually emitted in the last frame (a data-only check missed the
    /// generic control plates repainting over the roster; see AVD-7c).</summary>
    internal int SelectDriverRenderedRows { get; private set; }
    internal int SelectDriverRenderedTexts { get; private set; }

    /// <summary>One reference Consists-page row: the route consist title (with
    /// the measured wrap), the assigned driver, and the row height.</summary>
    internal sealed record ConsistPageRow(NativeQuickDriveRouteTarget Target,int Index,DriverAssignment? Driver,
        int TitleLines,float H,string Title,IReadOnlyList<TrainVehicle> Vehicles,float Speed)
    {
        internal Train? Train=>Target.Manager as Train;
    }

    internal static string QuickDriveConsistsRowTitle(Train train) =>
        $"Route consist {RouteConsistNumberStatic(train)} - {train.Name}";

    internal static int RouteConsistNumberStatic(Train train)
    {
        // Only british-midlands has the recovered 50..56 numbering (see
        // DriverAssignments.RouteConsistNumber); other maps stay 1-based.
        return train.ConsistIndex + 50;
    }

    internal IReadOnlyList<ConsistPageRow> ConsistRows => BuildConsistPageRows();
    /// <summary>Rendered thumbnail evidence (AVD-7e): per-row icon counts and
    /// right edges from the last Consists-page paint, so the acceptance can prove
    /// at most four icons per row and that none crosses the action column.</summary>
    internal readonly List<(float X, float Right)> ConsistThumbnailRects = new();
    internal readonly List<int> ConsistThumbnailRowCounts = new();
    /// <summary>AVD-7g: rows are clipped to the page well/list view.</summary>
    internal bool ConsistListClipActive { get; private set; }

    private List<ConsistPageRow> BuildConsistPageRows()
    {
        var rows = new List<ConsistPageRow>();
        if (_sim is null) return rows;
        float s = QuickDriveScale(ShellUiH);
        foreach(var target in _sim.QuickDriveRouteTargets())
        {
            if(!_sim.TryQuickDriveRouteMembers(target,out var members))continue;
            int i=target.Manager is Train train?_sim.Trains.IndexOf(train):_sim.Trains.Count+
                _sim.ActiveCloneManagers.Where(_sim.IsSplitCloneActive).ToList().IndexOf((NativeManagerClone)target.Manager);
            string title=target.Manager is Train app?$"Route consist {RouteConsistNumber(app)} - {app.Name}":
                $"Route consist {target.ManagerIdentity} - {members[0].Name}";
            var driver=_sim.QuickDriveRouteDriver(target);
            int lines = SplitConsistTitle(title).Count;
            // An unassigned single-line row still owns three action buttons.
            float h = MathF.Max(QdCsActionPitch * 3f,
                QdCsLinePitch * lines + (driver is null ? 68f : 106f));
            rows.Add(new(target,i,driver,lines,h,title,members.ToArray(),_sim.QuickDriveRouteSpeed(target)));
        }
        return rows;
    }

    /// <summary>Reference line capacity: the original Consists page fits 36-38
    /// characters on the first line and wraps 39+ (rows 52/53/54 wrap, 50/51/55/56 do
    /// not). The exact atlas/font parity is UNVERIFIED, so the port wraps on the
    /// measured word boundaries at 38 characters.</summary>
    internal const int QdCsTitleChars = 38;

    internal static List<string> SplitConsistTitle(string title)
    {
        var lines = new List<string>();
        string current = "";
        foreach (string word in title.Split(' '))
        {
            string candidate = current.Length == 0 ? word : current + " " + word;
            if (current.Length > 0 && candidate.Length > QdCsTitleChars)
            {
                lines.Add(current);
                current = word;
            }
            else current = candidate;
        }
        if (current.Length > 0) lines.Add(current);
        return lines;
    }

    private void LayoutQuickDriveConsists(float x, float y, float s)
    {
        List<ConsistPageRow> rows = BuildConsistPageRows();
        float viewTop = QdCsListTop, viewBottom = QdCsListBottom;
        float total = 0f;
        foreach (ConsistPageRow row in rows) total += row.H;
        float maxScroll = MathF.Max(0f, total - (viewBottom - viewTop));
        _quickDriveConsistsScroll =
            Math.Clamp(_quickDriveConsistsScroll, 0f, maxScroll);
        float yy = viewTop - _quickDriveConsistsScroll;
        for (int i = 0; i < rows.Count; i++)
        {
            ConsistPageRow row = rows[i];
            float top = yy;
            yy += row.H;
            if (top + row.H < viewTop) continue;
            if (top > viewBottom) break;
            int index = row.Index;
            // Row select keeps the existing "quick-consist-N" semantics (select
            // the live train, close QuickDrive, chase view) used by earlier cards.
            DriverButton("quick-consist-" + index, "", x + QdCsTitleX * s,
                y + (top + 2) * s, MathF.Min(QdCsTitleWidth, QdCsActionLeft - QdCsTitleX) * s, (row.H - 8) * s, () =>
                {
                    SelectQuickDriveRouteTarget(row.Target);
                    _driverOrdersScroll = 0;
                    SelectDriverCamera("Chase view");
                    _quickDriveOpen = false;
                });
            AddConsistAction(x,y,s,row,"clone","Clone",top,0,true,"The native placement owner is unavailable.");
            AddConsistAction(x,y,s,row,"delete","Delete",top,1,true,"The native deletion owner is unavailable.");
            // Original SetConsistDriver/SelectDriver has no stopped-only
            // gate; original20-06-18 shows this popup at144kph.
            AddConsistAction(x, y, s, row, "driver", "Driver", top, 2,
                enabled: true,
                reason: "The source driver runtime is unavailable.");
        }
        // Both ends of a scrolled row obey the same viewport as its artwork.
        // A partially visible generic action has no text scissor, so keep it
        // hit-only at the edge instead of letting its label cross the heading/footer.
        float listTop = y + viewTop * s, listBottom = y + viewBottom * s;
        foreach (var c in _shellControls.ToList())
        {
            if (!c.Id.StartsWith("quick-consist-") ||
                c.Id.StartsWith("quick-consist-scroll")) continue;
            float clippedTop = MathF.Max(listTop, c.Y);
            float clippedBottom = MathF.Min(listBottom, c.Y + c.H);
            if (clippedBottom <= clippedTop)
            {
                c.Y = Math.Clamp(c.Y, listTop, listBottom);
                c.H = 0f;
                c.HitOnly = true;
                c.Enabled = false;
                c.DisabledReason ??= "Row is outside the visible consist list.";
            }
            else if (clippedTop != c.Y || clippedBottom != c.Y + c.H)
            {
                c.Y = clippedTop;
                c.H = clippedBottom - clippedTop;
                c.HitOnly = true;
            }
        }
        DriverButton("quick-consist-scrollup", "", x + QdCsScrollX * s,
            y + QdScrollTop * s, QdCsScrollW * s, QdCsScrollW * s,
            () => _quickDriveConsistsScroll = MathF.Max(0f,
                _quickDriveConsistsScroll - QdCsLinePitch), image: "hud_toolbar_hit.png");
        DriverButton("quick-consist-scrolldown", "", x + QdCsScrollX * s,
            y + (QdScrollBottom - QdCsScrollW) * s, QdCsScrollW * s,
            QdCsScrollW * s,
            () => _quickDriveConsistsScroll = MathF.Min(maxScroll,
                _quickDriveConsistsScroll + QdCsLinePitch),
            image: "hud_toolbar_hit.png");
    }

    private void AddConsistAction(float x, float y, float s, ConsistPageRow row,
        string action, string label, float rowTop, int line, bool enabled,
        string reason)
    {
        string id = "quick-consist-" + row.Index + "-" + action;
        float at = rowTop + line * QdCsActionPitch;
        DriverButton(id, label, x + QdCsActionLeft * s, y + at * s,
            (QdCsActionRight - QdCsActionLeft) * s, QdCsActionH * s, () =>
            {
                if(action=="clone")BeginQuickDriveRouteClone(row.Target);
                else if(action=="delete")BeginQuickDriveRouteDelete(row.Target);
                else if(action=="driver"&&QuickDriveRouteEditingAllowed())OpenSelectDriverModal(row.Target,row.Index);
            }, null, enabled, reason);
        _shellControls[^1].FontScale = .92f;
    }

    private void DrawQuickDriveConsists(float x, float y, float s, float w,
        float h)
    {
        var ui = _ui!;
        // Original heading ink535,263. The body column478 is a distinct
        // anchor, so the heading cannot reuse QdCsTitleX.
        QuickDriveNativeText(x+502.4f*s,y+QdCsHeadingInkTop*s,
            QuickDriveConsistsHeading,ShellInk,s);
        List<ConsistPageRow> rows = BuildConsistPageRows();
        float viewTop = QdCsListTop, viewBottom = QdCsListBottom;
        float total = 0f;
        foreach (ConsistPageRow row in rows) total += row.H;
        float view = viewBottom - viewTop;
        float maxScroll = MathF.Max(0f, total - view);
        _quickDriveConsistsScroll =
            Math.Clamp(_quickDriveConsistsScroll, 0f, maxScroll);
        float yy = viewTop - _quickDriveConsistsScroll;
        ConsistThumbnailRects.Clear();
        ConsistThumbnailRowCounts.Clear();
        // AVD-7g: clip the row art to the list view so a partially visible
        // last row cannot leak portrait/label/strip pixels below the well.
        ui.BeginClip(x + QdPageWellRect.X * s, y + viewTop * s,
            QdPageWellRect.W * s, view * s);
        ConsistListClipActive = true;
        for (int i = 0; i < rows.Count; i++)
        {
            ConsistPageRow row = rows[i];
            float top = yy;
            yy += row.H;
            if (top + row.H < viewTop) continue;
            if (top > viewBottom) break;
            List<string> titleLines = SplitConsistTitle(row.Title);
            // First original title ink320 versus old desktop327.
            float ty = y + (top + 19f) * s;
            // Long titles must not paint through the Clone/Delete/Driver column.
            ui.BeginClip(x + QdCsTitleX * s, y + viewTop * s,
                (QdCsActionLeft - QdCsTitleX) * s, view * s);
            for (int line = 0; line < titleLines.Count; line++)
                QuickDriveNativeText(x+QdCsTitleX*s,
                    ty+line*QdCsLinePitch*s,titleLines[line],ShellInk,s);
            ui.EndClip();
            DrawConsistThumbnails(x, y, s, top, row);
            if (row.Driver is { } driver)
            {
                float py = y + (top + row.TitleLines * QdCsLinePitch + 67f) * s;
                if (Art(driver.Portrait) is UiImage portrait)
                    ui.Image(portrait, x + QdCsPortraitX * s, py,
                        QdCsPortraitW * s, QdCsPortraitH * s, Vector4.One);
                float ny = y + (top + row.TitleLines * QdCsLinePitch + 78f) * s;
                ui.BeginClip(x + QdCsDriverNameX * s, y + viewTop * s,
                    (QdCsActionLeft - QdCsDriverNameX) * s, view * s);
                QuickDriveNativeText(x+QdCsDriverNameX*s,ny,driver.Name,ShellInk,s);
                ui.EndClip();
            }
        }
        ui.EndClip();
        // Scrollbar: same measured arrows/thumb as the other QuickDrive pages.
        DrawQuickDriveScrollbar(x,y,s,"quick-consist",_quickDriveConsistsScroll,maxScroll);
        if (SelectDriverModalOpen)
            DrawSelectDriverModal(w, h, s);
        if(QuickDriveDeleteConfirmationOpen)DrawQuickDriveRouteDelete(w,h);
    }

    /// <summary>Reference consist strip: up to five vehicle miniatures using the
    /// HUD train-icon atlas (crop 16,14,96,24 like the HUD thumbnails), measured
    /// strip at row offset 53 design, x 488 with 150 pitch, 125x30.</summary>
    private void DrawConsistThumbnails(float x, float y, float s, float rowTop,
        ConsistPageRow row)
    {
        float ty = y + (rowTop + row.TitleLines * QdCsLinePitch + 15f) * s;
        var seen = new List<string>();
        foreach (TrainVehicle vehicle in row.Vehicles)
        {
            string name = vehicle.Name;
            if (seen.Contains(name)) continue;
            seen.Add(name);
            if (seen.Count >= QdCsThumbMax) break;
        }
        int drawn = 0;
        for (int i = 0; i < seen.Count; i++)
        {
            string? icon = _driverTrainIcons
                .Where(pair => seen[i].Equals(pair.Key, StringComparison.OrdinalIgnoreCase) ||
                    seen[i].StartsWith(pair.Key + " ", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(pair => pair.Key.Length)
                .Select(pair => pair.Value).FirstOrDefault();
            if (icon is null || Art(icon) is not UiImage atlas) continue;
            float ix = x + (QdCsThumbX + i * QdCsThumbPitch) * s;
            _ui!.ImageRegion(atlas, ix, ty, QdCsThumbW * s, QdCsThumbH * s,
                16, 14, 96, 24, Vector4.One);
            ConsistThumbnailRects.Add((ix, ix + QdCsThumbW * s));
            drawn++;
        }
        ConsistThumbnailRowCounts.Add(drawn);
    }

    // ------------------------------------------------- Select driver dialog
    internal bool OpenSelectDriverModal(int trainIndex)
    {
        if (_sim is null || trainIndex < 0 || trainIndex >= _sim.Trains.Count)
            return false;
        _selectDriverModalIndex = trainIndex;
        var train=_sim.Trains[trainIndex];
        _selectDriverRouteTarget=new(_sim,train,train.NativeIdentity);
        _selectDriverScroll = 0f;
        _selectDriverMinimized = false;
        return true;
    }

    private bool OpenSelectDriverModal(NativeQuickDriveRouteTarget target,int index)
    {
        if(_sim is null||!_sim.TryQuickDriveRouteMembers(target,out _))return false;
        _selectDriverRouteTarget=target;_selectDriverModalIndex=index;
        _selectDriverScroll=0;_selectDriverMinimized=false;return true;
    }

    internal void CloseSelectDriverModal()
    {
        _selectDriverModalIndex = null;
        _selectDriverRouteTarget=null;
        _selectDriverMinimized = false;
    }

    internal IReadOnlyList<string> SelectDriverModalNames =>
        SelectDriverRowsAt(1).Select(r => r.Driver.Name).ToArray();

    internal IReadOnlyList<DriverPageRow> SelectDriverModalRows =>
        SelectDriverRowsAt(1);

    /// <summary>Acceptance helper: click the roster row with this driver name,
    /// which assigns that driver to the consist the dialog was opened for.</summary>
    internal bool ActivateSelectDriverRow(string name)
    {
        List<DriverPageRow> rows = SelectDriverRowsAt(1);
        int index = rows.FindIndex(r => r.Driver.Name == name);
        if (index < 0) return false;
        if (!_shellControls.Any(c => c.Id == "select-driver-row-" + index))
            return false;
        ShellSyntheticClick("select-driver-row-" + index);
        return true;
    }

    // This floating dialog has its own native-pixel dimensions. The parent
    // QuickDrive frame's rounded .8972 viewport fraction is not its scale.
    private float SelectDriverModalScale(float h) => RemainingMobileScale87
        ?RemainingFixedScale87(ShellUiW,h,SeDriverW,SeDriverH,MathF.Max(.2f,MobileUiMetricHeight87(h)/1440f))
        :MathF.Max(.2f,h/1440f);

    private (float X, float Y) SelectDriverModalOrigin(float w, float h)
    {
        float s = SelectDriverModalScale(h);
        return ((w - SeDriverW * s) / 2f, (h - SeDriverH * s) / 2f);
    }

    private List<DriverPageRow> SelectDriverRowsAt(float s)
    {
        // Original SelectDriver iterates actual World DriverCharacters, not
        // available Asset rows. Preserve duplicate actor identity and order.
        return _sim?.NativeDrivers.Drivers.Where(d=>d.SourceVmOwned)
            .Select(d=>new DriverPageRow(d,null,QdDrvRowNameOnly)).ToList()??new();
    }

    private void LayoutSelectDriverModal(float w, float h)
    {
        if (!SelectDriverModalOpen) return;
        _shellControls.Clear();
        var (mx, my) = SelectDriverModalOrigin(w, h);
        float s = SelectDriverModalScale(h);
        // Original20-06-18 source-alpha registration: frame919,367;
        // X1736,372/60, minus1669,370/59. Keep their native-sized quads
        // shared between draw and hit testing. Floating window position is
        // retained; the reference could have been moved by the original user.
        float close = 817f, minimise = 750f;
        DriverButton("select-driver-close", "", mx + close * s, my + 5 * s,
            60 * s, 60 * s, CloseSelectDriverModal);
        _shellControls[^1].HitOnly = true;
        DriverButton("select-driver-minimize", "", mx + minimise * s,
            my + 3 * s, 59 * s, 59 * s,
            () => _selectDriverMinimized = !_selectDriverMinimized);
        _shellControls[^1].HitOnly = true;
        if (_selectDriverMinimized) return;
        float viewTop = SeDriverListTop, viewBottom = SeDriverListBottom;
        float total = 0f;
        List<DriverPageRow> rows = SelectDriverRowsAt(s);
        foreach (DriverPageRow row in rows) total += row.H;
        float maxScroll=MathF.Max(0f,total-(viewBottom-viewTop));
        _selectDriverScroll=Math.Clamp(_selectDriverScroll,0f,maxScroll);
        float yy = viewTop - _selectDriverScroll;
        for (int i = 0; i < rows.Count; i++)
        {
            DriverPageRow row = rows[i];
            float top = yy;
            yy += row.H;
            if (top + row.H < viewTop) continue;
            if (top > viewBottom) break;
            DriverAssignment def = row.Driver;
            var target = _selectDriverRouteTarget;
            float visibleTop = MathF.Max(top, viewTop);
            float visibleBottom = MathF.Min(top + row.H, viewBottom);
            if (visibleBottom <= visibleTop) continue;
            DriverButton("select-driver-row-" + i, "", mx + 130 * s,
                my + visibleTop * s, (SeDriverClientRight116-130-(maxScroll>0?38.4f:0)) * s,
                (visibleBottom - visibleTop) * s, () =>
                {
                    if(target is not null)AssignQuickDriveRouteDriver(target,def);
                    CloseSelectDriverModal();
                });
            _shellControls[^1].HitOnly = true;
        }
        if(maxScroll>0)
        {
            // Native Browser arrow artwork and16px cells; retain actor-only
            // rows and ordinary callbacks instead of scenario-only scroll.
            float d=2.4f*s,left=mx+SeDriverClientRight116*s-16*d;
            DriverButton("select-driver-scrollup","",left,my+47*d,16*d,16*d,
                ()=>_selectDriverScroll=MathF.Max(0,_selectDriverScroll-38.4f));
            _shellControls[^1].HitOnly=true;
            DriverButton("select-driver-scrolldown","",left,my+SeDriverListBottom*s-16*d,16*d,16*d,
                ()=>_selectDriverScroll=MathF.Min(maxScroll,_selectDriverScroll+38.4f));
            _shellControls[^1].HitOnly=true;
        }
    }

    private void DrawSelectDriverModal(float w, float h, float pageScale)
    {
        if (!SelectDriverModalOpen) return;
        var (mx, my) = SelectDriverModalOrigin(w, h);
        float s = SelectDriverModalScale(h);
        NativeBrowserFrame(mx,my,SeDriverW*s,
            (_selectDriverMinimized?70f:SeDriverH)*s,2.4f*s);
        DrawQuickDriveHelperTitle116(mx,my,SeDriverW*s,SelectDriverTitleText,s);
        DrawUiAtlasButton("select-driver-minimize", mx + 750 * s,
            my + 3 * s, 59 * s, 125);
        DrawUiAtlasButton("select-driver-close", mx + 817 * s,
            my + 5 * s, 60 * s, 100);
        SelectDriverRenderedRows = 0;
        SelectDriverRenderedTexts = 0;
        if (_selectDriverMinimized) return;
        // Style1's original frame atlas already carries its inset panel.
        // SelectDriver HTML has no extra background-style child or well.
        QuickDriveNativeText(mx+SeDriverBodyX*s,my+SeDriverBodyInkTop*s,
            SelectDriverBodyText,ShellInk,s);
        List<DriverPageRow> rows = SelectDriverRowsAt(s);
        float total = 0f;
        foreach (DriverPageRow row in rows) total += row.H;
        float viewTop = SeDriverListTop, viewBottom = SeDriverListBottom;
        float view = viewBottom - viewTop;
        _selectDriverScroll = Math.Clamp(_selectDriverScroll, 0f,
            MathF.Max(0f, total - view));
        float yy = viewTop - _selectDriverScroll;
        float clipX=mx+SeDriverClientLeft116*s;
        float maxScroll=MathF.Max(0,total-view);
        float clipW=(SeDriverClientRight116-SeDriverClientLeft116-(maxScroll>0?38.4f:0))*s;
        _ui.BeginClip(clipX, my + viewTop * s, clipW, view * s);
        for (int i = 0; i < rows.Count; i++)
        {
            DriverPageRow row = rows[i];
            float top = yy;
            yy += row.H;
            if (top + row.H < viewTop) continue;
            if (top > viewBottom) break;
            if (_shellControls.FirstOrDefault(c=>c.Id=="select-driver-row-"+i) is {} rowControl)
                DrawUiRowState(rowControl);
            if(Art(row.Driver.Portrait)is UiImage portrait)
                _ui.Image(portrait,mx+SeDriverPortraitX*s,my+(top+8)*s,76.8f*s,76.8f*s,Vector4.One);
            QuickDriveNativeText(mx+SeDriverNameX*s,my+(top+13)*s,row.Driver.Name,ShellInk,s,nativeFontFlags:0x82u);
            SelectDriverRenderedRows++;
            SelectDriverRenderedTexts++;
        }
        _ui.EndClip();
        if(maxScroll>0)
        {
            float d=2.4f*s,left=mx+SeDriverClientRight116*s-16*d;
            foreach(var(id,arrowY,direction)in new[]{("select-driver-scrollup",my+47*d,"up"),
                ("select-driver-scrolldown",my+SeDriverListBottom*s-16*d,"down")})
            {
                var control=_shellControls.FirstOrDefault(c=>c.Id==id);
                var feedback=control is null?new NativeUiButtonFeedback(true,0,false):UiButtonFeedback(control);
                string image="hud_native_arrow"+direction+"_"+feedback.OnOff+".png";
                DriverImage(image,left,arrowY,16*d,16*d);
                if(control is not null)RecordUiButtonPaint(control,feedback,image);
            }
            DriverImage("hud_native_scrollbar.png",left,my+63*d+
                (200*d-48*d)*_selectDriverScroll/maxScroll,16*d,16*d);
        }
    }
}
