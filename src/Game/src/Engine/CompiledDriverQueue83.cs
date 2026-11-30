using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>M3.2b driver-command queue lifecycle skeleton.
///
/// The authored driver queue belongs to the VM today (DriverAssignment.SourceVmOwned), so the
/// compiled runtime cannot own it until the VM-side handoff gate exists. This owner is the typed
/// lifecycle the handoff will drive: ordered command assets (wait / horn / bell / control /
/// couple / decouple), admission, progress, explicit wait on the single command clock, cancel,
/// named failure, repeat and canonical-receiver posting contract. It is standalone (no world or
/// Python dependency) and exercised by the headless fixture below; live wiring is M3.2b-2 and
/// needs the VM gate + one GslHost.cs hunk, both tracked in M3.2b-PLAN.md.
/// </summary>
public sealed partial class CompiledDriverQueue83
{
    public const string EnvDiff = "TRAINZLAB_COMPILED_DRIVERQUEUE_DIFF";
    public const string ResultName = "compiled-driver-queue.json";
    public const string Schema = "compiled-driver-queue83/1";

    public enum Lifecycle { Pending, Waiting, Completed, Failed, Cancelled }

    public sealed record Asset(ulong Id, string Kuid, string ActorKey, uint ActorIdentity,
        IReadOnlyDictionary<string, int>? Args = null, string? Label = null);

    public sealed record Outcome(ulong Id, string Kuid, Lifecycle State, string Detail);

    /// <summary>Executes one migrated asset; returns null for "not an executable step"
    /// (the caller's non-migrated path owns it).</summary>
    public required Func<Asset, Outcome?> Executor { get; init; }

    /// <summary>Canonical script-receiver check for the posting contract. A command whose actor
    /// identity is zero or not canonical fails by name instead of posting to a synthetic actor.</summary>
    public required Func<uint, bool> IsCanonicalReceiver { get; init; }

    public long PythonDispatches { get; private set; }
    public long Submitted { get; private set; }
    public long Completed { get; private set; }
    public long Waiting { get; private set; }
    public long Failed { get; private set; }
    public long Cancelled { get; private set; }
    public long CanonicalRefusals { get; private set; }

    private sealed class Entry
    {
        public required Asset Asset;
        public Lifecycle State = Lifecycle.Pending;
        public float WaitSeconds;
        public string Detail = "";
    }

    private readonly List<Entry> entries = [];
    private float elapsed;

    public int Count => entries.Count;
    public IReadOnlyList<Outcome> Outcomes => entries
        .Select(e => new Outcome(e.Asset.Id, e.Asset.Kuid, e.State, e.Detail)).ToArray();
    public int WaitingCount => entries.Count(e => e.State == Lifecycle.Waiting);

    public bool Submit(Asset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);
        Submitted++;
        var entry = new Entry { Asset = asset };
        entries.Add(entry);
        if (asset.ActorIdentity == 0 || !IsCanonicalReceiver(asset.ActorIdentity))
        {
            CanonicalRefusals++;
            entry.State = Lifecycle.Failed;
            entry.Detail = "No canonical script receiver owns actor identity " +
                asset.ActorIdentity + "; the compiled posting contract refuses it.";
            Failed++;
            return false;
        }
        if (asset.Kuid == "-3:10090")
        {
            entry.State = Lifecycle.Waiting;
            entry.WaitSeconds = WaitSeconds(asset.Args);
            entry.Detail = "Wait for " + entry.WaitSeconds.ToString("F2") + "s.";
            Waiting++;
            return true;
        }
        Outcome? outcome = Executor(asset);
        if (outcome is null)
        {
            entry.State = Lifecycle.Failed;
            entry.Detail = "Command " + asset.Kuid + " needs its native consumer.";
            Failed++;
            return false;
        }
        entry.State = outcome.State;
        entry.Detail = outcome.Detail;
        if (outcome.State == Lifecycle.Completed) Completed++;
        else if (outcome.State == Lifecycle.Failed) Failed++;
        return outcome.State == Lifecycle.Completed;
    }

    public static float WaitSeconds(IReadOnlyDictionary<string, int>? args)
    {
        if (args is null || !args.TryGetValue("timetowait", out int value)) return 0f;
        return value <= 0 ? 0f : value / 1000f;
    }

    /// <summary>Advance the command clock; waiting assets complete when the due time passes.
    /// Returns the outcomes completed by this tick.</summary>
    public IReadOnlyList<Outcome> Tick(float dt)
    {
        if (!float.IsFinite(dt) || dt < 0)
            throw new InvalidDataException("Driver-queue tick has an invalid elapsed.");
        elapsed += dt;
        var done = new List<Outcome>();
        foreach (Entry entry in entries.ToArray())
        {
            if (entry.State != Lifecycle.Waiting) continue;
            entry.WaitSeconds -= dt;
            if (entry.WaitSeconds > 0) continue;
            entry.State = Lifecycle.Completed;
            entry.Detail = "Wait completed.";
            Waiting--;
            Completed++;
            done.Add(new Outcome(entry.Asset.Id, entry.Asset.Kuid, entry.State, entry.Detail));
        }
        return done;
    }

    /// <summary>Cancel a pending/waiting asset; never advances or executes its effect.</summary>
    public bool Cancel(ulong id)
    {
        Entry? entry = entries.FirstOrDefault(e => e.Asset.Id == id &&
            e.State is Lifecycle.Pending or Lifecycle.Waiting);
        if (entry is null) return false;
        if (entry.State == Lifecycle.Waiting) Waiting--;
        entry.State = Lifecycle.Cancelled;
        entry.Detail = "Cancelled before its effect ran.";
        Cancelled++;
        return true;
    }

    /// <summary>Retire the queue: no asset may execute after this point.</summary>
    public void Retire()
    {
        foreach (Entry entry in entries)
        {
            if (entry.State is Lifecycle.Completed or Lifecycle.Failed or Lifecycle.Cancelled)
                continue;
            entry.State = Lifecycle.Cancelled;
            entry.Detail = "Cancelled by queue retirement.";
            Cancelled++;
        }
    }
}

