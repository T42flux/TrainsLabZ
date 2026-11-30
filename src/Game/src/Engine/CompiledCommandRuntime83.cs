using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>
/// M3.1 (Step D foundation): the compiled command runtime skeleton for the
/// migrated driver commands - horn, bell, control (DCC/headlight demand) and the
/// coupling messages Coupled / Decoupled / BadCouple.
///
/// <para>Typed command requests carry the migrated command id, actor/train owner,
/// arguments and the command's admission context; results carry the explicit state
/// (Pending/Admitted/Running/Waiting/Completed/Cancelled/Failed) and a named detail
/// for every refusal. Admission, progress, wait (due on the single command clock),
/// cancel and fail are all explicit. Coupled/Decoupled/BadCouple posting goes
/// through one coupler-capability owner (the decoded capability bits from
/// 0x54737c/0x545054 and the "Vehicle"/Coupled|Decoupled|BadCouple messages the
/// decoded C# owners already post), and every posted event is written through the
/// M1.1 <see cref="CompiledEventRuntime83"/> ordered/acked typed queue - never a
/// Python dispatch.</para>
///
/// <para>Horn mapping follows sound audit SND-04: the sound is resolved from the
/// driven/front locomotive (first locomotive with a per-car mapping in the travel
/// order), not from the first mapped car anywhere in the rake; the consist-name
/// mapping and the old first-mapped fallback are recorded separately and never
/// substitute a generic horn.</para>
///
/// <para>Default OFF. <c>TRAINZLAB_COMPILED_COMMANDS</c> is the explicit opt-in
/// (<c>1|on|verify|own</c>). <c>TRAINZLAB_COMPILED_COMMANDS_DIFF=&lt;dir&gt;</c> runs the
/// headless matrix fixture (horn/bell/control/couple/decouple x admission/progress/
/// wait/cancel/fail) before the window starts and exits with the result code.</para>
/// </summary>
public sealed partial class CompiledCommandRuntime83 : IDisposable
{
    public const string EnvOptIn = "TRAINZLAB_COMPILED_COMMANDS";
    public const string EnvDiff = "TRAINZLAB_COMPILED_COMMANDS_DIFF";

    /// <summary>The command asset ids whose normal path is compiled by this owner.</summary>
    public static readonly string[] MigratedCommandIds =
        ["horn", "bell", "control", "-3:10081", "-3:10082"];

    /// <summary>Legacy command ids whose semantics this owner understands: the driver
    /// command assets Couple (-3:10081) and Decouple (-3:10082), plus the hotkey
    /// commands. A known-but-unmigrated id maps false (the caller keeps its old path).</summary>
    public static bool TryMapCommandId(string id, out CommandKind kind)
    {
        switch (id)
        {
            case "horn": kind = CommandKind.Horn; return true;
            case "bell": kind = CommandKind.Bell; return true;
            case "control": kind = CommandKind.Control; return true;
            case "-3:10081": kind = CommandKind.Couple; return true;
            case "-3:10082": kind = CommandKind.Decouple; return true;
            default: kind = default; return false;
        }
    }

    public enum CommandKind { Horn, Bell, Control, Couple, Decouple }

    public enum CommandState
    {
        Pending, Admitted, Running, Waiting, Completed, Cancelled, Failed,
    }

    public enum CouplerPostKind { Coupled, Decoupled, BadCouple }

    /// <summary>One car as the horn mapping sees it: per-car horn sound (null when the
    /// car has no horn mapping) and whether it is a locomotive the driver can drive.</summary>
    public sealed record HornCar(string Key, bool IsLocomotive, string? HornSound);

    /// <summary>The decoded capability/permission admission the source Couple command
    /// needs (0x54737c end masks + 0x545054 world permission + retained-gap/speed).</summary>
    public sealed record CoupleAdmission(bool Contact, bool FrontCapability, bool RearCapability,
        bool SpeedWithinLimit, bool AlreadyConnected);

    public sealed record CommandRequest(ulong Id, CommandKind Kind, string ActorKey,
        IReadOnlyList<HornCar>? HornCars = null, string? ConsistHorn = null,
        int WaitMilliseconds = 0, float Dcc = 0, bool BellOn = false,
        CoupleAdmission? Couple = null, int VehicleCount = 0, bool Stopped = false,
        IReadOnlyDictionary<string, int>? Args = null, bool SuppressPosts = false,
        uint SourceIdentity = 0, uint PeerIdentity = 0, int? AutopilotMode = null,
        int? TargetEdge = null, float? TargetT = null, bool ClearTarget = false);

    public sealed record CommandResult(ulong Id, CommandKind Kind, CommandState State,
        string Detail, bool PythonDispatched);

    /// <summary>Post sink used by the coupler owner: (source,destination,major,minor,delay).
    /// The M1.1 typed queue binding turns this into an ordered/acked event; no Python host
    /// is involved.</summary>
    public delegate bool PostSink(uint source, uint destination, string major, string minor,
        uint rawDelay);

    private sealed class Pending
    {
        public required CommandRequest Request;
        public CommandState State = CommandState.Admitted;
        public float WaitSeconds;
        public string Detail = "";
    }

    private readonly List<Pending> commands = [];
    private readonly List<CommandResult> results = [];
    private readonly CouplerCapabilityOwner83 coupler;
    private float elapsed;
    private bool disposed;

    public CompiledCommandRuntime83()
    {
        coupler = new CouplerCapabilityOwner83(SendPost);
    }

    public static string RequestedMode { get; } = ParseMode(
        Environment.GetEnvironmentVariable(EnvOptIn));

    public static bool Requested => RequestedMode != "off";

    private static string ParseMode(string? raw)
    {
        string value = (raw ?? "").Trim().ToLowerInvariant();
        switch (value)
        {
            case "" or "0" or "off" or "false" or "no":
                return "off";
            case "1" or "on" or "true" or "yes" or "verify":
                return "verify";
            case "own" or "compiled" or "normal":
                return "own";
            default:
                Console.Error.WriteLine("compiled-commands: unknown " + EnvOptIn +
                    " value '" + raw + "'; compiled command runtime stays OFF.");
                return "off";
        }
    }

    public CouplerCapabilityOwner83 Coupler => coupler;
    public IReadOnlyList<CommandResult> Results => results.ToArray();
    public float Elapsed => elapsed;
    public int WaitingCount => commands.Count(c => c.State == CommandState.Waiting);

