namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using S=LegacyVmV2Transaction83.Section83;

    /// <summary>Concrete section DTOs for every recovered owner in this recipe.
    /// Remaining native/application participants must supply explicit adapters;
    /// CompleteWith never obtains values from an unrelated live/fresh capture.</summary>
    public static class LegacyVmV2SectionPlan83
    {
        private static readonly JsonSerializerOptions Json=new(CompiledCheckpointValues83.Json){PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
        public static IReadOnlyDictionary<string,S> Recovered(
            LegacyVmV2HostProjection83.InitializedStore83 store,LegacyVmV2HostProjection83.NativeBoundary83 boundary,
            LegacyAchievementUpgrade83 newAchievementEpoch,string currentCatalogueSha,string browserSourceSha,
            string crossingSourceSha,string achievementProviderSha)
        {
            var source=store.Source;var p=store.Projection;LegacyVmV2HostProjection83.ValidateBoundary(p,source,boundary);
            var epoch=newAchievementEpoch.State;
            if(epoch.OriginalSnapshotSha256!=source.Archive.SnapshotSha256||epoch.OriginalNativeSha256!=p.NativeSha256||epoch.BornAtClock!=source.Timeline.Clock||epoch.NativeObservedPrefix!=boundary.NewPostedPrefix)
                throw new InvalidDataException("The NEW participant epoch does not belong to this actual historical/native admission boundary.");
            LegacyAchievementUpgrade83.ValidateInitialAuthority(epoch);
            var states=new Dictionary<string,S>(StringComparer.Ordinal);
            void Add<T>(string name,string schema,T value,string why)=>states.Add(name,new(schema,JsonSerializer.SerializeToElement(value,Json),why));
            Add("host-timeline","trainzlab-host-timeline/1",source.Timeline,"recovered: exact outer/VM/root source clock");
            states.Add("host-runtime",new("trainzlab-host-runtime/1",LegacyVmV2HostProjection83.HostRuntime(p,boundary),"recovered: original profile; NEW: target observation ordinals at accepted source boundary, not old runtime counters"));
            Add("host-output","trainzlab-host-output/1",p.Output,"recovered: original states, schedules, crossing and lever outputs in original registration order");
            Add("signals","trainzlab-signals/1",LegacyVmV2HostProjection83.SignalCheckpoint(p,boundary),"recovered: all native/script signal state; NEW: derived candidate dependency cache and diagnostic epoch");
            Add("sessions","trainzlab-sessions/1",source.Sessions,"recovered: registered inactive profile, no activation/outcome replay; complete initialized objects in legacy-initialized-source");
            Add("driver-players","trainzlab-driver-players/1",source.Players,"recovered: exact old application drivers/player/script-identity absence laws");
            Add("driver-setup","direct-driver-setup83/1",new{catalogSha256=currentCatalogueSha,actors=new Dictionary<string,object>(),setups=new Dictionary<string,object>()},
                "recovered: no admitted native DriverSetup coroutine/actor in actual seed; original initialized DriverSetup object remains in typed initialized source store");
            states.Add("request-lifecycle",new("trainzlab-direct-request-lifecycle/1",LegacyVmV2HostProjection83.InactiveRequests(p,boundary),
                "recovered:19 exact native train identities, no running commands/VM pending work/cab-script instances; NEW: target request tokens/native observer prefix, no historical begin/complete counts claimed"));
            states.Add("session-domain",new("direct-authored-session-domain83/1",LegacyVmV2HostProjection83.SessionDomain(p,browserSourceSha),
                "recovered: no displayed Browser/pending page/deadline; original Init-installed60s cleanup handler; typed QuickDrive/Gcl original helpers are retained, not rerun"));
            Add("crossings","trainzlab-crossings/1",new{sourceSha256=crossingSourceSha,state=p.CrossingOwners},"recovered: actual source crossing auto/state fields and immutable original zone identity");
            Add("legacy-initialized-source","legacy-initialized-source83/1",LegacyVmV2SeedRecipe83.Capture(store),"recovered: exact original file, slot metadata/order, initialized fields and alias graph; no external artifact dependency after save");
            Add("legacy-achievement-upgrade","legacy-achievement-upgrade83/1",epoch,"NEW participant: explicit accepted-clock/input/message epoch; authoritative global progress is not a session snapshot");
            float clock=(float)epoch.BornAtClock;
            Add("achievements","trainzlab-direct-achievements-host/1",new{runtime=newAchievementEpoch.NewRuntimeState(achievementProviderSha),dccActivity=0f,cabActivity=0f,pollClock=clock,
                postedObserved=epoch.NativeObservedPrefix,tutorialCompletions=Array.Empty<string>()},
                "NEW participant: source constructor UI/queue defaults; no accepted input until a real new control event; no historical counters fabricated, no old tutorial completion reissued");
            return states;
        }
        public static IReadOnlyDictionary<string,S> CompleteWith(IReadOnlyDictionary<string,S> recovered,IReadOnlyDictionary<string,S> authoritativeOtherOwners)
        {
            var result=new Dictionary<string,S>(recovered,StringComparer.Ordinal);
            foreach(var p in authoritativeOtherOwners)
            {
                if(string.IsNullOrWhiteSpace(p.Value.Provenance))throw new InvalidDataException("An explicit source/native adapter proof is required: "+p.Key);
                if(!result.TryAdd(p.Key,p.Value))throw new InvalidDataException("A supplemental adapter cannot replace a recovered owner: "+p.Key);
            }
            // The actual configured checkpoint/CreateLegacyDocument and native
            // transaction enforce the complete required inventory, not a magic
            // fixed count from an older build's workboard receipt.
            return result;
        }
    }
}
