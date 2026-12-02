using System.Globalization;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Build 98 UI fix batch (Claude, 1 December 2026, user report): the QuickDrive World time popup traced to
/// the original value popup, the Imported Content window pieces from the original Extra Content (installed content)
/// window, and the Script Exceptions list scrollbar and row text.</summary>
public sealed partial class TrainzLabWindow
{
    // ---- QuickDrive World time -----------------------------------------------------------------------------------
    // The original QuickDrive rule (Base.ja 401543:1184 qdhtmlhandler) edits its clock as separate hour and minute
    // values, each in the original Surveyor/PropEditValue.txt popup: dialogdims 300,90 (ismodal), the value label at
    // 10,0, DECV (texture 6241) at 5,22, the numeric EDIT field at 25,22,240,16 and the mirrored INCV at 270,22, each
    // value clamped to its own range (hour 0..23, minute 0..59). This page shows both values in one popup, so the
    // minute row repeats the authored row 45 units lower. The frame, title plate, close button and tick footer are the
    // port's PropEditValue presentation (standard frame: client + (28, 44 + 56), content origin 14,30). The arrows are
    // the original small selector arrows (Surveyor/GUI arrow_off/on.tga; the "horizontal" right arrow is the mirrored
    // copy) with their on art while hovered or held. Close cancels and the tick keeps the edited time, as in the
    // original popup; Apply new time still applies it to the world.
    private int? _environmentTimeBefore98;

    private readonly record struct EnvironmentTimePopup98(Vector4 Frame, Vector2 Origin, float K)
    {
        internal Vector4 Arrow(int row, bool more) =>
            new(Origin.X + (more ? 270 : 5) * K, Origin.Y + (22 + row * 45) * K, 16 * K, 16 * K);
        // Touch targets keep the drawn 16-unit arrows and extend over the field ends, which take no input here.
        internal Vector4 ArrowHit(int row, bool more) =>
            new(Origin.X + (more ? 262 : -3) * K, Origin.Y + (16 + row * 45) * K, 32 * K, 28 * K);
        internal Vector4 Field(int row) => new(Origin.X + 25 * K, Origin.Y + (22 + row * 45) * K, 240 * K, 16 * K);
        internal Vector2 Label(int row) => new(Origin.X + 10 * K, Origin.Y + row * 45 * K);
        internal Vector4 Close => new(Frame.X + Frame.Z - 34 * K, Frame.Y + 2 * K, 30 * K, 30 * K);
        internal NativeDialogFooter926.Plan Footer => NativeDialogFooter926.AtFrame(Frame, K, false);
    }

    private EnvironmentTimePopup98 EnvironmentTimePopupGeometry98()
    {
        var (x, y, s) = QuickDriveBounds(ShellUiW, ShellUiH);
        const float clientW = 300, clientH = 90 + 45;
        float outerW = clientW + 28, outerH = clientH + 44 + 56;
        float k = MathF.Min(EnvironmentSliderDensity92F4 * s,
            MathF.Min((ShellUiW - 24) / outerW, (ShellUiH - 24) / outerH));
        float w = outerW * k, h = outerH * k;
        // Centred where the page's earlier World time picker sat (page 460,510 .. 1240,880).
        float left = Math.Clamp(x + 850 * s - w / 2, 12, MathF.Max(12, ShellUiW - w - 12));
        float top = Math.Clamp(y + 695 * s - h / 2, 12, MathF.Max(12, ShellUiH - h - 12));
        return new(new(left, top, w, h), new(left + 14 * k, top + 30 * k), k);
    }

    private void OpenEnvironmentTime98(EnvironmentDraft92 draft)
    {
        _environmentTimeBefore98 = draft.Minutes;
        _environmentEditor921 = "time";
    }

    private void CloseEnvironmentTime98(bool accept)
    {
        if (_environmentTimeBefore98 is { } minutes && _environmentDraft92 is { } draft)
        {
            if (!accept) draft.Minutes = minutes;
            else if (draft.Minutes != minutes) draft.CalendarChanged = true;
        }
        _environmentTimeBefore98 = null;
        _environmentEditor921 = null;
    }

