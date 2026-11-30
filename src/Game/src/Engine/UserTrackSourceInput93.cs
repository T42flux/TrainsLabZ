using System.Security.Cryptography;
using System.Collections.Frozen;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Explicit typed current TRK source. Original metadata is authenticated
/// and left unchanged, never rewritten/rehashed to impersonate a new export.</summary>
public sealed class UserTrackSourceInput93
{
    public UserTrackKnotProof93 Proof {get;}
    public string MapId {get;}
    public string AssetsRoot {get;}
    public AuthoredRouteData CurrentRoute=>Proof.CurrentRoute;
    public AuthoredTerrainData? CurrentTerrain {get;private set;}
    public IReadOnlySet<uint> ChangedCurves=>changed;
    private readonly UserTrackMetadataFootprint93 footprint;
    private IReadOnlySet<uint> changed=Array.Empty<uint>().ToFrozenSet();
    private IReadOnlyDictionary<uint,UserTrackCurveProjection93>? baseline,projected;
    private Scene? scene;
    private TrackNetwork? network;
    private NativeNormalSession? native;
    private int ownerThread;
    private UserHeightNativeLease93? nativeLease93;
    private UserTrackRestoreTransaction93? pendingRestore93;
    public UserTrackSourceInput93(string root,string map,UserTrackKnotProof93 proof,IReadOnlyDictionary<string,string> authenticatedPins)
    {AssetsRoot=Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));MapId=map;Proof=proof;footprint=new(AssetsRoot,map,authenticatedPins);}
    public void PrimeActualSource(SceneAssets original)
    {
        if(ReferenceEquals(original.UserTrackInput93,this)){RequireView(original);return;}
        if(projected is not null){RequireOriginal(original);return;}
        RequireOriginal(original);footprint.RequireUnchanged();
#if TRAINZLAB_SURVEYOR_90S1
        var currentTerrain=Surveyor.CoreOperations18.SurveyorTrackGeometry18.Terrain(Proof.Ground(),Proof.CurrentSha256);
#else
        throw new NotSupportedException("Original native terrain serializer is required for changed TRK source.");
#endif
        var oldCurves=UserTrackCurveBuilder93.Build(original,Proof.OriginalRoute,original.AuthoredTerrain!,Proof.OriginalBytes());
        var newCurves=UserTrackCurveBuilder93.Build(original,Proof.CurrentRoute,currentTerrain,Proof.CurrentBytes());
        var delta=newCurves.Keys.Where(h=>!newCurves[h].Words.SequenceEqual(oldCurves[h].Words)).ToHashSet();
        if(delta.Count==0)throw new InvalidDataException("Moved native knots produced no current source-curve change.");
        foreach(uint handle in delta)
        {
            var link=CurrentRoute.Links[handle];
            if(link.Kind!="tSkt"||CurrentRoute.CompositeParents.ContainsKey(handle)||!original.SplineAssets.TryGetValue(link.Kuid,out var asset)||asset.Class!="rail"||original.LinkVerdicts.Any(v=>v.Handle==handle))
                throw new NotSupportedException("This current track footprint needs its composite/non-rail/explicit-verdict consumer before admission.");
        }
        footprint.RequireUnchangedCurves(delta,CurrentRoute);
        foreach(var obj in original.AuthoredObjects)if(delta.Contains(checked((uint)obj.Coordinate.Edge)))throw new NotSupportedException("Changed track affects a selected original profile-object coordinate.");
        baseline=oldCurves;projected=newCurves;changed=delta.ToFrozenSet();CurrentTerrain=currentTerrain;
    }
    private void RequireOriginal(SceneAssets actual)
    {
        if(actual.UserTrackInput93 is not null||actual.UserTerrainHeight93 is not null||actual.MapId!=MapId||!string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(actual.AssetsDir)),AssetsRoot,StringComparison.OrdinalIgnoreCase)||
            actual.AuthoredRoute?.Sha256!=Proof.OriginalSha256||actual.AuthoredTerrain?.RouteSha256!=Proof.OriginalSha256||actual.AuthoredTerrain.SourceSha256!=Proof.GroundSha256||!actual.NativeSplineIdentities)
            throw new InvalidDataException("Track conversion requires the genuine original scene route/terrain/source context.");
        string path=Path.Combine(AssetsRoot,"maps",MapId,"authored_route.trk");if(Hash(File.ReadAllBytes(path))!=Proof.OriginalSha256)throw new InvalidDataException("Original on-disk route changed; no current-source repin allowed.");
    }
    public SceneAssets PrepareColdSource(SceneAssets original)
    {PrimeActualSource(original);return original.WithUserTrackInput93(this);}
    internal TrackData ProjectTrack(SceneAssets original)
    {
        RequireOriginal(original);RequirePrepared();
        return UserTrackGraphProjector93.Track(original,Proof,baseline!,projected!);
    }
    internal List<LinkHandle> ProjectLinks(SceneAssets original)
    {
        RequirePrepared();return UserTrackGraphProjector93.Links(original,Proof,projected!);
    }
    private void RequirePrepared()
    {if(projected is null||baseline is null||CurrentTerrain?.SourceSha256!=Proof.GroundSha256||CurrentTerrain.RouteSha256!=Proof.CurrentSha256)throw new InvalidOperationException("Current TRK source projections have not been proved.");footprint.RequireUnchanged();}
    public void RequireView(SceneAssets actual)
    {RequirePrepared();if(!ReferenceEquals(actual.UserTrackInput93,this)||!ReferenceEquals(actual.AuthoredRoute,CurrentRoute)||!ReferenceEquals(actual.AuthoredTerrain,CurrentTerrain))throw new InvalidOperationException("Reader is not consuming this exact current user TRK source view.");}
    public AuthoredRouteData OriginalForBridgePolicy(string map,AuthoredRouteData actual)
    {
        RequirePrepared();if(map!=MapId||!ReferenceEquals(actual,CurrentRoute)||CurrentRoute.Links.Values.Any(l=>(l.Kind=="rBkt"||CurrentRoute.CompositeParents.ContainsKey(l.Id))&&changed.Contains(l.Id)))throw new InvalidDataException("Original bridge policy cannot bind foreign/changed composite source.");
        return Proof.OriginalRoute;
    }
    public static byte[] ReadRouteBytes(SceneAssets assets)
    {
#if TRAINZLAB_SURVEYOR_90S1
        if(assets.SurveyorTrainRouteBytes93 is{}editorBytes)return editorBytes;
#endif
        if(assets.NativeCompletion93 is not null)return NativeCompletionBindings93.Require(assets).Composition.CaptureGraphBytes();
        string path=Path.Combine(assets.AssetsDir,"maps",assets.MapId,"authored_route.trk");byte[] original=File.ReadAllBytes(path);
        if(assets.UserTrackInput93 is not{}input)return original; // identical stock path/bytes
        input.RequireView(assets);if(Hash(original)!=input.Proof.OriginalSha256)throw new InvalidDataException("Original source TRK changed after user projection preparation.");return input.Proof.CurrentBytes();
    }
    internal void RequireRegistrationWorld53(TrainSim world)
    {RequireRegistrationNetwork53(world.Network);}
    internal void RequireRegistrationNetwork53(TrackNetwork actual)
    {
        RequireSceneConsumed();
        if(!ReferenceEquals(actual,network)||!ReferenceEquals(actual.AuthoredRoute,CurrentRoute)||!ReferenceEquals(actual.AuthoredTerrain,CurrentTerrain)||!NativeSourceSplineGeometry.HasUserTrackBinding93(scene!.Assets,actual))
            throw new InvalidOperationException("Current crossing registration graph is not this actual user Scene/world network source.");
    }
    internal UserTrackRegistrationInput53 CreateRegistrationInput53(TrainSim world)
    {RequireRegistrationWorld53(world);return new UserTrackRegistrationInput53(this,scene!.Assets,world);}
    public void ConsumeScene(Scene actual)
    {
        RequireView(actual.Assets);if(scene is not null)throw new InvalidOperationException("Track Scene receipt is single-use.");
        if(!actual.TerrainMesh.IsGpuResident||!ReferenceEquals(actual.Network.AuthoredRoute,CurrentRoute)||!ReferenceEquals(actual.Network.AuthoredTerrain,CurrentTerrain)||!NativeSourceSplineGeometry.HasUserTrackBinding93(actual.Assets,actual.Network))
            throw new InvalidOperationException("Normal Scene/fit/spline/TrackNetwork consumers did not adopt the current TRK source.");
        scene=actual;network=actual.Network;ownerThread=Environment.CurrentManagedThreadId;nativeLease93=new();
    }
    public void RequireSceneConsumed()
    {RequirePrepared();if(scene is null||Environment.CurrentManagedThreadId!=ownerThread||!scene.TerrainMesh.IsGpuResident)throw new InvalidOperationException("Actual current track Scene consumer absent/retired/wrong-thread.");RequireView(scene.Assets);}
    private void ValidateNativeSource93(TrackNetwork actualNetwork,NativeNormalSession actualNative)
    {
        if(!ReferenceEquals(actualNetwork,network)||!ReferenceEquals(actualNetwork.AuthoredRoute,CurrentRoute)||!ReferenceEquals(actualNetwork.AuthoredTerrain,CurrentTerrain)||!ReferenceEquals(actualNative.World.Network,actualNetwork)||actualNative.Suspended||
            !ReferenceEquals(actualNative.World.NativeWorld,actualNative.NativeWorld)||!ReferenceEquals(actualNative.Route.Source,CurrentRoute)||!ReferenceEquals(actualNative.Route.Sectors?.TerrainSource93,CurrentTerrain)||!actualNative.Route.Sectors.LoadedSectors.SetEquals(CurrentTerrain!.Grids.Keys))
            throw new InvalidOperationException("Actual native route/AI/sector consumers did not bind this exact current TRK/NTH1 source.");
    }
    public void ConsumeNative(TrackNetwork actualNetwork,NativeNormalSession actualNative)
    {RequireSceneConsumed();if(native is not null||actualNative.Origin!=NativeNormalSessionOrigin.Fresh)throw new InvalidOperationException("Current track fresh native receipt is one-use.");ValidateNativeSource93(actualNetwork,actualNative);nativeLease93!.BindFresh(actualNative.World,actualNative);native=actualNative;}
    public void RequireNativeConsumed()
    {RequireSceneConsumed();if(native is null||network is null)throw new InvalidOperationException("Current TRK has no actual live native consumer.");ValidateNativeSource93(network,native);nativeLease93!.Require(native.World,native);}
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private void RequireTransaction93(UserTrackRestoreTransaction93 tx)
    {
        if(Environment.CurrentManagedThreadId!=ownerThread||!ReferenceEquals(tx.Consumer,this)||!ReferenceEquals(tx,pendingRestore93)||
            !ReferenceEquals(tx.Scene,scene)||!ReferenceEquals(tx.Network,network)||!ReferenceEquals(tx.Plan.Native.Track93,this)||!ReferenceEquals(tx.Launch,tx.Plan.RestoreLaunch))
            throw new InvalidOperationException("Track restore authority is stale/foreign to the prepared source scene/thread/launch.");
    }
    private static void RequireRestoreFile93(UserTrackRestoreTransaction93 tx)
    {
        var opened=tx.Plan.Opened??throw new InvalidOperationException("Track restore lost its verified publication.");
        UserHeightRestoreInput93.Validate(tx.Path,tx.Plan.RestorePath,tx.Plan.RestoreSha256,tx.Document.UserSession93,tx.Plan.SavedIdentity,opened.SaveIdentity);
        tx.Launch.VerifyCurrentInputs();
    }
    internal UserTrackRestoreTransaction93 BeginRestore93(UserSessionLoadPlan93 plan,GslHost host,Scene actualScene,TrackNetwork actualNetwork,NativeNormalSession previous,TrainSim candidate,SessionSnapshotDoc doc,string path)
    {
        RequireNativeConsumed();
        var launch=plan.Launch;var replacement=plan.RestoreLaunch;
        if(!ReferenceEquals(plan.Native.Track93,this)||!ReferenceEquals(scene,actualScene)||!ReferenceEquals(network,actualNetwork)||!ReferenceEquals(native,previous)||
            previous.Origin!=NativeNormalSessionOrigin.Fresh||ReferenceEquals(candidate,previous.World)||candidate.NativeWorld is not null||doc.Native is null||pendingRestore93 is not null||
            launch is null||replacement is null||ReferenceEquals(launch,replacement)||plan.Opened is null||host.CurrentSession?.Id!=plan.Row.Session.Id||
            launch.ProgressScope93 is null||replacement.ProgressScope93?.Namespace!=launch.ProgressScope93.Namespace)
            throw new InvalidOperationException("Track restore needs the verified cold-load fresh base and a distinct fresh replacement lease/candidate/checkpoint.");
        launch.ValidateHost93(host,previous.World.NativeWorld);replacement.RequireFreshLease93();replacement.VerifyCurrentInputs();
        UserHeightRestoreInput93.Validate(path,plan.RestorePath,plan.RestoreSha256,doc.UserSession93,plan.SavedIdentity,plan.Opened.SaveIdentity);
        var ticket=nativeLease93!.Prepare(replacement,doc.Native,previous.World,previous,candidate);
        return pendingRestore93=new(this,plan,host,actualScene,actualNetwork,previous,candidate,doc,path,replacement,ticket);
    }
    internal void MarkRestoreCutover93(UserTrackRestoreTransaction93 tx)
    {
        RequireNativeConsumed();RequireTransaction93(tx);RequireRestoreFile93(tx);tx.Launch.RequireFreshLease93();
        nativeLease93!.Cutover(tx.Ticket,tx.Previous.World,tx.Previous);
    }
    internal void ConsumeRestoredNative93(UserTrackRestoreTransaction93 tx,TrackNetwork actualNetwork,NativeNormalSession replacement,SnapshotNativeContinuation? checkpoint)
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
    internal void CompleteRestore93(UserTrackRestoreTransaction93 tx,NativeNormalSession actual)
    {
        RequireNativeConsumed();RequireTransaction93(tx);RequireRestoreFile93(tx);
        if(!ReferenceEquals(actual,native)||!ReferenceEquals(actual.World,tx.Candidate))throw new InvalidOperationException("Track restore completion has another native world.");
        tx.Launch.ValidateHost93(tx.Host,actual.World.NativeWorld);
        nativeLease93!.Complete(tx.Ticket,actual.World,actual);pendingRestore93=null;
    }
    internal void AbortRestore93(UserTrackRestoreTransaction93 tx)
    {
        // Cleanup must remain possible after resource retirement; do not require
        // a live GL mesh or resurrect any old native object to cancel authority.
        RequireTransaction93(tx);bool crossed=nativeLease93!.Abort(tx.Ticket);pendingRestore93=null;
        if(crossed){native=null;network=null;}
    }

}
internal sealed class UserTrackRestoreTransaction93
{
    internal readonly UserTrackSourceInput93 Consumer;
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
    internal UserTrackRestoreTransaction93(UserTrackSourceInput93 consumer,UserSessionLoadPlan93 plan,GslHost host,Scene scene,TrackNetwork network,NativeNormalSession previous,TrainSim candidate,SessionSnapshotDoc document,string path,UserSessionLaunchContext93 launch,UserHeightNativeLease93.Ticket ticket)
    {Consumer=consumer;Plan=plan;Host=host;Scene=scene;Network=network;Previous=previous;Candidate=candidate;Document=document;Path=path;Launch=launch;Ticket=ticket;}
}

