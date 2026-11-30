namespace TrainzLab.Engine;

/// <summary>R10-NATIVE-1 acceptance: the native AI/signal/speedboard/obstacle/junction
/// producers exercised through the ordinary Outback session.
///
/// The scenario commands the ordinary session and measures the decoded native consumers, not
/// callback counts or lamp colours:
/// <list type="bullet">
/// <item>the manager main scanner walks the authored route objects (signals, tracksides and
/// the authored 2Ost speed signs), not only vehicles, and the 0x5ff854 facing producer answers
/// from that authored topology;</item>
/// <item>the VM's autopilot mode reaches the native control admission (+0x1b4/+0x1c8);</item>
/// <item>the decoded speed-demand request/scan (0x57f9e0/0x57f010) runs over the real
/// producers: an authored speed sign's own limit is the target, another manager's cars are the
/// occupied block, and an AI route target caps the demand; the red/release decision is measured
/// on the native object's stored aspect/policy the scan reads;</item>
/// <item>a switched authored junction publishes through the real controller and invalidates the
/// authored curves; a branch-dependent traversal exit is not demonstrable on this route's 2/2
/// port layouts and is reported as such.</item>
/// </list>
/// The stepped-level helpers 0x51dc90/0x51de18 are ported (NativeMemberSteppedLevel), so the
/// force-enabled SecondPost branch runs instead of refusing: this scenario asserts the world
/// stays installed, SecondPost keeps running and channel 0 carries the stepped reader. The
/// physical red stop/release and the AI target reach are asserted deterministically at a fixed
/// step by <c>--stepped-impl-check</c> (same ordinary session path); the branch-dependent USA
/// knot-480 mapping is asserted by the same check on that map.</summary>
public sealed partial class TrainzLabWindow
{
    private void BuildNativeSignalScenario()
    {
        void Step(string label, Action? run = null, Func<bool>? done = null, int max = 900)
            => _shellSteps.Enqueue(new ShellStep
            { Name = label, Run = run, Done = done, MaxFrames = max });
        void WaitFrames(int frames, string what)
        {
            int start = -1;
            Step($"wait {frames}f {what}", () => start = _shellFrame,
                () => start >= 0 && _shellFrame - start >= frames);
        }
        void WaitState(ShellStateKind state, string what, int max = 2400)
            => Step($"wait-state {state} ({what})", null, () => _shellState == state, max);
        // Checks run inside queued steps: the builder runs at window load, before a session exists.
        void Assert(string label, Func<bool> ok, Func<string>? detail = null)
            => Step("check " + label, () =>
                RecordShellCheck(label, SafeCheck(ok), detail is null ? null : SafeText(detail)));
        bool SafeCheck(Func<bool> check)
        {
            try { return check(); }
            catch (Exception e) { Console.WriteLine("native-signals: check threw - " + e); return false; }
        }
        string SafeText(Func<string> text)
        {
            try { return text(); }
            catch (Exception e) { return "detail threw: " + e.Message; }
        }

        NativeNormalSession? session = null;
        Train? driven = null;
        float redDemand = float.NaN, clearDemand = float.NaN;
        string redManager = "", targetDetail = "not attempted", junctionDetail = "not attempted";
        float targetNoTarget = float.NaN, targetWithTarget = float.NaN;

        Step("load outback free drive", () => BeginShellLoad(
            _shellMenu!.Sessions("outback-australia").First()));
        WaitState(ShellStateKind.Driver, "native-signals launch", 4800);
        Step("restore scenario focus", () => ShellFocusChanged(true));
        WaitFrames(20, "native world settle");
        Step("capture the native session", () =>
        {
            session = _nativeSession;
            driven = _sim!.Trains.FirstOrDefault(t => !t.Consumed && t.Vehicles.Count > 0);
            if (driven is not null)
                SelectActiveTrain(_sim.Trains.FindIndex(t => ReferenceEquals(t, driven)));
        });
        Assert("native world installed through the ordinary session path", () =>
            _sim?.NativeWorld is not null && session is { Suspended: false } && driven is not null,
            () => $"suspended='{session?.SuspensionReason}' world={(_sim?.NativeWorld is null ? "none" : "installed")}");

        // 1. The manager main scanner walks authored route objects; faces them from source data.
        WaitFrames(120, "route object scans");
        Assert("manager scanner walks the authored route objects", () =>
            session!.RegistryTrackObjects > 0 &&
            session.AuthoredFacing is { } facing && facing.FacingTrue + facing.FacingFalse > 0 &&
            _sim!.ManagerChains.Sum(chain => chain.Source.UndecidedSignalScans) > 0,
            () => $"registry={session?.RegistryTrackObjects} " +
                $"facingTrue={session?.AuthoredFacing?.FacingTrue} " +
                $"facingFalse={session?.AuthoredFacing?.FacingFalse} " +
                $"undecidedScans={_sim?.ManagerChains.Sum(chain => chain.Source.UndecidedSignalScans)} " +
                $"frames={_sim?.NativeWorld?.CompletedFrames}");
        Assert("facing producer answers from authored topology", () =>
            session!.AuthoredFacing is { } facing && facing.FacingTrue > 0 &&
            session.AuthoredFacing.BoundaryMembers.Count > 0,
            () => $"true={session?.AuthoredFacing?.FacingTrue} false={session?.AuthoredFacing?.FacingFalse} " +
                $"knots={session?.AuthoredFacing?.BoundaryMembers.Count}");
        Assert("authored speed signs are placed with their own saved coordinate", () =>
            session!.SpeedboardSigns > 0 &&
            session.SpeedboardLimits.Count == session.SpeedboardSigns &&
            session.SpeedboardLimits.Values.All(v => v > 0f),
            () => $"signs={session?.SpeedboardSigns} limits={session?.SpeedboardLimits.Count} " +
                $"trackmarks={session?.SpeedboardTrackmarks} unplaced={session?.UnplacedTrackObjects}");

        // 2. The VM autopilot mode reaches the native control admission.
        Step("mirror the VM autopilot mode into the native admission", () =>
        {
            driven!.ApplyVmControl(new GslTrainControl
            {
                Index = driven.ConsistIndex,
                AutopilotMode = NativeTrainControl.Autopilot,
                Dcc = 0f,
                Target = null,
            }, _network!);
            session!.Readback.PublishControlInputs();
            // This port has no route/session speed-limit producer. Command the manager's
            // current limit through its own native store so the scan has a target speed; the
            // value's origin is reported, never presented as a decoded producer.
            driven.Physics.EngineControls.Graph.State.Limit = 6f;
        });
        Assert("VM autopilot mode reaches the native control admission", () =>
            driven!.NativeAutopilotMode == NativeTrainControl.Autopilot &&
            driven.Physics.EngineControls.Graph.State.ControlType ==
                (uint)NativeTrainControl.Autopilot,
            () => $"trainMode={driven?.NativeAutopilotMode} " +
                $"controlType={driven?.Physics.EngineControls.Graph.State.ControlType} " +
                $"limit={driven?.Physics.EngineControls.Graph.State.Limit:F2}");

        // 3. A red decision and its release through the real applied-aspect store, measured on
        // the exact obstacle record the native demand scan consumes for a real authored signal.
        Step("decide red and release on a real signal object", () =>
        {
            session!.SignalFeed.ApplyFrame(RedAspects(0));
            var placement = session.TrackObjectPlacements.FirstOrDefault(p =>
                (p.Classification & NativeAuthoredClassification.SignalBit) != 0);
            if (placement is null) return;
            var state = new NativeTrackObjectIterator.State
            {
                Coordinate = placement.Coordinate,
                Direction = placement.Direction != 0,
                HasRegistry = true,
                Maximum = 1000,
            };
            var red = session.Obstacles!.Produce(1, state, placement.Id);
            session.SignalFeed.ApplyFrame(RedAspects(5));
            var clear = session.Obstacles.Produce(1, state, placement.Id);
            redDemand = red.HasSignalSpec ? red.SignalPolicy : float.NaN;
            clearDemand = clear.HasSignalSpec ? clear.SignalPolicy : float.NaN;
            redManager = placement.Id + " aspect=" + red.SignalAspect + "/" + clear.SignalAspect;
        });
        Assert("red signal decision stores the stop policy on the native object", () =>
            !float.IsNaN(redDemand) && redDemand == NativeSignalPolicy.Stop,
            () => $"object='{redManager}' redPolicy={redDemand} clearPolicy={clearDemand} " +
                $"applied={session?.SignalFeed.DecidedObjects}");
        Assert("released signal stores the clear policy on the native object", () =>
            clearDemand == NativeSignalPolicy.Clear,
            () => $"object='{redManager}' redPolicy={redDemand} clearPolicy={clearDemand}");

        // 4. Authored speedboard limit, occupied block and AI target in the same real scan.
        Step("scan until the authored speedboard and another manager's cars are exercised", () =>
        {
            for (int pass = 0; pass < 200; pass++)
            {
                foreach (var train in _sim!.Trains.Where(t => !t.Consumed && t.Vehicles.Count > 0))
                    session!.RunDemandScan(train);
                if (session!.Obstacles!.SpeedboardLimitsApplied > 0 &&
                    session.Obstacles.OtherManagerVehicles > 0)
                    return;
            }
        });
        Assert("authored speedboard limit reaches the native demand scan", () =>
            session!.Obstacles!.SpeedboardLimitsApplied > 0 &&
            session.Obstacles.LastSpeedboardId is { } id &&
            session.SpeedboardLimits.TryGetValue(id, out float authored) &&
            MathF.Abs(authored - session.Obstacles.LastSpeedboardLimit) < 1e-4f,
            () => $"applied={session?.Obstacles?.SpeedboardLimitsApplied} " +
                $"id={session?.Obstacles?.LastSpeedboardId} " +
                $"limit={session?.Obstacles?.LastSpeedboardLimit:F4} " +
                $"authored={(session?.Obstacles?.LastSpeedboardId is { } id && session.SpeedboardLimits.TryGetValue(id, out float v) ? v : 0f):F4} " +
                $"produced={session?.Obstacles?.Produced}");
        Assert("vehicle obstacle producer carries the other-manager block", () =>
        {
            var other = _sim!.Trains.FirstOrDefault(t => !t.Consumed && t.Vehicles.Count > 0 &&
                !ReferenceEquals(t, driven) && t.Vehicles[0].SourceGeometry is not null);
            if (other is null) return false;
            var car = other.Vehicles[0];
            var iterator = new NativeTrackObjectIterator.State
            {
                Coordinate = car.SourceGeometry!.Coordinate,
                Direction = car.SourceGeometry.Coordinate.Flipped,
                HasRegistry = true,
                Maximum = 1000,
            };
            var obstacle = session!.Obstacles!.Produce(driven!.NativeIdentity, iterator, car.SourceKey);
            var same = session.Obstacles.Produce(other.NativeIdentity, iterator, car.SourceKey);
            return (obstacle.Flags & 0x40000) != 0 && !obstacle.SameManager &&
                obstacle.HasVehicleSpec && obstacle.FrontSpan > 0f && same.SameManager;
        },
            () => $"otherVehiclesScanned={session?.Obstacles?.OtherManagerVehicles} " +
                $"produced={session?.Obstacles?.Produced}");

        Step("command an authored AI route target and rescan", () =>
        {
            foreach (var train in _sim!.Trains.Where(t => !t.Consumed && t.Vehicles.Count > 0))
            {
                var route = _nativeSession!.Route;
                var coordinate = train.Vehicles[0].SourceGeometry!.Coordinate;
                var ahead = NativeTrackTraversal.Advance(route.Route, coordinate, 20f).Coordinate;
                var point = route.Route.SamplePoint(ahead).Coordinates;
                int sectorX = (short)point.Sector;
                int sectorY = (short)(point.Sector >> 16);
                var graph = train.Physics.EngineControls.Graph.State;
                if (!(graph.Limit > 0f)) graph.Limit = 6f;
                graph.TargetPose = null;
                graph.TargetObject = 0;
                graph.TargetArea = 0;
                float without = session!.RunDemandScan(train);
                graph.TargetPose = new NativeSpatialPosition(0, 0,
                    point.Position.X + sectorX * 720f, point.Position.Y + sectorY * 720f,
                    point.Position.Z);
                graph.TargetMinimumSpeed = 3f;
                graph.TargetMinimumDistance = 0f;
                float with = session.RunDemandScan(train);
                graph.TargetPose = null;
                graph.TargetObject = 0;
                graph.TargetArea = 0;
                graph.ExtraBrake = 0;
                if (with < without - 0.001f)
                {
                    targetNoTarget = without;
                    targetWithTarget = with;
                    targetDetail = $"train='{train.Name}' without={without:F4} with={with:F4}";
                    return;
                }
            }
            targetDetail = "no manager demand was capped by the authored target";
        });
        Assert("AI route target caps the native demand", () =>
            targetWithTarget < targetNoTarget - 0.001f,
            () => targetDetail);

        // 5. The force-enabled SecondPost step 9 runs on the live ordinary session: the member
        // stepped level advances and channel 0 carries its reader. The physical red stop and
        // the target reach are measured deterministically by --stepped-impl-check (fixed step);
        // this live path asserts the world stays installed and the level is really stepped.
        int forceStartFrame = -1;
        long forceSecondPosts = 0, forceLevelUpdates = 0;
        Step("run force-enabled SecondPost frames", () =>
        {
            forceStartFrame = _shellFrame;
            forceSecondPosts = _sim!.SecondPostInvoked;
            forceLevelUpdates = _sim.SteppedLevelForcePathUpdates;
        }, () => forceStartFrame >= 0 && _shellFrame - forceStartFrame >= 180, 900);
        Assert("the force-enabled SecondPost path runs without suspending the world", () =>
            _sim!.NativeWorld is not null && session is { Suspended: false } &&
            _sim.SecondPostInvoked > forceSecondPosts &&
            _sim.SteppedLevelForcePathUpdates > forceLevelUpdates,
            () => $"suspended='{session?.SuspensionReason}' " +
                $"secondPost={forceSecondPosts}->{_sim?.SecondPostInvoked} " +
                $"stepped={forceLevelUpdates}->{_sim?.SteppedLevelForcePathUpdates} " +
                $"frames={_sim?.NativeAdvanceCalls}");
        Assert("the stepped level drives the engine-sound channel", () =>
        {
            var member = driven!.Vehicles.First(v => v.Spec.Engine is { FuelMassKg: > 0f });
            var stepped = _sim!.SteppedLevel(member);
            var channels = _sim.SoundChannels(member);
            return stepped.Period == NativeMemberSteppedLevel.DefaultPeriod &&
                float.IsFinite(stepped.Read()) &&
                channels.GetFloat(0) == stepped.Read() &&
                channels.GetBits(1) == _sim.EngineControls(member).Word1f8;
        },
            () =>
            {
                var member = driven!.Vehicles.First(v => v.Spec.Engine is { FuelMassKg: > 0f });
                var stepped = _sim!.SteppedLevel(member);
                var channels = _sim.SoundChannels(member);
                return $"member='{member.SourceKey}' period={stepped.Period:F3} " +
                    $"read={stepped.Read():F6} channel0={channels.GetFloat(0):F6} " +
                    $"current={stepped.Current:F4}/{stepped.CurrentCount} shifts={stepped.Shifts} " +
                    $"channel1=0x{channels.GetBits(1):X} word1f8=0x{_sim.EngineControls(member).Word1f8:X}";
            });

        // 6. A switched authored junction changes the native traversal exit.
        bool junctionBranchChanged = false;
        Step("switch an authored junction branch", () =>
        {
            var controller = session!.Junctions;
            if (controller is null || controller.Records.Count == 0)
            {
                junctionDetail = "no authored junction records";
                return;
            }
            foreach (var record in controller.Records)
            {
                var knot = session.Route.Source.Knots[record.Knot];
                var ports = knot.Handles.Where(h => h != uint.MaxValue).Distinct().ToList();
                if (ports.Count < 2) continue;
                foreach (uint incoming in ports)
                {
                    uint? exitBefore = NeighbourExit(session.Route, knot.Id, incoming);
                    if (exitBefore is null) continue;
                    for (int step = 0; step < 3; step++)
                    {
                        sbyte before = controller.Branch(knot.Id);
                        sbyte after = controller.Cycle(knot.Id);
                        uint? exitAfter = NeighbourExit(session.Route, knot.Id, incoming);
                        junctionDetail = $"knot={knot.Id} incoming={incoming} {before}->{after} " +
                            $"exit={exitBefore}->{exitAfter?.ToString() ?? "null"} " +
                            $"publications={controller.BranchPublications} " +
                            $"invalidated={controller.InvalidatedLinks} mapped={controller.Mapped} " +
                            $"refused={controller.Refusals}";
                        if (after != before)
                        {
                            junctionBranchChanged = true;
                            return;
                        }
                    }
                }
            }
        });
        Assert("switched authored junction publishes and invalidates the branch", () =>
            junctionBranchChanged && session!.Junctions is { } controller &&
            controller.BranchPublications > 0 && controller.InvalidatedLinks > 0,
            () => junctionDetail);
        // The branch-dependent traversal exit is a separate decoded question: on a 2/2 port
        // layout the eligible opposite-group port is unique, so the branch byte selects the
        // same exit. All five bound junctions are such layouts; the port reports that rather
        // than claiming a branch traversal it cannot demonstrate on this route's junctions.
        Assert("fitted junction state and authored branch are bound by the controller", () =>
            session!.Junctions is { } controller &&
            (controller.Mapped > 0 || controller.Unmapped > 0) &&
            session.JunctionRecords + session.JunctionRecordsRefused > 0,
            () => $"records={session?.JunctionRecords} refusedRecords={session?.JunctionRecordsRefused} " +
                $"mapped={session?.Junctions?.Mapped} unmapped={session?.Junctions?.Unmapped} " +
                $"refusals={session?.Junctions?.Refusals}");
        Step("return to the menu", ReturnToMenu);
        WaitFrames(5, "menu return");
    }

    /// <summary>The decided aspect list for every host signal: state 0 is stop, 5 is the first
    /// clear state of the decoded policy map. These are real <see cref="GslSignalState"/> values
    /// fed through the session's real aspect feed; the scenario's own decision is reported, not
    /// presented as a recovered VM result.</summary>
    private IReadOnlyList<GslSignalState> RedAspects(int state)
    {
        if (_gslHost is null) return Array.Empty<GslSignalState>();
        var list = new List<GslSignalState>();
        foreach (GslSignalInfo signal in _gslHost.Signals)
            list.Add(new GslSignalState
            {
                Index = signal.Index,
                State = state,
                Decided = true,
                Lit = true,
                Reason = "r10-native1-acceptance",
            });
        return list;
    }

    /// <summary>The authored port the knot's currently published branch selects for one
    /// arrival handle, read through the same authored route catalog the native traversal uses.</summary>
    private static uint? NeighbourExit(NativeAuthoredRouteBinding route, uint knot, uint incoming)
    {
        try { return route.Catalog.Neighbour(knot, incoming); }
        catch (Exception) { return null; }
    }
}