    // Counters: the migrated path never asks Python for anything.
    public long Submitted { get; private set; }
    public long Admitted { get; private set; }
    public long Completed { get; private set; }
    public long Waiting { get; private set; }
    public long Cancelled { get; private set; }
    public long Failed { get; private set; }
    public long PythonDispatches { get; private set; }
    public long PostsPosted => coupler.PostsPosted;
    public long DrivenLocoHorns { get; private set; }
    public long ConsistHorns { get; private set; }
    public long FirstMappedFallbackHorns { get; private set; }
    public long RefusedHorns { get; private set; }

    private PostSink? sink;
    private readonly List<(uint Source, uint Destination, string Major, string Minor)> posted =
        [];

    public IReadOnlyList<(uint Source, uint Destination, string Major, string Minor)>
        PostedEvents => posted.ToArray();

    /// <summary>Bind the ordered/acked event sink (the M1.1 compiled event queue through
    /// the source router producer path). Without a sink, coupling posts are refused by name.</summary>
    public void AttachPostSink(PostSink? postSink) => sink = postSink;

    private bool SendPost(uint source, uint destination, string major, string minor,
        uint rawDelay)
    {
        if (sink is null)
            throw new NotSupportedException(
                "No compiled event sink is attached; the coupler capability owner cannot post.");
        bool ok = sink(source, destination, major, minor, rawDelay);
        if (ok) posted.Add((source, destination, major, minor));
        return ok;
    }

    /// <summary>Submit one typed command. Invalid/refused admission records a Failed
    /// result with a named detail and returns false; valid commands run immediately or
    /// enter the explicit wait state.</summary>
    public bool Submit(CommandRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ObjectDisposedException.ThrowIf(disposed, this);
        Submitted++;
        if (string.IsNullOrEmpty(request.ActorKey))
        {
            Fail(request, "The command has no actor/consist owner.");
            return false;
        }
        switch (request.Kind)
        {
            case CommandKind.Horn:
                return SubmitHorn(request);
            case CommandKind.Bell:
                return SubmitBell(request);
            case CommandKind.Control:
                return SubmitControl(request);
            case CommandKind.Couple:
                return SubmitCouple(request);
            case CommandKind.Decouple:
                return SubmitDecouple(request);
            default:
                Fail(request, "Unknown compiled command kind.");
                return false;
        }
    }

    private bool SubmitHorn(CommandRequest request)
    {
        if (request.HornCars is null || request.HornCars.Count == 0)
        {
            RefusedHorns++;
            Fail(request, "The consist has no ordered cars for horn mapping.");
            return false;
        }
        var (sound, carIndex, choice) = ResolveDrivenHorn(request.HornCars,
            request.ConsistHorn);
        if (sound is null)
        {
            RefusedHorns++;
            Fail(request, "No hornsound mapping for the driven/front locomotive or the " +
                "consist; no generic horn is substituted.");
            return false;
        }
        switch (choice)
        {
            case "driven-loco": DrivenLocoHorns++; break;
            case "consist-mapping": ConsistHorns++; break;
            default: FirstMappedFallbackHorns++; break;
        }
        Admit(request, $"Horn id '{sound}' from {choice} (car {carIndex}).");
        return true;
    }

    private bool SubmitBell(CommandRequest request)
    {
        Admit(request, request.BellOn ? "Bell on." : "Bell off.");
        return true;
    }

    private bool SubmitControl(CommandRequest request)
    {
        if (!float.IsFinite(request.Dcc) || request.Dcc < -1f || request.Dcc > 1f)
        {
            Fail(request, "DCC control demand is not a finite value inside [-1,1].");
            return false;
        }
        Admit(request, "Control demand " + request.Dcc.ToString("F3") + ".");
        return true;
    }

    private bool SubmitCouple(CommandRequest request)
    {
        CoupleAdmission admission = request.Couple
            ?? throw new InvalidDataException(
                "The Couple command has no decoded capability/admission context.");
        if (admission.AlreadyConnected)
        {
            Fail(request, "The retained ends are already connected.");
            return false;
        }
        if (!admission.Contact)
        {
            Fail(request, "No retained native contact at the requested end (0x54737c).");
            return false;
        }
        if (!admission.FrontCapability || !admission.RearCapability)
        {
            Fail(request, "Coupler capability bits refuse the end (0x54737c masks).");
            return false;
        }
        Admit(request, "Couple admission OK.");
        return true;
    }

    private bool SubmitDecouple(CommandRequest request)
    {
        if (request.VehicleCount < 2)
        {
            Fail(request, "The consist has no interior coupling to decouple.");
            return false;
        }
        if (!request.Stopped)
        {
            Fail(request, "The consist must be stopped before its coupling is released.");
            return false;
        }
        Admit(request, "Decouple admission OK.");
        return true;
    }

    private void Admit(CommandRequest request, string detail)
    {
        Admitted++;
        var entry = new Pending
        {
            Request = request,
            State = CommandState.Running,
            Detail = detail,
        };
        commands.Add(entry);
        if (request.WaitMilliseconds > 0)
        {
            entry.State = CommandState.Waiting;
            entry.WaitSeconds = request.WaitMilliseconds / 1000f;
            Waiting++;
            return;
        }
        Execute(entry);
    }

