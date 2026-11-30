using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>SETTINGS-1: the original driver settings page's "Saved Settings"
/// list. Each entry is one named settings file under
/// <c>state-dir/UserData/settings/settings-library</c>; Load applies its preference fields,
/// Save writes the current preferences and Delete removes it after the
/// original <c>$drvr_settings_warn_delete</c> confirmation.
///
/// The original page only exposes Load/Save/Delete and its tooltips talk about
/// a selected settings file; no recovered string covers a name prompt. Save
/// therefore creates the next free "Settings N" file, and the UI states that
/// this is the port's adaptation.</summary>
public static class ShellSettingsLibrary
{
    public const string FolderName = "settings-library";

    public static string RootFor(string? stateDir) => PlayerDataLayout98.Settings(stateDir);

    public static string DirectoryFor(string? stateDir) =>
        Path.Combine(RootFor(stateDir), FolderName);

    /// <summary>File names (without .json) currently in the library, newest
    /// first so a just-saved file is always visible in the fixed four-row list.
    /// A missing folder is an empty library, never an error.</summary>
    public static IReadOnlyList<string> List(string? stateDir)
    {
        string directory = DirectoryFor(stateDir);
        try
        {
            return Directory.EnumerateFiles(directory, "*.json")
                .Where(path => !string.IsNullOrEmpty(Path.GetFileNameWithoutExtension(path)))
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .ThenBy(Path.GetFileNameWithoutExtension, StringComparer.OrdinalIgnoreCase)
                .Select(path => Path.GetFileNameWithoutExtension(path)!)
                .ToArray();
        }
        catch(DirectoryNotFoundException){return Array.Empty<string>();}
    }

    /// <summary>Rejects names that cannot be a single settings file. The UI never
    /// invents one, but Load/Delete still validate before touching disk.</summary>
    public static bool IsValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) &&
        name.Length <= 60 &&
        name == Path.GetFileName(name) &&
        name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
        name is not "." and not "..";

    public static string PathFor(string? stateDir, string name)
    {
        if (!IsValidName(name))
            throw new ArgumentException("Invalid settings name", nameof(name));
        return Path.Combine(DirectoryFor(stateDir), name + ".json");
    }

    public static ShellSettings? Load(string? stateDir, string name, out string? error)
    {
        error = null;
        if (!IsValidName(name))
        {
            error = "Invalid settings name.";
            return null;
        }
        string path = PathFor(stateDir, name);
        if (!File.Exists(path))
        {
            error = "Settings file is missing.";
            return null;
        }
        try
        {
            string json = File.ReadAllText(path);
            var loaded = ShellSettings.ReadSettingsDocument98(json);
            if (loaded is null)
                error = "Settings file is empty.";
            return loaded;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            error = "Settings file is unreadable.";
            return null;
        }
    }

    /// <summary>Writes the preference fields of the current settings under a
    /// library name. The last menu position is not part of a settings profile.</summary>
    public static void Save(string? stateDir, string name, ShellSettings settings)
    {
        if (!IsValidName(name))
            throw new ArgumentException("Invalid settings name", nameof(name));
        string directory = DirectoryFor(stateDir);
        Directory.CreateDirectory(directory);
        var copy = new ShellSettings
        {
            Schema = settings.Schema,
            UnitMode = settings.UnitMode,
            MetricUnits = settings.MetricUnits,
            DerailMode = settings.DerailMode,
            FieldOfView = settings.FieldOfView,
            HudScale = settings.HudScale,
            AutoPauseOnFocusLoss = settings.AutoPauseOnFocusLoss,
            VSync = settings.VSync,
            SoundVolume = settings.SoundVolume,
            Sound3D = settings.Sound3D,
            ResolutionScaling = settings.ResolutionScaling,
            SwapFreeCameraMouseButtons = settings.SwapFreeCameraMouseButtons,
            FreeCameraKeyboardFly = settings.FreeCameraKeyboardFly,
            LastRouteId = null,
            LastSessionId = null,
        };
        copy.CopyPreferencesFrom(settings);
        copy.Normalise();
        string path = PathFor(stateDir, name);
        ShellSettings.ReplaceSettingsDocument98(path, JsonSerializer.Serialize(copy,
            new JsonSerializerOptions { WriteIndented = true }));
    }

    public static bool Delete(string? stateDir, string name)
    {
        if (!IsValidName(name))
            return false;
        string path = PathFor(stateDir, name);
        if (!File.Exists(path))
            return false;
        File.Delete(path);
        return true;
    }

    /// <summary>The next free "Settings N" name, mirroring the original page's
    /// unnamed Save with a visible sequence instead of an unrecovered prompt.</summary>
    public static string NextName(string? stateDir)
    {
        var existing = new HashSet<string>(List(stateDir), StringComparer.OrdinalIgnoreCase);
        for (int index = 1; index < 1000; index++)
        {
            string candidate = "Settings " + index.ToString(
                System.Globalization.CultureInfo.InvariantCulture);
            if (!existing.Contains(candidate))
                return candidate;
        }
        return "Settings " + Guid.NewGuid().ToString("N")[..8];
    }
}
