using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.EditorIntegration;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.ManagedS1;
#endif

namespace TrainzLab.Engine;

public sealed record UserNativeDifference93(string Member,string Domain,string Reason,string? OriginalSha256=null,string? UserSha256=null);
public sealed class UserNativeEnvelopeResult93
{
    public bool CanUseOriginalPhysicalPopulation=>Differences.Count==0;
    public UserSceneryPoseConversion93? SceneryConversion {get;}
    public UserWaterConversion93? WaterConversion {get;}
    public UserTerrainHeightConsumer93? TerrainHeight93 {get;}
    public UserTrackSourceInput93? Track93 {get;}
    public UserNativeTopologyInput93? Topology93 {get;}
    public NativeRemainingSourceInput93? Remaining93 {get;}
    public UserLayerMetadata93? LayerMetadata93 {get;}
    public bool CanPrepareDriverSource=>CanUseOriginalPhysicalPopulation||LayerMetadata93 is{OnlyMetadataChanges:true}||SceneryConversion is not null||HighlandScenery98 is not null||WaterConversion is not null||TerrainHeight93 is not null||Track93 is not null||Topology93 is not null||Remaining93 is not null;
    public UserSessionBase93 Base { get; }
    public string PackagedAssetsRoot { get; }
    public string SceneAssetsRoot { get; }
    public string OriginalBundle { get; }
    public string UserNativeDirectory { get; }
    public string? DescriptorSha256 { get; }
    public string? CompleteOriginalFingerprint { get; }
    public string? CompleteUserFingerprint { get; }
    public IReadOnlyDictionary<string,string> OriginalMembers { get; }
    public IReadOnlyList<UserNativeDifference93> Differences { get; }
    internal string? RosworthF2Manifest98 { get; init; }
    internal SurveyorWorldOrigin98? AuthoredWorldOrigin98 { get; init; }
    internal IReadOnlyDictionary<uint,sbyte>? HighlandJunctionBranches98 { get; init; }
    internal HighlandSavedScenery98? HighlandScenery98 { get; init; }
    internal UserScenerySoundPosePlan93? ScenerySoundPlan98 => SceneryConversion?.SoundPlan ?? HighlandScenery98?.SoundPlan;
    internal UserNativeEnvelopeResult93(UserSessionBase93 basis,string assets,string scene,string original,string user,
        string? descriptor,string? originalFingerprint,string? userFingerprint,Dictionary<string,string> members,List<UserNativeDifference93> differences,UserSceneryPoseConversion93? conversion=null,UserWaterConversion93? water=null,UserTerrainHeightConsumer93? height=null,UserTrackSourceInput93? track=null,UserLayerMetadata93? layerMetadata=null,UserNativeTopologyInput93? topology=null,NativeRemainingSourceInput93? remaining=null)
    {Base=basis;PackagedAssetsRoot=assets;SceneAssetsRoot=scene;OriginalBundle=original;UserNativeDirectory=user;DescriptorSha256=descriptor;
        CompleteOriginalFingerprint=originalFingerprint;CompleteUserFingerprint=userFingerprint;
        OriginalMembers=new ReadOnlyDictionary<string,string>(members);Differences=differences.AsReadOnly();SceneryConversion=conversion;WaterConversion=water;TerrainHeight93=height;Track93=track;LayerMetadata93=layerMetadata;Topology93=topology;Remaining93=remaining;}
}

/// <summary>Rules/metadata-only supported subset. All native members, including
/// opaque/extension bytes, must equal the freshly reviewed packaged originals.
/// This reader never serializes replacement native data or converts edited geometry.</summary>
public static class UserNativeEnvelopeAdmission93
{
    private const string Construction="port/surveyor-board-construction-v1.bin";
    /// <summary>Bounded discovery bridge before registry.Open has its real target
    /// snapshot. This validates locator ownership/hashes and native equivalence;
    /// it does NOT replace registry.Open's current compiled/source re-admission.</summary>
    public static UserNativeEnvelopeResult93 AssessPublished(string packagedAssetsRoot,UserSessionRegistry93 registry,string userId)
    {
        var locator = ReadPublishedEditorLocator98(registry, userId);
        return Assess(packagedAssetsRoot, locator.Base, locator.Envelope, locator.State);
    }

    internal static (UserSessionBase93 Base, string Envelope, string State) ReadPublishedEditorLocator98(
        UserSessionRegistry93 registry, string userId)
    {
        if(!Guid.TryParseExact(userId,"N",out var guid)||guid.ToString("N")!=userId)throw new InvalidDataException("Invalid published user identity.");
        using var ownership=JsonDocument.Parse(Read(Member(registry.Root,"registry93.json"),4096));
        if(ownership.RootElement.GetProperty("Schema").GetString()!="trainslabz-user-session-registry/1"||ownership.RootElement.GetProperty("Owner").GetString()!="TrainzLab.Build93.UserSessions")throw new InvalidDataException("Foreign registry discovery owner.");
        string directory=Member(registry.Root,"user-sessions/"+userId);
        using var manifest=JsonDocument.Parse(Read(Member(directory,"manifest.json"),64*1024));var m=manifest.RootElement;
        if(m.GetProperty("Schema").GetString()!="trainslabz-user-session-registry/1"||m.GetProperty("Owner").GetString()!="TrainzLab.Build93.UserSessions"||m.GetProperty("UserId").GetString()!=userId)throw new InvalidDataException("Foreign user publication discovery identity.");
        byte[] baseBytes=Read(Member(directory,"base.json"),64*1024),contextBytes=Read(Member(directory,"editor-context.json"),64*1024);
        if(Hash(baseBytes)!=m.GetProperty("Files").GetProperty("base.json").GetString()||Hash(contextBytes)!=m.GetProperty("Files").GetProperty("editor-context.json").GetString())throw new InvalidDataException("User discovery locator hashes differ.");
        var basis=JsonSerializer.Deserialize<UserSessionBase93>(baseBytes)??throw new InvalidDataException("No base source locator.");
        if(basis!=m.GetProperty("Base").Deserialize<UserSessionBase93>())throw new InvalidDataException("Publication/base locator differs.");
        using var context=JsonDocument.Parse(contextBytes);string envelope=PlayerDataLayout98.Relocate(registry.State,Path.GetFullPath(context.RootElement.GetProperty("Path").GetString()??""));
        string state=registry.State;
        if(!UserSessionRegistry93.Within(state,envelope)||UserSessionRegistry93.Within(registry.Root,envelope)||
            Hash(Read(Member(envelope,"surveyor93.json"),8*1024*1024))!=context.RootElement.GetProperty("ManifestSha256").GetString())throw new InvalidDataException("Editor locator escaped user state or changed its envelope.");
        return (basis, envelope, state);
    }
    public static UserNativeEnvelopeResult93 Assess(string packagedAssetsRoot,UserSessionBase93 basis,string editorEnvelope)
        => Assess(packagedAssetsRoot, basis, editorEnvelope, null);

