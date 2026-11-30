using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.TerrainIntegration;

namespace TrainzLab.Engine;

/// <summary>Cold-source conversion: normal Scene fit/cut/GL and normal native
/// sector/off-track constructors consume the SAME actual edited source view.</summary>
public sealed class UserTerrainHeightConsumer93
{
    public UserTerrainHeightProof93 Proof {get;}
    public string MapId {get;}
    public string AssetsRoot {get;}
    public SurveyorTerrainSnapshot? Surface {get;private set;}
    public AuthoredTerrainData? NativeTerrain {get;private set;}
    public string? SourceIdentity93 {get;private set;}
    private Scene? scene;
    private TrackNetwork? network;
    private NativeNormalSession? native;
    private int ownerThread;
    private string? originalTerrainHash,currentTerrainHash;
    public UserTerrainHeightConsumer93(string root,string map,UserTerrainHeightProof93 proof)
    {AssetsRoot=Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));MapId=map;Proof=proof;}
    public void BindPinnedOriginalSurface(TerrainData originalTerrain)
    {
        if(Surface is not null)throw new InvalidOperationException("Height source already prepared.");
        originalTerrainHash=SurveyorTerrainSurface.TerrainHash(originalTerrain);Surface=Proof.BuildActualSurface(originalTerrain);currentTerrainHash=SurveyorTerrainSurface.TerrainHash(Surface.Terrain);
    }
    public SceneAssets PrepareColdSource(SceneAssets original)
    {
        if(Surface is null||NativeTerrain is not null||original.UserTerrainHeight93 is not null)throw new InvalidOperationException("Prepare one cold height source from freshly verified original assets.");
        if(original.MapId!=MapId||!string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(original.AssetsDir)),AssetsRoot,StringComparison.OrdinalIgnoreCase)||
            SurveyorTerrainSurface.TerrainHash(original.Terrain)!=originalTerrainHash||original.AuthoredRoute?.Sha256!=Proof.OriginalTrackSha256||
            original.AuthoredTerrain?.SourceSha256!=Proof.OriginalGroundSha256||original.AuthoredTerrain.RouteSha256!=Proof.OriginalTrackSha256)
            throw new InvalidDataException("Actual original render/native terrain/track source identity differs from height proof.");
#if TRAINZLAB_SURVEYOR_90S1
        // Root exposes the EXISTING exact NTH1 serializer; no new format,
        // guessed constructor, fake hash, loaded-board flag or grid is supplied.
        NativeTerrain=Surveyor.CoreOperations18.SurveyorTrackGeometry18.Terrain(Proof.CurrentNative(),Proof.OriginalTrackSha256);
#else
        throw new NotSupportedException("Original native height serializer is not compiled.");
