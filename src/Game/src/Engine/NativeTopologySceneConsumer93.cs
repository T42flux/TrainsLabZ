using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Actual Scene/native receipt for the paired topology generation.
/// Uses the existing one-use restore lease and file/host/identity transaction;
/// an edited graph is not accepted by merely setting an assets flag.</summary>
public sealed class NativeTopologySceneConsumer93
{
    private readonly UserNativeTopologyInput93 input;
    public NativeRuntimeConversion93 Conversion {get;private set;}=null!;
    private Scene? scene;
    private NativeNormalSession? native;
    private UserHeightNativeLease93? lease;
    private int thread;
    internal NativeTopologyRestore93? Pending {get;private set;}
    public NativeTopologySceneConsumer93(UserNativeTopologyInput93 source)=>input=source;
    public SceneAssets Prepare(SceneAssets original) => Prepare(original, null);

    internal SceneAssets Prepare(SceneAssets original, RosworthEditorGeometry97f11? closedGeometry,
        bool retainLegacyFreshDwarfs98 = false)
    {
        if(Conversion is not null)throw new InvalidOperationException("Native topology source already prepared.");
        // This is the SAME real source decoder used by Scene's TurntableNetwork,
        // not an empty external-owner set supplied to evade deck ownership.
        var external=TurntableRecord.LoadFromMap(original).Select(t=>unchecked((uint)t.DeckHandle)).ToHashSet();
        var view=input.PrepareColdSource93(original,external,closedGeometry,retainLegacyFreshDwarfs98);Conversion=NativeCompletionBindings93.Require(view);return view;
    }
    public void RequirePrepared(SceneAssets actual)
    {if(Conversion is null||!ReferenceEquals(actual.NativeCompletion93,Conversion))throw new InvalidDataException("Native topology Scene did not adopt its prepared generation.");NativeCompletionBindings93.Require(actual);}
    public void ConsumeScene(Scene actual)
    {
        RequirePrepared(actual.Assets);if(scene is not null||!actual.TerrainMesh.IsGpuResident||!ReferenceEquals(actual.Network.AuthoredRoute,Conversion.Geometry.Source)||!ReferenceEquals(actual.Network.AuthoredTerrain,Conversion.Terrain))
            throw new InvalidOperationException("Actual native topology Scene/network/GPU adoption is absent or repeated.");
        scene=actual;thread=Environment.CurrentManagedThreadId;lease=new();
    }
    public void RequireScene()
    {if(scene is null||Environment.CurrentManagedThreadId!=thread||!scene.TerrainMesh.IsGpuResident)throw new InvalidOperationException("Current native topology Scene is absent, retired or on another thread.");RequirePrepared(scene.Assets);}
    private void CheckNative(NativeNormalSession actual)
    {
        RequireScene();var network=scene!.Network;
        if(actual.Suspended||!ReferenceEquals(actual.World.NativeWorld,actual.NativeWorld)||!ReferenceEquals(actual.World.Network,network)||
            !ReferenceEquals(actual.Route.Source,Conversion.Geometry.Source)||!ReferenceEquals(network.AuthoredRoute,Conversion.Geometry.Source)||!ReferenceEquals(network.AuthoredTerrain,Conversion.Terrain)||
            !ReferenceEquals(actual.Route.Sectors?.TerrainSource93,Conversion.Terrain)||!actual.Route.Sectors.LoadedSectors.SetEquals(Conversion.Terrain.Grids.Keys)||actual.JunctionRecords!=Conversion.JunctionRecords.Count)
            throw new InvalidOperationException("Native topology route/sector/junction/world consumers did not adopt the exact prepared source.");
    }
    public void ConsumeFresh(NativeNormalSession actual)
    {CheckNative(actual);if(native is not null||actual.Origin!=NativeNormalSessionOrigin.Fresh)throw new InvalidOperationException("Native topology fresh receipt is one-use.");lease!.BindFresh(actual.World,actual);native=actual;}
    public void RequireNative()
    {RequireScene();if(native is null)throw new InvalidOperationException("Current native topology has no real native consumer.");CheckNative(native);lease!.Require(native.World,native);}
    internal UserTrackRegistrationInput53 Registration(TrainSim actual)
    {RequireScene();if(!ReferenceEquals(actual.Network,scene!.Network))throw new InvalidDataException("Topology registration uses another world network.");return new UserTrackRegistrationInput53(this,scene.Assets,actual);}
    internal void RequireNetwork(TrackNetwork actual)
    {RequireScene();if(!ReferenceEquals(actual,scene!.Network)||!ReferenceEquals(actual.AuthoredRoute,Conversion.Geometry.Source)||!ReferenceEquals(actual.AuthoredTerrain,Conversion.Terrain))throw new InvalidDataException("Current topology registration network changed.");}
    internal NativeTopologyRestore93 BeginRestore(UserSessionLoadPlan93 plan,GslHost host,NativeNormalSession previous,TrainSim candidate,SessionSnapshotDoc doc,string path)
    {
        RequireNative();var launch=plan.Launch;var replacement=plan.RestoreLaunch;
        if(!ReferenceEquals(plan.TopologyConsumer93,this)||!ReferenceEquals(native,previous)||previous.Origin!=NativeNormalSessionOrigin.Fresh||ReferenceEquals(candidate,previous.World)||candidate.NativeWorld is not null||doc.Native is null||Pending is not null||
            launch is null||replacement is null||ReferenceEquals(launch,replacement)||plan.Opened is null||host.CurrentSession?.Id!=plan.Row.Session.Id||launch.ProgressScope93 is null||replacement.ProgressScope93?.Namespace!=launch.ProgressScope93.Namespace)
            throw new InvalidOperationException("Topology restore needs its actual fresh base and distinct verified replacement lease/world/checkpoint.");
        launch.ValidateHost93(host,previous.World.NativeWorld);replacement.RequireFreshLease93();replacement.VerifyCurrentInputs();
        UserHeightRestoreInput93.Validate(path,plan.RestorePath,plan.RestoreSha256,doc.UserSession93,plan.SavedIdentity,plan.Opened.SaveIdentity);
        return Pending=new(this,plan,host,scene!,previous,candidate,doc,path,replacement,lease!.Prepare(replacement,doc.Native,previous.World,previous,candidate));
    }
    private void CheckRestore(NativeTopologyRestore93 tx,bool verifyFiles=true)
    {
        if(Environment.CurrentManagedThreadId!=thread||!ReferenceEquals(Pending,tx)||!ReferenceEquals(tx.Consumer,this)||!ReferenceEquals(tx.Scene,scene)||!ReferenceEquals(tx.Plan.TopologyConsumer93,this)||!ReferenceEquals(tx.Launch,tx.Plan.RestoreLaunch))
            throw new InvalidOperationException("Topology restore has a stale or foreign source/scene/lease owner.");
        if(verifyFiles){UserHeightRestoreInput93.Validate(tx.Path,tx.Plan.RestorePath,tx.Plan.RestoreSha256,tx.Document.UserSession93,tx.Plan.SavedIdentity,tx.Plan.Opened?.SaveIdentity);tx.Launch.VerifyCurrentInputs();}
    }
    internal void Cutover(NativeTopologyRestore93 tx)
    {RequireNative();CheckRestore(tx);tx.Launch.RequireFreshLease93();lease!.Cutover(tx.Ticket,tx.Previous.World,tx.Previous);}
    internal void ConsumeRestored(NativeTopologyRestore93 tx,NativeNormalSession actual,SnapshotNativeContinuation? checkpoint)
    {
        RequireScene();CheckRestore(tx);UserHeightNativeLease93.RequireOrigins(tx.Previous.Origin,actual.Origin);
        if(!ReferenceEquals(actual.World,tx.Candidate)||!ReferenceEquals(checkpoint,tx.Document.Native))throw new InvalidDataException("Restored topology world/checkpoint differs from the authorized candidate.");
        tx.Launch.RequireReservedForHeightRestore93(tx.Host,tx.Candidate);CheckNative(actual);lease!.Adopt(tx.Ticket,tx.Launch,checkpoint!,actual.World,actual);native=actual;
    }
    internal void Complete(NativeTopologyRestore93 tx,NativeNormalSession actual)
    {RequireNative();CheckRestore(tx);if(!ReferenceEquals(native,actual))throw new InvalidOperationException("Topology restore completion has another native owner.");tx.Launch.ValidateHost93(tx.Host,actual.World.NativeWorld);lease!.Complete(tx.Ticket,actual.World,actual);Pending=null;}
    internal bool Abort(NativeTopologyRestore93 tx)
    {CheckRestore(tx,false);bool crossed=lease!.Abort(tx.Ticket);Pending=null;if(crossed)native=null;return crossed;}
}

