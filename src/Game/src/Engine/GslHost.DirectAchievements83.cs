using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private DirectAchievementRuntime83? directAchievements83;
    private readonly object directTutorialIssuer83 = new();
    private DirectAchievementRuntime83.VariableToken83? directDriverAchievementToken83, directTutorialAchievementToken83;
    private float directDccActivity83, directCabActivity83, directAchievementPollClock83;
    private ulong directAchievementPostedObserved83;
    private HashSet<string> directTutorialCompletions83 = new(StringComparer.Ordinal);

    // TutorialComplete::Pause(false) invokes TUL.SetCurrentSessionComplete with
    // its authored float, then completes this rule. It does not end the session;
    // ordered pages/waits/EndScenario must still execute after it.
    private CompiledSessionEffectResult83 ApplyDirectTutorialComplete83(CompiledSessionEffectRequest83 request)
    {
        if(compiledSessions83?.Sessions.TryGetValue(request.SessionId,out var session)!=true||
            session.Entry.Rule(request.RuleIndex)is not{ScriptClass:"TutorialComplete"} descriptor)
            throw new InvalidDataException("Tutorial progress has no current original rule/profile owner.");
        float progress=checked((float)CompiledSessionProperties83.Number(request.Properties,"tutorialcompleterule.complete"));
        if(!float.IsFinite(progress))throw new InvalidDataException("Invalid original tutorial progress.");
        EnsureDirectAchievements83();
        if(!directAchievements83!.SetTutorialProgress83(directTutorialAchievementToken83!,directTutorialIssuer83,
            session.Entry.Kuid,progress,true,false))
            throw new InvalidOperationException("The original current-session progress owner refused the update.");
        directTutorialCompletions83.Add(descriptor.InstanceId(session.Id));
        PublishDirectAchievementGrants83();AchievementBrowsers83=directAchievements83.Browsers;
        compiledSessionsBaseCalls83++;return new(true);
    }

    internal (float Progress,string Name) ReadQuickDriveRequirement98(string group,string name)
    {
        EnsureDirectAchievements83();
        return directAchievements83!.QuickDriveRequirement98(group,name);
    }

    internal void EnsureDirectAchievements83()
    {
        if (!IsInProcess83) throw new InvalidOperationException("Direct Achievements requires the actual C# host.");
        if (directAchievements83 is null)
        {
            directAchievements83 = new(Path.GetFullPath(Path.Combine(compiledSignalMapDir83, "..", "..")),
                achievementStorePath83, true, evaluateCommittedConditions: legacyAchievementUpgrade83 is null && legacyAchievementPreparing83 is null && !LegacyUpgradeBootstrap83.Active);
            BindDirectAchievementTokens83();
            foreach (string name in new[] { "driving-experience-dcc", "driving-experience-cab", "driving-experience-steam", "switching-moves" })
                directAchievements83.RegisterVariable83(directDriverAchievementToken83!, this, name, 0);
        }
        achievementContext83 = directAchievements83.ContextToken;
        AchievementBrowsers83 = directAchievements83.Browsers;
    }
    private void BindDirectAchievementTokens83()
    {
        directDriverAchievementToken83 = directAchievements83!.IssueSourceToken83(this, "-16:10240", DirectAchievementRuntime83.DriverSha83);
        directTutorialAchievementToken83 = directAchievements83.IssueSourceToken83(directTutorialIssuer83, "447264:1010", DirectAchievementRuntime83.TutorialSha83);
    }
    internal object HandleInProcessAchievementRequest83(string command, JsonElement request)
    {
        EnsureDirectAchievements83();
        string context = request.GetProperty("context").GetString() ?? "";
        if (command == "achievement-adopt83")
        {
            directAchievements83!.Adopt(context);
            directAchievements83.Store.EnableBackgroundWrites();
        }
        else if (command == "achievement-event83") directAchievements83!.BrowserEvent(context,
            request.GetProperty("browser").GetInt32(), request.GetProperty("major").GetString() ?? "", request.GetProperty("minor").GetString() ?? "");
        else throw new InvalidDataException("Unknown direct Achievements operation.");
        AchievementBrowsers83 = directAchievements83!.Browsers;
        return new { achievementContext83, achievementBrowsers83 = DirectAchievementBrowserWire83() };
    }
    private object[] DirectAchievementBrowserWire83() => AchievementBrowsers83.Select(b => (object)new
    {
        id = b.Id, rect = b.Rect, title = b.Title, style = b.Style, scroll = b.Scroll,
        closeEnabled = b.CloseEnabled, buttons = b.Buttons, visible = b.Visible,
        html = b.Html, elements = b.Elements, images = b.Images,
    }).ToArray();

    /// <summary>Called only after an actual accepted PC/mobile control input.
    /// This is the native activity observation, never an idle frame timer.</summary>
    public void NotifyDirectAchievementActivity83(bool cab)
    {
        if (!IsInProcess83) return;
        float now = checked((float)LastAuthoritativeSubmittedClock);
        if (cab) directCabActivity83 = now; else directDccActivity83 = now;
        if(legacyAchievementUpgrade83 is{} epoch)
        {
            var owner=directAchievements83??throw new InvalidOperationException("Legacy upgrade has no adopted achievement participant.");
            if(epoch.Activity(cab,now))owner.BeginNewObservationEpoch83(now);
        }
    }

    internal void ObserveDirectAchievements83(float now)
    {
        EnsureDirectAchievements83();
        var owner = directAchievements83!;
        if (NativeServiceWorld is { NativeWorld: { } native } world)
        {
            var car = native.Managers.SelectMany(m => m.Members).Distinct().SingleOrDefault(c => c.SourceKey == _driverTickerVehicle83);
            if (car is not null)
            {
                uint identity = world.NativeManagerIdentityOf(car);
                var manager = world.ResolveNativePriorityManager(identity);
                var state = manager.ManagerGraph.State;
                var engine = world.GetNativeEngineType(car);
                if (!engine.HasValue) throw new InvalidOperationException("Achievements selected engine has no source type owner.");
                while (now - directAchievementPollClock83 >= .5f)
                {
                    directAchievementPollClock83 += .5f;
                    owner.ObserveDriving83(directDriverAchievementToken83!, this, directAchievementPollClock83,
                        NativeTrainControl.AllowsUserControl(checked((int)state.ControlType), world.DriverOwnerFor(manager.Key).IsLive(),state.ForceEnabled==1) &&
                        (legacyAchievementUpgrade83?.AllowsDriving(checked((int)state.Mode)) ?? true), checked((int)state.Mode),
                        directAchievementPollClock83 - directCabActivity83, checked((int)engine.Value), true, directDccActivity83);
                }
            }
            else while (now - directAchievementPollClock83 >= .5f)
            {
                directAchievementPollClock83 += .5f;
                owner.ObserveDriving83(directDriverAchievementToken83!, this, directAchievementPollClock83, false, 0, 0, 0, true, directDccActivity83);
            }

            // Both original Vehicle-Coupled and Vehicle-Decoupled handlers use
            // source car.GetMyTrain at delivery time and the persisted HasMoved
            // latch. Cars without a current owner are a genuine ignored branch.
            if (NativePostedRouter is { } router)
            {
                foreach (var delivery in router.Pending.Where(d => d.Sequence > directAchievementPostedObserved83))
                {
                    var packet = delivery.Message;
                    if (packet.Major == "Vehicle" && packet.Minor is "Coupled" or "Decoupled")
                    {
                        var sourceCar = native.Managers.SelectMany(m => m.Members).Distinct().SingleOrDefault(c => c.NativeIdentity == packet.Source);
                        if (sourceCar is not null)
                        {
                            var sourceManager = world.ResolveNativePriorityManager(world.NativeManagerIdentityOf(sourceCar));
                            var sourceState = sourceManager.ManagerGraph.State;
                            owner.ObserveSwitching83(directDriverAchievementToken83!, this, world.DerailState(sourceCar).Derailed != 0,
                                true, NativeTrainControl.AllowsUserControl(checked((int)sourceState.ControlType),world.DriverOwnerFor(sourceManager.Key).IsLive(),sourceState.ForceEnabled==1), sourceState.Started != 0);
                        }
                    }
                    directAchievementPostedObserved83 = delivery.Sequence;
                }
            }
        }
        if (compiledSessions83 is { } sessions)
        foreach (var session in sessions.Sessions.Values)
        foreach (var rule in session.Rules.Values.Where(CompiledSessionRuntime83.CanRecoverTutorialProgress83))
        {
            if (directTutorialCompletions83.Contains(rule.Id)) continue;
            // Compatibility for checkpoints produced before progress was bound
            // at the actual Pause(false) effect boundary. Preserve the authored
            // amount instead of promoting every progress marker to100 percent.
            ApplyDirectTutorialComplete83(new(session.Id,rule.RuleIndex,rule.ClassName,rule.Method,
                CompiledSessionProperties83.Object(session.Entry.Rule(rule.RuleIndex)!),CompiledSessionEffectKind83.TutorialProgress));
        }
        PublishDirectAchievementGrants83();
        AchievementBrowsers83 = owner.Browsers;
    }

    private void PublishDirectAchievementGrants83()
    {
        if (directAchievements83 is not { } owner || owner.PendingGrants83.Count == 0 || NativeServiceWorld is null) return;
        var router = NativePostedRouter ?? throw new InvalidOperationException("The achievement source has no current native posted-packet owner.");
        uint actor = AdmitInProcessServiceActor83("script-library:447264:1000:0", "Achievements", DirectAchievementRuntime83.SourceSha83);
        owner.PublishGranted83(_ => router.Post(actor, 0, "Achievement", "Granted"));
    }

    private sealed record DirectAchievementsCheckpoint83(DirectAchievementRuntime83.RuntimeState83 Runtime,
        float DccActivity, float CabActivity, float PollClock, ulong PostedObserved, string[] TutorialCompletions);
    private sealed record DirectAchievementsPrepared83(DirectAchievementRuntime83 Runtime,
        float DccActivity, float CabActivity, float PollClock, ulong PostedObserved, HashSet<string> TutorialCompletions,
        DirectAchievementRuntime83.VariableToken83 DriverToken, DirectAchievementRuntime83.VariableToken83 TutorialToken,
        IReadOnlyList<GslAchievementBrowser83> Browsers);
    private void BindInProcessAchievementsCheckpoint83()
    {
        EnsureDirectAchievements83();
        BindCheckpointOwner83("achievements", "trainzlab-direct-achievements-host/1", () =>
        {
            directAchievements83!.Store.Flush();
            if (directAchievements83!.Store.Deferred && directAchievements83.Store.PendingCount != 0)
                throw new InvalidOperationException("Adopt the gameplay achievement candidate before saving.");
            return new DirectAchievementsCheckpoint83(directAchievements83.Capture(), directDccActivity83, directCabActivity83, directAchievementPollClock83,
                directAchievementPostedObserved83, directTutorialCompletions83.Order(StringComparer.Ordinal).ToArray());
        }, saved =>
        {
            var context=ActiveInProcessRestoreContext83;
            var router=context?.Document.Native?.World.SourceScriptRouter??
                (context is null?NativeServiceWorld?.SourcePostedRouter?.Capture():null)
                ??throw new InvalidDataException("Achievements restore has no actual saved native router ledger.");
            if(saved.PostedObserved>router.Sequence||saved.PostedObserved<router.Acknowledged)
                throw new InvalidDataException("Achievements delivery prefix differs from its saved native packet owner.");
            if (!float.IsFinite(saved.DccActivity) || saved.DccActivity < 0 || !float.IsFinite(saved.CabActivity) || saved.CabActivity < 0 ||
                !float.IsFinite(saved.PollClock) || saved.PollClock < 0 ||
                saved.TutorialCompletions is null || saved.TutorialCompletions.Distinct().Count() != saved.TutorialCompletions.Length ||
                saved.TutorialCompletions.Any(key => compiledSessions83 is null || !compiledSessions83.Catalog.Sessions
                    .Any(s => s.Rules.Any(r => r.ScriptClass == "TutorialComplete" && r.InstanceId(s.SessionId) == key))))
                throw new InvalidDataException("Achievements activity/session continuation differs.");
            var candidate = new DirectAchievementRuntime83(Path.GetFullPath(Path.Combine(compiledSignalMapDir83, "..", "..")), achievementStorePath83, true,
                evaluateCommittedConditions: legacyAchievementUpgrade83 is null && legacyAchievementPreparing83 is null && !LegacyUpgradeBootstrap83.Active);
            candidate.Restore(saved.Runtime);
            if(legacyAchievementPreparing83 is not null||legacyAchievementUpgrade83 is not null)
                RegisterLegacyNewAchievementVariables83(candidate);
            return new DirectAchievementsPrepared83(candidate, saved.DccActivity, saved.CabActivity, saved.PollClock, saved.PostedObserved,
                new(saved.TutorialCompletions, StringComparer.Ordinal),
                candidate.IssueSourceToken83(this, "-16:10240", DirectAchievementRuntime83.DriverSha83),
                candidate.IssueSourceToken83(directTutorialIssuer83, "447264:1010", DirectAchievementRuntime83.TutorialSha83), candidate.Browsers);
        }, () => new DirectAchievementsPrepared83(directAchievements83!, directDccActivity83, directCabActivity83, directAchievementPollClock83,
            directAchievementPostedObserved83, directTutorialCompletions83, directDriverAchievementToken83!, directTutorialAchievementToken83!,
            AchievementBrowsers83), saved =>
        {
            directAchievements83 = saved.Runtime; directDccActivity83 = saved.DccActivity; directCabActivity83 = saved.CabActivity;
            directAchievementPollClock83 = saved.PollClock;
            directAchievementPostedObserved83 = saved.PostedObserved; directTutorialCompletions83 = saved.TutorialCompletions;
            directDriverAchievementToken83 = saved.DriverToken; directTutorialAchievementToken83 = saved.TutorialToken;
            achievementContext83 = directAchievements83.ContextToken; AchievementBrowsers83 = saved.Browsers;
        }, retired => retired.Runtime.Abort());
    }
}
