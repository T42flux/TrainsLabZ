using System.Text.Json;
using System.Security.Cryptography;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed record UserSessionPublishedRow93(string UserId,ShellSession Session,UserSessionBase93 Base,
    SurveyorAuthoringDocument93 Authoring,UserSessionSaveIdentity93 ContentIdentity);

public sealed class UserSessionLoadPlan93
{
    public UserSessionPublishedRow93 Row {get;}
    public UserNativeEnvelopeResult93 Native {get;}
    internal Surveyor.Native.SurveyorWorldOrigin98? AuthoredWorldOrigin98 => Native.AuthoredWorldOrigin98 ??
        Surveyor.Native.SurveyorWorldOrigin98.ReadEditorTools(Row.Authoring.ToolExtras97f11);
    public string SourceAssetsRoot=>Native.SceneAssetsRoot;
    public string CataloguePath=>UserSessionSourceCoordinator93.CataloguePath(SourceAssetsRoot,Row.Base.RuntimeRouteId,Row.Base.RuntimeSessionId);
    public string? RestorePath {get;}
    public string? RestoreSha256 {get;}
    public UserSessionSaveIdentity93? SavedIdentity {get;}
    private bool retainLegacyFreshDwarfs98;
    public OpenedUserSession93? Opened {get;private set;}
    public UserSessionLaunchContext93? Launch {get;private set;}
    public UserSessionLaunchContext93? RestoreLaunch {get;private set;}
    public IReadOnlySet<string>? TargetKeys {get;private set;}
    public UserScenerySceneBinding93? SceneryBinding {get;private set;}
    public NativeTopologySceneConsumer93? TopologyConsumer93 {get;private set;}
    public SceneAssets PrepareTopologySource93(SceneAssets original) => PrepareTopologySource93(original, null);

    internal SceneAssets PrepareTopologySource93(SceneAssets original, RosworthEditorGeometry97f11? closedGeometry)
    {
        var source = PrepareNativeTopology93(original, closedGeometry);
        if (Native.HighlandScenery98 is { } scenery)
            source = source.WithHighlandSavedScenery98(scenery, Native.OriginalBundle);
        source = source.WithHighlandSavedDriverSource98(Row.Authoring, Native.OriginalBundle);
        if (Native.HighlandJunctionBranches98 is { } branches)
            source.BindHighlandSavedJunctions98(branches);
        return source;
    }