    private void Execute(Pending entry)
    {
        CommandRequest request = entry.Request;
        switch (request.Kind)
        {
            case CommandKind.Horn:
            case CommandKind.Bell:
            case CommandKind.Control:
                // Native hotkey commands apply through existing C# control/audio owners;
                // they post no script message. Completion is immediate unless the command
                // carries an explicit wait (e.g. a timed bell hold or horn blast).
                entry.State = CommandState.Completed;
                Completed++;
                results.Add(new(request.Id, request.Kind, entry.State, entry.Detail, false));
                break;
            case CommandKind.Couple:
            {
                // M3.2b canonical-identity contract: a caller that provides real script-receiver
                // identities posts from those identities; synthetic actor hashes are never posted.
                uint source = request.SourceIdentity != 0
                    ? request.SourceIdentity : ActorId(request.ActorKey);
                uint peer = request.PeerIdentity != 0
                    ? request.PeerIdentity : ActorId(PeerKey(request.ActorKey));
                CoupleAdmission admission = request.Couple
                    ?? throw new InvalidDataException(
                        "The Couple command has no decoded admission context.");
                if (!admission.SpeedWithinLimit)
                {
                    // Decoded 0x545054 over-limit contact feedback: post BadCouple for both
                    // members through the one capability owner, then fail the command; the
                    // ends stay refused (capability bits cleared).
                    if (!request.SuppressPosts) coupler.PostBadCouple(source, peer, request.ActorKey,
                        PeerKey(request.ActorKey));
                    entry.State = CommandState.Failed;
                    Failed++;
                    results.Add(new(request.Id, request.Kind, entry.State,
                        entry.Detail + " Relative speed above the couple limit " +
                        "(0x545054); posted Vehicle/BadCouple for both members.", false));
                    break;
                }
                if (!request.SuppressPosts) coupler.PostCoupled(source, peer, request.ActorKey, PeerKey(request.ActorKey));
                entry.State = CommandState.Completed;
                Completed++;
                results.Add(new(request.Id, request.Kind, entry.State,
                    entry.Detail + " Posted Vehicle/Coupled for both members.", false));
                break;
            }
            case CommandKind.Decouple:
            {
                uint source = request.SourceIdentity != 0
                    ? request.SourceIdentity : ActorId(request.ActorKey);
                if (!request.SuppressPosts) coupler.PostDecoupled(source, request.ActorKey);
                entry.State = CommandState.Completed;
                Completed++;
                results.Add(new(request.Id, request.Kind, entry.State,
                    entry.Detail + " Posted Vehicle/Decoupled for the released member.", false));
                break;
            }
        }
    }

    /// <summary>Advance the command clock. Waiting commands whose due time passed run their
    /// action and complete; returns the results produced by this tick.</summary>
    public IReadOnlyList<CommandResult> Tick(float dt)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!float.IsFinite(dt) || dt < 0)
            throw new InvalidDataException("Compiled command tick has an invalid elapsed.");
        elapsed += dt;
        var produced = new List<CommandResult>();
        foreach (Pending entry in commands.ToArray())
        {
            if (entry.State != CommandState.Waiting) continue;
            entry.WaitSeconds -= dt;
            if (entry.WaitSeconds > 0) continue;
            Execute(entry);
            produced.Add(results[^1]);
        }
        return produced;
    }

    /// <summary>Cancel a command that has not completed: any waiting/running command becomes
    /// Cancelled with a result and its queued effect never runs.</summary>
    public bool Cancel(ulong id)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        Pending? entry = commands.FirstOrDefault(c => c.Request.Id == id &&
            c.State is CommandState.Waiting or CommandState.Running);
        if (entry is null) return false;
        entry.State = CommandState.Cancelled;
        Cancelled++;
        results.Add(new(entry.Request.Id, entry.Request.Kind, entry.State,
            "Cancelled before its effect ran.", false));
        return true;
    }

    private void Fail(CommandRequest request, string detail)
    {
        Failed++;
        results.Add(new(request.Id, request.Kind, CommandState.Failed, detail, false));
    }

    /// <summary>SND-04 driven/front-locomotive horn mapping. The car list must be in travel
    /// order (front of travel first). Selection order: driven/front locomotive that has a
    /// per-car mapping, then the consist-name mapping, then the old first-mapped-car
    /// fallback (kept only when no locomotive maps, and counted separately), else refusal.
    /// No generic horn is ever substituted.</summary>
    public static (string? Sound, int CarIndex, string Choice) ResolveDrivenHorn(
        IReadOnlyList<HornCar> travelOrder, string? consistHorn)
    {
        ArgumentNullException.ThrowIfNull(travelOrder);
        for (int i = 0; i < travelOrder.Count; i++)
            if (travelOrder[i].IsLocomotive && travelOrder[i].HornSound is { Length: > 0 } sound)
                return (sound, i, "driven-loco");
        if (!string.IsNullOrWhiteSpace(consistHorn))
            return (consistHorn, -1, "consist-mapping");
        for (int i = 0; i < travelOrder.Count; i++)
            if (travelOrder[i].HornSound is { Length: > 0 } sound)
                return (sound, i, "first-mapped-fallback");
        return (null, -1, "refused");
    }

    /// <summary>Stable non-zero script identity for the fixture/host actor keys: the same
    /// key always posts from the same source number (no list-index identity).</summary>
    internal static uint ActorId(string key)
    {
        uint hash = 2166136261u;
        foreach (char ch in key) hash = unchecked((hash ^ ch) * 16777619u);
        return hash == 0 ? 1u : hash;
    }

    private static string PeerKey(string key) => key + "|peer";

    public void Dispose()
    {
        if (disposed) return;
        commands.Clear();
        disposed = true;
    }
}

/// <summary>
/// One decoded coupler-capability owner (fixes coupling audit D8: the Python shadow and
/// the C# capability store were two owners). Owns the per-vehicle end masks
/// (0x54737c: bit0 = front/first member, bit1 = rear/last member), the breakage enable
/// gate (vehicle+0xb5d producer) and the single posting authority for
/// "Vehicle"/Coupled|Decoupled|BadCouple. Messages go through the supplied typed post
/// sink (M1.1 event queue); no Python host is called.</summary>
public sealed partial class CouplerCapabilityOwner83
{
    public sealed record Capability(bool Front, bool Rear, string? CoupledTo,
        bool BreakageEnabled);

    private readonly Dictionary<string, Capability> capabilities = new(StringComparer.Ordinal);
    private readonly CompiledCommandRuntime83.PostSink post;

    public CouplerCapabilityOwner83(CompiledCommandRuntime83.PostSink post)
        => this.post = post;

    public long PostsPosted { get; private set; }
    public long PairsCoupled { get; private set; }
    public long PairsDecoupled { get; private set; }
    public long BadCouples { get; private set; }
    public long Repairs { get; private set; }
    public long BreakageEnables { get; private set; }
    public long RefusedPosts { get; private set; }

    public Capability Get(string actorKey)
        => capabilities.TryGetValue(actorKey, out var value) ? value
            : new Capability(false, false, null, false);

    public ushort CapabilityMask(string actorKey)
    {
        Capability value = Get(actorKey);
        return (ushort)((value.Front ? 1 : 0) | (value.Rear ? 2 : 0));
    }

