namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using Binding=LegacyVmV2Transaction83.Binding83;

    public sealed partial class GslHost
    {
        private LegacyVmV2HostProjection83.InitializedStore83? legacyInitializedOwners83;
        public LegacyVmV2HostProjection83.InitializedStore83? LegacyInitializedOwners83=>legacyInitializedOwners83;
        private static readonly JsonSerializerOptions LegacyOwnerJson83=new(CompiledCheckpointValues83.Json){PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
        private static T LegacyRead83<T>(JsonElement value)=>value.Deserialize<T>(LegacyOwnerJson83)??throw new InvalidDataException("Missing converted legacy owner "+typeof(T).Name);

        /// <summary>Bind concrete existing prepare/read/publish owners. The root
        /// dispatcher must append ALL other actual participants and the native/
        /// application candidate; Prepare rejects any incomplete inventory.</summary>
        internal IReadOnlyList<Binding> LegacyRecoveredParticipantBindings83(
            LegacyVmV2Migration83.Prepared83 source,LegacyVmV2HostProjection83.Projection83 projection)
        {
            if(compiledSessions83 is null||compiledSignalRuntime83 is null||NativeServiceWorld is null)
                throw new InvalidOperationException("Bind the actual detached native world and immutable source metadata first.");
            var result=new List<Binding>();
            result.Add(new("host-timeline","trainzlab-host-timeline/1",value=>
            {var state=LegacyRead83<LegacyVmV2Migration83.Timeline83>(value);if(state.Clock!=source.Timeline.Clock)throw new InvalidDataException("Legacy source clock differs.");return state;},
                ()=>new LegacyVmV2Migration83.Timeline83(LastAuthoritativeSubmittedClock),value=>
            {var state=(LegacyVmV2Migration83.Timeline83)value!;_lastAuthoritativeFrameSeconds=state.Clock;_lastFrameSeconds=state.Clock;LastAcknowledgedVmClock=state.Clock;_frameInFlight=false;_stalls=0;}));
            RuntimeCursors83 Runtime()=>new(compiledRulesObserved83,compiledSessionsObserved83,compiledAiObserved83,compiledTriggersObserved83,compiledTriggersLastClock83,compiledProfileClock83,CurrentSession,new(compiledProfileObjects83));
            result.Add(new("host-runtime","trainzlab-host-runtime/1",value=>
            {
                var saved=LegacyRead83<RuntimeCursors83>(value);
                if(saved.Profile is not{}profile||!profile.Bound||profile.Active||profile.SourceSha256!=source.Profile.SourceSha256||profile.DataSha256!=source.Profile.DataSha256||profile.Id!=source.Profile.Id||
                    saved.Rules!=0||saved.Sessions!=0||saved.Ai!=0||saved.Triggers!=0||saved.TriggerClock!=source.Timeline.Clock||saved.ProfileClock!=source.Timeline.Clock||saved.Objects.Count!=0)
                    throw new InvalidDataException("Legacy inactive profile or explicit new implementation epoch differs.");return saved;
            },()=>Runtime(),value=>
            {var s=(RuntimeCursors83)value!;compiledRulesObserved83=s.Rules;compiledSessionsObserved83=s.Sessions;compiledAiObserved83=s.Ai;compiledTriggersObserved83=s.Triggers;compiledTriggersLastClock83=s.TriggerClock;compiledProfileClock83=s.ProfileClock;CurrentSession=s.Profile;compiledProfileObjects83=s.Objects;}));
            result.Add(new("host-output","trainzlab-host-output/1",value=>
            {
                var s=LegacyRead83<SignalOutput83>(value);
                if(!s.States.Select(x=>x.Index).Order().SequenceEqual(Signals.Select(x=>x.Index).Order())||s.Schedules.Keys.Any(i=>!Signals.Any(v=>v.Index==i))||s.Schedules.Values.Any(v=>!float.IsFinite(v.Elapsed)))
                    throw new InvalidDataException("Legacy signal output population/timer differs.");return s;
            },()=>new SignalOutput83(_states,NativeSignalSchedules.ToDictionary(p=>p.Key,p=>p.Value),_crossingStates,_leverStates),value=>
            {var s=(SignalOutput83)value!;_states=s.States;NativeSignalSchedules=s.Schedules;_crossingStates=s.Crossings;_leverStates=s.Levers;}));
            result.Add(new("sessions","trainzlab-sessions/1",value=>compiledSessions83.PrepareCheckpoint83(LegacyRead83<CompiledSessionRuntime83.Checkpoint83>(value)),()=>compiledSessions83,value=>compiledSessions83=(CompiledSessionRuntime83)value!,v=>((CompiledSessionRuntime83)v).Dispose(),v=>(v as CompiledSessionRuntime83)?.Dispose()));
            result.Add(new("signals","trainzlab-signals/1",value=>compiledSignalRuntime83.PrepareCheckpoint83(LegacyRead83<CompiledSignalRuntime83.Checkpoint83>(value)),()=>compiledSignalRuntime83,value=>compiledSignalRuntime83=(CompiledSignalRuntime83)value!));
            result.Add(new("session-domain","direct-authored-session-domain83/1",value=>PrepareSessionDomain83(LegacyRead83<SessionDomainSaved83>(value)),
                ()=>PrepareSessionDomain83(CaptureSessionDomain83(),readLive:true),value=>PublishSessionDomain83((SessionDomainLive83)value!)));
            result.Add(new("request-lifecycle","trainzlab-direct-request-lifecycle/1",value=>PrepareInProcessRequests83(LegacyRead83<InProcessRequestState83>(value)),
                ()=>ReadLiveInProcessRequests83(),value=>PublishInProcessRequests83((PreparedInProcessRequestState83)value!)));
            result.Add(new("driver-setup","direct-driver-setup83/1",value=>PrepareDirectDriverSetup83(LegacyRead83<DriverSetupSaved83>(value)),()=>CaptureDirectDriverSetup83(),value=>PublishDirectDriverSetup83((DriverSetupSaved83)value!)));
            result.Add(new("driver-players","trainzlab-driver-players/1",value=>
            {var players=LegacyRead83<InProcessDriverPlayerState83[]>(value);NativeDriverPlayerOwner78.ValidateCompiledCheckpoint((_restoringPlayerDriverOwner78??DriversInProcess83).Drivers.ToDictionary(d=>d.IdentityKey),players);return players;},
                ()=>NativeDriverPlayerOwner78.CaptureCompiledCheckpoint((_restoringPlayerDriverOwner78??DriversInProcess83).Drivers),_=>{}));
            result.Add(new("legacy-initialized-source","legacy-initialized-source83/1",value=>
            {
                return LegacyVmV2SeedRecipe83.Rehydrate(LegacyRead83<LegacyVmV2SeedRecipe83.State83>(value),compiledSessions83.Catalog);
            },()=>legacyInitializedOwners83,value=>legacyInitializedOwners83=(LegacyVmV2HostProjection83.InitializedStore83?)value,
                v=>((LegacyVmV2HostProjection83.InitializedStore83)v).Source.Dispose(),v=>(v as LegacyVmV2HostProjection83.InitializedStore83)?.Source.Dispose()));
            return result;
        }
    }
}
