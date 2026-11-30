using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

// M7 staged fixture (task-67). Runs headless before the window starts when
// TRAINZLAB_COMPILED_TRIGGERS_DIFF=<dir> is set and exits 0 only when every check is green.
// It never starts a window, a Python host, audio or the world: the recording host below is the
// only owner seam. The default-OFF gate is proven structurally in the same process (the runtime
// allocates nothing and rejects every enqueue before the fixture-forced mode is enabled).

public sealed class CompiledTriggerRecordingHost83 : ICompiledTriggerHost83
{
    public sealed record Delivery(string Kind, string Key, string Value, string Detail);

    public double ClockSeconds { get; set; }
    public bool AudioDeviceReady { get; set; } = true;
    public List<Delivery> Deliveries { get; } = [];
    public List<string> Logs { get; } = [];

    public bool StartSound(string id, string sourceKey, float gain, bool loop,
        string eventKind, string? assetKuid)
    {
        Deliveries.Add(new("sound", sourceKey, id,
            "gain=" + gain.ToString("F2") + " loop=" + loop + " kind=" + eventKind +
            " asset=" + (assetKuid ?? "-")));
        return true;
    }
    public bool StopSound(string id, string sourceKey)
    {
        Deliveries.Add(new("sound-stop", sourceKey, id, ""));
        return true;
    }
    public bool StartHorn(string trainStableKey, string hornId, string sourceKey)
    {
        Deliveries.Add(new("horn", trainStableKey, hornId, ""));
        return true;
    }
    public bool ReleaseHorn(string trainStableKey) => true;
    public bool SetBell(string trainStableKey, bool on)
    {
        Deliveries.Add(new("bell", trainStableKey, on ? "on" : "off", ""));
        return true;
    }
    public bool TriggerScenerySound(string sceneryKey, string sample, bool loop)
    {
        Deliveries.Add(new("scenery", sceneryKey, sample, loop ? "loop" : "one-shot"));
        return true;
    }
    public bool TriggerVehicleAssetSound(string assetKuid, string trigger, string sourceKey)
    {
        Deliveries.Add(new("vehicle-asset", sourceKey, assetKuid, trigger));
        return true;
    }
    public bool PlayJunctionPass(string junctionKey, float speedKmh)
    {
        Deliveries.Add(new("junction", junctionKey, speedKmh.ToString("F1"), ""));
        return true;
    }
    public bool PlayCouplingSlack(string memberStableKey, int variant,
        CompiledTriggerImpactKey83 impact)
    {
        Deliveries.Add(new("slack", memberStableKey, "fx_slack" + variant,
            impact.Canonical));
        return true;
    }
    public bool PortalEnter(string trainStableKey, string portalStableKey, string direction)
    {
        Deliveries.Add(new("portal", portalStableKey, trainStableKey, direction));
        return true;
    }
    public bool TurntableCommand(string turntableKey, string method, bool stop)
    {
        Deliveries.Add(new("turntable", turntableKey, method, stop ? "stop" : "run"));
        return true;
    }
    public void Log(string message) => Logs.Add(message);
}

public static class CompiledTriggerRuntime83Diff
{
    public const string Schema = "compiled-triggers-runtime/1";
    public const string ResultName = "compiled-triggers-runtime.json";