    /// <summary>RepairCoupler equivalent: set the end capability bits that a script repair
    /// restored (0x54737c masks). Returns true when a bit changed.</summary>
    public bool RepairCoupler(string actorKey, bool front, bool rear)
    {
        ArgumentException.ThrowIfNullOrEmpty(actorKey);
        Capability value = Get(actorKey);
        bool changed = (front && !value.Front) || (rear && !value.Rear);
        if (!changed) return false;
        capabilities[actorKey] = value with
        {
            Front = value.Front || front,
            Rear = value.Rear || rear,
        };
        Repairs++;
        return changed;
    }

    /// <summary>The decoded +0xb5d breakage gate producer for one vehicle.</summary>
    public bool SetBreakageEnabled(string actorKey, bool enabled)
    {
        ArgumentException.ThrowIfNullOrEmpty(actorKey);
        Capability value = Get(actorKey);
        if (value.BreakageEnabled == enabled) return false;
        capabilities[actorKey] = value with { BreakageEnabled = enabled };
        BreakageEnables++;
        return true;
    }

    /// <summary>Post "Vehicle"/"Coupled" for both members (decoded 0x54737c contact
    /// feedback order: caller then peer) and mark the pair coupled.</summary>
    public void PostCoupled(uint callerIdentity, uint peerIdentity, string callerKey,
        string peerKey)
    {
        Send(callerIdentity, "Coupled");
        Send(peerIdentity, "Coupled");
        capabilities[callerKey] = Get(callerKey) with { CoupledTo = peerKey };
        capabilities[peerKey] = Get(peerKey) with { CoupledTo = callerKey };
        PairsCoupled++;
    }

    /// <summary>Post "Vehicle"/"Decoupled" for the released member (decoded 0x5437ec
    /// member-endpoint send) and clear both sides' coupled link.</summary>
    public void PostDecoupled(uint memberIdentity, string memberKey)
    {
        Send(memberIdentity, "Decoupled");
        Capability value = Get(memberKey);
        if (value.CoupledTo is { } peerKey)
            capabilities[peerKey] = Get(peerKey) with { CoupledTo = null };
        capabilities[memberKey] = value with { CoupledTo = null };
        PairsDecoupled++;
    }

    /// <summary>Post "Vehicle"/"BadCouple" for both members (decoded over-limit contact
    /// feedback order) and keep the ends refused.</summary>
    public void PostBadCouple(uint callerIdentity, uint peerIdentity, string callerKey,
        string peerKey)
    {
        Send(callerIdentity, "BadCouple");
        Send(peerIdentity, "BadCouple");
        capabilities[callerKey] = Get(callerKey) with
        {
            Front = false,
            Rear = false,
            CoupledTo = null,
        };
        capabilities[peerKey] = Get(peerKey) with
        {
            Front = false,
            Rear = false,
            CoupledTo = null,
        };
        BadCouples++;
    }

    private void Send(uint source, string minor) => Send(source, minor, 0);

    private void Send(uint source, string minor, uint destination)
    {
        if (!post(source, destination, "Vehicle", minor, 0))
        {
            RefusedPosts++;
            throw new InvalidDataException("The compiled event sink refused the Vehicle/" +
                minor + " post.");
        }
        PostsPosted++;
    }

    /// <summary>Post one "Vehicle"/&lt;minor&gt; event from a member identity (used by the decoded
    /// contact/breakage sites when the compiled posting path is enabled).</summary>
    public void PostEvent(uint source, string minor, uint destination = 0)
        => Send(source, minor, destination);

    /// <summary>Post the same message for both contact members in decoded order (caller then
    /// peer).</summary>
    public void PostPair(uint caller, uint peer, string minor)
    {
        Send(caller, minor);
        Send(peer, minor);
    }
}

/// <summary>
/// M3.1 headless matrix fixture (env <c>TRAINZLAB_COMPILED_COMMANDS_DIFF</c>): runs the
/// horn/bell/control/couple/decouple command matrix through
/// <see cref="CompiledCommandRuntime83"/> with an attached M1.1 typed event queue,
/// covering admission, progress, wait, cancel and fail, then replays the exact posted
/// event sequence through both the M1.1 compiled event owner and the decoded
/// <see cref="NativeScriptRouter"/> reference and requires identical order and ack
/// boundary. No window, no assets, no Python process; the runtime has no Python
/// dispatch path at all.
/// </summary>
public static class CompiledCommandRuntime83Diff
{
    public const string Schema = "compiled-commands-diff83/1";
    public const string ResultName = "compiled-commands-diff.json";
    public const string TraceName = "compiled-commands-trace.json";
    public const string MarkdownName = "compiled-commands-diff.md";

    private sealed record Case(string Name, string Kind, string Expect,
        string ExpectDetail, int Posts, bool Cancel = false, int WaitMs = 0);

