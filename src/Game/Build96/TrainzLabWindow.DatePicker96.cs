using System.Globalization;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>State of the original EditWorld "datepicker" (a date field that drops down a month calendar).</summary>
internal class DatePicker96
{
    public DateTime Date = new(2010, 6, 1);
    public bool CalendarOpen;
    public int CalendarMonth = 6, CalendarYear = 2010;
    public Action? Changed;
    /// <summary>Build 98: the original "keepopen" flag (Surveyor Environment): the month panel is always shown.</summary>
    public bool KeepOpen98;
}

/// <summary>build96: the Surveyor Edit Environment date control, shared with the QuickDrive Environment page (plan item 6).</summary>
public sealed partial class TrainzLabWindow
{
    // ---- date picker (original EditWorld "datepicker"; also used by QuickDrive Environment) --------------------------
    private static readonly string[] Months96 = CultureInfo.InvariantCulture.DateTimeFormat.MonthNames.Take(12).ToArray();
    private void LayoutDatePicker96(DatePicker96 dialog, float x, float y, float w, float h, float k, Action<string, float, float, float, float, Action> hit)
        => LayoutDatePicker98(dialog, x, y, w, h, k, hit);
    // Build 98: the build 96 port calendar below is no longer called; the original month panel replaced it.
    private void LayoutDatePicker96Port(DatePicker96 dialog, float x, float y, float w, float h, float k, Action<string, float, float, float, float, Action> hit)
    {
        float rowH = MathF.Max(h, 22 * k);
        hit("date-field", x, y, w, rowH, () => { dialog.CalendarOpen = !dialog.CalendarOpen; dialog.CalendarMonth = dialog.Date.Month; dialog.CalendarYear = dialog.Date.Year; });
        if (!dialog.CalendarOpen) return;
        float cy = y + rowH + 4 * k, cell = w / 7;
        hit("date-prev", x, cy, 28 * k, 22 * k, () => { if (--dialog.CalendarMonth < 1) { dialog.CalendarMonth = 12; dialog.CalendarYear--; } });
        hit("date-next", x + w - 28 * k, cy, 28 * k, 22 * k, () => { if (++dialog.CalendarMonth > 12) { dialog.CalendarMonth = 1; dialog.CalendarYear++; } });
        hit("date-yprev", x + 30 * k, cy, 24 * k, 22 * k, () => dialog.CalendarYear = Math.Max(1, dialog.CalendarYear - 1));
        hit("date-ynext", x + w - 54 * k, cy, 24 * k, 22 * k, () => dialog.CalendarYear = Math.Min(9999, dialog.CalendarYear + 1));
        var first = new DateTime(dialog.CalendarYear, dialog.CalendarMonth, 1); int offset = (int)first.DayOfWeek; int days = DateTime.DaysInMonth(dialog.CalendarYear, dialog.CalendarMonth);
        float gy = cy + 26 * k + 18 * k;
        for (int day = 1; day <= days; day++)
        {
            int slot = offset + day - 1; float gx = x + slot % 7 * cell, yy = gy + slot / 7 * 20 * k; int chosen = day;
            hit("date-d" + day, gx, yy, cell, 20 * k, () =>
            {
                dialog.Date = new DateTime(dialog.CalendarYear, dialog.CalendarMonth, chosen, dialog.Date.Hour, dialog.Date.Minute, 0);
                dialog.CalendarOpen = false; dialog.Changed?.Invoke();
            });
        }
    }
    private void DrawDatePicker96(DatePicker96 dialog, float x, float y, float w, float h, float k)
        => DrawDatePicker98(dialog, x, y, w, h, k);
    private void DrawDatePicker96Port(DatePicker96 dialog, float x, float y, float w, float h, float k)
    {
        var ui = _ui!; float ts = k * .85f, rowH = MathF.Max(h, 22 * k);
        NativeWell(x, y, w, rowH, k);
        string label = dialog.Date.ToString(DateShort97f10 ? "dd/MM/yyyy" : "dddd, d MMMM yyyy", CultureInfo.InvariantCulture); // build97-fix10: Environment shows 20/10/2026
        float tw = ui.AndroidTextWidth(label, ts); ui.AndroidText(x + (w - tw) / 2, y + (rowH - 14 * ts) / 2, label, new Vector4(.95f, .87f, .35f, 1), ts);
        if (!dialog.CalendarOpen) return;
        float cy = y + rowH + 4 * k, cell = w / 7;
        int weeks = (int)Math.Ceiling(((int)new DateTime(dialog.CalendarYear, dialog.CalendarMonth, 1).DayOfWeek + DateTime.DaysInMonth(dialog.CalendarYear, dialog.CalendarMonth)) / 7.0);
        ui.Rect(x, cy, w, 26 * k + 18 * k + weeks * 20 * k + 4 * k, new Vector4(.08f, .14f, .18f, .97f));
        var white = Vector4.One;
        string title = Months96[dialog.CalendarMonth - 1] + " " + dialog.CalendarYear; float tt = ui.AndroidTextWidth(title, ts);
        ui.AndroidText(x + (w - tt) / 2, cy + 4 * k, title, white, ts);
        void Arrow(float ax, bool left, bool dbl) { float my = cy + 11 * k, s = 5 * k; for (int n = 0; n < (dbl ? 2 : 1); n++) { float o = n * 6 * k * (left ? 1 : -1); if (left) ui.Triangle(new(ax + o, my), new(ax + o + 8 * k, my - s), new(ax + o + 8 * k, my + s), white); else ui.Triangle(new(ax + o, my), new(ax + o - 8 * k, my + s), new(ax + o - 8 * k, my - s), white); } }
        Arrow(x + 8 * k, true, false); Arrow(x + w - 8 * k, false, false); Arrow(x + 34 * k, true, true); Arrow(x + w - 34 * k, false, true);
        string[] names = { "Su", "Mo", "Tu", "We", "Th", "Fr", "Sa" };
        for (int i = 0; i < 7; i++) { float nw = ui.AndroidTextWidth(names[i], ts * .85f); ui.AndroidText(x + i * cell + (cell - nw) / 2, cy + 26 * k, names[i], new Vector4(.6f, .75f, .85f, 1), ts * .85f); }
        var first = new DateTime(dialog.CalendarYear, dialog.CalendarMonth, 1); int offset = (int)first.DayOfWeek; int days = DateTime.DaysInMonth(dialog.CalendarYear, dialog.CalendarMonth);
        float gy = cy + 26 * k + 18 * k;
        for (int day = 1; day <= days; day++)
        {
            int slot = offset + day - 1; float gx = x + slot % 7 * cell, yy = gy + slot / 7 * 20 * k;
            bool chosen = dialog.Date.Year == dialog.CalendarYear && dialog.Date.Month == dialog.CalendarMonth && dialog.Date.Day == day;
            if (chosen) ui.Rect(gx + 1 * k, yy, cell - 2 * k, 19 * k, new Vector4(.2f, .45f, .55f, 1));
            string s = day.ToString(CultureInfo.InvariantCulture); float sw = ui.AndroidTextWidth(s, ts);
            ui.AndroidText(gx + (cell - sw) / 2, yy + 2 * k, s, chosen ? new Vector4(.95f, .87f, .35f, 1) : white, ts);
        }
    }

}