    public static int Run(string directory)
    {
        string root = Path.GetFullPath(directory);
        Directory.CreateDirectory(root);
        var mismatches = new List<string>();
        var checks = new List<object>();

        void Check(string name, bool ok, string detail)
        {
            checks.Add(new { name, ok, detail });
            if (!ok) mismatches.Add(name + ": " + detail);
        }

        // ---- 1. default-OFF gate: nothing allocates or delivers without the opt-in.
        var offHost = new CompiledTriggerRecordingHost83();
        using (var off = new CompiledTriggerRuntime83(offHost))
        {
            CompiledTriggerEvent83 sound = Sound("door_close", "scenery:1", loop: false);
            bool offEnqueued = off.Enqueue(sound);
            int offAdvanced = off.Advance(.1);
            Check("default-off refuses every enqueue and allocates no delivery",
                !offEnqueued && offAdvanced == 0 && offHost.Deliveries.Count == 0 &&
                off.Counters.OffRejections == 2,
                "enqueued=" + offEnqueued + " advanced=" + offAdvanced +
                " deliveries=" + offHost.Deliveries.Count + " off=" + off.Counters.OffRejections);
            Check("default-off structural python floor", off.PythonDispatches == 0,
                "pythonDispatches=" + off.PythonDispatches);
        }

        CompiledTriggerRuntime83.ForceActiveForFixture("verify");
        var host = new CompiledTriggerRecordingHost83 { ClockSeconds = 0 };
        using var runtime = new CompiledTriggerRuntime83(host);

        // ---- 2. SND-13 device-required receipt.
        host.AudioDeviceReady = false;
        bool deviceRefused = !runtime.Enqueue(Sound("horn_loop", "scenery:2"));
        var afterDevice = runtime.Counters;
        host.AudioDeviceReady = true;
        Check("SND-13 audio device required: delivery refused with a receipt",
            deviceRefused && afterDevice.DeviceRefusals == 1 && host.Deliveries.Count == 0,
            "refused=" + deviceRefused + " deviceRefusals=" + afterDevice.DeviceRefusals);

        // ---- 3. shared clock / due delivery.
        bool first = runtime.Enqueue(Sound("one", "scenery:3"));
        bool second = runtime.Enqueue(Sound("two", "scenery:4", dueClock: .4));
        int tick1 = runtime.Advance(.1);
        int tick2 = runtime.Advance(.2);
        int tick3 = runtime.Advance(.15);
        Check("shared audio clock delivers due events in clock order",
            first && second && tick1 == 1 && tick2 == 0 && tick3 == 1 &&
            Math.Abs(runtime.AudioClock - .45) < 1e-6 &&
            host.Deliveries.Count(d => d.Kind == "sound") == 2,
            "ticks=" + tick1 + "/" + tick2 + "/" + tick3 + " clock=" + runtime.AudioClock);

        // ---- 4. loop / one-shot explicit state.
        bool loopEnq = runtime.Enqueue(Sound("piston", "vehicle:1", loop: true));
        bool oneShotEnq = runtime.Enqueue(Sound("clank", "vehicle:1", oneShot: true));
        runtime.Advance(.05);
        var loopState = runtime.Counters;
        bool loopActive = runtime.IsLoopActive("piston");
        bool stopEnq = runtime.Enqueue(SoundStop("piston", "vehicle:1"));
        runtime.Advance(.05);
        Check("loop/one-shot state is explicit and a stop retires the loop",
            loopEnq && oneShotEnq && loopActive && stopEnq &&
            loopState.LoopRetirements >= 1 && loopState.OneShotRetirements >= 1 &&
            !runtime.IsLoopActive("piston"),
            "loop=" + loopActive + " afterStop=" + runtime.IsLoopActive("piston") +
            " loopRetire=" + loopState.LoopRetirements);

        // ---- 5. one-impact-one-event (SND-06).
        var impactA = Impact("car:1", "car:2", "contact:7");
        var impactB = Impact("car:1", "car:2", "contact:8");
        bool slack1 = runtime.Enqueue(Slack("car:1", 1, impactA));
        bool slackDup = runtime.Enqueue(Slack("car:1", 1, impactA));
        bool slack2 = runtime.Enqueue(Slack("car:1", 2, impactB));
        runtime.Advance(.3);
        var afterSlack = runtime.Counters;
        Check("one physical impact produces exactly one coupling event",
            slack1 && !slackDup && slack2 && afterSlack.CouplingSlackEvents == 2 &&
            afterSlack.DuplicateImpactsSuppressed == 1,
            "delivered=" + afterSlack.CouplingSlackEvents + " dup=" +
            afterSlack.DuplicateImpactsSuppressed);

        // ---- 6. invalid impact key refused (failing-first negative).
        bool invalidImpact = runtime.Enqueue(new CompiledTriggerEvent83(0,
            CompiledTriggerKind83.CouplingSlack, "car:9",
            ImpactKey: new CompiledTriggerImpactKey83("car:9", "car:9", "contact:1")));
        Check("coupling event with an invalid ImpactKey is refused", !invalidImpact,
            "accepted=" + invalidImpact);

        // ---- 7. horn precedence matrix (SND-03/04/05).
        var vehicleHorns = new Dictionary<string, string>
        {
            ["car:37"] = "horn_hs_n12_37",
            ["car:37b"] = "horn_hs_n12_37b",
        };
        string? driven = runtime.ResolveHorn("car:37b", vehicleHorns, "consist_horn");
        string? fallback = runtime.ResolveHorn("car:37b", vehicleHorns, "consist_horn");
        string? consist = runtime.ResolveHorn("car:missing", vehicleHorns, "consist_horn");
        string? none = runtime.ResolveHorn("car:missing", vehicleHorns, null);
        bool genericRefused = !runtime.Enqueue(new CompiledTriggerEvent83(0,
            CompiledTriggerKind83.Horn, "train:BR Class 37", Name: "horn_loco"));
        runtime.Advance(.05);
        Check("horn precedence is driven-cab then consist then named refusal",
            driven == "horn_hs_n12_37b" && fallback == "horn_hs_n12_37b" &&
            consist == "consist_horn" && none is null && genericRefused &&
            runtime.Counters.GenericHornRefusals >= 1,
            "driven=" + (driven ?? "-") + " consist=" + (consist ?? "-") +
            " none=" + (none ?? "-") + " genericRefused=" + genericRefused);

        // ---- 8. slack per impact, latency probe (SND-07).
        runtime.Enqueue(Slack("car:3", 0, Impact("car:3", "car:4", "contact:9")));
        runtime.Enqueue(new CompiledTriggerEvent83(0, CompiledTriggerKind83.Horn,
            "native-train:1", Name: "horn_hs_n12_37"));
        runtime.Advance(.25);
        Check("SND-07 records command->first-voice latency per impact",
            runtime.HornLatencySamples >= 1 &&
            runtime.HornLatencyLastSeconds >= 0,
            "samples=" + runtime.HornLatencySamples + " last=" +
            runtime.HornLatencyLastSeconds);

        // ---- 9. portal stable identity survives reorder; positional keys refused.
        bool portalA = runtime.Enqueue(Portal("native-train:3000027184", "portal:447264:9",
            "enter"));
        bool portalB = runtime.Enqueue(Portal("native-train:3000027185", "portal:447264:9",
            "leave"));
        bool portalIndex = runtime.Enqueue(Portal("0", "1", "enter"));
        bool portalIndex2 = runtime.Enqueue(Portal("native-train:1", "3", "enter"));
        runtime.Advance(.05);
        var portalDeliveries = host.Deliveries.Where(d => d.Kind == "portal").ToArray();
        var afterPortal = runtime.Counters;
        Check("portal identity is the stable authoring/train key, never a list index",
            portalA && portalB && !portalIndex && !portalIndex2 &&
            afterPortal.PortalEvents == 2 && afterPortal.PortalIdentityRefusals == 2 &&
            portalDeliveries.Length == 2 &&
            portalDeliveries[0].Key == "portal:447264:9",
            "events=" + afterPortal.PortalEvents + " refusals=" +
            afterPortal.PortalIdentityRefusals);

        // ---- 10. turntable single binding + one command queue.
        string[] seven = ["tt:deck", "tt:stop", "tt:reverse", "tt:step", "tt:control",
            "tt:state", "tt:view"];
        bool bind1 = runtime.InstallTurntableBindings(seven);
        bool bindSame = runtime.InstallTurntableBindings(seven);
        bool enqT1 = runtime.EnqueueTurntable("turntable:447264", "Step");
        bool enqTDup = runtime.EnqueueTurntable("turntable:447264", "Step");
        bool enqT2 = runtime.EnqueueTurntable("turntable:447264", "Stop", stop: true);
        runtime.Advance(.05);
        bool bindChanged = runtime.InstallTurntableBindings(["tt:deck"]);
        var afterTurntable = runtime.Counters;
        Check("turntable binds once and queues one command per action",
            bind1 && !bindSame && bindChanged && enqT1 && !enqTDup && enqT2 &&
            afterTurntable.TurntableCommandsIn == 2 &&
            afterTurntable.TurntableCommandsOut == 2 &&
            afterTurntable.TurntableBindingInstalls == 1 &&
            afterTurntable.TurntableBindingRebuilds == 1,
            "bind=" + bind1 + "/" + bindSame + " cmdIn=" +
            afterTurntable.TurntableCommandsIn + " out=" +
            afterTurntable.TurntableCommandsOut + " rebuilds=" +
            afterTurntable.TurntableBindingRebuilds);

        // ---- 11. failing-first negatives.
        bool loopConflict = runtime.Enqueue(Sound("bad", "scenery:5", loop: true,
            oneShot: true));
        bool unknown = runtime.Enqueue(new CompiledTriggerEvent83(0,
            CompiledTriggerKind83.TrackTrigger, "route:1"));
        bool bellEmpty = runtime.Enqueue(new CompiledTriggerEvent83(0,
            CompiledTriggerKind83.Bell, ""));
        Check("invalid loop/one-shot, nameless track trigger and keyless bell are refused",
            !loopConflict && !unknown && !bellEmpty,
            "loopConflict=" + loopConflict + " unknown=" + unknown + " bell=" + bellEmpty);

        // ---- 12. structural python floor + M1 queue adapter.
        bool ruleMapped = runtime.TryEnqueueRuleEvent(new CompiledRuleEvent83(1, 1, 1,
            "Sound", "Play"), "scenery:6");
        bool ruleUnknown = runtime.TryEnqueueRuleEvent(new CompiledRuleEvent83(2, 1, 1,
            "Tracker", "Pause"), "scenery:6");
        runtime.Advance(.05);
        Check("python floor is structural and the M1.1 event adapter only maps known majors",
            runtime.PythonDispatches == 0 && ruleMapped && !ruleUnknown,
            "pythonDispatches=" + runtime.PythonDispatches + " mapped=" + ruleMapped +
            " unknown=" + ruleUnknown);

        var counters = runtime.Counters;
        var payload = new
        {
            schema = Schema,
            mode = CompiledTriggerRuntime83.RequestedMode,
            checks,
            counters,
            detail = mismatches.Take(32).ToArray(),
        };
        File.WriteAllText(Path.Combine(root, ResultName),
            JsonSerializer.Serialize(payload, new JsonSerializerOptions
            {
                WriteIndented = true,
            }));
        bool green = mismatches.Count == 0;
        Console.WriteLine("compiled-triggers-diff: " + checks.Count + " checks, " +
            counters.Enqueued + " enqueued, " + counters.Delivered + " delivered, " +
            counters.DuplicateImpactsSuppressed + " duplicate impacts suppressed, " +
            counters.PortalIdentityRefusals + " portal refusals, pythonDispatches=" +
            counters.PythonDispatches + ", mismatches=" + mismatches.Count);
        foreach (string line in mismatches.Take(8)) Console.Error.WriteLine("  FAIL: " + line);
        return green ? 0 : 3;
    }

