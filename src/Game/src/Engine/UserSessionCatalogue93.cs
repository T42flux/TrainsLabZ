using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

/// <summary>Actual selected ORIGINAL inputs must supply these identities. User IDs
/// are overlay identities, never substitute native KUIDs.</summary>
public sealed record UserSessionBase93(string CatalogueSha256, string DataSha256,
    string SourceSha256, string RuntimeRouteId, string RuntimeSessionId,
    string NativeRouteKuid, string NativeProfileKuid);

/// <summary>Detached, validated preparation only. No native profile/object-loader
/// admission is asserted. Private byte buffers cannot change after validation.</summary>
public sealed class PreparedUserSession93
{
    private readonly byte[] source, catalogue, navigation;
    public string UserId { get; }
    public string RuntimeSessionId => "user-session:" + UserId;
    public string DataPath => "user-sessions/" + UserId + "/source.json";
    public string SourceDataSha256 { get; }
    public string CatalogueSha256 { get; }
    public UserSessionBase93 Base { get; }
    public bool NativeDriverAdmitted => false;
    internal PreparedUserSession93(string id, byte[] data, byte[] catalog,
        SessionNavigationDocument93 markers, UserSessionBase93 basis)
    {
        UserId=id;source=(byte[])data.Clone();catalogue=(byte[])catalog.Clone();Base=basis;
        SourceDataSha256=SurveyorAuthoring93.Hash(source);CatalogueSha256=SurveyorAuthoring93.Hash(catalogue);
        navigation=System.Text.Encoding.UTF8.GetBytes(markers.Write());
    }
    public byte[] SourceBytes() => (byte[])source.Clone();
    public byte[] CatalogueBytes() => (byte[])catalogue.Clone();
    public SessionNavigationDocument93 Navigation() => SessionNavigationDocument93.Read(
        System.Text.Encoding.UTF8.GetString(navigation),Base.RuntimeRouteId,RuntimeSessionId);
    public void RequireUnchangedBase(byte[] actualCatalogue,byte[] actualSource)
    {
        if(SurveyorAuthoring93.Hash(actualCatalogue)!=Base.CatalogueSha256||
            SurveyorAuthoring93.Hash(actualSource)!=Base.DataSha256)
            throw new InvalidDataException("User-session preparation belongs to different selected original bytes; re-prepare through admission.");
    }
}