/// <summary>build96 plan item 6: the QuickDrive Environment date uses the same date control as the Surveyor's Edit
/// Environment page (world time, Apply new time, season arrows and clock rate unchanged).</summary>
public sealed partial class TrainzLabWindow
{
    private readonly DatePicker96 _qdDate96 = new();
    private void SyncQuickDriveDate96(EnvironmentDraft92 d)
    {
        if (!_qdDate96.CalendarOpen) _qdDate96.Date = d.Date.ToDateTime(TimeOnly.MinValue);
        _qdDate96.Changed = () =>
        {
            if (_environmentDraft92 is not { } draft) return;
            draft.Date = DateOnly.FromDateTime(_qdDate96.Date); draft.CalendarChanged = true;
        };
    }
    private void LayoutQuickDriveDate96(float x, float y, float s, EnvironmentDraft92 d)
    {
        SyncQuickDriveDate96(d);
        LayoutQuickDriveDate98(_qdDate96, x + 460 * s, y + 644 * s, 440 * s, 80 * s, EnvironmentSliderDensity92F4 * s);
    }
    private void DrawQuickDriveDate96(float x, float y, float s, EnvironmentDraft92 d)
    {
        SyncQuickDriveDate96(d);
        DrawQuickDriveDate98(x + 460 * s, y + 644 * s, 440 * s, 80 * s, EnvironmentSliderDensity92F4 * s);
    }
}
