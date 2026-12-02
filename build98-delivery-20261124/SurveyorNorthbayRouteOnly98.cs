using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

internal static class SurveyorNorthbayRouteOnly98
{
    internal const string Map = "northbay-county-ts10";
    internal const string Runtime = "route-editor-northbay-county-ts10";
    internal const string WorkingIdentity = "970000:829045";
    internal const string Descriptor = "surveyor/route-only.json";
    internal const string Context = "route-only";
    internal const string EvidenceSha = "5807f5b19e72844a79d2e1a8a2dbec69e0c38193f4507260c92f27e66e40fffb";
    internal const string PointsSha = "2ac325465a9a830212030ee05cf1fff8ce288649ade8ee3e449e186b4cfda775";
    internal static readonly SurveyorNativeKuid NativeMap = new(829045, 44700u | (1u << 25));
    internal static readonly SurveyorNativeKuid WorkingSession = new(829045, 970000);

    internal static bool Matches(ShellSession session) => session.RouteId == Map && session.Id == Runtime &&
        session.SourceIdentity == WorkingIdentity && session.RouteQuickDrive115 && session.AuthoredProfileId is null;

    internal static bool Matches(SurveyorAuthoringDocument93? document) => document is not null &&
        document.RouteId == NativeMap.ToString() && document.SessionId == WorkingSession.ToString() &&
        document.SourceSha256 == EvidenceSha;

    internal static ShellSession Create() => new()
    {
        RouteId = Map, Id = Runtime, SourceIdentity = WorkingIdentity, Name = "Northbay County",
        State = "playable", Kind = "route-editor", RouteQuickDrive115 = true
    };
}
