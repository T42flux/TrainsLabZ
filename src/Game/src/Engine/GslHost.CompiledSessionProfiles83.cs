using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private Dictionary<string, GslProfileObjectFeed> compiledProfileObjects83 = new(StringComparer.Ordinal);

    internal object HandleInProcessSessionRequest83(string command, JsonElement request)
    {
        return command switch
        {
            "session-runtime" => JsonSerializer.Deserialize<JsonElement>(CaptureCompiledSessionRuntime83()),
            "session-start" => StartCompiledSessionProfile83(),
            _ => throw new InvalidDataException("Direct selected-profile registration needs the actual AuthoredSessionSelection and native object feeds, not an IPC substitute: " + command),
        };
    }
    private double compiledProfileClock83;
    public IReadOnlyDictionary<string, GslProfileObjectFeed> CompiledProfileObjects83 => compiledProfileObjects83;
    public CompiledSessionRuntime83? DirectSessionRuntime83 => compiledSessions83;

    public GslProfileResult RegisterCompiledSessionProfile83(AuthoredSessionSelection selected, TrainSim world,
        double clock, GslProfileContext context, IReadOnlyList<GslProfileObjectFeed> objects)
    {
        ArgumentNullException.ThrowIfNull(selected); ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(context); ArgumentNullException.ThrowIfNull(objects);
        if (!IsInProcess83) throw new InvalidOperationException("Direct profile registration needs the in-process host.");
        if (!double.IsFinite(clock) || clock < 0 || context.Module != 2 || context.DeviceFormFactor is < 1 or > 3 ||
            context.InstallationRights.Distinct().Count() != context.InstallationRights.Length)
            throw new InvalidDataException("Invalid direct session clock/capability context.");
        ValidateUserSessionWorld93(world);
        userSessionLaunch93?.RequirePairedNativeConsumers93();
        if(userSessionLaunch93 is{}userContext && (selected.Id!=userContext.Prepared.Base.RuntimeSessionId ||
            selected.SourceSha256!=userContext.Prepared.Base.SourceSha256))
            throw new InvalidDataException("User launch requires its actual verified native BASE population selection.");
        if (!ReferenceEquals(NativeServiceWorld, world)) BindNativeWorld(world);
        var runtime = EnsureCompiledSessions() ?? throw new InvalidOperationException(compiledSessionsError83 ?? "No direct session catalogue.");
        string runtimeSessionId=userSessionLaunch93?.Prepared.RuntimeSessionId??selected.Id;
        if (!runtime.Catalog.SessionMap.TryGetValue(runtimeSessionId, out var entry) || entry.Kuid != selected.Kuid ||
            !entry.SourceSha256.Equals(selected.SourceSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Compiled session differs from the actual selected source profile.");
        string catalogPath = ResolveCompiledSessionsCatalogue() ?? throw new InvalidDataException("No compiled session path.");
        string localRoot = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(catalogPath)!, "..", ".."));
        if (!string.IsNullOrWhiteSpace(compiledSignalMapDir83))
        {
            string map = Path.GetFileName(Path.TrimEndingDirectorySeparator(compiledSignalMapDir83));
            string actualRoot = Path.GetFullPath(Path.Combine(compiledSignalMapDir83, "..", ".."));
            if (RouteCatalogues98.AuthoredProfiles98(actualRoot, map) is { } files &&
                string.Equals(catalogPath, files.Programs, OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            {
                RouteCatalogues98.RequireAuthoredProfileMember98(map, entry.DataPath);
                localRoot = actualRoot;
            }
        }
        if(userSessionLaunch93 is{}userData)
        {
            userData.VerifyCurrentInputs();
            _=userData.ResolveVerifiedData(entry);
            localRoot=userData.OriginalRoot;
        }
        else
        {
        string data = Path.GetFullPath(Path.Combine(localRoot, entry.DataPath.Replace('/', Path.DirectorySeparatorChar)));
        if (!data.StartsWith(localRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            !Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(data))).Equals(entry.DataSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The authored session data does not match the compiled source identity.");
        }
        var registered = new Dictionary<string, GslProfileObjectFeed>(StringComparer.Ordinal);
        foreach (var item in objects)
        {
            if (string.IsNullOrWhiteSpace(item.RouteObjectId) || string.IsNullOrWhiteSpace(item.ClassName) || string.IsNullOrWhiteSpace(item.Kuid) ||
                !float.IsFinite(item.SourceDistance) || !float.IsFinite(item.T) || !float.IsFinite(item.Position.X) ||
                !float.IsFinite(item.Position.Y) || !float.IsFinite(item.Position.Z) || !registered.TryAdd(item.RouteObjectId, item))
                throw new InvalidDataException("Invalid or duplicated actual profile-object binding: " + item.RouteObjectId);
        }
        ConfigureDirectSessionBrowser83(localRoot);
        ResetCompiledSessionDomain83();
        int count = runtime.PrepareDirectSession83(runtimeSessionId);
        if (count != entry.RuleCount) throw new InvalidDataException("Typed session definition population is incomplete.");
        compiledProfileObjects83.Clear();
        foreach (var pair in registered) compiledProfileObjects83.Add(pair.Key, pair.Value);
        compiledProfileClock83 = clock;
        CurrentSession = new GslProfileResult
        {
            Success = true, Id = entry.SessionId, Kuid = entry.Kuid, SourceSha256 = entry.SourceSha256, DataSha256 = entry.DataSha256,
            Bound = true, Active = false, ReadyToActivate = true, LifecycleStarted = false,
            LifecycleQualification = "Original class/parent metadata bound to direct C# rule definitions; roots remain dormant until start.",
            RuleCount = entry.RuleCount, Initialized = count, ObjectCount = objects.Count, RegisteredObjects = registered.Count,
            Rules = entry.Rules.Select(rule => new GslProfileRuleResult
            { Index = rule.RuleIndex, ClassName = rule.ScriptClass, Initialized = true, Phase = "TypedPropertiesBound" }).ToArray(),
            Objects = objects.Select((item, index) => new GslProfileRuleResult
            { Index = index, ClassName = item.ClassName, Initialized = true, Phase = "NativeObjectBindingRegistered" }).ToArray(),
            ContextQualification = "Explicit module/device/installation context; no BuildFrame, RequestSync, source VM or interpreter dispatch.",
        };
        BindRegisteredStockNavigation93(localRoot,entry,world);
        return CurrentSession;
    }

    public GslProfileResult StartCompiledSessionProfile83()
    {
        ValidateUserSessionWorld93();
        if (CurrentSession is not { Bound: true, ReadyToActivate: true } selected)
            throw new InvalidOperationException("No fully registered compiled authored profile is ready.");
        if (!ActivateCompiledSession(selected.Id)) throw new InvalidOperationException(compiledSessionsError83 ?? "Compiled session activation failed.");
        var runtime = compiledSessions83!;
        runtime.Step(compiledProfileClock83);
        var state = runtime.Sessions[selected.Id];
        selected.Active = state.State == CompiledSessionState83.Active;
        selected.ReadyToActivate = false; selected.LifecycleStarted = true;
        selected.Success = state.State != CompiledSessionState83.Failed;
        selected.Error = state.FaultCode;
        selected.LifecycleQualification = "Direct C# authored root lifecycle started once; condition descendants remain dormant until their actual predicate is satisfied.";
        if (!selected.Success) throw new InvalidOperationException("Compiled authored startup failed: " + state.FaultCode);
        return selected;
    }

    public string CaptureCompiledSessionRuntime83()
    {
        if (compiledSessions83 is not { } runtime || CurrentSession is not { } profile)
            return JsonSerializer.Serialize(new { ok = true, rules = Array.Empty<object>(), profileId = (string?)null });
        var session = runtime.Sessions[profile.Id];
        return JsonSerializer.Serialize(new
        {
            ok = true, profileId = profile.Id, profile.Kuid, profile.SourceSha256,
            clock = session.ClockSeconds, compiledDirect = true, state = session.State.ToString(),
            result = session.Result.ToString(), variables = session.Statics,
            rules = session.Rules.Values.OrderBy(rule => rule.RuleIndex).Select(rule => new
            {
                index = rule.RuleIndex, className = rule.ClassName, phase = rule.Pc,
                state = rule.State.ToString(), active = rule.State is CompiledSessionRuleState83.Ready or CompiledSessionRuleState83.Waiting,
                complete = rule.State == CompiledSessionRuleState83.Ended, method = rule.Method,
                parent = rule.ParentId, children = rule.Children,
                properties = rule.PropertiesJson is null ? (JsonElement?)null : JsonSerializer.Deserialize<JsonElement>(rule.PropertiesJson),
                wait = rule.Wait, error = rule.LastError,
            }),
        });
    }
}
