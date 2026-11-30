using System.Globalization;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private const string QuickDriveDateField98 = "env-date-field";
    private const string QuickDriveDateToggle98 = "env-date-toggle";
    private const float QuickDriveDateArrowWidth98 = 20f;
    private NativeSettingsEditor? _quickDriveDateEditor98;
    private char? _quickDriveDatePreviousDigit98;

    private bool QuickDriveDateAvailable98 =>
        _quickDriveOpen && !_quickDriveMinimized && _quickDriveTab == 5 &&
        _shellFocus && _environmentEditor921 is null && !_quickDriveTipOpen &&
        !QuickDriveNestedOpen111 && !SelectDriverModalOpen && !QuickDriveDeleteConfirmationOpen &&
        !QuickDrivePlacementOpen && !DriverConfirmOpen && !_driverSaveNameOpen &&
        !_shellSettingsOpen && !SourceHelpOwnsInput78 && !SessionBrowserOwnsInput83 &&
        !GameplayAwardOwnsInput83 && !AchievementsOwnsInput98 && _driverAuxWindow is null;

    private bool QuickDriveDateOwnsText98 =>
        QuickDriveDateAvailable98 && _quickDriveDateEditor98 is not null;

    private (float X, float Y, float W, float H, float Scale) QuickDriveDateBounds98()
    {
        var (x, y, scale) = QuickDriveBounds(ShellUiW, ShellUiH);
        return (x + 460 * scale, y + 644 * scale, 440 * scale, 80 * scale,
            EnvironmentSliderDensity92F4 * scale);
    }

    private void LayoutQuickDriveDate98(DatePicker96 dialog, float x, float y, float w, float h, float scale)
    {
        LayoutDatePicker96(dialog, x, y, w, h, scale, (id, bx, by, bw, bh, run) =>
        {
            if (id == "date-field")
            {
                // IDatePicker input at 0x6c9fa4 reserves the last 20 source units for the drop button.
                float arrow = QuickDriveDateArrowWidth98 * scale;
                Add(QuickDriveDateField98, bx, by, bw - arrow, bh, BeginQuickDriveDateEdit98);
                Add(QuickDriveDateToggle98, bx + bw - arrow, by, arrow, bh, run);
                return;
            }
            Add("env-" + id, bx, by, bw, bh, run);
        });
        void Add(string id, float bx, float by, float bw, float bh, Action click)
        {
            DriverButton(id, "", bx, by, bw, bh, click);
            _shellControls[^1].HitOnly = true;
        }
    }

    private void BeginQuickDriveDateEdit98()
    {
        if (!QuickDriveDateAvailable98) return;
        _quickDriveDatePreviousDigit98 = null;
        var editor = _quickDriveDateEditor98;
        if (editor is null)
        {
            editor = new NativeSettingsEditor(false);
            editor.InsertText(_qdDate96.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
            _quickDriveDateEditor98 = editor;
        }

        var field = QuickDriveDateBounds98();
        float local = _shellActionPointer.X - field.X - 6 * field.Scale;
        float textScale = field.Scale * .85f;
        float previous = 0;
        for (int index = 1; index <= editor.ByteLength; index++)
        {
            float next = _ui!.AndroidTextWidth(editor.PrefixAt(index), textScale);
            if (local < (previous + next) * .5f)
            {
                editor.SetCaret(index - 1);
                return;
            }
            previous = next;
        }
        editor.SetCaret(editor.ByteLength);
    }

    private bool HandleQuickDriveDatePointer98(Vector2 point, UiControl? hit, bool pressed)
    {
        if (!pressed || !QuickDriveDateAvailable98) return false;
        string? id = hit?.Id;
        if (id != QuickDriveDateField98)
        {
            _quickDriveDateEditor98 = null;
            _quickDriveDatePreviousDigit98 = null;
        }
        if (!_qdDate96.CalendarOpen || id is QuickDriveDateField98 or QuickDriveDateToggle98) return false;

        var field = QuickDriveDateBounds98();
        var panel = CalendarPanelOrigin98(field.X, field.Y, field.W, field.H, field.Scale);
        if (point.X >= panel.X && point.X < panel.X + CalendarPanelWidth98 * field.Scale &&
            point.Y >= panel.Y && point.Y < panel.Y + CalendarPanelHeight98 * field.Scale)
            return false;

        _qdDate96.CalendarOpen = false;
        // Existing QuickDrive window controls can still close or switch the page on this tap.
        if (id?.StartsWith("quick-", StringComparison.Ordinal) == true)
            return false;

        _uiPressedControl = _uiPressActivatedControl = null;
        CancelFreeCameraGesture();
        _shellClickConsumed = true;
        return true;
    }

    private bool HandleQuickDriveDateText98(string text)
    {
        if (!QuickDriveDateOwnsText98) return false;
        EditDatePickerText98(_qdDate96, _quickDriveDateEditor98!, text, ref _quickDriveDatePreviousDigit98);
        return true;
    }

    private static void EditDatePickerText98(DatePicker96 dialog, NativeSettingsEditor editor,
        string text, ref char? previousDigit)
    {
        foreach (char c in text)
        {
            string[] parts = editor.Text.Split('/');
            int segment = QuickDriveDateSegment98(editor, parts);
            if (c is '/' or '-' or '.')
            {
                // 0x6c9a54 routes all three keys through the same segment/notify operation.
                if (segment == 2) continue;
                previousDigit = null;
                ApplyDatePickerText98(dialog, editor);
                SelectQuickDriveDateSegment98(editor, parts, segment + 1);
            }
            else if (char.IsAsciiDigit(c))
                EnterDatePickerDigit98(editor, parts, segment, c, ref previousDigit);
        }
    }

    private static int QuickDriveDateSegment98(NativeSettingsEditor editor, string[] parts)
    {
        if (editor.SelectionStart == 0 && editor.SelectionEnd == editor.ByteLength) return 0;
        if (editor.Cursor <= parts[0].Length) return 0;
        return editor.Cursor <= parts[0].Length + parts[1].Length + 1 ? 1 : 2;
    }

    private static void SelectQuickDriveDateSegment98(NativeSettingsEditor editor, string[] parts, int segment)
    {
        int start = segment switch { 0 => 0, 1 => parts[0].Length + 1, _ => parts[0].Length + parts[1].Length + 2 };
        editor.SetCaret(start);
        editor.SetCaret(start + parts[segment].Length, extend: true);
    }

    private static void RewriteQuickDriveDate98(NativeSettingsEditor editor, string[] parts, int segment, string replacement)
    {
        parts[segment] = replacement;
        for (int i = 0; i < 2; i++)
            if (i != segment && parts[i] == "0") parts[i] = "1";
        editor.Clear();
        editor.InsertText(string.Join("/", parts));
        SelectQuickDriveDateSegment98(editor, parts, segment);
    }

    private static void EnterDatePickerDigit98(NativeSettingsEditor editor, string[] parts, int segment,
        char digit, ref char? previousDigit)
    {
        // IDatePicker 0x6d0424 replaces the first digit's entire segment and extends it for subsequent keys.
        string value = digit.ToString();
        if (previousDigit is { } previous)
        {
            string before = parts[segment];
            if (segment == 2 && before.Length >= 4) before = before[^3..];
            value = before + digit;
            int number = int.Parse(value, CultureInfo.InvariantCulture);
            string pair = string.Concat(previous, digit);
            if (segment == 2)
            {
                if (number is > 250 and < 1000 or > 2200) value = pair;
            }
            else
            {
                int limit = segment == 0 ? 31 : 12;
                if (number > limit)
                    value = int.Parse(pair, CultureInfo.InvariantCulture) <= limit ? pair : digit.ToString();
                else if (value.Length > 2) value = value[^2..];
            }
        }
        previousDigit = digit;
        RewriteQuickDriveDate98(editor, parts, segment, value);
    }

    private bool HandleQuickDriveDateKey98(Keys key, bool control, bool shift)
    {
        if (!QuickDriveDateOwnsText98) return false;
        if (EditDatePickerKey98(_qdDate96, _quickDriveDateEditor98!, key, control, shift,
            ref _quickDriveDatePreviousDigit98))
            _quickDriveDateEditor98 = null;
        return true;
    }

    // True means Enter committed a valid date and the caller can release focus.
    private static bool EditDatePickerKey98(DatePicker96 dialog, NativeSettingsEditor editor,
        Keys key, bool control, bool shift, ref char? previousDigit)
    {
        if (key is Keys.Enter or Keys.KeyPadEnter) return ApplyDatePickerText98(dialog, editor);
        if (key is Keys.Backspace or Keys.Delete)
        {
            previousDigit = null;
            string[] parts = editor.Text.Split('/');
            int segment = QuickDriveDateSegment98(editor, parts);
            RewriteQuickDriveDate98(editor, parts, segment, "0");
            return false;
        }
        var mapped = SettingsEditorDesktopKey(key, control, shift);
        if (mapped.Mapped)
        {
            previousDigit = null;
            editor.ApplySourceKey(mapped.Code, mapped.Flags);
        }
        return false;
    }

    private static bool ApplyDatePickerText98(DatePicker96 dialog, NativeSettingsEditor editor)
    {
        if (!TryReadQuickDriveDate98(editor.Text, out DateTime date)) return false;
        // The keep-open Surveyor field changes the date, independent of its clock.
        dialog.Date = dialog.KeepOpen98 ? date.AddTicks(dialog.Date.TimeOfDay.Ticks) : date;
        dialog.CalendarMonth = date.Month;
        dialog.CalendarYear = date.Year;
        dialog.Changed?.Invoke();
        return true;
    }

    private static bool TryReadQuickDriveDate98(string text, out DateTime date)
    {
        date = default;
        string[] parts = text.Split('/');
        if (parts.Length != 3 ||
            !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int day) ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int month) ||
            !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int year) ||
            year is < 1 or > 4095 || month is < 1 or > 12 ||
            day < 1 || day > DateTime.DaysInMonth(year, month)) return false;

        date = new(year, month, day);
        return true;
    }

    private void ResetQuickDriveDateInput98()
    {
        _quickDriveDateEditor98 = null;
        _quickDriveDatePreviousDigit98 = null;
        _qdDate96.CalendarOpen = false;
    }

    private bool DismissQuickDriveDate98()
    {
        if (!QuickDriveDateAvailable98 || (_quickDriveDateEditor98 is null && !_qdDate96.CalendarOpen))
            return false;
        ResetQuickDriveDateInput98();
        return true;
    }

    private void DrawQuickDriveDate98(float x, float y, float w, float h, float scale)
    {
        DrawDatePicker98(_qdDate96, x, y, w, h, scale,
            QuickDriveDateAvailable98 ? _quickDriveDateEditor98 : null);
    }

    private void DrawQuickDriveDateCaret98(NativeSettingsEditor editor, float x, float y, float scale, float textScale)
    {
        var ui = _ui!;
        if (editor.HasSelection)
        {
            float left = ui.AndroidTextWidth(editor.PrefixAt(editor.SelectionStart), textScale);
            float right = ui.AndroidTextWidth(editor.PrefixAt(editor.SelectionEnd), textScale);
            ui.Rect(x + left, y, right - left, 14 * textScale, new(.3f, .6f, 1, 1));
        }
        else if (NativeSettingsEditor.CaretVisible((float)_shellWall.Elapsed.TotalSeconds))
        {
            float left = ui.AndroidTextWidth(editor.PrefixAt(editor.Cursor), textScale);
            ui.Rect(x + left, y, scale, 14 * textScale, Vector4.One);
        }
    }
}