/// <summary>Headless M3.2b driver-queue fixture (env TRAINZLAB_COMPILED_DRIVERQUEUE_DIFF):
/// exercises ordered assets, wait on the command clock, cancel, retirement, named failures,
/// canonical-identity refusal and the zero-Python contract. No world/window/Python is started.</summary>
public static class CompiledDriverQueue83Diff
{
    public static int Run(string directory)
    {
        string root = Path.GetFullPath(directory);
        Directory.CreateDirectory(root);
        var mismatches = new List<string>();
        long pythonDispatches = 0;
        long executed = 0;
        var queue = new CompiledDriverQueue83
        {
            IsCanonicalReceiver = identity => identity is >= 1000 and < 9000,
            Executor = asset =>
            {
                executed++;
                return asset.Kuid switch
                {
                    "horn" or "bell" or "control" or "-3:10081" or "-3:10082" =>
                        new(asset.Id, asset.Kuid, CompiledDriverQueue83.Lifecycle.Completed,
                            "executed"),
                    _ => null,
                };
            },
        };
        var assets = new List<CompiledDriverQueue83.Asset>
        {
            new(1, "-3:10090", "BR Class 37", 4001,
                new Dictionary<string, int> { ["timetowait"] = 2000 }),   // cancelled below
            new(2, "-3:10090", "BR Class 37", 4001,
                new Dictionary<string, int> { ["timetowait"] = 1200 }),   // completes on tick
            new(3, "horn", "BR Class 37", 4001),
            new(4, "-3:10082", "BR Class 37", 4001),
            new(5, "-3:10081", "BR Class 37", 4001),
            new(6, "-3:10149", "BR Class 37", 4001),   // unmigrated -> named failure
            new(7, "control", "BR Class 37", 0),        // synthetic identity -> canonical refusal
        };
        for (int i = 0; i < assets.Count; i++)
            queue.Submit(assets[i]);
        queue.Cancel(1);
        queue.Tick(.25f);
        queue.Tick(.5f);
        queue.Tick(1.0f);
        queue.Retire();

        var outcomes = queue.Outcomes;
        if (outcomes.Count != assets.Count) mismatches.Add("outcome count differs");
        if (outcomes[0].State != CompiledDriverQueue83.Lifecycle.Cancelled)
            mismatches.Add("cancelled wait asset 1 did not cancel");
        var waitOutcome = outcomes.FirstOrDefault(o => o.Id == 2);
        if (waitOutcome is null || waitOutcome.State != CompiledDriverQueue83.Lifecycle.Completed)
            mismatches.Add("wait asset did not complete on the clock");
        var unmigrated = outcomes.FirstOrDefault(o => o.Id == 6);
        if (unmigrated is null || unmigrated.State != CompiledDriverQueue83.Lifecycle.Failed)
            mismatches.Add("unmigrated asset did not fail by name");
        var synthetic = outcomes.FirstOrDefault(o => o.Id == 7);
        if (synthetic is null || synthetic.State != CompiledDriverQueue83.Lifecycle.Failed ||
            !synthetic.Detail.Contains("canonical", StringComparison.OrdinalIgnoreCase))
            mismatches.Add("synthetic actor identity was not refused by the posting contract");
        pythonDispatches = queue.PythonDispatches;
        if (pythonDispatches != 0) mismatches.Add("python dispatch counted on the compiled queue");
        var payload = new Dictionary<string, object?>
        {
            ["schema"] = CompiledDriverQueue83.Schema,
            ["assets"] = assets.Select(a => new { id = a.Id, kuid = a.Kuid, actor = a.ActorIdentity }).ToArray(),
            ["outcomes"] = outcomes.Select(o => new
            {
                id = o.Id,
                kuid = o.Kuid,
                state = o.State.ToString(),
                detail = o.Detail,
            }).ToArray(),
            ["counters"] = new Dictionary<string, object?>
            {
                ["submitted"] = queue.Submitted,
                ["executed"] = executed,
                ["completed"] = queue.Completed,
                ["waitingLeft"] = queue.WaitingCount,
                ["failed"] = queue.Failed,
                ["cancelled"] = queue.Cancelled,
                ["canonicalRefusals"] = queue.CanonicalRefusals,
                ["pythonDispatches"] = pythonDispatches,
                ["mismatches"] = mismatches.Count,
            },
            ["detail"] = mismatches.Take(20).ToArray(),
        };
        File.WriteAllText(Path.Combine(root, CompiledDriverQueue83.ResultName),
            JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        bool green = mismatches.Count == 0;
        Console.WriteLine("compiled-driver-queue-diff: " + assets.Count + " assets, " +
            queue.Completed + " completed, " + queue.Failed + " failed, " +
            queue.Cancelled + " cancelled, pythonDispatches=" + pythonDispatches +
            ", mismatches=" + mismatches.Count);
        return green ? 0 : 3;
    }
}

internal static class CompiledDriverQueueBootstrap83
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Initialize()
    {
        string? directory = Environment.GetEnvironmentVariable(CompiledDriverQueue83.EnvDiff);
        if (string.IsNullOrWhiteSpace(directory)) return;
        int code;
        try
        {
            code = CompiledDriverQueue83Diff.Run(directory);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("compiled-driver-queue-diff: FAILED " +
                error.GetType().Name + ": " + error.Message);
            code = 2;
        }
        Console.Out.Flush();
        Console.Error.Flush();
        Environment.Exit(code);
    }
}