public sealed partial class TrainzLabWindow
{
    private UserTrackRestoreTransaction93? userTrackRestore93;
    private void BeginUserTrackNativeRestore93(SessionSnapshotDoc doc,TrainSim candidate,string path)
    {
        BeginUserTopologyRestore93(doc,candidate,path);
        var plan=_activeUserSession93;if(plan?.Native.Track93 is not{}height)return;
        if(userTrackRestore93 is not null)throw new InvalidOperationException("Track restore transaction already pending.");
        if(_scene is null||_network is null||_nativeSession is null||_gslHost is null||!ReferenceEquals(_sim,_nativeSession.World))throw new InvalidOperationException("Track restore lost its actual base scene/network/world/host.");
        userTrackRestore93=height.BeginRestore93(plan,_gslHost,_scene,_network,_nativeSession,candidate,doc,path);
    }
    // Immediately BEFORE actual base NativeNormalSession.Dispose; not before
    // candidate/VM validation and not inferred from a possibly unchanged flag.
    private void MarkUserTrackNativeCutover93()
    {
        MarkUserTopologyCutover93();
        if(userTrackRestore93 is not{}tx)return;
        if(!ReferenceEquals(_activeUserSession93,tx.Plan)||!ReferenceEquals(_scene,tx.Scene)||!ReferenceEquals(_network,tx.Network)||!ReferenceEquals(_nativeSession,tx.Previous)||!ReferenceEquals(_sim,tx.Previous.World))throw new InvalidOperationException("Track native cutover is not the authorized live base boundary.");
        tx.Consumer.MarkRestoreCutover93(tx);
    }
    private void ConsumeUserTrackNative93(NativeNormalSessionOrigin origin,SnapshotNativeContinuation? snapshot)
    {
        ConsumeUserTopologyNative93(origin,snapshot);
        var plan=_activeUserSession93;if(plan?.Native.Track93 is not{}height)return;
        var actual=_nativeSession??throw new InvalidOperationException("Track native session is not installed.");
        if(_network is null||!ReferenceEquals(actual.World,_sim)||actual.Origin!=origin)throw new InvalidOperationException("Track native callback has a foreign current world/origin.");
        if(origin==NativeNormalSessionOrigin.Fresh)
        {if(userTrackRestore93 is not null)throw new InvalidOperationException("Fresh callback cannot replace an authorized restored candidate.");height.ConsumeNative(_network,actual);return;}
        var tx=userTrackRestore93??throw new InvalidOperationException("Restored height native callback lacks the verified one-use restore authority.");
        if(!ReferenceEquals(tx.Plan,plan)||!ReferenceEquals(tx.Host,_gslHost)||!ReferenceEquals(tx.Scene,_scene)||!ReferenceEquals(tx.Network,_network)||!ReferenceEquals(tx.Candidate,_sim)||!ReferenceEquals(tx.Document.Native,snapshot))throw new InvalidOperationException("Restored height callback escaped its actual transaction/checkpoint.");
        height.ConsumeRestoredNative93(tx,_network,actual,snapshot);
    }
    private void CompleteUserTrackNativeRestore93()
    {
        CompleteUserTopologyRestore93();
        if(userTrackRestore93 is not{}tx)return;
        if(!ReferenceEquals(_activeUserSession93,tx.Plan)||!ReferenceEquals(_scene,tx.Scene)||!ReferenceEquals(_network,tx.Network)||!ReferenceEquals(_nativeSession?.World,tx.Candidate))throw new InvalidOperationException("Track restore success is not the installed authorized candidate.");
        tx.Consumer.CompleteRestore93(tx,_nativeSession!);userTrackRestore93=null;
    }
    private void AbortUserTrackNativeRestore93()
    {
        AbortUserTopologyRestore93();
        if(userTrackRestore93 is not{}tx)return;
        userTrackRestore93=null;bool crossed=tx.Ticket.CrossedCutover;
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
                try{live.Suspend(new InvalidOperationException("Authorized track restore failed after native cutover; reopen the saved session."));}
                finally
                {
                    try{live.Dispose();}
                    finally{if(ReferenceEquals(live.World.NativeWorld,live.NativeWorld))live.World.UninstallNativeWorld();if(ReferenceEquals(_nativeSession,live))_nativeSession=null;}
                }
            }
        }
        catch(Exception cleanup){DebugLog.Add(DebugSeverity.Error,"track-restore-cleanup",cleanup.ToString());}
        finally
        {
            if(crossed&&ReferenceEquals(_scene,tx.Scene)&&ReferenceEquals(_activeUserSession93,tx.Plan))
                SetShellState(ShellStateKind.Error,"Track restore failed after native cutover; reopen the saved session.");
        }
    }
}