    private static void StepEnvironmentTime98(EnvironmentDraft92 draft, int part, int delta)
    {
        int hour = draft.Minutes / 60, minute = draft.Minutes % 60;
        if (part == 0) hour = Math.Clamp(hour + delta, 0, 23);
        else minute = Math.Clamp(minute + delta, 0, 59);
        draft.Minutes = hour * 60 + minute;
    }

    private void LayoutEnvironmentTime98(EnvironmentDraft92 draft)
    {
        _shellControls.RemoveAll(c => c.Id.StartsWith("env-", StringComparison.Ordinal));
        var popup = EnvironmentTimePopupGeometry98();
        void Hit(string id, Vector4 r, Action click)
        {
            DriverButton(id, "", r.X, r.Y, r.Z, r.W, click);
            _shellControls[^1].HitOnly = true;
        }
        for (int i = 0; i < 2; i++)
        {
            int part = i;
            Hit("env-picker-less-" + i, popup.ArrowHit(i, false), () => StepEnvironmentTime98(draft, part, -1));
            Hit("env-picker-more-" + i, popup.ArrowHit(i, true), () => StepEnvironmentTime98(draft, part, 1));
        }
        Hit("env-picker-close", popup.Close, () => CloseEnvironmentTime98(false));
        Hit("env-picker-ok", popup.Footer.First, () => CloseEnvironmentTime98(true));
    }

    private void DrawEnvironmentTime98(EnvironmentDraft92 draft)
    {
        var ui = _ui!;
        var popup = EnvironmentTimePopupGeometry98();
        float k = popup.K;
        ui.Rect(0, 0, ShellUiW, ShellUiH, new Vector4(0, 0, 0, .35f)); // the port's modal Data.ja dialog tint
        NativeDialog(popup.Frame.X, popup.Frame.Y, popup.Frame.Z, popup.Frame.W, "World time", k);
        NativeStandardDialogButton("env-picker-close", popup.Close.X, popup.Close.Y, popup.Close.Z, 96);
        var yellow = new Vector4(.95f, .87f, .35f, 1);
        for (int i = 0; i < 2; i++)
        {
            var label = popup.Label(i);
            ui.AndroidText(label.X, label.Y, i == 0 ? "Hour" : "Minute", Vector4.One, k);
            var field = popup.Field(i);
            NativeWell(field.X, field.Y - 2 * k, field.Z, field.W + 4 * k, k);
            string value = (i == 0 ? draft.Minutes / 60 : draft.Minutes % 60).ToString("00", CultureInfo.InvariantCulture);
            float width = ui.AndroidTextWidth(value, k);
            ui.AndroidText(field.X + (field.Z - width) / 2, field.Y + (field.W - 14 * k) / 2, value, yellow, k);
            Arrow("env-picker-less-" + i, popup.Arrow(i, false), "hud_sv96_arrow");
            Arrow("env-picker-more-" + i, popup.Arrow(i, true), "hud_sv96_arrow_right");
        }
        DrawNativeDialogFooter926(popup.Footer, "env-picker-ok");

        void Arrow(string id, Vector4 r, string art)
        {
            var control = _shellControls.FirstOrDefault(c => c.Id == id);
            var state = control is null ? default : UiButtonFeedback(control);
            string file = art + (state.Pressed || state.Hovered ? "_on.png" : "_off.png");
            DriverImage(file, r.X, r.Y, r.Z, r.W);
            RecordUiButtonPaint(control, state, file);
        }
    }

    // ---- Imported Content window pieces --------------------------------------------------------------------------
    // The original Extra Content window (Base.ja 401543:1120 extracontentmenu.gs GetMenuHTML and GetListHTML; its
    // Upload tab is the installed local content list): the list and headings sit on bgcolor #385765 inside the
    // border-left/right/bottom pieces, the tab row uses tab1 (first tab) and tab2 (others) with -off and -over art and
    // border-top/border-topright to their right, rows alternate #FFFFFF05 (odd) and #00000005 (even) and the selected
    // row is #52889F. The pieces are the staged browser_extra78_* copies of that asset's art. Every 16-unit border
    // piece keeps its dark rim 3 units inside its outer edge; a tab's rim on the frame is its row 40 of 48.
    private static readonly Vector4 ImportedPanel98 = new(56 / 255f, 87 / 255f, 101 / 255f, 1);
    private static readonly Vector4 ImportedSelectedRow98 = new(82 / 255f, 136 / 255f, 159 / 255f, 1);
    private static Vector4 ImportedStripe98(int index) => index % 2 == 1 ? new(1, 1, 1, 5 / 255f) : new(0, 0, 0, 5 / 255f);