    public static int Run(string directory)
    {
        string root = Path.GetFullPath(directory);
        Directory.CreateDirectory(root);
        var mismatches = new List<string>();
        var rows = new List<object>();
        var expectedPosts = new List<(uint Source, uint Destination, string Major, string Minor)>();
        long submitted = 0, admitted = 0, completed = 0, waiting = 0, cancelled = 0,
            failed = 0, pythonDispatches = 0, posts = 0, postMismatches = 0,
            ackMismatches = 0;
        string postTraceSha = "";
        string referenceTraceSha = "";

        // The typed event sink is the M1.1 owner; the reference backend for the replay is
        // the decoded router, exactly as in the M1.1 differential.
        using var events = new CompiledEventRuntime83(NativeMessageRouter.CreateSourceInitialized());
        using var runtime = new CompiledCommandRuntime83();
        runtime.AttachPostSink((source, destination, major, minor, delay) =>
            events.Post(source, destination, major, minor, delay));

        var cases = BuildCases();
        void CheckCase(Case testCase, CompiledCommandRuntime83.CommandResult result,
            string expectedState)
        {
            if (!string.Equals(result.State.ToString(), expectedState,
                StringComparison.OrdinalIgnoreCase))
                mismatches.Add(testCase.Name + ": state " + result.State + " != " +
                    expectedState);
            if (testCase.ExpectDetail.Length > 0 &&
                result.Detail.IndexOf(testCase.ExpectDetail,
                    StringComparison.OrdinalIgnoreCase) < 0)
                mismatches.Add(testCase.Name + ": detail '" + result.Detail +
                    "' lacks '" + testCase.ExpectDetail + "'");
        }
        foreach (Case testCase in cases)
        {
            var request = Request(testCase);
            bool ok = runtime.Submit(request);
            submitted++;
            if (testCase.WaitMs > 0)
            {
                // Explicit wait: no effect until the command clock passes the due time.
                var before = runtime.Results.Count;
                if (testCase.Cancel)
                {
                    bool cancelledDuringWait = runtime.Cancel(request.Id);
                    cancelled++;
                    var cancelResult = runtime.Results[^1];
                    rows.Add(Row(testCase, cancelResult, 0, cancelledDuringWait));
                    CheckCase(testCase, cancelResult, "cancelled");
                    continue;
                }
                float step = 0.25f;
                runtime.Tick(step);
                bool sawWaiting = runtime.Results.Count == before;
                for (int i = 0; i < 40 && runtime.Results.Count == before; i++)
                    runtime.Tick(step);
                waiting++;
                var waitResult = runtime.Results[^1];
                rows.Add(Row(testCase, waitResult, 0, false));
                CheckCase(testCase, waitResult, "completed");
                if (!sawWaiting)
                    mismatches.Add(testCase.Name + ": wait state was not observable");
                continue;
            }
            if (!ok)
            {
                failed++;
                var refused = runtime.Results[^1];
                rows.Add(Row(testCase, refused, 0, false));
                CheckCase(testCase, refused, "failed");
                continue;
            }
            admitted++;
            var completedResult = runtime.Results[^1];
            rows.Add(Row(testCase, completedResult, 0, false));
            CheckCase(testCase, completedResult, testCase.Expect);
            if (completedResult.State == CompiledCommandRuntime83.CommandState.Completed)
                completed++;
            else if (completedResult.State == CompiledCommandRuntime83.CommandState.Failed)
                failed++;
        }
        pythonDispatches = runtime.PythonDispatches;
        posts = runtime.PostsPosted;
        var posted = runtime.PostedEvents;
        if (posts != posted.Count)
            mismatches.Add("post counter differs from recorded posts");
        expectedPosts = BuildExpectedPosts();
        if (posted.Count != expectedPosts.Count)
            mismatches.Add("posted event count " + posted.Count + " != expected " +
                expectedPosts.Count);
        int common = Math.Min(posted.Count, expectedPosts.Count);
        for (int i = 0; i < common && i < posted.Count; i++)
        {
            var actual = posted[i];
            var expected = expectedPosts[i];
            if (actual.Source != expected.Source || actual.Destination != expected.Destination ||
                actual.Major != expected.Major || actual.Minor != expected.Minor)
            {
                postMismatches++;
                if (mismatches.Count < 40)
                    mismatches.Add("post " + i + " " + actual + " != expected " + expected);
            }
        }

        // Replay the same ordered post stream through the M1.1 typed owner and the decoded
        // router reference; require equal delivery order (sequence+message) and ack boundary.
        using var replayCompiled =
            new CompiledEventRuntime83(NativeMessageRouter.CreateSourceInitialized());
        using var replayReference = NativeScriptRouter.CreateForCheck(false);
        var compiledTrace = new StringBuilder();
        var referenceTrace = new StringBuilder();
        foreach (var (source, destination, major, minor) in posted)
        {
            replayCompiled.Post(source, destination, major, minor);
            replayReference.Post(source, destination, major, minor);
        }
        var replayCompiledDeliveries = new List<CompiledEventRuntime83.Delivery>();
        for (int i = 0; i < 8; i++)
        {
            replayCompiled.Advance(1f / 60f, d => replayCompiledDeliveries.Add(d));
            replayReference.AdvancePostedPackets(1f / 60f);
        }
        var referenceDeliveries = replayReference.Pending.ToArray();
        if (replayCompiledDeliveries.Count != referenceDeliveries.Length)
        {
            postMismatches++;
            mismatches.Add("replay delivery count " + replayCompiledDeliveries.Count +
                " != reference " + referenceDeliveries.Length);
        }
        int replayCommon = Math.Min(replayCompiledDeliveries.Count,
            referenceDeliveries.Length);
        for (int i = 0; i < replayCommon; i++)
        {
            string compiledRow = replayCompiledDeliveries[i].Sequence + "|" +
                MessageRow(replayCompiledDeliveries[i].Event);
            string referenceRow = referenceDeliveries[i].Sequence + "|" +
                ReferenceRow(referenceDeliveries[i].Message);
            compiledTrace.AppendLine(compiledRow);
            referenceTrace.AppendLine(referenceRow);
            if (compiledRow != referenceRow)
            {
                postMismatches++;
                if (mismatches.Count < 40)
                    mismatches.Add("replay delivery " + i + " differs");
            }
        }
        if (replayReference.Sequence > 0)
        {
            try
            {
                replayReference.Acknowledge(replayReference.Sequence);
                replayCompiled.Acknowledge(replayCompiled.Sequence);
            }
            catch (InvalidDataException error)
            {
                ackMismatches++;
                mismatches.Add("ack boundary refused: " + error.Message);
            }
            if (replayCompiled.Acknowledged != replayReference.Acknowledged)
            {
                ackMismatches++;
                mismatches.Add("ack boundary differs");
            }
        }
        postTraceSha = Hash(compiledTrace.ToString());
        referenceTraceSha = Hash(referenceTrace.ToString());
        if (postTraceSha != referenceTraceSha && postMismatches == 0)
        {
            postMismatches++;
            mismatches.Add("replay trace hash differs");
        }

        // Migrated ids: the compiled owner maps every migrated legacy id and no other
        // controllable path exists for them (zero Python dispatch measured above).
        long mappedIds = 0, unmappedIds = 0;
        foreach (string id in CompiledCommandRuntime83.MigratedCommandIds)
            if (CompiledCommandRuntime83.TryMapCommandId(id, out _)) mappedIds++;
            else mismatches.Add("migrated id not mapped: " + id);
        foreach (string id in new[] { "-3:10149", "-3:10090", "-3:10083" })
            if (!CompiledCommandRuntime83.TryMapCommandId(id, out _)) unmappedIds++;

        // M3.2 own-refusal: a refusing/absent typed sink must surface a named failure and
        // never silently drop a command (no fallback in own mode).
        bool ownRefusalProven = false;
        string ownRefusalDetail = "";
        try
        {
            using var ownRuntime = new CompiledCommandRuntime83();
            ownRuntime.AttachPostSink((_, _, _, _, _) => false);
            ownRuntime.Submit(new CompiledCommandRuntime83.CommandRequest(90,
                CompiledCommandRuntime83.CommandKind.Couple, "own-refusal-actor",
                Couple: new CompiledCommandRuntime83.CoupleAdmission(true, true, true,
                    true, false)));
            ownRefusalDetail = "no refusal was raised";
        }
        catch (InvalidDataException error)
        {
            ownRefusalProven = true;
            ownRefusalDetail = error.Message;
        }
        if (!ownRefusalProven)
            mismatches.Add("own-mode sink refusal was not surfaced: " + ownRefusalDetail);

        // M3.2b canonical identity posting contract: caller-provided receiver identities are
        // used verbatim; no synthetic actor hash may reach the posting path.
        bool canonicalIdentityProven = false;
        string canonicalIdentityDetail = "";
        try
        {
            using var canonical = new CompiledCommandRuntime83();
            var sources = new List<uint>();
            canonical.AttachPostSink((source, _, _, _, _) =>
            {
                sources.Add(source);
                return true;
            });
            canonical.Submit(new CompiledCommandRuntime83.CommandRequest(91,
                CompiledCommandRuntime83.CommandKind.Couple, "canonical-actor",
                Couple: new(true, true, true, true, false),
                SourceIdentity: 4242, PeerIdentity: 4243));
            canonicalIdentityProven = sources.Count == 2 && sources[0] == 4242 &&
                sources[1] == 4243;
            canonicalIdentityDetail = "sources=" + string.Join(",", sources);
        }
        catch (Exception error)
        {
            canonicalIdentityDetail = error.GetType().Name + ": " + error.Message;
        }
        if (!canonicalIdentityProven)
            mismatches.Add("canonical identity posting contract failed: " +
                canonicalIdentityDetail);

        var (hornRows, hornMismatches) = BuildHornChecks();
        if (hornMismatches > 0)
            mismatches.Add("driven-locomotive horn checks failed: " + hornMismatches);
        var (couplerRows, couplerMismatches) = BuildCouplerChecks(runtime);
        if (couplerMismatches > 0)
            mismatches.Add("coupler-capability checks failed: " + couplerMismatches);

        bool green = mismatches.Count == 0 && pythonDispatches == 0 && postMismatches == 0 &&
            ackMismatches == 0 && postTraceSha == referenceTraceSha && hornMismatches == 0 &&
            ownRefusalProven && canonicalIdentityProven;
        var payload = new Dictionary<string, object?>
        {
            ["schema"] = Schema,
            ["fixture"] = "m3.1 compiled command runtime matrix",
            ["optInEnv"] = CompiledCommandRuntime83.EnvOptIn,
            ["requestedMode"] = CompiledCommandRuntime83.RequestedMode,
            ["counters"] = new Dictionary<string, object?>
            {
                ["cases"] = cases.Count,
                ["submitted"] = submitted,
                ["admitted"] = admitted,
                ["completed"] = completed,
                ["waiting"] = runtime.WaitingCount,
                ["cancelled"] = cancelled,
                ["failed"] = failed,
                ["posts"] = posts,
                ["migratedIdsMapped"] = mappedIds,
                ["unmigratedIdsRejected"] = unmappedIds,
                ["pythonDispatches"] = pythonDispatches,
                ["postMismatches"] = postMismatches,
                ["ackMismatches"] = ackMismatches,
                ["postsCoupled"] = runtime.Coupler.PairsCoupled,
                ["postsDecoupled"] = runtime.Coupler.PairsDecoupled,
                ["postsBadCouple"] = runtime.Coupler.BadCouples,
                ["couplerRepairs"] = runtime.Coupler.Repairs,
                ["breakageEnables"] = runtime.Coupler.BreakageEnables,
                ["drivenLocoHorns"] = runtime.DrivenLocoHorns,
                ["consistHorns"] = runtime.ConsistHorns,
                ["firstMappedFallbackHorns"] = runtime.FirstMappedFallbackHorns,
                ["refusedHorns"] = runtime.RefusedHorns,
                ["postTraceSha256"] = postTraceSha,
                ["referenceTraceSha256"] = referenceTraceSha,
                ["ownRefusalProven"] = ownRefusalProven,
            ["canonicalIdentityProven"] = canonicalIdentityProven,
            ["mismatches"] = mismatches.Count,
            },
            ["cases"] = rows,
            ["hornChecks"] = hornRows,
            ["couplerChecks"] = couplerRows,
            ["postedEvents"] = posted.Select(p => new
            {
                source = p.Source,
                destination = p.Destination,
                major = p.Major,
                minor = p.Minor,
            }).ToArray(),
            ["detail"] = mismatches.Take(40).ToArray(),
        };
        File.WriteAllText(Path.Combine(root, ResultName),
            JsonSerializer.Serialize(payload,
                new JsonSerializerOptions { WriteIndented = true }));
        File.WriteAllText(Path.Combine(root, TraceName),
            JsonSerializer.Serialize(new
            {
                schema = Schema,
                expectedPosts = expectedPosts.Select(p => new
                {
                    source = p.Source,
                    destination = p.Destination,
                    major = p.Major,
                    minor = p.Minor,
                }).ToArray(),
                postedEvents = posted.Select(p => new
                {
                    source = p.Source,
                    destination = p.Destination,
                    major = p.Major,
                    minor = p.Minor,
                }).ToArray(),
                compiledTrace = compiledTrace.ToString().Split('\n',
                    StringSplitOptions.RemoveEmptyEntries),
                referenceTrace = referenceTrace.ToString().Split('\n',
                    StringSplitOptions.RemoveEmptyEntries),
            }, new JsonSerializerOptions { WriteIndented = true }));

        var markdown = new StringBuilder();
        markdown.AppendLine("# M3.1 compiled command runtime matrix (headless)");
        markdown.AppendLine();
        markdown.AppendLine("Schema: `" + Schema + "`");
        markdown.AppendLine();
        markdown.AppendLine("| counter | value |");
        markdown.AppendLine("|---|---|");
        foreach (var (key, value) in new (string, object?)[]
        {
            ("cases", cases.Count), ("submitted", submitted), ("admitted", admitted),
            ("completed", completed), ("waitingLeft", runtime.WaitingCount),
            ("cancelled", cancelled), ("failed", failed), ("posts", posts),
            ("migrated ids mapped", mappedIds),
            ("unmigrated ids rejected", unmappedIds),
            ("python dispatches", pythonDispatches),
            ("post mismatches", postMismatches),
            ("ack mismatches", ackMismatches),
            ("coupler checks", couplerRows.Count),
            ("compiled trace sha256", postTraceSha),
            ("reference trace sha256", referenceTraceSha),
            ("mismatches", mismatches.Count),
        })
            markdown.AppendLine("| " + key + " | " + value + " |");
        markdown.AppendLine();
        markdown.AppendLine(green ? "Verdict: **GREEN**" : "Verdict: **RED**");
        if (mismatches.Count > 0)
        {
            markdown.AppendLine();
            markdown.AppendLine("Mismatches:");
            foreach (string row in mismatches.Take(40)) markdown.AppendLine("- " + row);
        }
        File.WriteAllText(Path.Combine(root, MarkdownName), markdown.ToString());
        Console.WriteLine("compiled-commands-diff: " + cases.Count + " cases, " +
            submitted + " submitted, " + admitted + " admitted, " + completed +
            " completed, " + cancelled + " cancelled, " + failed + " failed, " + posts +
            " posts, pythonDispatches=" + pythonDispatches + ", postMismatches=" +
            postMismatches + ", ackMismatches=" + ackMismatches + ", sha=" + postTraceSha[..16]);
        return green ? 0 : 3;
    }