    private SceneAssets PrepareNativeTopology93(SceneAssets original, RosworthEditorGeometry97f11? closedGeometry)
    {
        if(Native.Remaining93 is{}remaining)
        {
            if(Native.Topology93 is{}composedTopology93)
            {
                if(!ReferenceEquals(composedTopology93.Remaining93,remaining)||TopologyConsumer93 is not null)throw new InvalidDataException("Mixed native source requires one exact topology/domain composition.");
                TopologyConsumer93=new(composedTopology93);
                return TopologyConsumer93.Prepare(original, closedGeometry, retainLegacyFreshDwarfs98);
            }
            if(Native.Topology93 is not null||Native.Track93 is not null||Native.TerrainHeight93 is not null||Native.WaterConversion is not null||Native.SceneryConversion is not null)throw new InvalidDataException("Typed train source cannot silently stack with an uncomposed physical domain.");
            var binding=NativeSourceSplineGeometry.RequireCurrentSourceBinding93(original);
            return remaining.PrepareScene93(original,original,binding,Path.Combine(original.AssetsDir,"sounds/scenery",NativeRouteContent111.SceneryFile(original.MapId)),
                retainLegacyFreshDwarfs98);
        }
        if(Native.Topology93 is not{}input)return original;
        if(TopologyConsumer93 is not null)throw new InvalidOperationException("Native topology preparation is single-use.");
        TopologyConsumer93=new(input);return TopologyConsumer93.Prepare(original, closedGeometry);
    }
    private readonly string stateRoot;
    internal UserSessionLoadPlan93(string state,UserSessionPublishedRow93 row,UserNativeEnvelopeResult93 native,string? path,string? sha,UserSessionSaveIdentity93? saved,
        bool retainLegacyFreshDwarfs98 = false)
    {
        stateRoot=state;Row=row;Native=native;RestorePath=path;RestoreSha256=sha;SavedIdentity=saved;
        this.retainLegacyFreshDwarfs98 = retainLegacyFreshDwarfs98;
    }
    public UserScenerySceneBinding93? PrepareSceneryForActualScene(SceneAssets assets)
    {
        Native.WaterConversion?.BindActualSource(assets);
        if(Native.SceneryConversion is null)return null;
        if(SceneryBinding is not null)throw new InvalidOperationException("Edited scenery scene factory is already bound.");
        return SceneryBinding=Native.SceneryConversion.BindActualSceneAssets(assets);
    }
    public void RequireSceneConversionBound(Scene scene)
    {
        if (Native.HighlandScenery98 is { } scenery && !ReferenceEquals(scenery, scene.Assets.AppliedHighlandScenery98))
            throw new InvalidDataException("The actual scene did not adopt the reviewed Highland scenery placements.");
        if(Native.Remaining93 is{}remaining)
        {
            var plan=scene.Assets.NativeRemainingPlan93??throw new InvalidOperationException("Typed native train Scene source was not consumed.");
            if(!ReferenceEquals(plan.Source,remaining.Source)||scene.Consists.Count!=plan.Vehicles.Consists.Count||scene.ViewerSim?.Trains.Sum(t=>t.Vehicles.Count)!=plan.Vehicles.Members.Count)throw new InvalidDataException("Actual Scene did not consume the complete current native fleet.");
            plan.Source.RequireHydration97f11(remaining.Hydration93);
            remaining.Hydration93.RequireNormalFactory93(plan.Vehicles);
            scene.RequireEditedDomainLayerConsumerUi93(plan);
        }
        TopologyConsumer93?.RequirePrepared(scene.Assets);
        if(Native.SceneryConversion is not null)
            (SceneryBinding??throw new InvalidOperationException("Edited-native Scene factory hook is missing.")).RequireSceneConsumer(scene.SurveyorScenery);
    }
    public void RequireNativeSceneConsumed()
    {if(Native.SceneryConversion is not null)(SceneryBinding??throw new InvalidOperationException("No edited scenery scene binding.")).RequireConsumed();Native.WaterConversion?.RequireConsumed();Native.TerrainHeight93?.RequireSceneConsumed();Native.Track93?.RequireSceneConsumed();if(Native.Topology93 is not null)(TopologyConsumer93??throw new InvalidOperationException("Missing current topology Scene consumer.")).RequireScene();}
    public void FinishAfterActualScene(SceneAssets assets,TrainSim? viewer,string stockAchievementPath,CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        var actual=CanonicalSessionTargets93.Capture(assets,viewer,Native);TargetKeys=actual.Targets.Keys.ToHashSet(StringComparer.Ordinal);
        var registry=new UserSessionRegistry93(stateRoot,SourceAssetsRoot,CataloguePath);
        var opened=registry.Open(Row.UserId,TargetKeys);
        UserSessionSaveIdentity93.RequireMatches(Row.ContentIdentity,opened.SaveIdentity);
        if(RestorePath is not null)
        {
            if(UserSessionSourceCoordinator93.HashFile(RestorePath,256*1024*1024)!=RestoreSha256)throw new InvalidDataException("Saved user state changed during loading.");
            UserSessionSaveIdentity93.RequireMatches(SavedIdentity,opened.SaveIdentity);
        }
        var launch=opened.OpenLaunch(SourceAssetsRoot,CataloguePath,stockAchievementPath);
        var restore=RestorePath is null?null:opened.OpenLaunch(SourceAssetsRoot,CataloguePath,stockAchievementPath);
        launch.AttachScenerySoundPlan93(Native.ScenerySoundPlan98);
        launch.AttachWater93(Native.WaterConversion);restore?.AttachWater93(Native.WaterConversion);
        launch.AttachHeight93(Native.TerrainHeight93);restore?.AttachHeight93(Native.TerrainHeight93);
        launch.AttachTrack93(Native.Track93);restore?.AttachTrack93(Native.Track93);
        launch.AttachTopology93(TopologyConsumer93);restore?.AttachTopology93(TopologyConsumer93);
        restore?.AttachScenerySoundPlan93(Native.ScenerySoundPlan98);
        cancel.ThrowIfCancellationRequested();Opened=opened;Launch=launch;RestoreLaunch=restore;
    }
}

