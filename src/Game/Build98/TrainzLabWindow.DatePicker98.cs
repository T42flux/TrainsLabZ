using System.Globalization;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Build 98 (27 November 2026, user: the calendar "isn't quite right" in the QuickDrive Environment page and the
/// Surveyor Environment dialog). Both now draw the original EditWorld "datepicker": IDatePicker (IEditBox + TTimeDate)
/// and its IDatePicker::IDropPanel month view, decoded from libtrainz_ang1gs.so (panel render 0x6cde28, panel input
/// 0x6c9ba0, picker render 0x6cd960, picker input 0x6c9fa4, panel placement 0x6c96cc; strings $datepicker_day_N and
/// $datepicker_month_N in InterfaceTextHandheld.txt). Reference photo: Surveyor-reference/Environment/IMG_20261020_203840.
///
/// Decoded, in original dialog units (k = pixels per unit):
/// - the month panel is 190 wide at (field right - 186, field bottom), a 9-slice well with 16 px source and 8 px borders;
/// - month arrows are 22 x 22 at (2, 4) and (190 - 24, 4); the title is the month name only, centred at x 95;
/// - day names "Sun".."Sat" and the days are centred at x 23.75 * (column + 1); text rows at y 16 (title), 32.33 (day
///   names) and 50 + 18.333 * row for six rows of seven days;
/// - days of the previous and next month are grey (0.6), the month's own days white; the chosen day has a black cell
///   (23.75 x 18.333) under a (0.6, 0.7, 0.8, 0.5) inset;
/// - the leading days are numbered with the current month's length (October 2026 shows 28 29 30 31), and the 1st never
///   starts the first row (a month starting on Sunday gets a full row of the previous month);
/// - the month arrows move the chosen date by one month and keep its day, clamped by the plain month table (February
///   clamps to 28); a day tap only accepts the month's own days; the leap test is year &amp; 3 == 0;
/// - in the Surveyor ("keepopen") the panel is always shown and the field has no drop button; elsewhere the button on the
///   field's right toggles the panel.
///
/// Arrow art: the UI skin's standard-buttons atlas (Base.ja 30501:12021 standard-buttons.texture, hud_standard-buttons.png),
/// row 0 back and row 32 forward with its own off/over/on cells: one glossy round arrow for each direction, matching the
/// original photo (user, 27 Nov). The build 96 year buttons are gone at the user's request: the original has none.
///
/// Port values, not decoded: panel height 160 and the text's vertical centre (both measured on the photo), and day hit
/// cells centred on the drawn boxes (the original's hit rows sit about 5 units above its text, awkward for touch).</summary>
public sealed partial class TrainzLabWindow
{
    private static readonly string[] CalendarDayNames98 = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
    private static readonly string[] CalendarMonthNames98 =
    {
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December",
    };
    // The original month table (February 28); the panel adds the leap day only when it numbers the grid.
    private static readonly int[] CalendarMonthTable98 = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };
    private const float CalendarPanelWidth98 = 190f, CalendarPanelHeight98 = 160f, CalendarPanelShift98 = 186f;
    private const float CalendarColumn98 = 23.75f, CalendarRow98 = 18.333334f, CalendarFirstRow98 = 50f;
    private const float CalendarTextCentre98 = 1.2f; // photo-measured offset from the original text row to its visual centre
    private static readonly Vector4 CalendarGrey98 = new(.6f, .6f, .6f, 1f);
    private static readonly Vector4 CalendarSelection98 = new(.6f, .7f, .8f, .5f);

    private static int CalendarDaysInMonth98(int year, int month)
        => CalendarMonthTable98[month - 1] + (month == 2 && (year & 3) == 0 ? 1 : 0);

    /// <summary>The panel's 42 cells: (0-based day, segment 0 previous / 1 current / 2 next month), as 0x6cde28 fills them.</summary>
    private static void CalendarCells98(DateTime date, Span<(int Day, int Segment)> cells, out int lead)
    {
        int daysInMonth = CalendarDaysInMonth98(date.Year, date.Month);
        int firstWeekday = ((int)date.DayOfWeek - (date.Day - 1) % 7 + 7) % 7;
        lead = firstWeekday == 0 ? 7 : firstWeekday;
        int value = daysInMonth - lead, segment = 0;
        for (int i = 0; i < cells.Length; i++)
        {
            cells[i] = (value, segment);
            if (++value == daysInMonth) { value = 0; segment++; }
        }
    }

    private static DateTime CalendarWithDay98(DateTime date, int year, int month, int day)
        => new(year, month, Math.Clamp(day, 1, DateTime.DaysInMonth(year, month)), date.Hour, date.Minute, date.Second);

    /// <summary>0x6c9ba0 month arrow: one month on, the day kept and clamped by the plain month table.</summary>
    private static DateTime CalendarStepMonth98(DateTime date, int step)
    {
        int month = date.Month + step, year = date.Year;
        if (month > 12) { month = 1; year++; }
        if (month < 1) { month = 12; year--; }
        if (year < 1 || year > 4095) return date; // the original keeps the year in 12 bits
        return CalendarWithDay98(date, year, month, Math.Min(date.Day, CalendarMonthTable98[month - 1]));
    }

    private static Vector2 CalendarPanelOrigin98(float x, float y, float w, float h, float k)
        => new(x + w - CalendarPanelShift98 * k, y + h);

    /// <summary>One glossy standard-buttons arrow (row 0 back, row 32 forward) with the hit control's off/over/on cell.
    /// The Surveyor dialog and the QuickDrive page register the same hit under different prefixes.</summary>
    private void CalendarArrowButton98(string hit, float x, float y, float size, int row)
    {
        string surveyor = "editor-host:sv96dlg:" + hit;
        NativeStandardDialogButton(_shellControls.Any(c => c.Id == surveyor) ? surveyor : "env-" + hit, x, y, size, row);
    }

    private void LayoutDatePicker98(DatePicker96 dialog, float x, float y, float w, float h, float k,
        Action<string, float, float, float, float, Action> hit)
    {
        bool keepOpen = dialog.KeepOpen98;
        if (keepOpen) dialog.CalendarOpen = true;
        // 0x6c9fa4: outside "keepopen" the field's right-hand 20 units toggle the panel. The whole field answers here.
        hit("date-field", x, y, w, h, () =>
        {
            if (dialog.KeepOpen98) return;
            dialog.CalendarOpen = !dialog.CalendarOpen;
            dialog.CalendarMonth = dialog.Date.Month; dialog.CalendarYear = dialog.Date.Year;
        });
        if (!dialog.CalendarOpen) return;
        var panel = CalendarPanelOrigin98(x, y, w, h, k);
        void Set(DateTime date)
        {
            dialog.Date = date;
            dialog.CalendarMonth = date.Month; dialog.CalendarYear = date.Year;
            dialog.Changed?.Invoke();
        }
        // The arrows answer on the original 24 x 26 corner areas, with a little touch slop.
        hit("date-prev", panel.X, panel.Y, 26 * k, 28 * k, () => Set(CalendarStepMonth98(dialog.Date, -1)));
        hit("date-next", panel.X + (CalendarPanelWidth98 - 26) * k, panel.Y, 26 * k, 28 * k, () => Set(CalendarStepMonth98(dialog.Date, 1)));
        Span<(int Day, int Segment)> cells = stackalloc (int, int)[42];
        CalendarCells98(dialog.Date, cells, out _);
        for (int i = 0; i < cells.Length; i++)
        {
            // 0x6c9ba0 accepts a day under 15 in the first four rows and one of 15 or more from the third row on,
            // which is exactly the month's own days.
            if (cells[i].Segment != 1) continue;
            int column = i % 7, row = i / 7, day = cells[i].Day + 1;
            float left = panel.X + (CalendarColumn98 * (column + 1) - CalendarColumn98 / 2) * k;
            float top = panel.Y + (CalendarFirstRow98 + CalendarTextCentre98 + row * CalendarRow98 - CalendarRow98 / 2) * k;
            hit("date-d" + day, left, top, CalendarColumn98 * k, CalendarRow98 * k, () =>
            {
                Set(CalendarWithDay98(dialog.Date, dialog.Date.Year, dialog.Date.Month, day));
                if (!dialog.KeepOpen98) dialog.CalendarOpen = false;
            });
        }
    }

    private void DrawDatePicker98(DatePicker96 dialog, float x, float y, float w, float h, float k,
        NativeSettingsEditor? editor = null)
    {
        var ui = _ui!;
        float ts = k * .85f;
        bool keepOpen = dialog.KeepOpen98;
        var white = Vector4.One;
        // IEditBox field: the original short date, left aligned in white.
        NativeWell(x, y, w, h, k);
        string label = editor?.Text ?? dialog.Date.ToString(DateShort97f10 || keepOpen ? "dd/MM/yyyy" : "dddd, d MMMM yyyy", CultureInfo.InvariantCulture);
        ui.BeginClip(x + 3 * k, y, w - (keepOpen ? 6 : 26) * k, h);
        try
        {
            float textX = x + 6 * k, textY = y + (h - 14 * ts) / 2;
            if (editor is not null) DrawQuickDriveDateCaret98(editor, textX, textY, k, ts);
            ui.AndroidText(textX, textY, label, white, ts);
        }
        finally { ui.EndClip(); }
        if (!keepOpen)
        {
            // 0x6cd960 drop button at (right - 20, top - 2) .. (right + 2, bottom + 2).
            float bx = x + w - 20 * k, cy = y + h / 2, s = 4 * k;
            ui.Triangle(new(bx + 10 * k - s, cy - s * .6f), new(bx + 10 * k + s, cy - s * .6f), new(bx + 10 * k, cy + s * .7f), white);
        }
        if (!dialog.CalendarOpen && !keepOpen) return;

        var panel = CalendarPanelOrigin98(x, y, w, h, k);
        float px = panel.X, py = panel.Y, pw = CalendarPanelWidth98 * k, ph = CalendarPanelHeight98 * k;
        SkinSlice("hud_background-well.png", px, py, pw, ph, 0, 0, 16, 16, 8, 8, 8, 8, k);

        // Month arrows: 22 x 22 at (2, 4) and (190 - 24, 4), one glossy arrow each way.
        CalendarArrowButton98("date-prev", px + 2 * k, py + 4 * k, 22 * k, 0);
        CalendarArrowButton98("date-next", px + pw - 24 * k, py + 4 * k, 22 * k, 32);

        float Line(float originalRow) => py + (originalRow + CalendarTextCentre98) * k - 7 * ts;
        void Centred(string text, float centreX, float row, Vector4 colour)
        {
            float tw = ui.AndroidTextWidth(text, ts);
            ui.AndroidText(px + centreX * k - tw / 2, Line(row), text, colour, ts);
        }
        Centred(CalendarMonthNames98[dialog.Date.Month - 1], 95, 16, white);
        for (int i = 0; i < 7; i++) Centred(CalendarDayNames98[i], CalendarColumn98 * (i + 1), 32.333334f, white);

        Span<(int Day, int Segment)> cells = stackalloc (int, int)[42];
        CalendarCells98(dialog.Date, cells, out int lead);
        // The chosen day's cell: black, then the translucent inset one unit inside it.
        int chosen = lead + dialog.Date.Day - 1;
        float sx = px + (CalendarColumn98 * (chosen % 7 + 1) - CalendarColumn98 / 2) * k;
        float sy = py + (CalendarFirstRow98 + CalendarTextCentre98 + chosen / 7 * CalendarRow98 - CalendarRow98 / 2) * k;
        ui.Rect(sx, sy, CalendarColumn98 * k, CalendarRow98 * k, new Vector4(0, 0, 0, 1));
        ui.Rect(sx + k, sy + k, (CalendarColumn98 - 2) * k, (CalendarRow98 - 2) * k, CalendarSelection98);
        for (int i = 0; i < cells.Length; i++)
        {
            var (day, segment) = cells[i];
            Centred((day + 1).ToString(CultureInfo.InvariantCulture), CalendarColumn98 * (i % 7 + 1),
                CalendarFirstRow98 + i / 7 * CalendarRow98, segment == 1 ? white : CalendarGrey98);
        }
    }
}
