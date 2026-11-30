using System.Text.Json;
using TrainzLab.Assets;
using Section=TrainzLab.Engine.LegacyVmV2Transaction83.Section83;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    internal LegacyVmV2HostProjection83.InitializedStore83 ReadLegacyR6Source86(LegacyVmV2SeedRecipe83.State83 archive)
    {
        EnsureCompiledSessions();EnsureCompiledRules();EnsureCompiledAi();EnsureCompiledCommands();
        return LegacyVmV2SeedRecipe83.Rehydrate(archive,compiledSessions83?.Catalog
            ??throw new InvalidOperationException("Actual detached source catalogue is absent."));
    }
    internal IReadOnlyDictionary<string,Section> PrepareLegacyR6Recovered86(
        LegacyVmV2HostProjection83.InitializedStore83 original,LegacyAchievementUpgrade83 epoch,
        SessionSnapshotDoc doc,SceneAssets assets)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No detached native source world.");
        var boundary=ProveLegacyNativeBoundary83(original.Source,original.Projection,world,assets,doc.Native!);
        inProcessCrossings83??=new(InProcessRegistry83!,compiledSignalMapDir83);
        ConfigureDirectSessionBrowser83(Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..")));
        return LegacyVmV2SectionPlan83.Recovered(original,boundary,epoch,
            compiledSessions83!.Catalog.ContentSha256,DirectBrowserSourceSha25683
                ??throw new InvalidDataException("Actual Browser source hash is absent."),
            inProcessCrossings83.SourceSha256,directAchievements83?.CatalogSha256
                ??throw new InvalidDataException("Actual achievement provider catalogue hash is absent."));
    }

    internal IReadOnlyDictionary<string,Section> PrepareLegacyR6Other86(string original,SessionSnapshotDoc doc,SceneAssets assets)
    {
        // Exact original VM has no active threads, queued messages or commands.
        // New storage below starts at acceptance, not at an invented historical
        // zero-activity epoch. The archived original instances remain recovered.
        _=LegacyInactiveTriggers84.Prepare(original);
        using var outer=JsonDocument.Parse(original);
        using var vm=JsonDocument.Parse(outer.RootElement.GetProperty("vmStatics").GetString()!);
        foreach(var node in vm.RootElement.GetProperty("nodes").EnumerateArray())
            if(node.TryGetProperty("library",out var library)&&library.ValueKind==JsonValueKind.String&&
                (library.GetString() is "portaltunnel" or "portaltunnelinfo"))
                throw new InvalidDataException("An initialized original Portal instance needs its actual coroutine adapter, not NEW storage.");
        var json=new JsonSerializerOptions(CompiledCheckpointValues83.Json){PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
        var result=new Dictionary<string,Section>(StringComparer.Ordinal);
        void Add<T>(string key,string schema,T packet,string evidence)=>result.Add(key,new(schema,JsonSerializer.SerializeToElement(packet,json),evidence));
        Add("session-conditions","direct-authored-native-conditions83/1",
            new ConditionsSaved83(compiledSessions83?.Catalog.ContentSha256??throw new InvalidOperationException("Actual source catalogue absent."),
                null,new(StringComparer.Ordinal),new(StringComparer.Ordinal)),
            "NEW compiled condition observer storage after exact original inactive/no-pending boundary; all original initialized paused condition objects remain in recovered legacy-initialized-source, no condition activation/result is invented");
        // Original source metadata plus admitted canonical native actors are the
        // authority. No host Capture or authored replacement train fleet is read.
        var source=NativeIndustrySource83.LoadPortals(Path.Combine(assets.AssetsDir,"maps",assets.MapId));
        var actors=new Dictionary<int,uint>();var owners=new Dictionary<int,NativePortalRuntime83.Saved>();
        foreach(var portal in source.Industries)
        {
            string key=portal.RecordOffset.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if(!doc.Native!.World.ObjectIdentities.TryGetValue(key,out uint actor)||actor==0||actors.Values.Contains(actor))
                throw new InvalidDataException("Legacy Portal requires its actual admitted canonical native actor.");
            actors.Add(portal.RecordOffset,actor);
            // Source constructor has real services bound to this detached world;
            // no event, Tick, scan, emission, random call or success callback runs.
            // This is explicitly NEW Portal storage, after original absence proof.
            owners.Add(portal.RecordOffset,CreateDirectPortalRuntime83(portal,actor).Capture());
        }
        var triggerStorage=CreateDirectPortalTriggers83(source,actors);
        ulong prefix=doc.Native!.World.SourceScriptRouter?.Acknowledged
            ??throw new InvalidDataException("Actual native router acceptance prefix is absent.");
        Add("portals","direct-original-portals83/1",new DirectPortalCheckpoint83(source.SourceSha256,actors,triggerStorage.Capture(),owners,prefix),
            "NEW original-source Portal/zone storage after byte-exact absence of initialized old Portal instances and all pending VM work; actual canonical native map identities and ACK acceptance prefix; no old Portal activity inferred");
        if(compiledAi83 is not null)
            Add("ai",CompiledAiRuntime83.CheckpointSchema,new CompiledAiRuntime83.CaptureState(CompiledAiRuntime83.CheckpointSchema,
                doc.SimClock,0,false,new(0,0,0,0,0,0,0,0,0,0,0,0,0),Array.Empty<CompiledAiRuntime83.SavedInstance>(),
                Array.Empty<CompiledAiDecision83>(),Array.Empty<CompiledRuleEvent83>(),Array.Empty<CompiledRuleEvent83>()),
                "NEW compiled AI observation epoch at acceptance; exact original has no active thread/command/inbox; not recovered historical diagnostic counts");
        if(compiledCommands83 is not null)
        {
            SortedDictionary<string,long> Epoch(string keys)=>new(keys.Split(' ').ToDictionary(k=>k,_=>0L),StringComparer.Ordinal);
            Add("commands","trainzlab-commands/1",new CompiledCommandRuntime83.Checkpoint83(0,
                Array.Empty<CompiledCommandRuntime83.PendingCheckpoint83>(),Array.Empty<CompiledCommandRuntime83.CommandResult>(),
                Array.Empty<CompiledCommandRuntime83.PostedCheckpoint83>(),
                new(new(StringComparer.Ordinal),Epoch("PostsPosted PairsCoupled PairsDecoupled BadCouples Repairs BreakageEnables RefusedPosts")),
                Epoch("Submitted Admitted Completed Waiting Cancelled Failed PythonDispatches DrivenLocoHorns ConsistHorns FirstMappedFallbackHorns RefusedHorns")),
                "NEW optional compiled command/capability observation epoch after exact original pending-work absence; original native coupler/control state remains authoritative");
        }
        return result;
    }
}