/// <summary>The existing Loading worker signals verified content identity before
/// main-thread teardown, then waits without running scene/global asset builders.
/// No native activation or root rule initialization is performed by this barrier.</summary>
public sealed class UserSessionLoadBarrier93
{
    private readonly int ownerThread=Environment.CurrentManagedThreadId;
    private readonly TaskCompletionSource<UserSessionLoadPlan93> ready=new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<bool> committed=new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Task<UserSessionLoadPlan93> Ready=>ready.Task;
    public bool Committed {get;private set;}
    public void PublishPreflight(UserSessionLoadPlan93 plan){if(!ready.TrySetResult(plan))throw new InvalidOperationException("Load preflight already published.");}
    public void WaitForCommit(CancellationToken cancel)=>committed.Task.WaitAsync(cancel).GetAwaiter().GetResult();
    public void CommitOnOwnerThread(){if(Environment.CurrentManagedThreadId!=ownerThread||!ready.Task.IsCompletedSuccessfully||Committed)throw new InvalidOperationException("No unique owner-thread verified load preflight.");Committed=true;committed.SetResult(true);}
    public void Cancel()=>committed.TrySetCanceled();
}

public static class UserSessionSourceCoordinator93
{
    public static bool IsUser(ShellSession? row)=>row?.Id.StartsWith("user-session:",StringComparison.Ordinal)==true;
    public static string Id(string runtimeId)
    {string id=runtimeId.StartsWith("user-session:",StringComparison.Ordinal)?runtimeId[13..]:"";if(!Guid.TryParseExact(id,"N",out var g)||g.ToString("N")!=id)throw new InvalidDataException("Invalid user session runtime identity.");return id;}
    public static string CataloguePath(string assets,string route)=>CataloguePath(assets,route,null);
    internal static string CataloguePath(string assets,string route,string? profile)
        =>Path.Combine(assets,"catalog","m5",NativeRouteContent111.SessionFile(route,profile));
    public static string StateRoot(string? configured)=>Path.GetFullPath(configured??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TrainzLab"));
    public static IReadOnlyList<UserSessionPublishedRow93> Discover(string state,string assets,string route)
    {
        var registry=new UserSessionRegistry93(state,assets,CataloguePath(assets,route));
        var rows=new List<UserSessionPublishedRow93>();
        foreach(string id in registry.PublishedIds())
        {
            try
            {
                var row=ReadPublication(registry,id,false);
                if(row.Session.RouteId==route)rows.Add(row);
            }
            catch(Exception error) when(error is IOException or InvalidDataException or UnauthorizedAccessException
                or JsonException or ArgumentException or InvalidOperationException or KeyNotFoundException or OverflowException)
            {
                DebugLog.Add(DebugSeverity.Warning,"user-sessions","Ignoring invalid publication "+id+": "+error.Message);
            }
        }
        return rows.ToArray();
    }
    public static UserSessionPublishedRow93 ReadForSavedIdentity(string state,string assets,UserSessionSaveIdentity93 saved)
    {var registry=new UserSessionRegistry93(state,assets,CataloguePath(assets,saved.Base.RuntimeRouteId,saved.Base.RuntimeSessionId));var row=ReadPublication(registry,saved.UserId,false);if(row.Session.Id!=saved.RuntimeSessionId)throw new InvalidDataException("Saved runtime user identity differs from its GUID.");return row;}
    internal static string PublishedEditorEnvelope98(string state, string assets, ShellSession requested)
    {
        string id = Id(requested.Id);
        var registry = new UserSessionRegistry93(state, assets, CataloguePath(assets, requested.RouteId, requested.AuthoredProfileId));
        var locator = UserNativeEnvelopeAdmission93.ReadPublishedEditorLocator98(registry, id);
        var source = locator.Base;
        if (requested.RouteId != source.RuntimeRouteId || requested.AuthoredProfileId != source.RuntimeSessionId ||
            requested.SourceIdentity != source.NativeProfileKuid)
            throw new InvalidDataException("The selected session and its published editor locator identify different sources.");
        return locator.Envelope;
    }

    public static UserSessionLoadPlan93 PrepareLoad(string state,string assets,ShellSession requested,string? restorePath,CancellationToken cancel)
        => PrepareLoadFromPublication98(state, assets, requested, restorePath, cancel, null);

    internal static UserSessionLoadPlan93 PrepareLoadFromPublication98(string state,string assets,ShellSession requested,string? restorePath,
        CancellationToken cancel,UserSessionSaveIdentity93? publication,UserNativeEnvelopeResult93? f2Review = null)
    {
        cancel.ThrowIfCancellationRequested();string id=Id(requested.Id);
        var registry=new UserSessionRegistry93(state,assets,CataloguePath(assets,requested.RouteId,requested.AuthoredProfileId));
        var row=ReadPublication(registry,id,true);
        if (publication is not null) UserSessionSaveIdentity93.RequireMatches(publication, row.ContentIdentity);
        if(row.Session.RouteId!=requested.RouteId||row.Session.AuthoredProfileId!=requested.AuthoredProfileId||row.Session.SourceIdentity!=requested.SourceIdentity)
            throw new InvalidDataException("User row changed or does not name its actual native base.");
        UserNativeEnvelopeResult93 native;
        if (restorePath is null && publication is not null && f2Review is not null && f2Review.Base==row.Base &&
            UserNativeEnvelopeAdmission93.RevalidateRosworthF2Review98(assets,registry,id,f2Review))
        {
            native=f2Review;
            Console.WriteLine("loading: Rosworth F2 retains revalidated native topology admission");
        }
        else native=UserNativeEnvelopeAdmission93.AssessPublished(assets,registry,id);
        RequireNative(native);cancel.ThrowIfCancellationRequested();
        // Alternate descriptor contexts are selected explicitly, never mixed with
        // the outer scene. Re-preparation is required if that context has different base bytes.
        ReadActualBase(native.SceneAssetsRoot,row.Base);
        UserSessionSaveIdentity93? saved=null;string? saveSha=null;
        bool retainLegacyFreshDwarfs98 = false;
        if(restorePath is not null)
        {
            byte[] bytes=Read(restorePath,256*1024*1024);saveSha=Hash(bytes);
            saved=ReadSaveIdentity(bytes, out retainLegacyFreshDwarfs98);
            UserSessionSaveIdentity93.RequireMatches(saved,row.ContentIdentity);
        }
        cancel.ThrowIfCancellationRequested();return new(state,row,native,restorePath,saveSha,saved,retainLegacyFreshDwarfs98);
    }
    public static (UserNativeEnvelopeResult93 Native,SurveyorAuthoringDocument93 Authoring,UserSessionBase93 Base) ReviewManualEnvelope(string assets,string envelope)
        => ReviewManualEnvelope(assets, envelope, null);

    internal static (UserNativeEnvelopeResult93 Native,SurveyorAuthoringDocument93 Authoring,UserSessionBase93 Base)
        ReviewManualEnvelope(string assets, string envelope, string? state,string? expectedManifest=null)
    {
        var document=SurveyorAuthoringStore93.OpenPinned98(envelope,expectedManifest);var graph=document.RuleGraph??throw new InvalidDataException("Save needs actual source-rule metadata before publishing Driver content.");
        string path=CataloguePath(assets,graph.RuntimeRouteId,graph.RuntimeSessionId);byte[] catalogue=Read(path,32*1024*1024);
        var cat=JsonSerializer.Deserialize<CompiledSessionCatalog83>(catalogue,CompiledSessionCatalog83.JsonOptions)!;cat.ValidateOrThrow();
        var matches=cat.Sessions.Where(s=>s.SessionId==graph.RuntimeSessionId).ToArray();if(matches.Length!=1)throw new InvalidDataException("Actual source profile is absent or ambiguous.");var entry=matches[0];
        byte[] source=ReadOriginalMember(assets,entry.DataPath,8*1024*1024);using var parsed=JsonDocument.Parse(source);
        var basis=new UserSessionBase93(Hash(catalogue),Hash(source),entry.SourceSha256,entry.Route,entry.SessionId,parsed.RootElement.GetProperty("routeKuid").GetString()!,entry.Kuid);
        var native=UserNativeEnvelopeAdmission93.Assess(assets,basis,envelope,state,expectedManifest);RequireNative(native);ReadActualBase(native.SceneAssetsRoot,basis);return(native,document,basis);
    }
    public static OpenedUserSession93 PublishManualEnvelope(string state,string envelope,UserNativeEnvelopeResult93 native,UserSessionBase93 basis,IReadOnlySet<string> targets)
        => PublishManualEnvelopePinned98(state,envelope,native,basis,targets,null);

    internal static OpenedUserSession93 PublishManualEnvelopePinned98(string state,string envelope,UserNativeEnvelopeResult93 native,
        UserSessionBase93 basis,IReadOnlySet<string> targets,string? expectedManifest)
    {
        RequireNative(native);var inputs=ReadActualBase(native.SceneAssetsRoot,basis);var document=SurveyorAuthoringStore93.OpenPinned98(envelope,expectedManifest);
        var author=new SurveyorAuthoring93(document,false,true);author.BindCompiledRuleMetadata93(inputs.Catalogue,inputs.Source,basis.RuntimeSessionId);
        using var source=JsonDocument.Parse(inputs.Source);string id=Guid.NewGuid().ToString("N");
        var registry=new UserSessionRegistry93(state,native.SceneAssetsRoot,CataloguePath(native.SceneAssetsRoot,basis.RuntimeRouteId,basis.RuntimeSessionId));
        var pair=author.ProjectUserSession93(source.RootElement,"user-sessions/"+id+"/source.json");
        var prepared=UserSessionCatalogue93.Prepare(id,basis,inputs.Catalogue,inputs.Source,author.Snapshot(),pair,registry.PublishedIds().ToHashSet(StringComparer.Ordinal),targets);
        return registry.PublishPinned98(prepared,envelope,targets,expectedManifest);
    }
    public static void ApplyEnvironment(SurveyorAuthoringDocument93 document,EnvironmentClock clock,NativeWorldSettings settings,string runtimeId)
    {
        var value=document.SessionEnvironment??document.RouteEnvironment;if(value is null)return;value.Validate();
        clock.SetTimeOfDay(value.Hours,"user overlay "+runtimeId);clock.SetAuthoredRateIndex(value.RateIndex+1);
        if(value.IsoDate is{}date)clock.SetDate(DateOnly.ParseExact(date,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture));
        if(!settings.SetRate(value.RateIndex))throw new InvalidDataException("Actual world rate owner refused the user environment.");
        settings.SetWeather(value.WeatherKind,value.WeatherMode);
        settings.SetSurveyorPrecipitation97f11(value.Precipitation97f11);
        clock.PublishGameTime(settings);
        ApplyEnvironmentAppearance10(value, settings);
        // Session derailment type; Default (null) keeps the player's Settings choice.
        if(value.DerailLevel is int derail)settings.DerailLevel=derail;
    }

    internal static void ApplyEnvironmentAppearance10(SurveyorAuthoringDocument93 document, NativeWorldSettings settings)
    {
        if ((document.SessionEnvironment ?? document.RouteEnvironment) is not { } value) return;
        value.Validate();
        ApplyEnvironmentAppearance10(value, settings);
    }

    private static void ApplyEnvironmentAppearance10(SurveyorEnvironment93 value, NativeWorldSettings settings)
    {
        settings.LightingKeys97f11 = value.LightingKeys97f11;
        settings.WaterColour97f11 = value.WaterColour97f11;
        settings.SkyAsset97f11 = value.SkyAsset97f11;
        settings.WaterAsset97f11 = value.WaterAsset97f11;
        settings.WindStrength97f11 = value.WindStrength97f11 ?? settings.WindStrength97f11;
        settings.SnowLine97f11 = value.SnowLine97f11 ?? settings.SnowLine97f11;
    }
    public static UserSessionSaveIdentity93? ReadSaveIdentity(string path)=>ReadSaveIdentity(Read(path,256*1024*1024), out _);
    private static UserSessionSaveIdentity93? ReadSaveIdentity(byte[] bytes, out bool retainLegacyFreshDwarfs98)
    {
        using var doc=JsonDocument.Parse(bytes);if(doc.RootElement.GetProperty("schema").GetString()!="trainzlab-session/1")throw new InvalidDataException("Unknown session snapshot schema.");
        // An older Driver continuation pins the exact pre-promotion aliases,
        // document hash, and ordered query slots. Reconstruct its saved scope.
        var root = doc.RootElement;
        retainLegacyFreshDwarfs98 = !(root.TryGetProperty("native", out var native) && native.ValueKind == JsonValueKind.Object &&
            native.TryGetProperty("editedDomains93", out var domains) && domains.ValueKind == JsonValueKind.Object &&
            domains.TryGetProperty("freshDwarfSignals98", out var generation) && generation.ValueKind == JsonValueKind.True);
        return root.TryGetProperty("userSession93",out var value)&&value.ValueKind!=JsonValueKind.Null
            ?value.Deserialize<UserSessionSaveIdentity93>(SessionSnapshotDoc.Json)??throw new InvalidDataException("Missing user save identity."):null;
    }
    public static void RequireNative(UserNativeEnvelopeResult93 result)
    {if(!result.CanPrepareDriverSource)throw new NotSupportedException("Native edits retained; Driver conversion is still required: "+string.Join("; ",result.Differences.Select(d=>d.Domain+" / "+d.Member+": "+d.Reason)));}
    private static UserSessionPublishedRow93 ReadPublication(UserSessionRegistry93 registry,string id,bool allHashes)
    {
        string root=registry.RequirePublicationDirectory93(id);
        byte[] manifestBytes=Read(Path.Combine(root,"manifest.json"),64*1024);using var doc=JsonDocument.Parse(manifestBytes);var manifest=doc.RootElement;
        if(manifest.GetProperty("Schema").GetString()!="trainslabz-user-session-registry/1"||manifest.GetProperty("Owner").GetString()!="TrainzLab.Build93.UserSessions"||manifest.GetProperty("UserId").GetString()!=id)throw new InvalidDataException("Foreign publication metadata.");
        var hashes=manifest.GetProperty("Files").EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.GetString()!,StringComparer.Ordinal);
        string[] expected={"source.json","catalogue.json","navigation.json","authoring.json","base.json","projection-entry.json","editor-context.json"};
        if(!hashes.Keys.ToHashSet().SetEquals(expected))throw new InvalidDataException("Wrong user publication member set.");
        byte[] FileMember(string name){byte[] bytes=Read(Path.Combine(root,name),name=="catalogue.json"?32*1024*1024:8*1024*1024);if(Hash(bytes)!=hashes[name])throw new InvalidDataException("User publication hash changed: "+name);return bytes;}
        var basis=JsonSerializer.Deserialize(FileMember("base.json"),UserSessionRegistry93.BaseContract98)??throw new InvalidDataException("Missing base profile.");
        if(basis!=manifest.GetProperty("Base").Deserialize(UserSessionRegistry93.BaseContract98))throw new InvalidDataException("Base metadata differs.");
        var author=SurveyorAuthoring93.Decode(FileMember("authoring.json"));
        if (allHashes)
            foreach (string name in expected)
                if (name is not ("base.json" or "authoring.json")) _ = FileMember(name);
        string runtime="user-session:"+id;
        var identity=new UserSessionSaveIdentity93(1,id,runtime,hashes["authoring.json"],hashes["source.json"],hashes["catalogue.json"],hashes["navigation.json"],Hash(manifestBytes),basis);
        return DescribePublication98(identity, author);
    }

