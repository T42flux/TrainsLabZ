namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text.Json;
    using TrainzLab.Assets;
    using S=LegacyVmV2Transaction83.Section83;

    public sealed partial class TrainzLabWindow
    {
        private LegacyVmV2Transaction83.Prepared83 PrepareLegacyR4Candidate84(
            GslHost actualHost,LegacyVmV2Migration83.Prepared83 source,LegacyVmV2HostProjection83.Projection83 projection,
            NormalSessionCandidateService.Result actualState,SessionSnapshotDoc actualDoc,SceneAssets actualAssets,
            IReadOnlyDictionary<string,S> recovered,IReadOnlyDictionary<string,S> authoritativeOther,
            LegacyVmV2Transaction83.Binding83 actualApplicationNative,S originalApplicationNativeState,
            Action<string> bindDetachedCheckpointContext,Action verifyActualCandidateAndGlobalStore,SourceMiscToolsUiContext83 authoritativeWindowSettings)
        {
            string original=source.OriginalSnapshotJson;
            var native=actualDoc.Native??throw new InvalidDataException("Actual detached native document required.");
            verifyActualCandidateAndGlobalStore();
            _=actualHost.ProveLegacyNativeBoundary83(source,projection,actualState.Candidate,actualAssets,native);
            _=LegacySavedProducts83.Prepare(original,actualDoc);
            // Bell UI reads the authoritative prospective trigger packet, never
            // the current host's triggers or a fresh constructor Capture.
            var other=new Dictionary<string,S>(authoritativeOther,StringComparer.Ordinal);
            bool hasTriggers=actualHost.LegacyHasConfiguredTriggers84();
            if(hasTriggers&&!other.ContainsKey("triggers"))
                other.Add("triggers",new("trainzlab-triggers/1",
                    JsonSerializer.SerializeToElement(LegacyInactiveTriggers84.Prepare(original),new JsonSerializerOptions(CompiledCheckpointValues83.Json){PropertyNamingPolicy=JsonNamingPolicy.CamelCase}),
                    "recovered actual empty original sound/stub/turntable/thread/message work; NEW compiled trigger storage/counters from this accepted boundary, not zero historical activity"));
            IReadOnlyDictionary<string,bool> bells=new Dictionary<string,bool>(StringComparer.Ordinal);
            if(hasTriggers)
            {
                var triggerPacket=other["triggers"];
                if(triggerPacket.Schema!="trainzlab-triggers/1")throw new InvalidDataException("Prospective trigger schema differs.");
                var triggers=triggerPacket.State.Deserialize<CompiledTriggerRuntime83.Checkpoint83>(new JsonSerializerOptions(CompiledCheckpointValues83.Json){PropertyNameCaseInsensitive=true})
                    ??throw new InvalidDataException("Prospective trigger state is absent.");
                bells=triggers.Bells;
            }
            var ui=PrepareLegacyProspectiveMiscUi84(actualState,actualDoc,bells,authoritativeWindowSettings);
            var supplemental=new Dictionary<string,S>(StringComparer.Ordinal);
            void Add(string name,string schema,JsonElement state,string why)=>supplemental.Add(name,new(schema,state,why));
            Add("misc-tools","direct-misc-tools83/1",actualHost.PrepareLegacyNewMiscTools83(original,ui),"NEW menu storage; real detached selection/manager, prospective trigger bells and authoritative Window settings; decouple follows ordinary load reset");
            Add("signal-query","source-compiled-signal-query-receipt83/1",actualHost.PrepareLegacyDetachedQueryReceipt83(actualDoc,actualAssets),"actual detached journal/registry and immutable signal slots; acknowledged prefix only");
            Add("vehicle-pfx","source-vehicle-pfx83/1",actualHost.PrepareLegacyVehiclePfxObserver83(original,actualDoc),"NEW observer at actual native ACK; preserved native emitter controls");
            Add("train-schedules","direct-train-schedules83/1",actualHost.PrepareLegacyStoppedTrainSchedules83(original),"exact inactive unscheduled historical driver boundary");
            Add("vehicle-details","direct-vehicle-details83/1",actualHost.PrepareLegacyDetailsPages83(original),"actual original Details-page absence; actual immutable providers");
            Add("presentation","trainzlab-direct-presentation/1",PrepareLegacyInactivePresentation83(original,actualDoc),"NEW pass-through presentation layer on actual saved router clock; ordinary SnapshotUi remains authoritative");
            Add("industries","direct-original-industries83/1",actualHost.PrepareLegacyNewIndustries83(original,actualDoc,actualAssets),"NEW industry storage with actual admitted canonical actors; actual saved vehicle products retained");
            Add("native-track-graph",NativeTrackGraphCheckpoint83.Schema,LegacyActualGraphLedger83.PrepareRequiredLegacyGraph(original,actualDoc),"ledger of this actual native graph, including actual permit wrappers");
            Add("legacy-lifecycle","direct-legacy-lifecycle83/1",actualHost.PrepareLegacyAdmittedLifecycle83(source,projection,actualState.Candidate,actualAssets,native),"source lifecycle inputs; admitted flag follows ordinary full native proof");
            Add("host-junctions","trainzlab-host-junctions/1",LegacyNewHostJunctions84.Prepare(original),
                "NEW compiled host junction request queue; actual original VM/engine pending work absent; saved native point/router/permit state untouched");
            if(!other.ContainsKey("rules")&&actualHost.PrepareLegacyInactiveRules84(original) is{}rulePacket)
                other.Add("rules",rulePacket);
            var complete=LegacyR4Packets84.Compose(recovered,supplemental,other);
            return actualHost.PrepareLegacyWholeCandidate83(complete,actualApplicationNative,originalApplicationNativeState,
                source.Timeline.Clock,bindDetachedCheckpointContext,verifyActualCandidateAndGlobalStore);
        }
    }
}
