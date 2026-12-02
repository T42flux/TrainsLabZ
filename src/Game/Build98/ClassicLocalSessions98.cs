#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

internal sealed record ClassicLocalSession98(string Map, string SourceSha256, string Name, string Description,
    RouteOnlyPlaytestSave98 Save)
{
    internal const string Kind = "classic-local-session";
    private const string Prefix = Kind + ":";

    internal ShellSession Row() => new()
    {
        Id = Prefix + Save.LocalSessionId98, RouteId = Map, Name = Name, Description = Description,
        SourceIdentity = SourceSha256, Kind = Kind, State = "playable", BrowserOrigin98 = BrowserAssetOrigin98.Local
    };

    internal static bool IsLocal(ShellSession? session) => session?.Kind == Kind;

    internal static string Id(ShellSession session)
    {
        if (!IsLocal(session) || !session.Id.StartsWith(Prefix, StringComparison.Ordinal))
            throw new InvalidDataException("The selected row is not a local Classic session.");
        string id = session.Id[Prefix.Length..];
        RequireId(id);
        return id;
    }

    internal static void RequireId(string? id)
    {
        if (!Guid.TryParseExact(id, "N", out var guid) || guid.ToString("N") != id)
            throw new InvalidDataException("The local Classic session ID is invalid.");
    }

    private static string Root(string? state, string map)
    {
        if (map.Length is 0 or > 128 || !map.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-'))
            throw new InvalidDataException("The local Classic session route ID is invalid.");
        return Path.Combine(PlayerDataLayout98.LocalRoutes(state), "surveyor", "classic-sessions", map);
    }

    internal static IReadOnlyList<ShellSession> Discover(string? state, ClassicRouteEditorSource98 source)
    {
        string root = Root(state, source.Map);
        UserSessionRegistry93.NoLinks(root);
        if (!Directory.Exists(root)) return [];
        var rows = new List<ShellSession>();
        foreach (string path in Directory.EnumerateFiles(root, "*.json"))
        {
            try { rows.Add(Read(state, source, Path.GetFileNameWithoutExtension(path)).Row()); }
            catch (Exception error) when (PreparedLocalVehicleStore98.DataError(error))
            { DebugLog.Add(DebugSeverity.Warning, "classic-session", error.Message); }
        }
        return rows.OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.Id, StringComparer.Ordinal).ToArray();
    }

    internal static ClassicLocalSession98 Read(string? state, ClassicRouteEditorSource98 source, string id)
    {
        RequireId(id);
        string path = Path.Combine(Root(state, source.Map), id + ".json");
        UserSessionRegistry93.NoLinks(path);
        using var json = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(path, 64 * 1024));
        var locator = json.RootElement;
        if (locator.GetProperty("schema").GetString() != Kind + "/1" ||
            locator.GetProperty("map").GetString() != source.Map ||
            locator.GetProperty("sourceSha256").GetString() != source.EvidenceSha)
            throw new InvalidDataException("The local session belongs to a different Classic route source.");
        var save = new RouteOnlyPlaytestSave98(locator.GetProperty("folder").GetString() ?? "",
            locator.GetProperty("manifestSha256").GetString() ?? "", id);
        _ = NorthbayRouteEditorResume98.Resolve(state, save);
        return new(source.Map, source.EvidenceSha, locator.GetProperty("name").GetString() ?? "",
            locator.GetProperty("description").GetString() ?? "", save);
    }

    internal static void Publish(string? state, ClassicRouteEditorSource98 source, string envelope,
        RouteOnlyPlaytestSave98 save, SurveyorAuthoringDocument93 document)
    {
        string id = save.LocalSessionId98!;
        RequireId(id);
        if (!source.Matches(document) || document.ClassicLocalSessionId98 != id ||
            !string.Equals(NorthbayRouteEditorResume98.Resolve(state, save), Path.GetFullPath(envelope), StringComparison.Ordinal))
            throw new InvalidDataException("The local session publication differs from the saved Classic editor document.");
        string root = Root(state, source.Map);
        string path = Path.Combine(root, id + ".json");
        UserSessionRegistry93.NoLinks(path);
        Directory.CreateDirectory(root);
        string temporary = Path.Combine(root, "." + Guid.NewGuid().ToString("N"));
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, new { schema = Kind + "/1", map = source.Map, sourceSha256 = source.EvidenceSha,
                    folder = save.Folder, manifestSha256 = save.ManifestSha256, name = document.SessionProperties.Name,
                    description = document.SessionProperties.Description });
                stream.Flush(true);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    internal static void Retire(string? state, ClassicRouteEditorSource98 source, string id)
    {
        _ = Read(state, source, id);
        string root = Root(state, source.Map);
        string from = Path.Combine(root, id + ".json");
        string to = Path.Combine(root, "deleted-" + id + "-" + Guid.NewGuid().ToString("N") + ".retired");
        File.Move(from, to);
    }
}
#endif