    private static List<Case> BuildCases() =>
    [
        new("horn-driven-loco", "horn", "completed", "driven-loco", 0),
        new("horn-consist-mapping", "horn", "completed", "consist-mapping", 0),
        new("horn-unmapped-refusal", "horn", "failed", "no hornsound", 0),
        new("horn-wait-blast", "horn", "completed", "Horn id", 0, WaitMs: 2500),
        new("horn-cancel-wait", "horn", "cancelled", "Cancelled", 0, Cancel: true,
            WaitMs: 2500),
        new("bell-toggle", "bell", "completed", "Bell on", 0),
        new("bell-wait-hold", "bell", "completed", "Bell off", 0, WaitMs: 1200),
        new("control-dcc-ok", "control", "completed", "Control demand", 0),
        new("control-dcc-out-of-range", "control", "failed", "[-1,1]", 0),
        new("control-cancel", "control", "cancelled", "Cancelled", 0, Cancel: true,
            WaitMs: 800),
        new("couple-contact-ok", "couple", "completed", "Vehicle/Coupled", 2, WaitMs: 0),
        new("couple-wait-contact", "couple", "completed", "Vehicle/Coupled", 2,
            WaitMs: 500),
        new("couple-no-contact", "couple", "failed", "retained native contact", 0),
        new("couple-capability-refused", "couple", "failed", "capability bits", 0),
        new("couple-over-limit", "couple", "failed", "couple limit", 0),
        new("decouple-ok", "decouple", "completed", "Vehicle/Decoupled", 1),
        new("decouple-single-car", "decouple", "failed", "interior coupling", 0),
        new("decouple-moving", "decouple", "failed", "stopped", 0),
        new("decouple-wait-stop", "decouple", "completed", "Vehicle/Decoupled", 1,
            WaitMs: 1000),
    ];

