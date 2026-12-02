#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

internal sealed record ClassicRouteEditorSource98(string Map, string RouteKuid, string Name,
    string RuntimeId, string WorkingIdentity, string EvidenceSha)
{
    internal const string Kind = "route-editor";
    internal const string Context = "route-only";
    internal const string Descriptor = "surveyor/route-only.json";

    internal static ClassicRouteEditorSource98 Read(string map, JsonElement manifest, JsonElement descriptor)
    {
        if (descriptor.GetProperty("schema").GetString() != "trainslabz-surveyor-content/1" ||
            descriptor.GetProperty("mapId").GetString() != map || !descriptor.GetProperty("routeOnly98").GetBoolean() ||
            manifest.GetProperty("id").GetString() != map || !manifest.GetProperty("routePreparationOnly98").GetBoolean())
            throw new InvalidDataException("The map-only editor descriptor differs from the registered Classic route.");
        string routeKuid = manifest.GetProperty("sourceRoute").GetProperty("kuid").GetString() ?? "";
        var identity = routeKuid.Split(':');
        if (identity.Length != 3 || !uint.TryParse(identity[1], out uint content))
            throw new InvalidDataException("The map-only editor lacks an exact route KUID.");
        string working = "970000:" + content;
        string runtime = "route-editor-" + map;
        var profiles = descriptor.GetProperty("profiles");
        if (profiles.GetArrayLength() != 1 || profiles[0].GetProperty("sourceIdentity").GetString() != working ||
            profiles[0].GetProperty("runtimeSessionId").GetString() != runtime)
            throw new InvalidDataException("The map-only working layers differ from the registered Classic route.");
        string hash = profiles[0].GetProperty("profileSha256").GetString() ?? "";
        if (hash.Length != 64 || hash.Any(c => !Uri.IsHexDigit(c)))
            throw new InvalidDataException("The map-only editor has an invalid source hash.");
        return new(map, routeKuid, manifest.GetProperty("name").GetString() ?? map, runtime, working, hash);
    }

    internal ShellSession Create() => new()
    {
        RouteId = Map, Id = RuntimeId, SourceIdentity = WorkingIdentity, Name = Name,
        State = "playable", Kind = Kind, RouteQuickDrive115 = true
    };

    internal bool Matches(ShellSession session) => session.RouteId == Map && session.Id == RuntimeId &&
        session.SourceIdentity == WorkingIdentity && session.Kind == Kind && session.RouteQuickDrive115 &&
        session.AuthoredProfileId is null;

    internal bool Matches(SurveyorAuthoringDocument93? document) =>
        Matches(document, RouteKuid, WorkingIdentity + ":0", EvidenceSha);

    internal static bool Matches(SurveyorAuthoringDocument93? document, string route, string working, string evidence) =>
        document is not null && document.RouteId == route && document.SessionId == working &&
        document.SourceSha256 == evidence && ClassicLocalRules98.Matches(document) &&
        document.ProfileJunctions98 is not { Length: > 0 };
}
#endif