    internal static UserSessionPublishedRow93 DescribePublication98(UserSessionSaveIdentity93 identity, SurveyorAuthoringDocument93 author)
    {
        var basis = identity.Base;
        var row = new ShellSession
        {
            Id = identity.RuntimeSessionId, RouteId = basis.RuntimeRouteId, AuthoredProfileId = basis.RuntimeSessionId,
            SourceIdentity = basis.NativeProfileKuid, Name = author.SessionProperties.Name,
            BrowserOrigin98 = BrowserAssetOrigin98.Local,
            Description = author.SessionProperties.Description, Kind = "user-overlay93", State = "published",
            RuleCount = author.Rules.Length, RulesDetail = "Immutable user version; native/source validation runs during Loading."
        };
        return new(identity.UserId, row, basis, author, identity);
    }
    private static (byte[] Catalogue,byte[] Source) ReadActualBase(string assets,UserSessionBase93 basis)
    {
        byte[] cat=ReadOriginalMember(assets,"catalog/m5/"+NativeRouteContent111.SessionFile(basis.RuntimeRouteId,basis.RuntimeSessionId),32*1024*1024);
        var catalogue=JsonSerializer.Deserialize<CompiledSessionCatalog83>(cat,CompiledSessionCatalog83.JsonOptions)!;catalogue.ValidateOrThrow();
        var entries=catalogue.Sessions.Where(s=>s.SessionId==basis.RuntimeSessionId).ToArray();if(entries.Length!=1||entries[0].Route!=basis.RuntimeRouteId||entries[0].SourceSha256!=basis.SourceSha256)throw new InvalidDataException("Selected physical source profile differs.");
        byte[] data=ReadOriginalMember(assets,entries[0].DataPath,8*1024*1024);
        if(Hash(cat)!=basis.CatalogueSha256||Hash(data)!=basis.DataSha256)throw new InvalidDataException("Reviewed scene context has different original catalogue/source bytes; explicitly re-prepare this user version for that context.");return(cat,data);
    }
    private static byte[] ReadOriginalMember(string root,string relative,int limit)
    {if(relative.Contains(':')||relative.Contains('\\')||relative.Contains(".tzarc",StringComparison.OrdinalIgnoreCase)||relative.Split('/').Any(p=>p is "" or "." or ".."))throw new InvalidDataException("Unsafe original source path.");return Read(Path.Combine(root,relative),limit);}
    private static byte[] Read(string path,int maximum)
    {UserSessionRegistry93.NoLinks(path);using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);if(file.Length>maximum)throw new InvalidDataException("Bounded user metadata extent exceeded.");byte[] bytes=new byte[checked((int)file.Length)];file.ReadExactly(bytes);return bytes;}
    public static string HashFile(string path,int maximum)=>Hash(Read(path,maximum));
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