    internal static UserNativeEnvelopeResult93 Assess(string packagedAssetsRoot, UserSessionBase93 basis,
        string editorEnvelope, string? state, string? expectedManifest=null)
    {
        string assets=Path.TrimEndingDirectorySeparator(Path.GetFullPath(packagedAssetsRoot)),scene=assets,originalPath="",userPath="";
        string? descriptorSha=null,originalFingerprint=null,userFingerprint=null;
        var members=new Dictionary<string,string>(StringComparer.Ordinal);var differences=new List<UserNativeDifference93>();
        UserSceneryPoseConversion93? conversion=null;
        UserWaterConversion93? water=null;
        UserTerrainHeightConsumer93? height=null;
        UserTrackSourceInput93? track=null;
        UserNativeTopologyInput93? topology=null;
        NativeRemainingSourceInput93? remaining=null;
        UserLayerMetadata93? layerMetadata=null;
        SurveyorWorldOrigin98? physicalWorldOrigin = null;
        bool reusableRosworthF298=false;
        IReadOnlyDictionary<uint,sbyte>? highlandBranches = null;
        HighlandSavedScenery98? highlandScenery = null;
        bool admittedHighlandScenery = false;
        try
        {
            string descriptor=Member(assets,"maps/"+basis.RuntimeRouteId+"/"+NativeRouteContent111.EditorDescriptor97f11(basis.RuntimeRouteId,basis.RuntimeSessionId));
            byte[] descriptorBytes=Read(descriptor,8*1024*1024);descriptorSha=Hash(descriptorBytes);
            using var document=JsonDocument.Parse(descriptorBytes);var root=document.RootElement;
            if(root.GetProperty("schema").GetString()!="trainslabz-surveyor-content/1"||root.GetProperty("mapId").GetString()!=basis.RuntimeRouteId)
                throw new InvalidDataException("Packaged descriptor does not identify the selected base route.");
            var profiles=root.GetProperty("profiles").EnumerateArray().Where(p=>SameBase(p.GetProperty("sourceIdentity").GetString(),basis.NativeProfileKuid)).ToArray();
            if(profiles.Length!=1||profiles[0].GetProperty("profileSha256").GetString()!=basis.SourceSha256)
                throw new InvalidDataException("No unique packaged native profile with the verified original source hash.");
            Dictionary<string,string> pins;
            using (new LoadTiming("editor packaged source pins"))
                pins = VerifyPackagedPins98(assets, root.GetProperty("files"));
            if(root.TryGetProperty("sceneAssetsRoot",out var context))
            {scene=Member(assets,context.GetString()??"");if(!pins.ContainsKey(Member(scene,"manifest.json")))throw new InvalidDataException("Separate source scene context is not pinned.");}
            originalPath=Member(assets,profiles[0].GetProperty("bundle").GetString()??"");
            var original=ReadNativeMembers(originalPath);
            if(original.ContainsKey(Construction))throw new InvalidDataException("A construction handoff is not a packaged original bundle.");
            foreach(var file in original)
            {
                string sha=Hash(file.Value);members.Add(file.Key,sha);
                if(!pins.TryGetValue(Member(originalPath,file.Key),out string? expected)||expected!=sha)
                    throw new InvalidDataException("Complete original native member set contains an unpinned/changed file: "+file.Key);
            }
            var native=LoadCodec(original);var encoded=native.EncodeFiles();
            if(!Equal(original,encoded))throw new InvalidDataException("Original codec roundtrip is not byte-identical; no equivalence is assumed.");
            if(!SameBase(native.RouteId.ToString(),basis.NativeRouteKuid)||!SameBase(native.SessionId.ToString(),basis.NativeProfileKuid)||members["session/profile.dat"]!=basis.SourceSha256)
                throw new InvalidDataException("Actual native map/profile identity or profile.dat source hash differs from the selected base.");
            originalFingerprint=CompleteFingerprint(original,members);
            if(!SurveyorAuthoringStore93.IsEnvelope(editorEnvelope))throw new InvalidDataException("Driver subset needs an actual saved authoring/native envelope.");
            var (authored, verifiedNativeDirectory, user, userHashes) =
                SurveyorAuthoringStore93.OpenDriverEnvelope04(editorEnvelope,ReadNativeMembers,expectedManifest);
            if(!SameBase(authored.RouteId,basis.NativeRouteKuid)||!SameBase(authored.SessionId,basis.NativeProfileKuid)||authored.SourceSha256!=basis.SourceSha256)
                throw new InvalidDataException("Editor envelope belongs to a foreign base route/profile/source.");
#if TRAINZLAB_SURVEYOR_90S1
            if (authored.StockJunctionMoves98 is { Length:>0 } moves)
            {
                SurveyorS1Source.ValidateStockJunctionMoves98(moves.Where(move=>!move.Session),false,
                    original["route/mapfile.obs"],user["route/mapfile.obs"]);
                SurveyorS1Source.ValidateStockJunctionMoves98(moves.Where(move=>move.Session),true,
                    original["session/profile.obs"],user["session/profile.obs"]);
            }
            if (authored.StockJunctionRetirements98 is { Length:>0 } retirements)
                SurveyorJunctionColdValidation28.ValidateDirectStockRetirements98(retirements,
                    original["route/mapfile.obs"],original["session/profile.obs"],
                    user["route/mapfile.obs"],user["session/profile.obs"]);
#endif
            if (authored.HighlandJunctions98 is not null)
            {
                if (basis.RuntimeRouteId != HighlandProfile4Placement98.Map ||
                    !original["route/mapfile.trk"].AsSpan().SequenceEqual(user["route/mapfile.trk"]) ||
                    !original["session/profile.trk"].AsSpan().SequenceEqual(user["session/profile.trk"]))
                    throw new InvalidDataException("Saved Highland junction directions need their exact original track banks.");
                string mapSource = Member(scene, "maps/" + basis.RuntimeRouteId);
                var journal = new SurveyorAuthoring93(authored, allowRoute: false, allowSession: false);
                var junctions = new SurveyorHighlandJunctionBank98(original["route/mapfile.trk"], mapSource, journal);
                highlandBranches = junctions.EffectiveBranches(SurveyorScope93.Session);
            }
            userPath = verifiedNativeDirectory;
            userFingerprint=CompleteFingerprint(user,userHashes);
            bool originalBoardHandoff=false;bool blank97f1=basis.RuntimeRouteId==NativeRouteContent111.NewRoute97f1;
            var raw=user.Where(p=>p.Key!=Construction).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
            IReadOnlyDictionary<string,byte[]> physicalOriginal=original;
            bool createdBookmarks=SurveyorNativeBookmarks98.AdmitNew(original,raw,blank97f1);
            int expectedNativeCount=original.Count+(createdBookmarks?1:0);
            bool admittedBookmarks=createdBookmarks, admittedWorldOrigin = false;
            if(raw.Count==expectedNativeCount&&original.Keys.All(raw.ContainsKey))
            {
                const string bookmarkMember=SurveyorNativeBookmarks98.File;
                if(createdBookmarks||original.TryGetValue(bookmarkMember,out var originalBookmarks)&&
                    !originalBookmarks.AsSpan().SequenceEqual(raw[bookmarkMember]))
                {
                    if(!createdBookmarks)SurveyorNativeBookmarks98.ValidateEdit(original[bookmarkMember],raw[bookmarkMember]);
                    physicalOriginal=new Dictionary<string,byte[]>(original,StringComparer.Ordinal)
                        { [bookmarkMember]=raw[bookmarkMember] };
                    admittedBookmarks=true;
                }
                const string originMember = "route/config.chump";
                if (!original[originMember].AsSpan().SequenceEqual(raw[originMember]) &&
                    SurveyorWorldOrigin98.ReadEditorTools(authored.ToolExtras97f11) is { } worldOrigin &&
                    new SurveyorNativeConfig(original[originMember]).EncodeWorldOrigin98(worldOrigin).AsSpan().SequenceEqual(raw[originMember]))
                {
                    physicalOriginal = new Dictionary<string, byte[]>(physicalOriginal, StringComparer.Ordinal)
                        { [originMember] = raw[originMember] };
                    physicalWorldOrigin = new SurveyorNativeConfig(raw[originMember]).ReadWorldOrigin98();
                    admittedWorldOrigin = true;
                }
                bool fullLayers93=false;
                try{layerMetadata=UserLayerMetadata93.Prepare(physicalOriginal,raw);}catch(NotSupportedException){fullLayers93=true;}
                physicalOriginal=layerMetadata?.PhysicalComparison(physicalOriginal,raw)??physicalOriginal;
                var changed=physicalOriginal.Where(p=>!p.Value.AsSpan().SequenceEqual(raw[p.Key])).Select(p=>p.Key).ToArray();
                var remainingMembers93=new HashSet<string>(new[]{"route/mapfile.obs","session/profile.obs","route/mapfile.trk","session/profile.trk","route/mapfile.lyr","session/profile.lyr","route/mapfile.trc","session/profile.dat"},StringComparer.Ordinal);
                bool changedGround=changed.Contains("route/mapfile.gnd");
                if(changedGround && !user.ContainsKey(Construction))
                    throw new NotSupportedException("Edited ground requires its actual saved board checkpoint.");
                if(changedGround && !blank97f1 && changed.All(k=>k is "route/mapfile.gnd" or "route/mapfile.obs"))
                {
                    try{water=UserWaterConversion93.Prepare(scene,basis.RuntimeRouteId,original["route/mapfile.gnd"],raw["route/mapfile.gnd"]);}
                    catch(NotSupportedException)
                    {
                        try{height=new UserTerrainHeightConsumer93(scene,basis.RuntimeRouteId,new UserTerrainHeightProof93(original["route/mapfile.gnd"],raw["route/mapfile.gnd"],original["route/mapfile.trk"]));}
                        catch(NotSupportedException){} // Board, paint, or mixed ground edits use the complete source below.
                    }
                }
                if(blank97f1 || changedGround && water is null && height is null)
                    remainingMembers93.Add("route/mapfile.gnd");
                if (!fullLayers93 && changed.Contains(HighlandSavedScenery98.RouteMember) &&
                    changed.All(member => member is HighlandSavedScenery98.RouteMember or "route/mapfile.gnd") &&
                    (!changedGround || water is not null || height is not null) &&
                    HighlandProfile4Session98.Matches(basis.RuntimeRouteId, basis.RuntimeSessionId) &&
                    basis.NativeRouteKuid == HighlandProfile4Placement98.RouteKuid &&
                    basis.NativeProfileKuid == HighlandProfile4Placement98.ProfileKuid &&
                    basis.SourceSha256 == HighlandProfile4Placement98.ProfileSha)
                    highlandScenery = HighlandSavedScenery98.Prepare(scene, pins, physicalOriginal, raw);
                else if((fullLayers93||changed.Any(k=>remainingMembers93.Contains(k)))&&changed.All(remainingMembers93.Contains))
                {
                    var trainAuthority93=authored.TrainAuthoring93;
                    var donorHashes=(trainAuthority93?.Constructions??Array.Empty<Surveyor.TrainAuthoring.NativeTrainConstruction93>()).Where(c=>c.Composition is not null).SelectMany(c=>c.Composition!.Members).Select(k=>k.SourceSha256).ToHashSet(StringComparer.Ordinal);
                    var donors = Surveyor.TrainAuthoring.LocalClass47Stock98.Installed(scene, basis.RuntimeRouteId,
                        state, donorHashes);
                    VerifySharedTrainStockPins98(assets, donors, pins);
                    remaining=new NativeRemainingSourceInput93(scene,basis.RuntimeRouteId,original,user,pins,trainAuthority93,donors,state,assets,authored.ProfileJunctions98,authored.StockJunctionMoves98);
                    topology=new UserNativeTopologyInput93(scene,basis.RuntimeRouteId,original,user,pins,remaining);
                    reusableRosworthF298=expectedManifest is not null && basis.RuntimeRouteId==NativeRouteContent111.Rosworth &&
                        string.Equals(scene,assets,StringComparison.Ordinal) && !changedGround && donors.Count==0;
                }
                if(remaining is null&&changed.SequenceEqual(new[]{"route/mapfile.trk"}))
                {
                    if(!user.ContainsKey(Construction))throw new NotSupportedException("Edited track requires its actual saved board checkpoint.");
                    try{track=new UserTrackSourceInput93(scene,basis.RuntimeRouteId,new UserTrackKnotProof93(original["route/mapfile.trk"],raw["route/mapfile.trk"],original["route/mapfile.gnd"]),pins);}
                    catch(NotSupportedException){topology=new UserNativeTopologyInput93(scene,basis.RuntimeRouteId,original,user,pins);}
                }
                if(track is null&&topology is null&&changed.Any(k=>k is "route/mapfile.trk" or "session/profile.trk" or "session/profile.obs")&&changed.All(k=>k is "route/mapfile.trk" or "session/profile.trk" or "route/mapfile.obs" or "session/profile.obs"))
                {
                    if(!user.ContainsKey(Construction))throw new NotSupportedException("Edited topology requires its actual saved board checkpoint.");
                    topology=new UserNativeTopologyInput93(scene,basis.RuntimeRouteId,original,user,pins);
                }
                if(highlandScenery is null&&remaining is null&&changed.Contains("route/mapfile.obs")&&changed.All(k=>k is "route/mapfile.gnd" or "route/mapfile.obs"))
                    conversion=UserSceneryPoseConversion93.Prepare(assets,scene,basis.RuntimeRouteId,root,pins,physicalOriginal,raw,water,height);
            }
            if(user.TryGetValue(Construction,out var companion))
            {
#if TRAINZLAB_SURVEYOR_90S1
                if(user.Count!=expectedNativeCount+1||raw.Count!=expectedNativeCount||original.Keys.Any(k=>!raw.ContainsKey(k))||
                    physicalOriginal.Any(p=>p.Key!="route/mapfile.gnd"&&p.Key!="route/mapfile.obs"&&!(p.Key=="route/mapfile.trk"&&track is not null)&&!(remaining is not null&&p.Key is "route/mapfile.trc" or "session/profile.dat" or "route/mapfile.lyr" or "session/profile.lyr")&&!(topology is not null&&p.Key is "route/mapfile.trk" or "session/profile.trk" or "route/mapfile.obs" or "session/profile.obs")&&!p.Value.AsSpan().SequenceEqual(raw[p.Key]))||
                    !Equal(physicalOriginal,raw)&&water is null&&conversion is null&&highlandScenery is null&&height is null&&track is null&&topology is null&&remaining is null)
                    throw new NotSupportedException("Board handoff needs unchanged native content or a concrete separately consumed native conversion.");
                layerMetadata?.RequireNative(raw);
                topology?.RequireNative93(user);
                remaining?.RequireCurrentNative93(user);
                if(!blank97f1)RequireOriginalBoardHandoff93(assets,scene,originalPath,basis,pins,original,user,companion,water,height,track,topology);
                originalBoardHandoff=true;
#else
                throw new NotSupportedException("Board handoff requires the original Surveyor board decoder.");
#endif
            }
            foreach(string key in original.Keys.Union(user.Keys,StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal))
            {
                if(key==Construction&&originalBoardHandoff||key==SurveyorNativeBookmarks98.File&&admittedBookmarks||
                    key=="route/config.chump"&&admittedWorldOrigin)continue;
                bool hasOriginal=original.TryGetValue(key,out var a),hasUser=user.TryGetValue(key,out var b);
                if(hasOriginal&&hasUser&&a!.AsSpan().SequenceEqual(b))continue;
                differences.Add(new(key,Domain(key),!hasOriginal?"Additional native member":!hasUser?"Missing native member":"Native bytes changed",
                    hasOriginal?members[key]:null,hasUser?Hash(b!):null));
            }
            admittedHighlandScenery = highlandScenery is not null &&
                differences.All(row => row.Member == HighlandSavedScenery98.RouteMember ||
                    (row.Member == "route/mapfile.gnd" && (water is not null || height is not null)) ||
                    layerMetadata?.CurrentSha256.ContainsKey(row.Member) == true);
            if ((authored.HighlandEndpoints98 is not null || authored.HighlandRoster98 is not null) &&
                (basis.RuntimeRouteId != HighlandProfile4Placement98.Map || conversion is not null || water is not null ||
                 height is not null || track is not null || topology is not null || remaining is not null ||
                 (differences.Count != 0 && !admittedHighlandScenery && layerMetadata is not { OnlyMetadataChanges: true })))
                throw new NotSupportedException("Saved Highland journals require unchanged physical route and profile members.");
            // With no recorded differences and no admitted bookmark edit, raw contains
            // exactly the original native bytes whose codec roundtrip passed above.
            // A new or changed bookmark still needs its own complete roundtrip.
            if(differences.Count==0 && (admittedBookmarks || admittedWorldOrigin))
            {
                var userBundle=LoadCodec(raw);
                if(userBundle.RouteId!=native.RouteId||userBundle.SessionId!=native.SessionId||!Equal(raw,userBundle.EncodeFiles()))
                    throw new InvalidDataException("User codec/native identities did not roundtrip the exact complete byte cohort.");
            }

        }
        catch(Exception error)when(error is IOException or InvalidDataException or ArgumentException or InvalidOperationException or NotSupportedException or KeyNotFoundException or JsonException or OverflowException)
        {conversion=null;water=null;height=null;track=null;topology=null;remaining=null;layerMetadata=null;admittedHighlandScenery=false;physicalWorldOrigin=null;differences.Add(new("admission","source/envelope-validation",error.Message));}
        return new(basis,assets,scene,originalPath,userPath,descriptorSha,originalFingerprint,userFingerprint,members,differences,conversion,water,height,track,layerMetadata,topology,remaining)
        {
            RosworthF2Manifest98=reusableRosworthF298 && topology is not null && remaining is not null ? expectedManifest : null,
            AuthoredWorldOrigin98=physicalWorldOrigin,
            HighlandScenery98=admittedHighlandScenery ? highlandScenery : null,
            HighlandJunctionBranches98=differences.Count==0 || admittedHighlandScenery ||
                (layerMetadata is { OnlyMetadataChanges: true } && differences.All(row => row.Member is "route/mapfile.lyr" or "session/profile.lyr"))
                ? highlandBranches : null
        };
    }