public static class UserSessionCatalogue93
{
    public static PreparedUserSession93 Prepare(string userId, UserSessionBase93 basis,
        byte[] actualCatalogue, byte[] actualSource, SurveyorAuthoringDocument93 document,
        SurveyorUserSessionProjection93 pair, IReadOnlySet<string> existingUserIds,
        IReadOnlySet<string> currentCanonicalTargets)
    {
        if(!Guid.TryParseExact(userId,"N",out var id)||id.ToString("N")!=userId||existingUserIds.Contains(userId))
            throw new InvalidDataException("Choose a unique stable lowercase user session ID; replacement requires explicit lifecycle ownership.");
        if(actualCatalogue.Length>32*1024*1024||actualSource.Length>8*1024*1024||pair.SourceBytes.Length>8*1024*1024)
            throw new InvalidDataException("Bounded user-session input exceeded.");
        if(SurveyorAuthoring93.Hash(actualCatalogue)!=basis.CatalogueSha256||SurveyorAuthoring93.Hash(actualSource)!=basis.DataSha256)
            throw new InvalidDataException("Selected original catalogue/source hashes differ.");
        var original=JsonSerializer.Deserialize<CompiledSessionCatalog83>(actualCatalogue,CompiledSessionCatalog83.JsonOptions)
            ??throw new InvalidDataException("Missing actual compiled catalogue.");
        original.ValidateOrThrow();
        if(original.Sessions.Select(s=>s.SessionId).Distinct(StringComparer.Ordinal).Count()!=original.Sessions.Count)
            throw new InvalidDataException("Ambiguous original session IDs.");
        var entry=original.Sessions.SingleOrDefault(s=>s.SessionId==basis.RuntimeSessionId)
            ??throw new InvalidDataException("Selected original profile is absent.");
        using var source=JsonDocument.Parse(actualSource);
        if(source.RootElement.GetProperty("schema").GetString()!="original-authored-session/1"||
            source.RootElement.GetProperty("id").GetString()!=basis.RuntimeSessionId||
            BaseKuid(source.RootElement.GetProperty("kuid").GetString())!=BaseKuid(basis.NativeProfileKuid)||
            BaseKuid(source.RootElement.GetProperty("routeKuid").GetString())!=BaseKuid(basis.NativeRouteKuid))
            throw new InvalidDataException("Original source sidecar route/profile identity differs.");
        if(entry.Route!=basis.RuntimeRouteId||entry.SourceSha256!=basis.SourceSha256||entry.DataSha256!=basis.DataSha256||
            BaseKuid(entry.Kuid)!=BaseKuid(basis.NativeProfileKuid)||entry.RouteKuid is not null&&BaseKuid(entry.RouteKuid)!=BaseKuid(basis.NativeRouteKuid)||
            BaseKuid(document.RouteId)!=BaseKuid(basis.NativeRouteKuid)||BaseKuid(document.SessionId)!=BaseKuid(basis.NativeProfileKuid))
            throw new InvalidDataException("User overlay has foreign original route/profile/source lineage.");
        if(document.RuleGraph is null)throw new InvalidDataException("Unadmitted authoring preview has no rule graph.");
        string dataPath="user-sessions/"+userId+"/source.json";
        if(pair.CompiledEntry.GetProperty("dataPath").GetString()!=dataPath||
            pair.CompiledEntry.GetProperty("pendingUserDataAdmission").GetBoolean()||
            pair.CompiledEntry.GetProperty("dataSha256").GetString()!=SurveyorAuthoring93.Hash(pair.SourceBytes))
            throw new InvalidDataException("Detached projection is not its exact paired user-only data destination.");
        // Rebuild admission from real original bytes. A serialized editor graph,
        // copied source checksum, or preview flag cannot act as an admission token.
        var author=new SurveyorAuthoring93(document,false,true);
        author.BindCompiledRuleMetadata93(actualCatalogue,actualSource,basis.RuntimeSessionId);
        var expected=author.ProjectUserSession93(source.RootElement,dataPath);
        if(!expected.SourceBytes.AsSpan().SequenceEqual(pair.SourceBytes)||
            !JsonNode.DeepEquals(JsonNode.Parse(expected.CompiledEntry.GetRawText()),JsonNode.Parse(pair.CompiledEntry.GetRawText())))
            throw new InvalidDataException("Source/descriptor pair differs from re-admitted authoring projection.");
        var markers=SurveyorNavigationBridge93.Project(author.Snapshot(),currentCanonicalTargets);
        string runtimeId="user-session:"+userId;
        if(original.Sessions.Any(s=>s.SessionId==runtimeId))throw new InvalidDataException("User runtime identity collides with an installed session.");
        string prefix="session:"+basis.RuntimeSessionId+":rule:";
        var rebound=markers.Points.Select(p=>p with{ObjectiveId="session:"+runtimeId+":rule:"+p.ObjectiveId[prefix.Length..]}).ToArray();
        var navigation=new SessionNavigationDocument93(1,basis.RuntimeRouteId,runtimeId,rebound);navigation.Validate(basis.RuntimeRouteId,runtimeId);
        var overlay=JsonNode.Parse(pair.CompiledEntry.GetRawText())!.AsObject();
        overlay["sessionId"]=runtimeId;overlay["portUserIdentity93"]=userId;
        overlay["originalRuntimeSessionId93"]=basis.RuntimeSessionId;
        overlay["nativeDriverAdmitted93"]=false;HashNode(overlay);
        var candidate=JsonNode.Parse(actualCatalogue)!.AsObject();
        candidate["sessions"]!.AsArray().Add(overlay);
        candidate["portUserCatalogue93"]=true;
        candidate["originalCatalogueSha25693"]=basis.CatalogueSha256;
        var rows=candidate["sessions"]!.AsArray();var coverage=candidate["coverage"]!.AsObject();
        int Sum(string field)=>rows.Sum(s=>s![field]!.GetValue<int>());
        coverage["sessionCount"]=rows.Count;coverage["ruleCount"]=Sum("ruleCount");
        coverage["declaredRuleCount"]=Sum("ruleCount");coverage["compiledRules"]=Sum("compiledRules");coverage["blockedRules"]=Sum("blockedRules");
        coverage["routeCount"]=rows.Select(s=>s!["route"]!.GetValue<string>()).Distinct().Count();
        coverage["sessionsFullyCompiled"]=rows.Count(s=>s!["blockedRules"]!.GetValue<int>()==0);
        HashNode(coverage);HashNode(candidate);
        byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(candidate);
        // Existing loader validation is mandatory, not replaced by our hashes.
        JsonSerializer.Deserialize<CompiledSessionCatalog83>(bytes,CompiledSessionCatalog83.JsonOptions)!.ValidateOrThrow();
        return new(userId,pair.SourceBytes,bytes,navigation,basis);
    }

    private static void HashNode(JsonObject node)
    {node.Remove("contentSha256");node["contentSha256"]=SurveyorAuthoring93.Hash(JsonSerializer.SerializeToUtf8Bytes(node));}
    private static string BaseKuid(string? text)
    {
        if(string.IsNullOrWhiteSpace(text))throw new InvalidDataException("Missing original KUID.");
        string value=text.Trim();
        if(value.StartsWith("<kuid2:",StringComparison.Ordinal)&&value.EndsWith('>'))value=value[7..^1];
        else if(value.StartsWith("<kuid:",StringComparison.Ordinal)&&value.EndsWith('>'))value=value[6..^1];
        var pieces=value.Split(':');
        if(pieces.Length is not(2 or 3)||!int.TryParse(pieces[0],NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int user)||
            !uint.TryParse(pieces[1],NumberStyles.None,CultureInfo.InvariantCulture,out uint content)||
            pieces.Length==3&&!uint.TryParse(pieces[2],NumberStyles.None,CultureInfo.InvariantCulture,out _))
            throw new InvalidDataException("Invalid original KUID.");
        return user.ToString(CultureInfo.InvariantCulture)+":"+content.ToString(CultureInfo.InvariantCulture);
    }
}