#endif
        SourceIdentity93=Proof.CurrentGroundSha256+":"+currentTerrainHash+":"+NativeTerrain.Sha256;
        return original.WithUserTerrainHeight93(this);
    }
    internal void RequirePreparedSource()
    {
        if(Surface is null||NativeTerrain is null||SourceIdentity93 is null||SurveyorTerrainSurface.TerrainHash(Surface.Terrain)!=currentTerrainHash||NativeTerrain.SourceSha256!=Proof.CurrentGroundSha256||NativeTerrain.RouteSha256!=Proof.OriginalTrackSha256)
            throw new InvalidOperationException("Prepared actual terrain source was changed or never admitted.");
    }
    public void ConsumeScene(Scene actual)
    {
        RequirePreparedSource();if(scene is not null)throw new InvalidOperationException("Height Scene receipt is single-use.");
        if(!ReferenceEquals(actual.Assets.UserTerrainHeight93,this)||!ReferenceEquals(actual.Assets.Terrain,Surface!.Terrain)||!ReferenceEquals(actual.Assets.AuthoredTerrain,NativeTerrain)||
            !actual.TerrainMesh.IsGpuResident||actual.TerrainChunks136.Sum(c=>c.IndexCount)!=actual.TerrainMesh.IndexCount)
            throw new InvalidOperationException("Actual existing fit/cut/terrain mesh/chunk consumer did not adopt the edited source view.");
        scene=actual;ownerThread=Environment.CurrentManagedThreadId;nativeLease93=new UserHeightNativeLease93();
    }
    public void RequireSceneConsumed()
    {
        RequirePreparedSource();if(scene is null||Environment.CurrentManagedThreadId!=ownerThread||!scene.TerrainMesh.IsGpuResident||!ReferenceEquals(scene.Assets.UserTerrainHeight93,this))throw new InvalidOperationException("Actual height Scene consumer is missing, retired or on another owner thread.");
    }
    public void ConsumeNative(TrackNetwork actualNetwork,NativeNormalSession actualNative)
    {
        RequireSceneConsumed();if(native is not null||actualNative.Origin!=NativeNormalSessionOrigin.Fresh)throw new InvalidOperationException("Height fresh native receipt is single-use and cannot authorize a restore.");
        ValidateNativeSource93(actualNetwork,actualNative);nativeLease93!.BindFresh(actualNative.World,actualNative);
        network=actualNetwork;native=actualNative;
    }
    public void RequireNativeConsumed()
    {
        RequireSceneConsumed();if(native is null||network is null)throw new InvalidOperationException("Edited heights have no live exact native terrain owner; user rule activation refused.");
        ValidateNativeSource93(network,native);nativeLease93!.Require(native.World,native);
    }
    private UserHeightNativeLease93? nativeLease93;
    private UserHeightRestoreTransaction93? pendingRestore93;
    private void ValidateNativeSource93(TrackNetwork actualNetwork,NativeNormalSession actualNative)
    {
        if(!ReferenceEquals(actualNetwork.AuthoredTerrain,NativeTerrain)||!ReferenceEquals(actualNative.World.Network,actualNetwork)||actualNative.Suspended||
            !ReferenceEquals(actualNative.World.NativeWorld,actualNative.NativeWorld)||!ReferenceEquals(actualNative.Route.Sectors?.TerrainSource93,NativeTerrain)||
            !actualNative.Route.Sectors.LoadedSectors.SetEquals(NativeTerrain!.Grids.Keys))
            throw new InvalidOperationException("Actual network/native sector constructor did not consume the same edited height grids.");
    }
    private void RequireTransaction93(UserHeightRestoreTransaction93 tx)
    {
        if(Environment.CurrentManagedThreadId!=ownerThread||!ReferenceEquals(tx.Consumer,this)||!ReferenceEquals(tx,pendingRestore93)||
            !ReferenceEquals(tx.Scene,scene)||!ReferenceEquals(tx.Network,network)||!ReferenceEquals(tx.Plan.Native.TerrainHeight93,this)||!ReferenceEquals(tx.Launch,tx.Plan.RestoreLaunch))
            throw new InvalidOperationException("Height restore authority is stale/foreign to the prepared source scene/thread/launch.");
    }
    private static void RequireRestoreFile93(UserHeightRestoreTransaction93 tx)
    {
        var opened=tx.Plan.Opened??throw new InvalidOperationException("Height restore lost its verified publication.");
        UserHeightRestoreInput93.Validate(tx.Path,tx.Plan.RestorePath,tx.Plan.RestoreSha256,tx.Document.UserSession93,tx.Plan.SavedIdentity,opened.SaveIdentity);
        tx.Launch.VerifyCurrentInputs();
    }
    internal UserHeightRestoreTransaction93 BeginRestore93(UserSessionLoadPlan93 plan,GslHost host,Scene actualScene,TrackNetwork actualNetwork,NativeNormalSession previous,TrainSim candidate,SessionSnapshotDoc doc,string path)
    {
        RequireNativeConsumed();
        var launch=plan.Launch;var replacement=plan.RestoreLaunch;
        if(!ReferenceEquals(plan.Native.TerrainHeight93,this)||!ReferenceEquals(scene,actualScene)||!ReferenceEquals(network,actualNetwork)||!ReferenceEquals(native,previous)||
            previous.Origin!=NativeNormalSessionOrigin.Fresh||ReferenceEquals(candidate,previous.World)||candidate.NativeWorld is not null||doc.Native is null||pendingRestore93 is not null||
            launch is null||replacement is null||ReferenceEquals(launch,replacement)||plan.Opened is null||host.CurrentSession?.Id!=plan.Row.Session.Id||
            launch.ProgressScope93 is null||replacement.ProgressScope93?.Namespace!=launch.ProgressScope93.Namespace)
            throw new InvalidOperationException("Height restore needs the verified cold-load fresh base and a distinct fresh replacement lease/candidate/checkpoint.");
        launch.ValidateHost93(host,previous.World.NativeWorld);replacement.RequireFreshLease93();replacement.VerifyCurrentInputs();
        UserHeightRestoreInput93.Validate(path,plan.RestorePath,plan.RestoreSha256,doc.UserSession93,plan.SavedIdentity,plan.Opened.SaveIdentity);
        var ticket=nativeLease93!.Prepare(replacement,doc.Native,previous.World,previous,candidate);
        return pendingRestore93=new(this,plan,host,actualScene,actualNetwork,previous,candidate,doc,path,replacement,ticket);
    }
    internal void MarkRestoreCutover93(UserHeightRestoreTransaction93 tx)
    {
        RequireNativeConsumed();RequireTransaction93(tx);RequireRestoreFile93(tx);tx.Launch.RequireFreshLease93();
        nativeLease93!.Cutover(tx.Ticket,tx.Previous.World,tx.Previous);
    }
    internal void ConsumeRestoredNative93(UserHeightRestoreTransaction93 tx,TrackNetwork actualNetwork,NativeNormalSession replacement,SnapshotNativeContinuation? checkpoint)
    {
        RequireSceneConsumed();RequireTransaction93(tx);RequireRestoreFile93(tx);
        UserHeightNativeLease93.RequireOrigins(tx.Previous.Origin,replacement.Origin);
        if(!ReferenceEquals(actualNetwork,tx.Network)||!ReferenceEquals(replacement.World,tx.Candidate)||!ReferenceEquals(checkpoint,tx.Document.Native))throw new InvalidOperationException("Restored height native world/checkpoint differs from its authorized candidate.");
        // The real GslHost.BeginRestoredUserWorld93 must already have reserved
        // THIS fresh RestoreLaunch for THIS host/candidate, but not completed it.
        tx.Launch.RequireReservedForHeightRestore93(tx.Host,tx.Candidate);
        ValidateNativeSource93(actualNetwork,replacement);
        nativeLease93!.Adopt(tx.Ticket,tx.Launch,checkpoint!,replacement.World,replacement);
        network=actualNetwork;native=replacement;
    }
    internal void CompleteRestore93(UserHeightRestoreTransaction93 tx,NativeNormalSession actual)
    {
        RequireNativeConsumed();RequireTransaction93(tx);RequireRestoreFile93(tx);
        if(!ReferenceEquals(actual,native)||!ReferenceEquals(actual.World,tx.Candidate))throw new InvalidOperationException("Height restore completion has another native world.");
        tx.Launch.ValidateHost93(tx.Host,actual.World.NativeWorld);
        nativeLease93!.Complete(tx.Ticket,actual.World,actual);pendingRestore93=null;
    }
    internal void AbortRestore93(UserHeightRestoreTransaction93 tx)
    {
        // Cleanup must remain possible after resource retirement; do not require
        // a live GL mesh or resurrect any old native object to cancel authority.
        RequireTransaction93(tx);bool crossed=nativeLease93!.Abort(tx.Ticket);pendingRestore93=null;
        if(crossed){native=null;network=null;}
    }

}

