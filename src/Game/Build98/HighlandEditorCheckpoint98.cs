#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

internal static class HighlandEditorCheckpoint98
{
    internal const string DriverUnavailable = "The original Driver Setup program is unavailable.";
    private const string Marker = "highland-steaming-chips-editor98";
    private const string SaveNameFormat = "yyyyMMdd-HHmmss-fffffff";

    internal static bool Matches(ShellSession? session) =>
        session is { State: "unavailable", SourceIdentity: HighlandProfile4Placement98.ProfileKuid } &&
        HighlandProfile4Session98.Matches(session.RouteId, session.AuthoredProfileId ?? "");

    internal static bool Matches(SurveyorAuthoringDocument93? document) =>
        document is { RouteId: HighlandProfile4Placement98.RouteKuid, SessionId: HighlandProfile4Placement98.ProfileKuid,
            SourceSha256: HighlandProfile4Placement98.ProfileSha, RuleGraph: null };

    internal static (string Path, string ManifestSha256)? Read(string? stateDirectory)
    {
        string root = Root(stateDirectory);
        string marker = Path.Combine(root, Marker);
        UserSessionRegistry93.NoLinks(marker);
        if (Directory.Exists(marker))
            throw new InvalidDataException("The Highland editor checkpoint locator is a directory.");
        if (!File.Exists(marker)) return null;
        if (new FileInfo(marker).Length > 128) throw new InvalidDataException("The Highland editor checkpoint locator is too large.");
        string[] fields = File.ReadAllLines(marker);
        if (fields.Length != 2 || !IsSaveName(fields[0]) || !IsHash(fields[1]))
            throw new InvalidDataException("The Highland editor checkpoint locator is invalid.");
        string folder = Path.Combine(root, fields[0]);
        UserSessionRegistry93.NoLinks(folder);
        return (folder, fields[1]);
    }

    internal static void Write(string? stateDirectory, string folder, string manifest, bool retry)
    {
        string root = Root(stateDirectory);
        string name = Path.GetFileName(folder);
        if (!IsSaveName(name) || !IsHash(manifest) ||
            !string.Equals(Path.GetFullPath(folder), Path.Combine(root, name), StringComparison.Ordinal))
            throw new InvalidDataException("The Highland editor checkpoint must be in the active local route directory.");
        string marker = Path.Combine(root, Marker);
        string temporary = marker + "." + Guid.NewGuid().ToString("N");
        UserSessionRegistry93.NoLinks(folder);
        if (Read(stateDirectory) is { } previous &&
            !Matches(SurveyorAuthoringStore93.OpenPinned98(previous.Path, previous.ManifestSha256)))
            throw new InvalidDataException("The previous Highland editor checkpoint identifies a different document.");
        if (retry && !Matches(SurveyorAuthoringStore93.OpenPinned98(folder, manifest)))
            throw new InvalidDataException("The pending Highland editor checkpoint identifies a different document.");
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

    private static string Root(string? stateDirectory) =>
        Path.GetFullPath(Path.Combine(PlayerDataLayout98.LocalRoutes(stateDirectory), "surveyor"));

    private static bool IsSaveName(string name) =>
        DateTime.TryParseExact(name, SaveNameFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) &&
        parsed.ToString(SaveNameFormat, CultureInfo.InvariantCulture) == name;

    private static bool IsHash(string value) => value.Length == 64 &&
        value.All(character => character is >= '0' and <= '9' or >= 'a' and <= 'f');
}
#endif
