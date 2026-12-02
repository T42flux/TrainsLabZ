#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Assets;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal static class ClassicLocalRules98
{
    private const string MessagePopup = "-18:1263:0";
    private static readonly JsonSerializerOptions Json = CompiledSessionCatalog83.JsonOptions;

    internal static string RuntimeId(string localId) => "classic-local-rules-" + localId;

    internal static bool Matches(SurveyorAuthoringDocument93 document)
    {
        if (document.RuleGraph is not { } graph) return document.Rules.Length == 0;
        return document.ClassicLocalSessionId98 is { } id && Guid.TryParseExact(id, "N", out _) &&
            graph.RuntimeSessionId == RuntimeId(id) &&
            graph.Nodes.All(node => node.UserAdded && node.TemplateIndex == -1 && node.GlobalRule98 == MessagePopup);
    }

    internal static (SurveyorRuleGraph93 Graph, IReadOnlySet<string> Available) Bind(SceneAssets assets,
        SurveyorAuthoringDocument93 document)
    {
        var configured = Environment.GetEnvironmentVariable(GslHost.CompiledSessionsCatalogVariable);
        string path = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(assets.AssetsDir, "catalog", "m5", NativeRouteContent111.SessionFile(assets.MapId, null))
            : configured;
        var info = new FileInfo(path);
        if (!info.Exists || info.Length > 32 * 1024 * 1024)
            throw new InvalidDataException("The installed stock rule catalogue is unavailable for this Classic session.");
        byte[] bytes = File.ReadAllBytes(path);
        var catalogue = JsonSerializer.Deserialize<CompiledSessionCatalog83>(bytes, Json)
            ?? throw new InvalidDataException("The installed stock rule catalogue is empty.");
        catalogue.ValidateOrThrow();
        return Validate(catalogue, document, assets.MapId, SurveyorAuthoring93.Hash(bytes));
    }

    private static (SurveyorRuleGraph93 Graph, IReadOnlySet<string> Available) Validate(CompiledSessionCatalog83 catalogue,
        SurveyorAuthoringDocument93 document, string map, string catalogueSha)
    {
        if (document.ClassicLocalSessionId98 is not { } id || !Guid.TryParseExact(id, "N", out _) || !Matches(document))
            throw new InvalidDataException("The rule graph does not belong to this Classic local session or contains an unsupported rule.");
        var identity = new { id, map, document.RouteId, document.SessionId, document.SourceSha256 };
        string source = SurveyorAuthoring93.Hash(JsonSerializer.SerializeToUtf8Bytes(identity, Json));
        var empty = new CompiledSessionEntry83
        {
            SessionId = RuntimeId(id), Route = map, RouteKuid = document.RouteId,
            SourceSha256 = document.SourceSha256, DataSha256 = source, ContentSha256 = source,
        };
        var baseline = JsonSerializer.SerializeToElement(empty, Json);
        var available = new HashSet<string>(StringComparer.Ordinal);
        var template = SurveyorGlobalRuleTemplates98.Descriptor(MessagePopup);
        if (template.Deserialize<CompiledSessionRuleDescriptor83>(Json) is { ProgramKey: { } key } rule &&
            catalogue.ProgramMap.TryGetValue(key, out var program) && program.ContentSha256 == rule.ProgramSha256 &&
            program.LibrarySha256 == rule.LibrarySha256 && program.ScriptClass == rule.ScriptClass &&
            program.UnsupportedCodes.Count == 0)
            available.Add(MessagePopup);

        if (document.RuleGraph is not { } graph)
            return (new(empty.SessionId, catalogueSha, baseline, [], map), available);
        if (graph.RuntimeRouteId != map ||
            !JsonNode.DeepEquals(JsonNode.Parse(graph.OriginalEntry.GetRawText()), JsonNode.Parse(baseline.GetRawText())))
            throw new InvalidDataException("The local rule graph differs from its empty map and session source.");
        SurveyorGlobalRuleTemplates98.RequireSaved(graph, available);
        SurveyorAuthoring93.ValidateSourceRules(document, document with { RuleGraph = null, Rules = [] });
        if (graph.Nodes.Any(node => node.Children.Length != 0 &&
                !SurveyorRuleStructure93.AcceptsChildren(graph, node.RuntimeIndex)))
            throw new InvalidDataException("The selected local rule does not accept child rules.");
        return (graph, available);
    }

    internal static CompiledSessionCatalog83 Attach(CompiledSessionCatalog83 source, SurveyorAuthoringDocument93 document,
        string map, RouteOnlyPlaytestSave98 save)
    {
        if (save.LocalSessionId98 != document.ClassicLocalSessionId98 || save.ManifestSha256.Length != 64 ||
            !save.ManifestSha256.All(Uri.IsHexDigit))
            throw new InvalidDataException("Local rules require their exact saved session envelope.");
        var (graph, _) = Validate(source, document, map, source.ContentSha256);
        if (source.SessionMap.ContainsKey(graph.RuntimeSessionId))
            throw new InvalidDataException("Local rules are already registered for this session.");
        if (document.Rules.Any(rule => new SurveyorMessagePopup98(rule.Instance).Mode != 0) ||
            string.IsNullOrWhiteSpace(document.MessagePopupText98))
            throw new InvalidDataException("Select session text and enter a message in every local Message Popup before driving.");
        var entry = JsonNode.Parse(SurveyorRuleStructure93.ProjectEntry(document).GetRawText())!.AsObject();
        entry["dataSha256"] = save.ManifestSha256;
        entry.Remove("pendingUserDataAdmission");
        entry.Remove("contentSha256");
        string hash = SurveyorAuthoring93.Hash(JsonSerializer.SerializeToUtf8Bytes(entry, Json));
        entry["contentSha256"] = hash;
        var local = entry.Deserialize<CompiledSessionEntry83>(Json)!;
        var coverage = JsonSerializer.SerializeToNode(source.Coverage, Json)!.AsObject();
        coverage["sessionCount"] = source.Sessions.Count + 1;
        coverage["declaredRuleCount"] = source.Coverage.DeclaredRuleCount + local.RuleCount;
        coverage["ruleCount"] = source.Coverage.RuleCount + local.RuleCount;
        coverage["compiledRules"] = source.Coverage.CompiledRules + local.CompiledRules;
        coverage["sessionsFullyCompiled"] = source.Coverage.SessionsFullyCompiled + 1;
        coverage["contentSha256"] = CombinedHash(source.Coverage.ContentSha256);
        var runtime = new CompiledSessionCatalog83
        {
            Schema = source.Schema, Source = source.Source, Programs = source.Programs, BlockedPrograms = source.BlockedPrograms,
            Sessions = [..source.Sessions, local], Coverage = coverage.Deserialize<CompiledSessionCoverage83>(Json)!,
            ContentSha256 = CombinedHash(source.ContentSha256),
        };
        runtime.ValidateOrThrow();
        return runtime;

        string CombinedHash(string upstream) => SurveyorAuthoring93.Hash(JsonSerializer.SerializeToUtf8Bytes(
            new { upstream, local = hash }, Json));
    }
}

public sealed partial class SurveyorAuthoring93
{
    private SurveyorRuleGraph93? _emptyClassicLocalGraph98;

    internal void BindClassicLocalRules98(SceneAssets assets)
    {
        Permit(SurveyorScope93.Session);
        var (graph, available) = ClassicLocalRules98.Bind(assets, _document);
        _globalRulePrograms98 = available;
        if (_document.RuleGraph is null) _emptyClassicLocalGraph98 = graph;
        else ObserveRuleAdmission93(graph);
    }
}
#endif