internal sealed record NativeTopologyRestore93(NativeTopologySceneConsumer93 Consumer,UserSessionLoadPlan93 Plan,GslHost Host,Scene Scene,NativeNormalSession Previous,
    TrainSim Candidate,SessionSnapshotDoc Document,string Path,UserSessionLaunchContext93 Launch,UserHeightNativeLease93.Ticket Ticket);

public sealed partial class TrainzLabWindow
{
    private NativeTopologyRestore93? topologyRestore93;
    private void BeginUserTopologyRestore93(SessionSnapshotDoc doc,TrainSim candidate,string path)
    {
        if(_activeUserSession93?.TopologyConsumer93 is not{} consumer)return;
        if(topologyRestore93 is not null||_gslHost is null||_nativeSession is null||_scene is null||!ReferenceEquals(_nativeSession.World,_sim))throw new InvalidOperationException("Topology restore has no unique current native base.");
        topologyRestore93=consumer.BeginRestore(_activeUserSession93,_gslHost,_nativeSession,candidate,doc,path);
    }
    private void MarkUserTopologyCutover93()
    {
        if(topologyRestore93 is not{}tx)return;
        if(!ReferenceEquals(_activeUserSession93,tx.Plan)||!ReferenceEquals(_scene,tx.Scene)||!ReferenceEquals(_nativeSession,tx.Previous)||!ReferenceEquals(_sim,tx.Previous.World))throw new InvalidOperationException("Topology native cutover escaped its actual live base boundary.");
        tx.Consumer.Cutover(tx);
    }
    private void ConsumeUserTopologyNative93(NativeNormalSessionOrigin origin,SnapshotNativeContinuation? checkpoint)
    {
        if(_activeUserSession93?.TopologyConsumer93 is not{}consumer)return;var actual=_nativeSession??throw new InvalidOperationException("Topology native session is absent.");
        if(!ReferenceEquals(actual.World,_sim)||actual.Origin!=origin)throw new InvalidOperationException("Topology native callback has a foreign world/origin.");
        if(origin==NativeNormalSessionOrigin.Fresh){if(topologyRestore93 is not null)throw new InvalidOperationException("Fresh topology cannot overwrite a pending restore.");consumer.ConsumeFresh(actual);return;}
        var tx=topologyRestore93??throw new InvalidOperationException("Restored topology callback lacks its one-use transaction.");
        if(!ReferenceEquals(tx.Plan,_activeUserSession93)||!ReferenceEquals(tx.Host,_gslHost)||!ReferenceEquals(tx.Scene,_scene)||!ReferenceEquals(tx.Candidate,_sim))throw new InvalidOperationException("Topology restore callback escaped its authorized host/scene/candidate.");
        consumer.ConsumeRestored(tx,actual,checkpoint);
    }
    private void CompleteUserTopologyRestore93()
    {if(topologyRestore93 is not{}tx)return;if(!ReferenceEquals(_activeUserSession93,tx.Plan)||!ReferenceEquals(_scene,tx.Scene)||!ReferenceEquals(_nativeSession?.World,tx.Candidate))throw new InvalidOperationException("Topology completion has another installed candidate.");tx.Consumer.Complete(tx,_nativeSession!);topologyRestore93=null;}
    private void AbortUserTopologyRestore93()
    {
        if(topologyRestore93 is not{}tx)return;topologyRestore93=null;bool crossed=tx.Ticket.CrossedCutover;
        try
        {
            tx.Consumer.Abort(tx);
            if(crossed&&ReferenceEquals(_scene,tx.Scene)&&ReferenceEquals(_activeUserSession93,tx.Plan)&&_nativeSession is{}live&&(ReferenceEquals(live,tx.Previous)||ReferenceEquals(live.World,tx.Candidate)))
            {
                StopScenerySounds();_scene.UnbindVehicleAnimations();
                try{live.Suspend(new InvalidOperationException("Authorized topology restore failed after cutover; reopen the saved session."));}
                finally{try{live.Dispose();}finally{if(ReferenceEquals(live.World.NativeWorld,live.NativeWorld))live.World.UninstallNativeWorld();if(ReferenceEquals(_nativeSession,live))_nativeSession=null;}}
            }
        }
        catch(Exception error){DebugLog.Add(DebugSeverity.Error,"topology-restore-cleanup",error.ToString());}
        finally{if(crossed&&ReferenceEquals(_scene,tx.Scene)&&ReferenceEquals(_activeUserSession93,tx.Plan))SetShellState(ShellStateKind.Error,"Topology restore failed after native cutover; reopen the saved session.");}
    }
}