    private static CompiledTriggerEvent83 Sound(string name, string sourceKey,
        bool loop = false, bool oneShot = false, double dueClock = 0)
        => new(0, CompiledTriggerKind83.Sound, sourceKey, Name: name, Loop: loop,
            OneShot: oneShot, DueClock: dueClock);

    private static CompiledTriggerEvent83 SoundStop(string name, string sourceKey)
        => new(0, CompiledTriggerKind83.Sound, sourceKey, Name: name, Stop: true);

    private static CompiledTriggerImpactKey83 Impact(string a, string b, string contact)
        => CompiledTriggerImpactKey83.TryCreate(a, b, contact, out var key) && key is not null
            ? key : throw new InvalidDataException("fixture impact key invalid");

    private static CompiledTriggerEvent83 Slack(string member, int variant,
        CompiledTriggerImpactKey83 impact)
        => new(0, CompiledTriggerKind83.CouplingSlack, member, Variant: variant,
            ImpactKey: impact, Name: "fx_slack" + variant);

    private static CompiledTriggerEvent83 Portal(string trainKey, string portalKey,
        string direction)
        => new(0, CompiledTriggerKind83.PortalPassage, trainKey,
            DestStableKey: portalKey, Direction: direction);
}

internal static class CompiledTriggerBootstrap83
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Initialize()
    {
        string? directory = Environment.GetEnvironmentVariable(
            CompiledTriggerRuntime83.EnvDiff);
        if (string.IsNullOrWhiteSpace(directory)) return;
        int code;
        try
        {
            code = CompiledTriggerRuntime83Diff.Run(directory);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("compiled-triggers-diff: FAILED " +
                error.GetType().Name + ": " + error.Message);
            code = 2;
        }
        Console.Out.Flush();
        Console.Error.Flush();
        Environment.Exit(code);
    }
}