    private float ImportedSectionWidth98(float tabsWidth, float d) => MathF.Min(117 * d, tabsWidth / ImportedSections98.Length);

    private void DrawImportedFrame98(float fx, float fy, float fw, float fh, float tabsEnd, float d)
    {
        _ui!.Rect(fx, fy, fw, fh, ImportedPanel98);
        float rim = 3 * d, piece = 16 * d;
        float right = fx + fw - piece + rim, bottom = fy + fh - piece + rim, side = fy + 8 * d;
        DriverImage(ExtraContentImage78("border_left"), fx - rim, side, piece, MathF.Max(0, bottom - side));
        DriverImage(ExtraContentImage78("border_right"), right, side, piece, MathF.Max(0, bottom - side));
        DriverImage(ExtraContentImage78("border_bottomleft"), fx - rim, bottom, piece, piece);
        DriverImage(ExtraContentImage78("border_bottom"), fx - rim + piece, bottom, MathF.Max(0, right - fx + rim - piece), piece);
        DriverImage(ExtraContentImage78("border_bottomright"), right, bottom, piece, piece);
        if (right > tabsEnd) DriverImage(ExtraContentImage78("border_top"), tabsEnd, fy - 40 * d, right - tabsEnd, 48 * d);
        DriverImage(ExtraContentImage78("border_topright"), right, fy - 40 * d, piece, 48 * d);
    }

    private void DrawImportedTab98(int index, bool selected, bool over, float tabsX, float tabsY, float tabsWidth,
        float frameTop, float d)
    {
        float section = ImportedSectionWidth98(tabsWidth, d);
        bool first = index == 0;
        string family = first ? "tab1" : "tab2";
        string key = selected ? family : family + (over ? "_over" : "_off");
        float x = tabsX + index * section - (first ? 3 * d : 0);
        float w = section + (first ? 3 * d : 0);
        // Rigid rounded corners and the 12-row rim band; the flat face stretches to the port's tab height.
        SkinSlice(ExtraContentImage78(key), x, tabsY, w, frameTop + 8 * d - tabsY, 0, 0, first ? 159 : 156, 48, 8, 8, 8, 12, d);
    }

    // ---- Script Exceptions ---------------------------------------------------------------------------------------
    // The LIST droplist's scroll column uses the port's original droplist art (IScrollBar arrows, rail and knob).
    private void DrawExceptionScroll98(ExceptionBox98 body, float s, int offset, int maximum)
    {
        var up = ExceptionScrollArrow98(body, s, true);
        var down = ExceptionScrollArrow98(body, s, false);
        _ui!.Rect(up.X, body.Y + 5 * s, 16 * s, body.H - 10 * s, new Vector4(.2f, .2f, .2f, .65f));
        float railTop = body.Y + 17 * s, railHeight = body.H - 34 * s;
        float thumb = railTop + (railHeight - 16 * s) * offset / Math.Max(1, maximum);
        DriverImage("hud_sv93_scrollbar.png", up.X, thumb, 16 * s, 16 * s);
        DriverImage(_exceptionPressed98 == "LSUP" ? "hud_sv93_arrowup_on.png" : "hud_sv93_arrowup_off.png", up.X, up.Y, up.W, up.H);
        DriverImage(_exceptionPressed98 == "LSDN" ? "hud_sv93_arrowdown_on.png" : "hud_sv93_arrowdown_off.png", down.X, down.Y, down.W, down.H);
    }

    // Long report labels end with "..." inside the list, as the original list rows do.
    private string ExceptionEllipsis98(string text, float width, float s)
    {
        var ui = _ui!;
        if (ui.AndroidTextWidth(text, s) <= width) return text;
        int low = 0, high = text.Length;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            if (ui.AndroidTextWidth(text[..mid] + "...", s) <= width) low = mid; else high = mid - 1;
        }
        return text[..low].TrimEnd() + "...";
    }
}
