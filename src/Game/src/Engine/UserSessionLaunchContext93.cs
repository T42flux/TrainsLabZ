using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Explicit two-root read resolver for one prepared user launch. Construction
/// verifies real published paired data; it never writes or replaces original assets.</summary>
public sealed class UserSessionLaunchContext93
{
    public PreparedUserSession93 Prepared { get; }
    public string OriginalRoot { get; }
    public string UserRoot { get; }
    public string OriginalCataloguePath { get; }
    public UserSessionProgressScope93? ProgressScope93 { get; }
    private UserScenerySoundPosePlan93? requiredScenerySound93;
    internal void AttachScenerySoundPlan93(UserScenerySoundPosePlan93? plan)
    {
        RequireFreshLease93();
        if(plan is null||!plan.RequiresConsumer)return;
        if(requiredScenerySound93 is not null||plan.MapId!=Prepared.Base.RuntimeRouteId||!string.Equals(plan.AssetsRoot,OriginalRoot,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Paired sound requirement belongs to a different original user source context.");
        requiredScenerySound93=plan;
    }
    private UserWaterConversion93? requiredWater93;
    internal void AttachWater93(UserWaterConversion93? water)
    {RequireFreshLease93();if(requiredWater93 is not null)throw new InvalidOperationException("Water proof already attached.");requiredWater93=water;}
    private UserTerrainHeightConsumer93? requiredHeight93;
    internal void AttachHeight93(UserTerrainHeightConsumer93? height){RequireFreshLease93();if(requiredHeight93 is not null)throw new InvalidOperationException("Height proof already attached.");requiredHeight93=height;}
    private UserTrackSourceInput93? requiredTrack93;
    private NativeTopologySceneConsumer93? requiredTopology93;
    internal void AttachTopology93(NativeTopologySceneConsumer93? topology)
    {
        RequireFreshLease93();if(topology is null)return;
        if(requiredTopology93 is not null||requiredTrack93 is not null||topology.Conversion.Original.MapId!=Prepared.Base.RuntimeRouteId||!string.Equals(Path.GetFullPath(topology.Conversion.Original.AssetsDir),OriginalRoot,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Paired topology requirement belongs to another original route/source context.");
        requiredTopology93=topology;
    }
    internal void AttachTrack93(UserTrackSourceInput93? track){RequireFreshLease93();if(requiredTrack93 is not null)throw new InvalidOperationException("Current track proof already attached.");requiredTrack93=track;}
    internal void RequirePairedNativeConsumers93(){requiredScenerySound93?.RequireActualConsumer93();requiredWater93?.RequireConsumed();requiredHeight93?.RequireNativeConsumed();requiredTrack93?.RequireNativeConsumed();requiredTopology93?.RequireNative();}
    internal void RequireReservedForHeightRestore93(object host,object simulator)
    {
        lock(leaseGate)
            if(!claimed||retired||!ReferenceEquals(host,hostOwner)||!ReferenceEquals(simulator,simOwner)||nativeOwner is not null||expectedNativeAtReservation is not null)
                throw new InvalidOperationException("Height restore requires the real pending GslHost reservation for this exact replacement lease/candidate.");
    }
    internal UserTrackRegistrationInput53? CreateRegistrationInput53(TrainSim actualWorld)
    {RequireFreshLease93();VerifyCurrentInputs();return requiredTopology93?.Registration(actualWorld)??requiredTrack93?.CreateRegistrationInput53(actualWorld);}
    private readonly string originalDataPath;
    private readonly object leaseGate=new();
    private object? hostOwner,simOwner,nativeOwner,expectedNativeAtReservation;
    private bool claimed,retired;
    internal void RequireFreshLease93()
    {lock(leaseGate)if(claimed||retired)throw new InvalidOperationException("User launch context is already claimed or retired.");}
    internal void ClaimHost93(object host,object nativeWorld)
    {
        ReserveHost93(host,nativeWorld,nativeWorld);
        CompleteNativeHost93(host,nativeWorld,nativeWorld);
    }
    internal void ReserveHost93(object host,object simulator,object? alreadyComposedNative=null)
    {
        ArgumentNullException.ThrowIfNull(host);ArgumentNullException.ThrowIfNull(simulator);
        lock(leaseGate)
        {
            if(claimed||retired)throw new InvalidOperationException("User launch context is single-use; open a fresh verified context.");
            hostOwner=host;simOwner=simulator;expectedNativeAtReservation=alreadyComposedNative;claimed=true;
        }
    }
    internal void CompleteNativeHost93(object host,object simulator,object nativeWorld)
    {
        ArgumentNullException.ThrowIfNull(nativeWorld);
        lock(leaseGate)
        {
            if(!claimed||retired||nativeOwner is not null||!ReferenceEquals(host,hostOwner)||
                !ReferenceEquals(simulator,simOwner)||expectedNativeAtReservation is not null&&!ReferenceEquals(expectedNativeAtReservation,nativeWorld))
                throw new InvalidOperationException("Native completion does not match the reserved user host/TrainSim or is repeated.");
            nativeOwner=nativeWorld;
        }
    }
    internal void ValidateHost93(object host,object? nativeWorld)
    {
        lock(leaseGate)
            if(!claimed||retired||nativeOwner is null||!ReferenceEquals(host,hostOwner)||!ReferenceEquals(nativeWorld,nativeOwner))
                throw new InvalidOperationException("User launch context has a stale host/native-world lease.");
    }
    internal void RetireHost93(object host)
    {
        lock(leaseGate)
        {
            if(!ReferenceEquals(host,hostOwner))throw new InvalidOperationException("Only the owning host can retire user launch.");
            retired=true;hostOwner=null;simOwner=null;nativeOwner=null;expectedNativeAtReservation=null;
        }
    }
    private UserSessionLaunchContext93(PreparedUserSession93 prepared,string originalRoot,string userRoot,string originalCataloguePath,UserSessionProgressScope93? progress=null)
    {
        ProgressScope93=progress;
        Prepared=prepared;OriginalRoot=Path.TrimEndingDirectorySeparator(Path.GetFullPath(originalRoot));
        UserRoot=Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppLinkPolicy95.FromOwnerRoot(userRoot)));
        OriginalCataloguePath=Path.GetFullPath(originalCataloguePath);
        if(Within(OriginalRoot,UserRoot)||Within(UserRoot,OriginalRoot)||!Within(OriginalRoot,OriginalCataloguePath)||
            OriginalRoot.Contains(".tzarc",StringComparison.OrdinalIgnoreCase)||UserRoot.Contains(".tzarc",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("User launch requires separate original/user roots and an original-root catalogue.");
        byte[] original=ReadBounded(OriginalCataloguePath,32*1024*1024);
        var catalogue=Decode(original);
        var entries=catalogue.Sessions.Where(s=>s.SessionId==prepared.Base.RuntimeSessionId).ToArray();
        if(entries.Length!=1)throw new InvalidDataException("Prepared base profile is absent or ambiguous.");
        originalDataPath=ResolveOriginal(entries[0].DataPath);
        VerifyCurrentInputs();
    }
    public static UserSessionLaunchContext93 Open(PreparedUserSession93 prepared,string originalRoot,string userRoot,string originalCataloguePath)
        =>new(prepared,originalRoot,userRoot,originalCataloguePath);
    public static UserSessionLaunchContext93 OpenWithProgress93(OpenedUserSession93 session,string originalRoot,string originalCataloguePath,string stockAchievementPath)
        =>new(session.Prepared,originalRoot,session.RegistryRoot,originalCataloguePath,new UserSessionProgressScope93(session,stockAchievementPath));
    internal void RequireProgressIsolation93(string? actualStockPath)
    {
        if(ProgressScope93 is null)throw new InvalidOperationException("User activation requires a verified registry-owned progress namespace; stock achievement inheritance is refused.");
        ProgressScope93.RequireStockOwner(actualStockPath,Prepared.RuntimeSessionId);
    }

    public void VerifyCurrentInputs()
    {
        lock(leaseGate)if(retired)throw new InvalidOperationException("User launch context is retired.");
        Prepared.RequireUnchangedBase(ReadBounded(OriginalCataloguePath,32*1024*1024),ReadBounded(originalDataPath,8*1024*1024));
        byte[] published=ReadBounded(ResolveUserData(),8*1024*1024);
        if(Hash(published)!=Prepared.SourceDataSha256||!published.AsSpan().SequenceEqual(Prepared.SourceBytes()))
            throw new InvalidDataException("Published user source differs from the paired preparation.");
    }
    public CompiledSessionCatalog83 LoadCatalogue()
    {
        VerifyCurrentInputs();byte[] bytes=Prepared.CatalogueBytes();
        if(Hash(bytes)!=Prepared.CatalogueSha256)throw new InvalidDataException("Prepared user catalogue changed.");
        return Decode(bytes);
    }
    public string ResolveVerifiedData(CompiledSessionEntry83 entry)
    {
        lock(leaseGate)if(retired)throw new InvalidOperationException("User launch context is retired.");
        string path;
        if(entry.SessionId==Prepared.RuntimeSessionId)
        {
            if(entry.DataPath!=Prepared.DataPath||entry.DataSha256!=Prepared.SourceDataSha256||
                entry.SourceSha256!=Prepared.Base.SourceSha256)
                throw new InvalidDataException("User entry does not name its exact paired source.");
            path=ResolveUserData();
        }
        else path=ResolveOriginal(entry.DataPath);
        if(!Hash(ReadBounded(path,8*1024*1024)).Equals(entry.DataSha256,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The authored session data does not match the compiled source identity.");
        return path;
    }
    public string PhysicalProfileId(string runtimeSessionId)
    {
        lock(leaseGate)if(retired)throw new InvalidOperationException("User launch context is retired.");
        return runtimeSessionId==Prepared.RuntimeSessionId?Prepared.Base.RuntimeSessionId:
            throw new InvalidDataException("This user launch does not own the requested runtime session.");
    }
    public string ResolveOriginal(string relative)
    {
        lock(leaseGate)if(retired)throw new InvalidOperationException("User launch context is retired.");
        if(relative.StartsWith("user-sessions/",StringComparison.Ordinal))throw new InvalidDataException("Original resolver cannot read user content.");
        return ResolveWithin(OriginalRoot,relative);
    }
    private string ResolveUserData()
    {
        string path=ResolveWithin(UserRoot,Prepared.DataPath);
        // User publication must not point through directory/file symlinks into
        // another content owner. This is checked again at every paired data read.
        for(string? at=path;at is not null;at=Path.GetDirectoryName(at))
            if(AppLinkPolicy95.IsForeignAlias(at))
                throw new InvalidDataException("User content resolver refuses a reparse-point alias.");
        return path;
    }
    private static string ResolveWithin(string root,string relative)
    {
        if(string.IsNullOrWhiteSpace(relative)||relative.Contains('\\')||relative.Contains(':')||
            relative.Contains(".tzarc",StringComparison.OrdinalIgnoreCase)||relative.Split('/').Any(s=>s is "" or "." or ".."))
            throw new InvalidDataException("Content data path is not a canonical relative source path.");
        string path=Path.GetFullPath(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar)));
        if(!Within(root,path)||path==root)throw new InvalidDataException("Content data escaped its owner root.");
        return path;
    }
    private static bool Within(string root,string path)=>string.Equals(root,path,StringComparison.OrdinalIgnoreCase)||path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    private static byte[] ReadBounded(string path,int maximum)
    {
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
        if(file.Length>maximum)throw new InvalidDataException("User launch source exceeds bounded extent.");
        byte[] bytes=new byte[checked((int)file.Length)];file.ReadExactly(bytes);return bytes;
    }
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static CompiledSessionCatalog83 Decode(byte[] bytes)
    {
        var result=JsonSerializer.Deserialize<CompiledSessionCatalog83>(bytes,CompiledSessionCatalog83.JsonOptions)
            ??throw new InvalidDataException("Missing compiled session catalogue.");
        result.ValidateOrThrow();return result;
    }
}
