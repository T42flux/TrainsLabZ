using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Differential fixture for the compiled scheduler law.
///
/// Reads <c>scheduler-traces.json</c> from the given directory, runs every case
/// through <see cref="NativeSignalScheduler83"/>, and writes
/// <c>scheduler-results.json</c>. It starts no window, loads no world and changes
/// no game state; the paired reference run is
/// <c>artifacts/compiled-gameplay-20261027/scheduler-differential.py</c>, which
/// executes the same traces through the reference
/// <c>src/ScriptVm/native_signal_scheduler.py</c> and compares field by field.
///
/// Every case supplies the object's live dirty word and (optionally) a dirty word
/// the refresh body writes while it runs, so the dirty-during-refresh law is
/// exercised, not assumed.</summary>
public static class CompiledSignalSchedulerCheck83
{
    public const string TracesName="scheduler-traces.json";
    public const string ResultsName="scheduler-results.json";
    public const string Schema="compiled-signal-scheduler-results83/1";

    public static int Run(string directory)
    {
        string root=Path.GetFullPath(directory);
        string traces=Path.Combine(root,TracesName);
        if(!File.Exists(traces))
        {
            Console.Error.WriteLine("compiled-signal-scheduler-check: missing "+traces);
            return 2;
        }
        using JsonDocument document=JsonDocument.Parse(File.ReadAllBytes(traces));
        var rootElement=document.RootElement;
        if(rootElement.GetProperty("schema").GetString()!="compiled-signal-scheduler-traces83/1")
        {
            Console.Error.WriteLine("compiled-signal-scheduler-check: unknown trace schema");
            return 2;
        }
        var results=new List<Dictionary<string,object?>>();
        var totals=new NativeSignalScheduler83();
        foreach(JsonElement testCase in rootElement.GetProperty("cases").EnumerateArray())
        {
            string name=testCase.GetProperty("name").GetString()??"?";
            JsonElement source=testCase.GetProperty("state");
            var state=new NativeSignalScheduler83.Schedule
            {
                Flags=source.GetProperty("flags").GetUInt32(),
                Pending=source.GetProperty("pending").GetInt32(),
                PendingKind=source.GetProperty("pendingKind").GetUInt32(),
                Elapsed=(float)source.GetProperty("elapsed").GetDouble(),
                OwnerState=source.GetProperty("ownerState").GetUInt32(),
                OwnerKind=source.GetProperty("ownerKind").GetUInt32(),
                Cache=source.GetProperty("cache").GetUInt32(),
                CachedKind=(uint)source.GetProperty("cachedKind").GetUInt64(),
            };
            float dt=(float)testCase.GetProperty("dt").GetDouble();
            uint dirty=testCase.GetProperty("dirty").GetUInt32();
            uint refreshDirty=testCase.GetProperty("refreshDirty").GetUInt32();
            uint[] words=testCase.TryGetProperty("randomWords",out JsonElement wordRows)
                ?wordRows.EnumerateArray().Select(v=>v.GetUInt32()).ToArray()
                :Array.Empty<uint>();
            int wordIndex=0;
            bool refreshRan=false,resetRan=false;
            bool ran=totals.Tick(state,dt,ref dirty,
                ()=>{refreshRan=true;dirty=refreshDirty;return true;},
                ()=>wordIndex<words.Length?words[wordIndex++]:0u,
                ()=>{resetRan=true;NativeSignalScheduler83.ResetOwner(state);});
            results.Add(new Dictionary<string,object?>
            {
                ["name"]=name,
                ["ran"]=ran,
                ["refreshRan"]=refreshRan,
                ["resetRan"]=resetRan,
                ["flags"]=state.Flags,
                ["elapsedBits"]=BitConverter.SingleToUInt32Bits(state.Elapsed),
                ["ownerState"]=state.OwnerState,
                ["ownerKind"]=state.OwnerKind,
                ["cache"]=state.Cache,
                ["cachedKind"]=state.CachedKind,
                ["dirtyAfter"]=dirty,
                ["elapsedAfterSecondTick"]=SecondTick(state,dt),
            });
        }
        var output=new Dictionary<string,object?>
        {
            ["schema"]=Schema,
            ["cases"]=results,
            ["counters"]=new Dictionary<string,object?>
            {
                ["ticks"]=totals.Totals.Ticks,
                ["pendingApplied"]=totals.Totals.PendingApplied,
                ["pendingResets"]=totals.Totals.PendingResets,
                ["eligibleDirty"]=totals.Totals.EligibleDirty,
                ["eligibleClean"]=totals.Totals.EligibleClean,
                ["dirtyClears"]=totals.Totals.DirtyClears,
                ["refreshes"]=totals.Totals.Refreshes,
                ["refusals"]=totals.Totals.Refusals,
                ["jitterDraws"]=totals.Totals.JitterDraws,
                ["survivingDirtyWrites"]=totals.Totals.SurvivingDirtyWrites,
            },
        };
        File.WriteAllText(Path.Combine(root,ResultsName),
            JsonSerializer.Serialize(output,new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"compiled-signal-scheduler-check: {results.Count} cases, "+
            $"{totals.Totals.Refreshes} refreshes, {totals.Totals.JitterDraws} jitter draws");
        return 0;
    }

    /// <summary>The same schedule advanced a second time with a clean dirty word,
    /// so the sign-flipped jitter accumulator is observable in the results (a
    /// refreshed body must not be eligible again immediately).</summary>
    private static uint SecondTick(NativeSignalScheduler83.Schedule state,float dt)
    {
        var copy=new NativeSignalScheduler83.Schedule
        {
            Flags=state.Flags,
            Pending=state.Pending,
            PendingKind=state.PendingKind,
            Elapsed=state.Elapsed,
            OwnerState=state.OwnerState,
            OwnerKind=state.OwnerKind,
            Cache=state.Cache,
            CachedKind=state.CachedKind,
        };
        uint dirty=0;
        new NativeSignalScheduler83().Tick(copy,dt,ref dirty,()=>true,()=>0u,null);
        return BitConverter.SingleToUInt32Bits(copy.Elapsed);
    }
}