internal sealed class UserHeightRestoreTransaction93
{
    internal readonly UserTerrainHeightConsumer93 Consumer;
    internal readonly UserSessionLoadPlan93 Plan;
    internal readonly GslHost Host;
    internal readonly Scene Scene;
    internal readonly TrackNetwork Network;
    internal readonly NativeNormalSession Previous;
    internal readonly TrainSim Candidate;
    internal readonly SessionSnapshotDoc Document;
    internal readonly string Path;
    internal readonly UserSessionLaunchContext93 Launch;
    internal readonly UserHeightNativeLease93.Ticket Ticket;
    internal UserHeightRestoreTransaction93(UserTerrainHeightConsumer93 consumer,UserSessionLoadPlan93 plan,GslHost host,Scene scene,TrackNetwork network,NativeNormalSession previous,TrainSim candidate,SessionSnapshotDoc document,string path,UserSessionLaunchContext93 launch,UserHeightNativeLease93.Ticket ticket)
    {Consumer=consumer;Plan=plan;Host=host;Scene=scene;Network=network;Previous=previous;Candidate=candidate;Document=document;Path=path;Launch=launch;Ticket=ticket;}
}

public sealed partial class TrainzLabWindow
{
    private UserHeightRestoreTransaction93? userHeightRestore93;
    private void BeginUserHeightNativeRestore93(SessionSnapshotDoc doc,TrainSim candidate,string path)
    {
        var plan=_activeUserSession93;if(plan?.Native.TerrainHeight93 is not{}height){BeginUserTrackNativeRestore93(doc,candidate,path);return;}
        if(userHeightRestore93 is not null)throw new InvalidOperationException("Height restore transaction already pending.");
        if(_scene is null||_network is null||_nativeSession is null||_gslHost is null||!ReferenceEquals(_sim,_nativeSession.World))throw new InvalidOperationException("Height restore lost its actual base scene/network/world/host.");
        userHeightRestore93=height.BeginRestore93(plan,_gslHost,_scene,_network,_nativeSession,candidate,doc,path);
    }
    // Immediately BEFORE actual base NativeNormalSession.Dispose; not before
    // candidate/VM validation and not inferred from a possibly unchanged flag.
    private void MarkUserHeightNativeCutover93()
    {
        if(userHeightRestore93 is not{}tx){MarkUserTrackNativeCutover93();return;}
        if(!ReferenceEquals(_activeUserSession93,tx.Plan)||!ReferenceEquals(_scene,tx.Scene)||!ReferenceEquals(_network,tx.Network)||!ReferenceEquals(_nativeSession,tx.Previous)||!ReferenceEquals(_sim,tx.Previous.World))throw new InvalidOperationException("Height native cutover is not the authorized live base boundary.");
        tx.Consumer.MarkRestoreCutover93(tx);
    }
    private void ConsumeUserHeightNative93(NativeNormalSessionOrigin origin,SnapshotNativeContinuation? snapshot)
    {
        var plan=_activeUserSession93;if(plan?.Native.TerrainHeight93 is not{}height){ConsumeUserTrackNative93(origin,snapshot);return;}
        var actual=_nativeSession??throw new InvalidOperationException("Height native session is not installed.");
        if(_network is null||!ReferenceEquals(actual.World,_sim)||actual.Origin!=origin)throw new InvalidOperationException("Height native callback has a foreign current world/origin.");
        if(origin==NativeNormalSessionOrigin.Fresh)
        {if(userHeightRestore93 is not null)throw new InvalidOperationException("Fresh callback cannot replace an authorized restored candidate.");height.ConsumeNative(_network,actual);return;}
        var tx=userHeightRestore93??throw new InvalidOperationException("Restored height native callback lacks the verified one-use restore authority.");
        if(!ReferenceEquals(tx.Plan,plan)||!ReferenceEquals(tx.Host,_gslHost)||!ReferenceEquals(tx.Scene,_scene)||!ReferenceEquals(tx.Network,_network)||!ReferenceEquals(tx.Candidate,_sim)||!ReferenceEquals(tx.Document.Native,snapshot))throw new InvalidOperationException("Restored height callback escaped its actual transaction/checkpoint.");
        height.ConsumeRestoredNative93(tx,_network,actual,snapshot);
    }
    private void CompleteUserHeightNativeRestore93()
    {
        if(userHeightRestore93 is not{}tx){CompleteUserTrackNativeRestore93();return;}
        if(!ReferenceEquals(_activeUserSession93,tx.Plan)||!ReferenceEquals(_scene,tx.Scene)||!ReferenceEquals(_network,tx.Network)||!ReferenceEquals(_nativeSession?.World,tx.Candidate))throw new InvalidOperationException("Height restore success is not the installed authorized candidate.");
        tx.Consumer.CompleteRestore93(tx,_nativeSession!);userHeightRestore93=null;
    }
    private void AbortUserHeightNativeRestore93()
    {
        if(userHeightRestore93 is not{}tx){AbortUserTrackNativeRestore93();return;}
        userHeightRestore93=null;bool crossed=tx.Ticket.CrossedCutover;
        try
        {
            tx.Consumer.AbortRestore93(tx);
            // Pre-cutover rollback leaves the original live receipt unchanged.
            // Post-cutover failure has NO recoverable old native session in this
            // Save transaction; invalidate and retire ONLY this captured owner.
            if(crossed&&ReferenceEquals(_scene,tx.Scene)&&ReferenceEquals(_activeUserSession93,tx.Plan)&&_nativeSession is{}live&&
                (ReferenceEquals(live,tx.Previous)||ReferenceEquals(live.World,tx.Candidate)))
            {
                StopScenerySounds();
                _scene.UnbindVehicleAnimations();
                try{live.Suspend(new InvalidOperationException("Authorized height restore failed after native cutover; reopen the saved session."));}
                finally
                {
                    try{live.Dispose();}
                    finally{if(ReferenceEquals(live.World.NativeWorld,live.NativeWorld))live.World.UninstallNativeWorld();if(ReferenceEquals(_nativeSession,live))_nativeSession=null;}
                }
            }
        }
        catch(Exception cleanup){DebugLog.Add(DebugSeverity.Error,"height-restore-cleanup",cleanup.ToString());}
        finally
        {
            if(crossed&&ReferenceEquals(_scene,tx.Scene)&&ReferenceEquals(_activeUserSession93,tx.Plan))
                SetShellState(ShellStateKind.Error,"Height restore failed after native cutover; reopen the saved session.");
        }
    }
}
