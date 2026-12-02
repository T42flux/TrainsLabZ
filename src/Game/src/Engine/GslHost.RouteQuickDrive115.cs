using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    public NativeRouteQuickDriveIdentity115? RouteQuickDrive115 {get;private set;}
#if TRAINZLAB_SURVEYOR_90S1
    private (Surveyor.EditorIntegration.SurveyorAuthoringDocument93 Document, string Map,
        RouteOnlyPlaytestSave98 Save)? classicLocalRules98;
#endif

    /// <summary>Fresh-route default construction is separate from authored
    /// profile registration. A cold load prepares definitions without activation;
    /// its typed checkpoint later publishes the saved lifecycle exactly once.</summary>
    public void RegisterRouteQuickDrive115(SceneAssets assets,TrainSim world,double clock,bool restoring)
    {
        var identity=assets.RouteQuickDrive115??throw new InvalidDataException("No actual route-only launch identity.");
        identity.Validate(assets);
        bool hasMapStock = assets.HasVerifiedRouteOnlyPopulation98 &&
            world.Trains.Sum(train => train.Vehicles.Count) == assets.NativeRemainingPlan93!.Vehicles.Members.Count;
        if(!IsInProcess83||_frameInFlight||CurrentSession is not null||!double.IsFinite(clock)||clock<0||
            !hasMapStock && (assets.Consists.Count!=0||world.Trains.Count!=0)||
            compiledSessions83?.Sessions.Values.Any(s=>s.State!=CompiledSessionState83.Registered)==true)
            throw new InvalidOperationException("Route default construction requires a fresh empty world/host.");
        if(!ReferenceEquals(NativeServiceWorld,world))BindNativeWorld(world);
        RouteQuickDrive115=identity;
#if TRAINZLAB_SURVEYOR_90S1
        classicLocalRules98 = null;
        if (assets.ClassicLocalAuthoring98 is { Rules.Length: > 0 } authoring)
            classicLocalRules98 = (authoring, assets.MapId, assets.RoutePlaytest98
                ?? throw new InvalidDataException("Local rules require their saved editor envelope."));
#endif
        // Native route signal construction may have attached the dormant base
        // catalogue. No authored roots have started; install the generated entry
        // before any rule actor, source frame or checkpoint is admitted.
        compiledSessions83?.Dispose();compiledSessions83=null;compiledSessionsInit83=false;
        var runtime=EnsureCompiledSessions()??throw new InvalidDataException(compiledSessionsError83??"No route default runtime.");
        ConfigureDirectSessionBrowser83(Path.Combine(assets.AssetsDir,"local"));
        ResetCompiledSessionDomain83();compiledProfileObjects83.Clear();compiledProfileClock83=clock;
        if(runtime.PrepareDirectSession83(identity.RuntimeId)!=5)
            throw new InvalidDataException("Original route default definitions are incomplete.");
#if TRAINZLAB_SURVEYOR_90S1
        string? localRuntime = null;
        if (classicLocalRules98 is { } local)
        {
            localRuntime = Surveyor.EditorIntegration.ClassicLocalRules98.RuntimeId(local.Document.ClassicLocalSessionId98!);
            if (runtime.PrepareDirectSession83(localRuntime) != local.Document.Rules.Length)
                throw new InvalidDataException("The local session rule definitions are incomplete.");
        }
#endif
        if (!restoring)
        {
            runtime.Activate(identity.RuntimeId);
#if TRAINZLAB_SURVEYOR_90S1
            if (localRuntime is not null)
            {
                runtime.ResetNewLocalLists98(localRuntime);
                runtime.Activate(localRuntime);
            }
#endif
            runtime.Step(clock);
        }
    }

    internal bool TryReadRouteQuickDriveEditing115(TrainSim world,out bool preplanned,out string? refusal)
    {
        preplanned=false;refusal="The route's original QuickDrive default owner is unavailable.";
        if(!IsInProcess83||!ReferenceEquals(NativeServiceWorld,world)||CurrentSession is not null||
            RouteQuickDrive115 is not{}identity||compiledSessions83 is not{UsesDirectAuthoredPrograms:true}runtime||
            !runtime.Sessions.TryGetValue(identity.RuntimeId,out var session)||
            session.Entry.SourceSha256!=identity.NativeDefaultsSha256||session.Entry.DataSha256!=identity.Hash||
            session.Entry.Kuid.Length!=0)return false;
        var rules=session.Rules.Values.Where(r=>r.ClassName=="QuickDrive").ToArray();
        if(rules.Length!=1||rules[0].RuleIndex!=3||rules[0].ProgramSha256!=session.Entry.Rule(3)?.ProgramSha256||
            rules[0].State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused||rules[0].PropertiesJson is null)return false;
        try
        {
            using var properties=JsonDocument.Parse(rules[0].PropertiesJson);
            var flag=CompiledSessionProperties83.Find(properties.RootElement,"isPrePlannedSession");
            if(flag is null||flag.Value.ValueKind!=JsonValueKind.Number||!flag.Value.TryGetInt32(out int value)||value!=0)return false;
        }
        catch(JsonException){return false;}
        refusal=null;return true;
    }
}