    private static CompiledCommandRuntime83.CommandRequest Request(Case testCase) => testCase.Kind switch
    {
        "horn" => new(1, CompiledCommandRuntime83.CommandKind.Horn, "BR Class 37 yellow 1",
            HornCars: testCase.Name switch
            {
                "horn-driven-loco" => [new("wagon-a", false, null), new("loco-a", true, "horn_a")],
                "horn-consist-mapping" => [new("wagon-a", false, null), new("loco-a", true, null)],
                "horn-unmapped-refusal" => [new("wagon-a", false, null)],
                "horn-wait-blast" => [new("loco-a", true, "horn_a")],
                _ => [new("loco-a", true, "horn_a")],
            },
            ConsistHorn: testCase.Name == "horn-consist-mapping" ? "horn_consist" : null,
            WaitMilliseconds: testCase.WaitMs),
        "bell" => new(2, CompiledCommandRuntime83.CommandKind.Bell, "BR Class 37 yellow 1",
            BellOn: testCase.Name != "bell-wait-hold", WaitMilliseconds: testCase.WaitMs),
        "control" => new(3, CompiledCommandRuntime83.CommandKind.Control,
            "BR Class 37 yellow 1",
            Dcc: testCase.Name == "control-dcc-out-of-range" ? 1.5f : 0.42f,
            WaitMilliseconds: testCase.WaitMs),
        "couple" => new(4, CompiledCommandRuntime83.CommandKind.Couple,
            "BR Class 37 yellow 1", WaitMilliseconds: testCase.WaitMs,
            Couple: testCase.Name switch
            {
                "couple-no-contact" => new(false, true, true, true, false),
                "couple-capability-refused" => new(true, false, true, true, false),
                "couple-over-limit" => new(true, true, true, false, false),
                _ => new(true, true, true, true, false),
            }),
        "decouple" => new(5, CompiledCommandRuntime83.CommandKind.Decouple,
            "BR Class 37 yellow 1", WaitMilliseconds: testCase.WaitMs,
            VehicleCount: testCase.Name == "decouple-single-car" ? 1 : 12,
            Stopped: testCase.Name != "decouple-moving"),
        _ => throw new InvalidDataException("Unknown fixture case kind."),
    };

    private static object Row(Case testCase, CompiledCommandRuntime83.CommandResult result,
        int posts, bool cancelledDuringWait) => new
    {
        name = testCase.Name,
        kind = testCase.Kind,
        state = result.State.ToString(),
        detail = result.Detail,
        pythonDispatched = result.PythonDispatched,
        posts,
        cancelledDuringWait,
    };