    internal static bool RevalidateRosworthF2Review98(string packagedAssetsRoot,UserSessionRegistry93 registry,
        string userId,UserNativeEnvelopeResult93 reviewed)
    {
        if (reviewed.RosworthF2Manifest98 is not { } envelopeSha ||
            reviewed.Base.RuntimeRouteId!=NativeRouteContent111.Rosworth ||
            !string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(packagedAssetsRoot)),reviewed.PackagedAssetsRoot,StringComparison.Ordinal))
            return false;
        try
        {
            var locator=ReadPublishedEditorLocator98(registry,userId);
            if (locator.Base!=reviewed.Base ||
                !string.Equals(Path.Combine(locator.Envelope,"native"),reviewed.UserNativeDirectory,StringComparison.Ordinal))
                return false;
            // Reopen both admitted source cohorts. Same bytes, paths and membership
            // prove that the already decoded topology still owns this launch.
            string descriptor=Member(reviewed.PackagedAssetsRoot,"maps/"+locator.Base.RuntimeRouteId+"/"+
                NativeRouteContent111.EditorDescriptor97f11(locator.Base.RuntimeRouteId,locator.Base.RuntimeSessionId));
            byte[] descriptorBytes=Read(descriptor,8*1024*1024);
            if (Hash(descriptorBytes)!=reviewed.DescriptorSha256) return false;
            using var source=JsonDocument.Parse(descriptorBytes);
            _=VerifyPackagedPins98(reviewed.PackagedAssetsRoot,source.RootElement.GetProperty("files"));
            var original=ReadNativeMembers(reviewed.OriginalBundle);
            if (original.Count!=reviewed.OriginalMembers.Count || original.Any(file=>
                !reviewed.OriginalMembers.TryGetValue(file.Key,out var hash) || Hash(file.Value)!=hash)) return false;
            _=SurveyorAuthoringStore93.OpenPinned98(locator.Envelope,envelopeSha);
            return true;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or
            ArgumentException or InvalidOperationException or NotSupportedException or KeyNotFoundException or JsonException or OverflowException)
        {
            // Preserve the ordinary admission's diagnostics and refusal policy.
            return false;
        }
    }
