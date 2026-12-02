#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text;

namespace TrainzLab.Engine;

internal static class NorthbayRouteEditorResume98
{
    private static string Marker(bool sessionScope, string? map)
    {
        if (sessionScope) return "northbay-first-save-editor98";
        if (map is null || map == SurveyorNorthbayRouteOnly98.Map) return "northbay-route-editor98";
        if (map.Length is 0 or > 128 || !map.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-'))
            throw new InvalidDataException("Invalid map identifier for the editor locator.");
        return "classic-route-editor98-" + map;
    }
    private const string SaveNameFormat = "yyyyMMdd-HHmmss-fffffff";

    internal static (string Path, string ManifestSha256)? Read(string? stateDirectory, bool sessionScope = false, string? map = null)
    {
        string root = Path.Combine(PlayerDataLayout98.LocalRoutes(stateDirectory), "surveyor");
        string marker = Path.Combine(root, Marker(sessionScope, map));
        UserSessionRegistry93.NoLinks(marker);
        if (!File.Exists(marker)) return null;
        if (new FileInfo(marker).Length > 128) throw new InvalidDataException("The editor locator is too large.");
        string[] values = File.ReadAllLines(marker);
        if (values.Length != 2 || !IsSaveName(values[0]) || !IsHash(values[1]))
            throw new InvalidDataException("The editor locator has an invalid save name or manifest.");
        return (Resolve(stateDirectory, new(values[0], values[1])), values[1]);
    }

    internal static string Resolve(string? stateDirectory, RouteOnlyPlaytestSave98 identity)
    {
        if (!IsSaveName(identity.Folder) || !IsHash(identity.ManifestSha256))
            throw new InvalidDataException("The edited route checkpoint has an invalid envelope name or manifest.");
        string root = Path.Combine(PlayerDataLayout98.LocalRoutes(stateDirectory), "surveyor");
        string folder = Path.Combine(root, identity.Folder);
        UserSessionRegistry93.NoLinks(folder);
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("The edited route checkpoint is no longer installed.");
        return folder;
    }

    internal static void Write(string root, string folder, string manifest, bool sessionScope = false, string? map = null)
    {
        var name = Path.GetFileName(folder);
        if (!IsSaveName(name) || !IsHash(manifest) ||
            Path.GetFullPath(folder) != Path.GetFullPath(Path.Combine(root, name)))
            throw new InvalidDataException("The editor save is outside the normal local route directory.");
        string markerName = Marker(sessionScope, map);
        string marker = Path.Combine(root, markerName);
        string temporary = Path.Combine(root, markerName + "." + Guid.NewGuid().ToString("N"));
        UserSessionRegistry93.NoLinks(folder);
        UserSessionRegistry93.NoLinks(marker);
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(Encoding.ASCII.GetBytes(name + "\n" + manifest + "\n"));
                stream.Flush(true);
            }
            File.Move(temporary, marker, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static bool IsSaveName(string name) =>
        DateTime.TryParseExact(name, SaveNameFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) &&
        parsed.ToString(SaveNameFormat, CultureInfo.InvariantCulture) == name;

    private static bool IsHash(string? value) => value is { Length: 64 } &&
        value.All(character => (character >= '0' && character <= '9') || (character >= 'a' && character <= 'f'));
}
#endif