    private static List<(uint Source, uint Destination, string Major, string Minor)>
        BuildExpectedPosts()
    {
        var posts = new List<(uint, uint, string, string)>();
        // couple-contact-ok: caller then peer (decoded contact-feedback order)
        posts.Add((Actor("BR Class 37 yellow 1"), 0, "Vehicle", "Coupled"));
        posts.Add((Actor("BR Class 37 yellow 1|peer"), 0, "Vehicle", "Coupled"));
        // couple-wait-contact: same order after the wait clears
        posts.Add((Actor("BR Class 37 yellow 1"), 0, "Vehicle", "Coupled"));
        posts.Add((Actor("BR Class 37 yellow 1|peer"), 0, "Vehicle", "Coupled"));
        // couple-over-limit: decoded 0x545054 over-limit feedback posts BadCouple to both
        posts.Add((Actor("BR Class 37 yellow 1"), 0, "Vehicle", "BadCouple"));
        posts.Add((Actor("BR Class 37 yellow 1|peer"), 0, "Vehicle", "BadCouple"));
        // decouple-ok: member-endpoint Decoupled
        posts.Add((Actor("BR Class 37 yellow 1"), 0, "Vehicle", "Decoupled"));
        // decouple-wait-stop: same after wait
        posts.Add((Actor("BR Class 37 yellow 1"), 0, "Vehicle", "Decoupled"));
        return posts;
    }

    private static uint Actor(string key) => CompiledCommandRuntime83.ActorId(key);

    private static (List<object> Rows, int Failures) BuildCouplerChecks(
        CompiledCommandRuntime83 runtime)
    {
        var rows = new List<object>();
        int failures = 0;
        string actor = "BR Class 37 yellow 1";
        var before = runtime.Coupler.Get(actor);
        bool repaired = runtime.Coupler.RepairCoupler(actor, front: true, rear: true);
        bool breakage = runtime.Coupler.SetBreakageEnabled(actor, true);
        var after = runtime.Coupler.Get(actor);
        rows.Add(new
        {
            name = "single capability owner repairs end masks (0x54737c)",
            ok = repaired && runtime.Coupler.CapabilityMask(actor) == 3 && after.Front &&
                after.Rear && !before.Front,
            mask = runtime.Coupler.CapabilityMask(actor),
            repaired,
        });
        if (!repaired || runtime.Coupler.CapabilityMask(actor) != 3) failures++;
        rows.Add(new
        {
            name = "vehicle+0xb5d breakage gate has one producer",
            ok = breakage && after.BreakageEnabled && runtime.Coupler.BreakageEnables == 1,
            enabled = after.BreakageEnabled,
            breakageEnables = runtime.Coupler.BreakageEnables,
        });
        if (!breakage || !after.BreakageEnabled) failures++;
        rows.Add(new
        {
            name = "BadCouple posted for both members by the same owner",
            ok = runtime.Coupler.BadCouples == 1 && runtime.Coupler.PostsPosted == 8,
            badCouples = runtime.Coupler.BadCouples,
            posts = runtime.Coupler.PostsPosted,
        });
        if (runtime.Coupler.BadCouples != 1 || runtime.Coupler.PostsPosted != 8) failures++;
        return (rows, failures);
    }

    private static (List<object> Rows, int Failures) BuildHornChecks()
    {
        var checks = new List<object>();
        int failures = 0;
        // SND-04: a leading wagon with its own mapping must not beat the driven
        // locomotive further back in the rake.
        var rake = new List<CompiledCommandRuntime83.HornCar>
        {
            new("wagon-mapped", false, "wagon_horn"),
            new("loco-driven", true, "loco_horn"),
        };
        var (sound, index, choice) = CompiledCommandRuntime83.ResolveDrivenHorn(rake, null);
        checks.Add(new
        {
            name = "snd-04 driven loco beats first mapped car",
            ok = sound == "loco_horn" && index == 1 && choice == "driven-loco",
            sound,
            index,
            choice,
        });
        var (consistSound, consistIndex, consistChoice) =
            CompiledCommandRuntime83.ResolveDrivenHorn(
                [new("wagon-mapped", false, "wagon_horn")], "consist_horn");
        checks.Add(new
        {
            name = "consist mapping used only when no driven loco maps",
            ok = consistSound == "consist_horn" && consistIndex == -1 &&
                consistChoice == "consist-mapping",
            sound = consistSound,
            index = consistIndex,
            choice = consistChoice,
        });
        var (fallbackSound, fallbackIndex, fallbackChoice) =
            CompiledCommandRuntime83.ResolveDrivenHorn(
                [new("wagon-mapped", false, "wagon_horn")], null);
        checks.Add(new
        {
            name = "first-mapped fallback is explicit and counted",
            ok = fallbackSound == "wagon_horn" && fallbackIndex == 0 &&
                fallbackChoice == "first-mapped-fallback",
            sound = fallbackSound,
            index = fallbackIndex,
            choice = fallbackChoice,
        });
        var (refusedSound, _, refusedChoice) =
            CompiledCommandRuntime83.ResolveDrivenHorn([new("wagon", false, null)], null);
        checks.Add(new
        {
            name = "no generic horn substitution",
            ok = refusedSound is null && refusedChoice == "refused",
            sound = refusedSound,
            choice = refusedChoice,
        });
        failures = checks.Count(r =>
            !(bool)r.GetType().GetProperty("ok")!.GetValue(r)!);
        return (checks, failures);
    }

    private static string MessageRow(CompiledEventRuntime83.PostedEvent value)
        => value.Source + "|" + value.Destination + "|" + value.Major + "|" + value.Minor +
           "|" + value.MajorCode + "|" + value.MinorCode + "|" + value.TimeWord;

    private static string ReferenceRow(NativePostedMessages.Message value)
        => value.Source + "|" + value.Destination + "|" + value.Major + "|" + value.Minor +
           "|" + value.MajorCode + "|" + value.MinorCode + "|" + value.TimeWord;

    private static string Hash(string value)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}

/// <summary>Headless M3.1 fixture bootstrap. Runs before <c>Main</c> only when
/// <c>TRAINZLAB_COMPILED_COMMANDS_DIFF</c> names an output directory; the process then
/// exits with the fixture result (0 green, 2 fixture failure, 3 mismatch). With the
/// variable unset this is one environment read and no behaviour change.</summary>
internal static class CompiledCommandRuntimeBootstrap83
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Initialize()
    {
        string? directory = Environment.GetEnvironmentVariable(
            CompiledCommandRuntime83.EnvDiff);
        if (string.IsNullOrWhiteSpace(directory)) return;
        int code;
        try
        {
            code = CompiledCommandRuntime83Diff.Run(directory);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("compiled-commands-diff: FAILED " +
                error.GetType().Name + ": " + error.Message);
            code = 2;
        }
        Console.Out.Flush();
        Console.Error.Flush();
        Environment.Exit(code);
    }
}