#if TRAINZLAB_SURVEYOR_90S1
    private static void RequireOriginalBoardHandoff93(string assets,string scene,string originalBundle,UserSessionBase93 basis,IReadOnlyDictionary<string,string> pins,
        IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> user,byte[] companion,UserWaterConversion93? water,UserTerrainHeightConsumer93? height,UserTrackSourceInput93? track,UserNativeTopologyInput93? topology)
    {
        // Compare canonical filesystem paths, never differently-spelled separator
        // keys from an outer locator against a new inner-context lookup.
        static string Canonical(string path)=>Path.GetFullPath(path).Replace(Path.AltDirectorySeparatorChar,Path.DirectorySeparatorChar);
        var dependencies=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var pin in pins)if(!dependencies.TryAdd(Canonical(pin.Key),pin.Value))throw new InvalidDataException("Aliased original board dependency.");
        byte[] Pinned(string path,int maximum)
        {if(!dependencies.TryGetValue(Canonical(path),out var sha))throw new InvalidDataException("Unpinned original board dependency: "+path);var bytes=Read(path,maximum);if(Hash(bytes)!=sha)throw new InvalidDataException("Original board dependency changed: "+path);return bytes;}
        // Same-root context is already selected by this reviewed route descriptor.
        // Its map path is derived from the validated route ID, not an unpinned
        // package root locator. The actual consumed map/terrain/session metadata
        // still need exact descriptor pins (ordinary legacy descriptors need the
        // explicit lineage-checked dependency overlay supplied to root).
        string map=Member(scene,"maps/"+basis.RuntimeRouteId+"/manifest.json");
        if(!string.Equals(Canonical(assets),Canonical(scene),StringComparison.OrdinalIgnoreCase))
        {
            using var rootManifest=JsonDocument.Parse(Pinned(Member(scene,"manifest.json"),8*1024*1024));
            if(rootManifest.RootElement.GetProperty("version").GetInt32()!=2)throw new InvalidDataException("Unknown original board root manifest.");
            var maps=rootManifest.RootElement.GetProperty("maps").EnumerateArray().Where(r=>r.GetProperty("id").GetString()==basis.RuntimeRouteId).ToArray();
            if(maps.Length!=1)throw new InvalidDataException("Original board map locator is absent or ambiguous.");
            string located=Member(scene,maps[0].GetProperty("path").GetString()??"");
            if(!string.Equals(Canonical(located),Canonical(map),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Original board map locator differs from its selected source route.");
            // Authenticate the inner descriptor with the OUTER pin BEFORE using
            // any of its relative pins. It cannot supply its own trust anchor.
            string innerName = NativeRouteContent111.IsFreshSession98(basis.RuntimeRouteId, basis.RuntimeSessionId)
                ? NativeRouteContent111.FreshSessionDescriptor98 : "surveyor-content.json";
            using var inner=JsonDocument.Parse(Pinned(Member(Path.GetDirectoryName(map)!,innerName),8*1024*1024));var descriptor=inner.RootElement;
            if(descriptor.GetProperty("schema").GetString()!="trainslabz-surveyor-content/1"||descriptor.GetProperty("mapId").GetString()!=basis.RuntimeRouteId||descriptor.TryGetProperty("sceneAssetsRoot",out _))
                throw new InvalidDataException("Foreign or nested original board context descriptor.");
            var profiles=descriptor.GetProperty("profiles").EnumerateArray().Where(p=>SameBase(p.GetProperty("sourceIdentity").GetString(),basis.NativeProfileKuid)).ToArray();
            if(profiles.Length!=1||profiles[0].GetProperty("profileSha256").GetString()!=basis.SourceSha256||
                !string.Equals(Canonical(Member(scene,profiles[0].GetProperty("bundle").GetString()??"")),Canonical(originalBundle),StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Outer and inner original board profile/bundle identities differ.");
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);int count=0;
            foreach(var pin in descriptor.GetProperty("files").EnumerateArray())
            {
                if(++count>8192)throw new InvalidDataException("Inner board descriptor pin extent exceeded.");
                string path=Canonical(Member(scene,pin.GetProperty("path").GetString()??"")),sha=pin.GetProperty("sha256").GetString()??"";
                if(sha.Length!=64||sha.Any(c=>!Uri.IsHexDigit(c))||!seen.Add(path))throw new InvalidDataException("Invalid/aliased inner board pin.");
                sha=sha.ToLowerInvariant();
                if(dependencies.TryGetValue(path,out var previous)&&previous!=sha)throw new InvalidDataException("Conflicting outer/inner board dependency pins.");
                dependencies[path]=sha;
            }
            foreach(var pair in new[]{("sceneTrack","route/mapfile.trk"),("sceneGround","route/mapfile.gnd")})
                if(!Pinned(Member(scene,descriptor.GetProperty(pair.Item1).GetString()??""),128*1024*1024).AsSpan().SequenceEqual(original[pair.Item2]))
                    throw new InvalidDataException("Inner scene native source differs from the selected original bundle.");
        }
        using var manifest=JsonDocument.Parse(Pinned(map,8*1024*1024));
        if(manifest.RootElement.GetProperty("id").GetString()!=basis.RuntimeRouteId)throw new InvalidDataException("Original board map context differs.");
        string profileKuid;
        if (HighlandProfile4Session98.Matches(basis.RuntimeRouteId, basis.RuntimeSessionId))
        {
            string entryPath = Member(Path.GetDirectoryName(map)!, HighlandProfile4Session98.Bank + "/entry.json");
            byte[] entry = Pinned(entryPath, 64 * 1024);
            if (basis.NativeRouteKuid != HighlandProfile4Placement98.RouteKuid ||
                basis.NativeProfileKuid != HighlandProfile4Placement98.ProfileKuid ||
                basis.SourceSha256 != HighlandProfile4Placement98.ProfileSha ||
                Hash(entry) != HighlandProfile4Placement98.EntrySha)
                throw new InvalidDataException("The Highland board review requires its exact typed source profile.");
            profileKuid = HighlandProfile4Placement98.ProfileKuid;
        }
        else
        {
            string placementIndex = NativeRouteContent111.AuthoredPlacementPath98(scene, basis.RuntimeRouteId, basis.RuntimeSessionId);
            using var selections=JsonDocument.Parse(Pinned(placementIndex, 8*1024*1024));
            if(selections.RootElement.GetProperty("schema").GetString()!="original-authored-session-placements/1")throw new InvalidDataException("Unknown original board session source.");
            var rows=selections.RootElement.GetProperty("profiles").EnumerateArray().Where(r=>r.GetProperty("mapId").GetString()==basis.RuntimeRouteId&&
                r.GetProperty("id").GetString()==basis.RuntimeSessionId).ToArray();
            if(rows.Length!=1||!SameBase(rows[0].GetProperty("kuid").GetString(),basis.NativeProfileKuid)||rows[0].GetProperty("sourceSha256").GetString()!=basis.SourceSha256)
                throw new InvalidDataException("Original board selected session identity differs.");
            profileKuid = rows[0].GetProperty("kuid").GetString()!;
        }
        string canonical=basis.RuntimeRouteId+"@"+profileKuid+"@"+basis.SourceSha256;
        string terrain=Member(Path.GetDirectoryName(map)!,manifest.RootElement.GetProperty("terrain").GetString()??"");
        if(!dependencies.TryGetValue(Canonical(terrain),out var terrainSha))throw new InvalidDataException("Original board terrain is unpinned.");
        var surface=TrainzLab.Assets.AssetLoader.ReadUserBoardTerrain93(terrain,terrainSha);
        track?.Proof.RequireNative(user);
        if(topology is not null && topology.Snapshot.ChangedMembers.Contains("route/mapfile.gnd"))
        {
            _=new Surveyor.Backend22.SurveyorBoardSource22(canonical,original["route/mapfile.trk"],
                new SurveyorNativeGround(original["route/mapfile.gnd"]),surface,user,companion,null,out var edited);
            topology.BindBoardSurface98(edited,original["route/mapfile.gnd"],surface);
            return;
        }
        using var boardTiming = new LoadTiming("editor no-construction board handoff");
        var decoded=Surveyor.Backend22.SurveyorBoardConstruction22.Decode(companion,user);
        var source=new Surveyor.Backend22.SurveyorBoardSource22(canonical,original["route/mapfile.trk"],new SurveyorNativeGround(original["route/mapfile.gnd"]),surface,
            original,null,Surveyor.Backend22.SurveyorBoardConstruction22.NativeFingerprint(original));
        if(water is not null){water.RequireCurrentNative(user);source.Prepare(new SurveyorNativeGround(user["route/mapfile.gnd"]));}
        if(height is not null){height.Proof.RequireNative(user);height.BindPinnedOriginalSurface(surface);source.Prepare(new SurveyorNativeGround(user["route/mapfile.gnd"]));}
        var expected = source.CaptureSave22(user);
        // Both decodes use the same native cohort. Byte equality proves the
        // already validated companion also has the encoded canonical context.
        if (expected.MatchesEncodedBytes98(companion) && decoded.StateKey22 == source.StateKey22)
            return;

        // Preserve the pinned source decode diagnostic for a rejected handoff.
        _ = Surveyor.Backend22.SurveyorBoardConstruction22.Decode(expected.Encode(),user);
        throw new NotSupportedException("Board handoff is not the exact original no-construction checkpoint/donors/mapping.");
    }
#endif
    // Exactly LoadBundle's catalog/codec admission, using the already bounded
    // complete raw snapshot so no file can change between admission and encoding.
    private static SurveyorNativeRoute LoadCodec(IReadOnlyDictionary<string,byte[]> files)
    {var catalog=new SurveyorNativeCatalog();catalog.Admit(files["route/config.chump"]);catalog.Admit(files["session/config.chump"]);return new(files,catalog);}
    private static bool Equal(IReadOnlyDictionary<string,byte[]> a,IReadOnlyDictionary<string,byte[]> b)
        =>a.Count==b.Count&&a.All(p=>b.TryGetValue(p.Key,out var value)&&p.Value.AsSpan().SequenceEqual(value));
    private static Dictionary<string,byte[]> ReadNativeMembers(string directory)
    {
        var result=new Dictionary<string,byte[]>(StringComparer.Ordinal);var aliases=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;
        void Walk(string root)
        {
            UserSessionRegistry93.NoLinks(root);
            foreach(var path in Directory.EnumerateFileSystemEntries(root))
            {
                UserSessionRegistry93.NoLinks(path);if(Directory.Exists(path)){Walk(path);continue;}
                string name=Path.GetRelativePath(directory,path).Replace('\\','/');_=Member(directory,name);
                if(result.Count>=4096||!aliases.Add(name))throw new InvalidDataException("Native member count/case alias refused.");
                byte[] bytes=Read(path,128*1024*1024);total=checked(total+bytes.Length);if(total>512L*1024*1024)throw new InvalidDataException("Native bundle exceeds bounded extent.");result.Add(name,bytes);
            }
        }
        Walk(Path.GetFullPath(directory));return result;
    }
    private static byte[] Read(string path,int maximum)
    {UserSessionRegistry93.NoLinks(path);using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);if(file.Length>maximum)throw new InvalidDataException("Native input exceeds bounded extent.");byte[] bytes=new byte[checked((int)file.Length)];file.ReadExactly(bytes);return bytes;}
    internal static void VerifySharedTrainStockPins98(string assets,
        IReadOnlyList<Surveyor.TrainAuthoring.NativeTrainStockSource93> donors, Dictionary<string, string> pins)
    {
        foreach (var donor in donors)
        {
            if (donor.InstalledPath98 is not { } installed || pins.ContainsKey(installed)) continue;
            string relative = Path.GetRelativePath(assets, installed).Replace('\\', '/');
            string path = Member(assets, relative);
            if (Surveyor.TrainAuthoring.NativeTrainStockBroker93.PackagedDonorHash98(relative) is { } hash)
            {
                if (!donor.Session || Hash(donor.NativeBytes) != hash ||
                    !donor.NativeBytes.AsSpan().SequenceEqual(Read(path, 1024 * 1024)))
                    throw new InvalidDataException("The original packaged Surveyor donor differs from its exact source.");
                pins.Add(path, hash);
                continue;
            }
            var parts = relative.Split('/');
            int map = parts[0] switch { "maps" => 0, "surveyor-contexts" => 2, _ => -1 };
            if (map < 0 || parts.Length != map + 7 || parts[map] != "maps" ||
                parts[map + 2] != "surveyor" || parts[map + 3] != "bundles" ||
                (parts[map + 5], parts[map + 6]) != (donor.Session ? ("session", "profile.dat") : ("route", "mapfile.trc")))
                continue;

            string route = parts[map + 1];
            string descriptor = Member(assets, $"maps/{route}/{NativeRouteContent111.EditorDescriptor97f11(route)}");
            using var document = JsonDocument.Parse(Read(descriptor, 8 * 1024 * 1024));
            var source = document.RootElement;
            if (source.GetProperty("schema").GetString() != "trainslabz-surveyor-content/1" ||
                source.GetProperty("mapId").GetString() != route)
                throw new InvalidDataException("Stock donor descriptor does not identify its installed route.");

            string bundle = string.Join("/", parts, 0, map + 5);
            string sha = Hash(donor.NativeBytes);
            bool profile = source.GetProperty("profiles").EnumerateArray().Any(entry =>
                entry.GetProperty("bundle").GetString() == bundle &&
                (!donor.Session || entry.GetProperty("profileSha256").GetString() == sha));
            var matches = source.GetProperty("files").EnumerateArray()
                .Where(entry => entry.GetProperty("path").GetString() == relative).ToArray();
            if (!profile || matches.Length != 1 || matches[0].GetProperty("sha256").GetString() != sha ||
                !donor.NativeBytes.AsSpan().SequenceEqual(Read(path, 128 * 1024 * 1024)))
                throw new InvalidDataException("Native train stock bank differs from its installed route descriptor: " + relative);
            pins.Add(path, sha);
        }
    }

    private static Dictionary<string,string> VerifyPackagedPins98(string assets, JsonElement entries)
    {
        const int maximumCount = 8192;
        const long maximumMember = 128L * 1024 * 1024;
        const long maximumTotal = 512L * 1024 * 1024;
        int count = entries.GetArrayLength();
        if (count > maximumCount) throw new InvalidDataException("Packaged descriptor exceeds bounded member count.");
        var pins = new Dictionary<string,string>(count, StringComparer.OrdinalIgnoreCase);
        long total = 0;
        var jobs = new (string Relative, string File, string Sha, long Length)[count];
        int index = 0;
        foreach (var pin in entries.EnumerateArray())
        {
            string relative = pin.GetProperty("path").GetString() ?? "";
            string path = Member(assets, relative);
            string sha = pin.GetProperty("sha256").GetString() ?? "";
            if (sha.Length != 64 || sha.Any(c => !Uri.IsHexDigit(c)) || !pins.TryAdd(path, sha.ToLowerInvariant()))
                throw new InvalidDataException("Invalid/duplicate descriptor pin.");
            long length = new FileInfo(path).Length;
            total = checked(total + length);
            if (length > maximumMember || total > maximumTotal)
                throw new InvalidDataException("Packaged descriptor exceeds bounded byte extent.");
            jobs[index++] = (relative, path, sha, length);
        }

        void Verify(int i)
        {
            var job = jobs[i];
            using var file = new FileStream(job.File, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (file.Length != job.Length || !Convert.ToHexString(SHA256.HashData(file)).Equals(job.Sha, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Packaged descriptor pin changed: " + job.Relative);
        }

        int workers = RoutePreparation926.Workers;
        if (workers <= 1)
        {
            for (int i = 0; i < count; i++) Verify(i);
        }
        else
        {
            int firstFailed = count;
            var errors = new Exception?[count];
            Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = workers }, i =>
            {
                if (i > Volatile.Read(ref firstFailed)) return;
                try { Verify(i); }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    errors[i] = error;
                    int prior = Volatile.Read(ref firstFailed);
                    while (i < prior)
                    {
                        int observed = Interlocked.CompareExchange(ref firstFailed, i, prior);
                        if (observed == prior) break;
                        prior = observed;
                    }
                }
            });
            if (firstFailed < count)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(errors[firstFailed]!).Throw();
        }
        return pins;
    }

    private static string Member(string root,string relative)
    {
        if(string.IsNullOrWhiteSpace(relative)||relative.StartsWith('/')||relative.Contains('\\')||relative.Contains(':')||relative.Contains(".tzarc",StringComparison.OrdinalIgnoreCase)||relative.Split('/').Any(p=>p is "" or "." or ".."))throw new InvalidDataException("Unsafe native member path.");
        string full=Path.GetFullPath(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar)));if(!UserSessionRegistry93.Within(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)),full))throw new InvalidDataException("Native path escaped content root.");UserSessionRegistry93.NoLinks(full);return full;
    }
    internal static bool SameBase(string? a,string? b)
    {
        static string Base(string? input)
        {
            string value=input?.Trim()??"";
            if(value.StartsWith("<kuid2:",StringComparison.Ordinal)&&value.EndsWith('>'))value=value[7..^1];
            else if(value.StartsWith("<kuid:",StringComparison.Ordinal)&&value.EndsWith('>'))value=value[6..^1];
            var parts=value.Split(':');
            if(parts.Length is not(2 or 3)||!int.TryParse(parts[0],System.Globalization.NumberStyles.AllowLeadingSign,System.Globalization.CultureInfo.InvariantCulture,out int user)||
                !uint.TryParse(parts[1],System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out uint content)||
                parts.Length==3&&!uint.TryParse(parts[2],System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out _))return "";
            return user.ToString(System.Globalization.CultureInfo.InvariantCulture)+":"+content.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        string key=Base(a);return key.Length>0&&key==Base(b);
    }
    // Source-compatible NativeFingerprint22 byte ordering for a complete file
    // map, BUT intentionally does not omit its optional construction sidecar.
    // This is evidence hashing only, never a new native serializer.
    public static string CompleteFingerprint(IReadOnlyDictionary<string,byte[]> files)
        => CompleteFingerprint(files, null);

    private static string CompleteFingerprint(IReadOnlyDictionary<string,byte[]> files,
        IReadOnlyDictionary<string,string>? verifiedHashes)
    {
        using var memory = new MemoryStream();
        using (var writer = new BinaryWriter(memory, Encoding.UTF8, true))
        {
            foreach (var file in files.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                byte[] name = Encoding.UTF8.GetBytes(file.Key);
                writer.Write(name.Length);
                writer.Write(name);
                writer.Write(file.Value.LongLength);
                writer.Write(verifiedHashes is null ? SHA256.HashData(file.Value) : Convert.FromHexString(verifiedHashes[file.Key]));
            }
        }
        return Hash(memory.ToArray());
    }
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static string Domain(string path)=>path switch
    {
        "route/mapfile.gnd"=>"terrain/water",
        "route/mapfile.trk"=>"route-track", "session/profile.trk"=>"session-track",
        "route/mapfile.obs"=>"route-scenery", "session/profile.obs"=>"session-objects",
        "route/mapfile.trc"=>"vehicles/consists",
        "route/mapfile.lyr" or "session/profile.lyr"=>"layers",
        "route/config.chump" or "session/config.chump"=>"native-config/identity",
        "session/profile.dat"=>"native-profile/rules/vehicles/environment",
        Construction=>"board-construction",
        _=>"native-extension/opaque"
    };
}
