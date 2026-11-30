using System.Globalization;

namespace TrainzLab.Engine;

/// <summary>Text recovered from the original Saved Sessions page.
///
/// Reference authority (opened for SAVEDLG-REF-1):
/// <list type="bullet">
/// <item><c>Menus/Saved-Sessions/Screenshot_2026-10-20-19-36-52-321...jpg</c> and
/// <c>...19-36-55-219...jpg</c>: no header row; a row is name, route, then
/// <c>17:50, 02/10/2026</c> with <c>00:11:26</c> stacked beneath; the selected
/// row is blue; labels <c>Delete Session</c> / <c>Back to Menu</c> /
/// <c>Resume Session</c>.</item>
/// <item><c>Menus/Saved-Sessions/Screenshot_2026-10-20-19-36-58-872...jpg</c>:
/// one-line delete prompt <c>Delete saved session 'game-state-snapshot'?</c>,
/// no-entry icon, round check/X, X close and no title.</item>
/// <item><c>Driver/Save-Session/Screenshot_2026-10-20-19-39-11-016...jpg</c>:
/// <c>Save Driver Session</c> title, editable prefilled name
/// <c>Free Dive - 20-10-2026, 20.39</c>, round check/X, X close.</item>
/// </list>
/// The earlier UI-TEXT-1 values came from the English string table (which does
/// not describe this mobile page) and were reverted to the frames here.</summary>
internal static class BrowserSessionsText
{
    // Saved Sessions frame labels.
    internal const string Back = "Back to Menu";
    internal const string Resume = "Resume Session";
    internal const string DeleteSession = "Delete Session";

    // Generic browser delete action (Routes/Sessions pages use Delete Route /
    // Delete Session); the Saved Sessions page uses DeleteSession above.
    internal const string Delete = "Delete";
    // Mobile Session-Selection frames use these labels, unlike the desktop table.
    internal const string Load = "Drive Session";
    internal const string Routes = "Back to Routes";
    internal const string SessionsTitle = "SESSIONS";

    // $svyr_menu_warn_delete_saved_session_x
    internal const string DeletePromptFormat = "Delete saved session '{0}'?";

    // $drvr_save_title
    internal const string SaveDriverSessionTitle = "Save Driver Session";
    // $drvr_save_name = "$(SESSION) - $(DATE)"; the reference date cell
    // "Free Dive - 20-10-2026, 20.39" fixes DATE to dd-MM-yyyy, HH.mm.
    internal const string SaveNameFormat = "{0} - {1}";
    internal const string SaveNameDateFormat = "dd-MM-yyyy, HH.mm";

    // $drvr_default_session_name. The reference row's name is
    // "game-state-snapshot"; unnamed/legacy fixed slots keep that display name
    // while their on-disk identity stays quick.json.
    internal const string DefaultSaveName = "game-state-snapshot";

    // Frame: "17:50, 02/10/2026" (24-hour time, comma, day/month/year).
    internal const string TimeFormat = "HH:mm, dd/MM/yyyy";

    internal static string FormatSavedTime(DateTime value)
        => (value.Kind == DateTimeKind.Utc ? value.ToLocalTime() : value).ToString(TimeFormat, CultureInfo.InvariantCulture);

    internal static string FormatPlayed(TimeSpan value)
        // $(HOURS) is the total count, not TimeSpan's modulo-24 "hh".
        => $"{(long)value.TotalHours:00}:{value.Minutes:00}:{value.Seconds:00}";

    internal static string DeletePrompt(string name)
        => string.Format(CultureInfo.InvariantCulture, DeletePromptFormat, name);

    internal static string DefaultSaveNameFor(string sessionName, DateTime now)
        => string.Format(CultureInfo.InvariantCulture, SaveNameFormat,
            sessionName, now.ToString(SaveNameDateFormat, CultureInfo.InvariantCulture));
}
