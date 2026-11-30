using TrainzLab.Assets;

namespace TrainzLab.Engine;

// I4 — capture/apply of the installed native world's continuation state from inside the
// composition partial (the state owners below are private to TrainSim). The schema and the
// validated apply order live in NativeContinuationState.cs; this file only reads/writes the
// real owners. Nothing here invents a value: an owner that is absent is either not written
// (a named unsupported row) or refused by name during validation.

public sealed partial class TrainSim
{
    /// <summary>Capture the world-owned half of the native continuation block. The session
    /// adds its own clocks/RNG/signal schedules and the scene-load identity table. The
    /// sidecar fingerprint is supplied by the session (it holds the loaded assets).</summary>
    internal SnapshotNativeContinuation CaptureNativeContinuationState(string vehicleInputsSha256)
    {
        if (AuthoredGeometry is null || PhysicalMembership is null || ManagerMembership is null)
            throw new InvalidOperationException(
                "Only an installed native world can capture native continuation state.");
        var snapshot = new SnapshotNativeContinuation
        {
            UnifiedControlOrientation=true,
            RouteSha256 = AuthoredGeometry.Route.Source.Sha256,
            VehicleInputsSha256 = vehicleInputsSha256,
            IdentityCeiling = IdentityPool?.Ceiling ?? 0,
            PhysicalContacts = LiveVehicleContacts?.Capture(),
            QuickDriveOrigins = QuickDriveOrigins.Values.Distinct().Select(origin=>origin with{Recipe=origin.Recipe?.Capture()}).ToList(),
        };
        snapshot.World.CabControls=cabControlOwners.Values.Select(c=>c.Capture()).ToList();
        snapshot.World.DriverOwnership=CaptureNativeDriverOwnership();
        snapshot.World.TrackGraph=SourceTrackGraph?.Capture();
        snapshot.World.IdentityCeiling = snapshot.IdentityCeiling;
        snapshot.World.FrameCount = _frameCount?.Value ?? 0;
        snapshot.World.FrameStamp = _frameStampCounter?.Current ?? 0;
        snapshot.World.FrameTimeSeconds = _frameTime.Seconds;
        snapshot.World.CloneIdentityBase = _cloneIdentityBase;
        snapshot.World.CloneMembershipSerial = _cloneMembershipSerial;
        snapshot.World.RegistrationKind0Cursor = _worldRegistrationList.Kind0Cursor;
        snapshot.World.RegistrationKind1Cursor = _worldRegistrationList.Kind1Cursor;
        snapshot.World.RegistrationUsedSlots.AddRange(_worldRegistrationList.UsedSlots);
        snapshot.World.QuickDriveWorldLinks=QuickDriveWorldLinks.ToList();
        snapshot.World.PermissionActive = _worldPermission.Active;
        snapshot.World.PermissionUnrestricted = _worldPermission.Unrestricted;
        snapshot.World.PermissionReferences = _worldPermission.References;
        snapshot.World.DriverMode = _worldDriverMode.Read();
        snapshot.World.CoordinateSector = _worldCoordinates.Sector;
        snapshot.World.DriverMessages = _driverMessageEvents?.Capture().ToList();
        snapshot.World.DriverMessageHistory = _driverMessageEvents?.History.Capture();
        snapshot.World.DriverViewPresent = _worldDriverView.Present;
        snapshot.World.DriverViewTarget = _worldDriverView.Target;
        snapshot.World.DriverViewSelection = _worldDriverView.Selection;
        snapshot.World.DriverViewManager = _worldDriverView.ViewManager;
        snapshot.World.DriverViewExternalOwner = _worldDriverView.ExternalOwner;

        // The world owns every car it composed, including the members an active split clone has
        // moved out of every Train container: the movement solver still integrates them and the
        // clone manager still reports them. Capture the union in world order (Train rosters
        // first, then each active clone's ordered members) so a split save carries the complete
        // solver roster, not just the post-split application rosters.
        var activeClones = _activeCloneManagers
            .Where(clone => !_retiredCloneManagers.Contains(clone) &&
                _cloneWorldManagers.ContainsKey(clone))
            .Concat(QuickDriveRetainedCloneTombstones).Distinct().ToArray();
        var cars = Trains.SelectMany(t => t.Vehicles)
            .Concat(activeClones.SelectMany(clone => clone.Members))
            .Distinct()
            .ToArray();
        snapshot.VehicleCount = cars.Length;
        foreach (TrainVehicle car in cars)
        {
            NativeSourceVehicleGeometry.Vehicle geometry = car.SourceGeometry ??
                throw new InvalidOperationException(
                    "Car '" + car.SourceKey + "' has no authored geometry owner.");
            NativeMotionVehicle motion = geometry.Motion;
            NativeMemberNativeState member = ManagerMembership.MemberState.TryGetValue(car, out var state)
                ? state
                : throw new InvalidOperationException(
                    "Car '" + car.SourceKey + "' has no native member state.");
            var row = new SnapshotNativeVehicle
            {
                Id = car.SourceKey,
                NativeIdentity = car.NativeIdentity,
                OffTrack = CaptureNativeOffTrack(car),
                RigidHistory = CaptureNativeRigidHistory(car),
                Derailed = ManagerSourceOwner(car).Failure.Derailed,
                HornSounding = _voices.TryGetValue(car,out var voices)?voices.HornSounding:null,
                HornDemand = car.NativeHornDemand,
                RunningNumber = CaptureNativeRunningNumber126(car),
                Animation = _vehicleAnimations.GetValueOrDefault(car)?.Capture(),
                Coordinate = CaptureCoordinate(geometry.Coordinate),
                RefreshFlags = geometry.State.RefreshFlags,
                PlacementInvalid = geometry.State.PlacementInvalid,
                TotalRequestedDistance = geometry.State.TotalRequestedDistance,
                DistanceSinceRefresh = geometry.State.DistanceSinceRefresh,
                CachedCurveDegrees = geometry.CachedCurveDegrees,
                DerailAngleRadians = geometry.DerailAngleRadians,
                TraversalCompleted = geometry.TraversalCompleted,
                Height = geometry.Height,
                SpanHeightFlag = geometry.SpanHeightFlag,
                PitchRate = geometry.PitchRate,
                Speed = geometry.Speed,
                SourceVelocityDisplacement=geometry.SourceVelocityDisplacement,
                RollRate = geometry.RollRate,
                Lateral = geometry.Lateral,
                Offsets = new[]
                {
                    geometry.Offsets.FrontCoupler, geometry.Offsets.RearCoupler,
                    geometry.Offsets.Bogie0, geometry.Offsets.Bogie1,
                },
                MomentumKgMps = motion.MomentumKgMps,
                MassKg = motion.MassKg,
                FrontConnected = motion.FrontConnected,
                RearConnected = motion.RearConnected,
                FrontGapMeters = motion.FrontGapMeters,
                RearGapMeters = motion.RearGapMeters,
                Frozen = motion.Frozen,
                MotionBlockerWord = motion.MotionBlockerWord,
                PredictionMeters = motion.PredictionMeters,
                CorrectionMeters = motion.CorrectionMeters,
                RemainderMeters = motion.RemainderMeters,
                FrontAccumulator = motion.FrontAccumulator,
                RearAccumulator = motion.RearAccumulator,
                FrontReadback = motion.FrontReadback,
                RearReadback = motion.RearReadback,
                CouplingFeedbackSuppressed=car.CouplingFeedbackSuppressed,
                CouplerBreakageEnabled=car.ModeGate.Value,
                SpecialCoupling=car.SpecialCoupling,
                Highbeam=car.Highbeam,
                DitchFlashing=car.DitchFlashing,
                HeadlightPower=car.HeadlightPower,
                ConnectedMode = member.ConnectedMode.Mode,
                ManagerLinkWord = member.ManagerLink.Word8,
                ManagerLinkByte = member.ManagerLink.ByteC,
                SpecificationWord34 = member.Specification.Word34,
                SpecificationByte2a4 = member.Specification.Byte2a4,
                SpecificationByte2cc = member.Specification.Byte2cc,
                SpecificationValue2d0 = member.Specification.Value2d0,
                PhysicalOrientation = PhysicalMembership.ControlOrientation(car),
            };
            row.PointCoordinates.AddRange(
                geometry.Points.CaptureCoordinates().Select(CaptureCoordinate));
            row.Points.AddRange(geometry.Points.CapturePoints().Select(CapturePoint));
            if (geometry.Body is { } body)
                row.Body = new SnapshotNativeBody
                {
                    Centre = CapturePoint(body.Centre),
                    QX = body.Orientation.X,
                    QY = body.Orientation.Y,
                    QZ = body.Orientation.Z,
                    QW = body.Orientation.W,
                    Grade = body.Grade,
                };
            snapshot.Vehicles.Add(row);
        }

        foreach (Train train in Trains)
        {
            NativeManagerMembershipOwner owner = ManagerMembership.Owners.TryGetValue(train, out var found)
                ? found
                : throw new InvalidOperationException(
                    "Train '" + train.Name + "' has no native membership owner.");
            snapshot.Trains.Add(new SnapshotNativeTrain
            {
                ConsistIndex = train.ConsistIndex,
                Name = train.Name,
                NativeIdentity = train.NativeIdentity,
                Consumed = train.Consumed,
                Members = owner.Members.Ordered.Select(v => v.SourceKey).ToList(),
            });
            if (train.Physics.EngineControls.Graph is { } graph)
                snapshot.Managers.Add(CaptureManagerRow(train.ConsistIndex, train.NativeIdentity,
                    graph,!train.Consumed&&train.Vehicles.Count>0&&_managerChains.TryGetValue(train,out var trainChain)?trainChain.FollowupOwner:null));
        }

        foreach (NativeManagerClone clone in activeClones)
        {
            // The live clone manager's own graph owns thresholds and speed-notification flags;
            // a fresh graph over clone.State would capture those two owners at their defaults.
            NativeManagerControlGraph cloneGraph = _cloneChainOwners.TryGetValue(clone, out var chainOwners)
                ? chainOwners.Graph
                : new NativeManagerControlGraph(clone.State);
            var row = new SnapshotNativeClone
            {
                Retired = IsQuickDriveRetiredClone(clone),
                SourceConsistIndex = clone.Source.ConsistIndex,
                Name = clone.Name,
                ManagerIdentity = clone.ManagerIdentity,
                ClassMarker = clone.ClassMarker,
                Mode = clone.Mode,
                ControlType = clone.ControlType,
                Word18c = clone.Word18c,
                Flags190A = clone.Flags190.A,
                Flags190B = clone.Flags190.B,
                Flags190C = clone.Flags190.C,
                Word1e8 = clone.Word1e8,
                Record14 = clone.Record14.ToArray(),
                Word2c0 = clone.Word2c0,
                PostPending = clone.PostPending,
                MembershipSerial = clone.MembershipSerial,
                WorldListSlot = clone.WorldListSlot,
                Activated = clone.Activated,
                Steps = clone.Steps,
                Members = clone.Members.Select(v => v.SourceKey).ToList(),
                State = CaptureManagerRow(clone.Source.ConsistIndex, clone.ManagerIdentity,
                    cloneGraph,clone.Members.Count>0&&_cloneChains.TryGetValue(clone,out var cloneChain)?cloneChain.FollowupOwner:null),
            };
            if (_cloneSourceOrder.TryGetValue(clone, out var order))
                row.PreSplitOrder = order.Select(entry => new SnapshotNativePreSplit
                {
                    Car = entry.Car.SourceKey,
                    Index = entry.Index,
                }).ToList();
            snapshot.Clones.Add(row);
        }

        // Deferred owners (world+0xcc0): each element with the car's identity, its live +0xb30
        // age word and its +0x22c object-flags word. The set is produced only by the manager
        // release receiver, so the release context that created it is captured beside it.
        snapshot.World.DeferredOwnerCount = _deferredVehicles.Count;
        snapshot.World.DeletedVehicles=_deletedSourceVehicles83.Count==0?null:_deletedSourceVehicles83.Order(StringComparer.Ordinal).ToList();
        foreach (var pair in _deferredVehicles)
        {
            snapshot.World.DeferredOwnerIdentities.Add(pair.Key.NativeIdentity);
            snapshot.World.DeferredOwners.Add(new SnapshotNativeDeferredOwner
            {
                Car = pair.Key.SourceKey,
                Identity = pair.Key.NativeIdentity,
                Age = pair.Value.Age,
                Flags = pair.Value.Flags,
            });
        }
        snapshot.World.ManagerReleaseCount = _managerReleases;
        snapshot.World.ManagerReleaseCleanupMessages = _managerReleaseCleanupMessages;
        foreach (NativeManagerReleaseEvent release in _managerReleaseEvents)
        {
            snapshot.World.ManagerReleases.Add(new SnapshotNativeManagerRelease
            {
                ConsistIndex = release.Manager.ConsistIndex,
                ManagerIdentity = release.ManagerIdentity,
                Members = release.Members.ToList(),
                CleanupMessages = release.CleanupMessages,
            });
        }
        snapshot.World.DeferredDispatchCount = _deferredDispatchCount;
        snapshot.World.DeferredRetireDispatches = _deferredRetireDispatches;
        snapshot.World.MembershipSerialNext = NativeMembershipSerial.Peek;

        // Posted-message queues: the world router and every manager/clone router, with each
        // message's interned names and due/ready time word. A retired split-clone manager has
        // no continuation row (its members were returned to the source manager and its empty
        // path drained the queue on retirement), so only the routers of the captured clone
        // rows are persisted; the restore owns exactly the same set.
        if(sourcePostedRouter is {} sourceRouter)
            snapshot.World.SourceScriptRouter=sourceRouter.Capture();
        else
        {
            AddQueue(snapshot, "world", _worldMessageRouter);
            foreach (var pair in _messageRoutersPosted)
                AddQueue(snapshot, "train:" + pair.Key.ConsistIndex, pair.Value);
            var capturedClones = snapshot.Clones
                .Select(c => c.ManagerIdentity).ToHashSet();
            foreach (var pair in _cloneMessageRoutersPosted)
                if (capturedClones.Contains(pair.Key.ManagerIdentity))
                    AddQueue(snapshot, "clone:" + pair.Key.ManagerIdentity, pair.Value);
        }

        // The refused branches are named in the file itself so an operator can read the
        // contract, and the restore validates the same conditions before mutating.
        foreach (var item in NativeContinuationInventory.Items)
            if (!item.Persisted) snapshot.NamedUnsupported.Add("[" + item.Area + "] " + item.Item_ + ": " + item.Producer);
        return snapshot;
    }

    private static void AddQueue(SnapshotNativeContinuation snapshot, string owner,
        NativePostedMessages? messages)
    {
        if (messages is null) return;
        var queue = new SnapshotNativeMessageQueue
        {
            Owner = owner,
            Enabled = messages.Enabled,
            ClockWord = messages.ClockWord,
            Ready = messages.ReadyMessages.Select(ToSnapshot).ToList(),
            Delayed = messages.DelayedHeap.Select(ToSnapshot).ToList(),
        };
        snapshot.MessageQueues.Add(queue);
    }

    private static SnapshotNativeMessage ToSnapshot(NativePostedMessages.Message message) => new()
    {
        Source = message.Source,
        Destination = message.Destination,
        Major = message.Major,
        Minor = message.Minor,
        RawDelay = message.RawDelay,
        TimeWord = message.TimeWord,
        Flags = message.Flags,
    };

    private static SnapshotNativeCoordinate CaptureCoordinate(NativeTrackCoordinate coordinate)
        => new() { Edge = coordinate.Edge, Distance = coordinate.Distance, Flipped = coordinate.Flipped };

    private static SnapshotNativePoint CapturePoint(NativeVehicleTrackPoint point)
        => new()
        {
            Sector = point.Coordinates.Sector,
            X = point.Coordinates.Position.X,
            Y = point.Coordinates.Position.Y,
            Z = point.Coordinates.Position.Z,
            RawFlag = point.RawFlag,
        };

    private static SnapshotNativeManager CaptureManagerRow(int consistIndex, uint managerId,
        NativeManagerControlGraph graph,NativeConsistFollowup? followup=null)
    {
        NativeManagerState s = graph.State;
        var row = new SnapshotNativeManager
        {
            ConsistIndex = consistIndex,
            ManagerId = managerId,
            TrainHandle = s.TrainHandle,
            Reverser = s.Reverser,
            DynamicMode = s.DynamicMode,
            AuxiliaryInput = s.AuxiliaryInput,
            EpSelector = s.EpSelector,
            EpPosition = s.EpPosition,
            AuxiliaryMode = s.AuxiliaryMode,
            TrainMode = s.TrainMode,
            Demand = s.Demand,
            Damping = s.Damping,
            Thrashing = s.Thrashing,
            TrainPriorityNumber = s.TrainPriorityNumber,
            ShowInConsistMenu = s.ShowInConsistMenu,
            DesktopInputs = s.DesktopInputs,
            Mode = s.Mode,
            AuxiliaryTimestamp = s.AuxiliaryTimestamp,
            Hold = s.Hold,
            Scale = s.Scale,
            AverageMemberValue = s.AverageMemberValue,
            LimitingObject = s.LimitingObject,
            Limit = s.Limit,
            FloatingOffset = s.FloatingOffset,
            FloatingEnabled = s.FloatingEnabled,
            Timer = s.Timer,
            TrackAudioAccumulator = s.TrackAudioAccumulator,
            TrackAudioBucket = s.TrackAudioBucket,
            TrackAudioRotation = s.TrackAudioRotation,
            EmptyAge = s.EmptyAge,
            Frozen = s.Frozen,
            PostPending = s.PostPending,
            InitializationEnabled = s.InitializationEnabled,
            Parameter = s.Parameter,
            MemberFlag = s.MemberFlag,
            DitchFlag = s.DitchFlag,
            Highbeam = s.Highbeam,
            Sanding = s.Sanding,
            Pulse = s.Pulse,
            PulseRemaining = s.PulseRemaining,
            Advisory = s.Advisory,
            ControlType = s.ControlType,
            TurnaroundDeadline=s.TurnaroundDeadline,
            FollowupCurrent=followup?.Current.Words.ToArray(),
            FollowupTarget=followup?.Target.Words.ToArray(),
            FollowupRate=followup?.Rate,
            ForceEnabled = s.ForceEnabled,
            GraceTimer = s.GraceTimer,
            GraceEnabled = s.GraceEnabled,
            Policy = s.Policy,
            TrainLength = s.TrainLength,
            Stop = s.Stop,
            Started = s.Started,
            StationaryFrames = s.StationaryFrames,
            LastDemand = s.LastDemand,
            DemandDeadline = s.DemandDeadline,
            BrakeLight = s.BrakeLight,
            BrakeDeadline = s.BrakeDeadline,
            TargetObject = s.TargetObject,
            TargetArea = s.TargetArea,
            TargetMinimumSpeed = s.TargetMinimumSpeed,
            TargetMinimumDistance = s.TargetMinimumDistance,
            WeightedMass = s.WeightedMass,
            ExtraBrake = s.ExtraBrake,
            CurrentWord288 = s.CurrentWord288,
            PreviousWord28c = s.PreviousWord28c,
            CurrentWord290 = s.CurrentWord290,
            PreviousWord294 = s.PreviousWord294,
            UnforcedWord1d8 = s.UnforcedWord1d8,
            UnforcedSpeed1dc = s.UnforcedSpeed1dc,
            SignedSpeed = s.SignedSpeed,
            ExternalRate = s.ExternalRate,
            ExternalRemaining = s.ExternalRemaining,
            Clearance = s.Clearance,
            BrakingSpan = s.BrakingSpan,
            SpeedFactor = s.SpeedFactor,
            MembershipSerial = s.MembershipSerial,
            ClassMarker = s.ClassMarker,
            DeclaredMemberCount = s.DeclaredMemberCount,
            FrontBlockSeen = s.FrontBlockSeen,
            FrontBlockDistance = s.FrontBlockDistance,
            FrontBlockObject = s.FrontBlockObject,
            RearBlockSeen = s.RearBlockSeen,
            RearBlockDistance = s.RearBlockDistance,
            RearBlockObject = s.RearBlockObject,
            TargetReferenceIdentity = s.TargetReference is null ? 0u
                : throw new NotSupportedException(
                    "A retained manager target reference (manager+0x220) has no durable identity " +
                    "producer; the save refuses to persist the pointer instead of inventing one."),
            SpeedNotificationFlags = graph.SpeedEvents.Flags,
        };
        if (s.TargetPose is { } pose)
            row.TargetPose = new SnapshotNativeSpatial
            {
                SectorX = pose.SectorX,
                SectorY = pose.SectorY,
                X = pose.X,
                Y = pose.Y,
                Z = pose.Z,
            };
        Array.Copy(graph.Thresholds.Values, row.ThresholdValues, 4);
        return row;
    }

    /// <summary>Apply the post-composition world owners from the saved block. Called after
    /// <see cref="ComposeNativeWorld"/> installed the world, so every owner exists.
    /// </summary>
    internal void ApplyNativeWorldContinuation(SnapshotNativeContinuation snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        using var spanRestore=SuppressNativeSpanDerailment();
        PrepareQuickDriveRetiredCloneOwners(snapshot);
        var savedCars=snapshot.Vehicles.ToDictionary(row=>row.Id,StringComparer.Ordinal);
        foreach(var saved in savedCars.Values)
            if(saved.RunningNumber is{} runningNumber&&!runningNumber.Valid())
                throw new InvalidDataException("Invalid original RunningNumber before native publication.");
        var rigidCars=Trains.SelectMany(train=>train.Vehicles).ToArray();
        foreach(var car in rigidCars)
        {
            var row=savedCars[car.SourceKey];
            if(row.RigidHistory is {} history)ValidateNativeRigidHistory(car,history);
            else if(row.OffTrack is {} offTrack)ValidateNativeOffTrack(car,offTrack);
        }
        foreach(var car in Trains.SelectMany(train=>train.Vehicles))
        {
            var row=savedCars[car.SourceKey];
            RestoreNativeRunningNumber126(car,row.RunningNumber);
            ManagerSourceOwner(car).Failure.Derailed=row.Derailed;
            car.NativeHornDemand=row.HornDemand??0f;
            if(row.HornSounding is byte sounding)
            {
                // Released managers have no active chain, but their deferred
                // vehicles still retain their constructor-owned logical flag.
                if(!_voices.TryGetValue(car,out var voices))
                    _voices.Add(car,voices=new NativeMemberVoices());
                voices.HornSounding=sounding;
            }
        }
        foreach(var car in rigidCars)
        {
            var row=savedCars[car.SourceKey];
            if(row.RigidHistory is {} history)RestoreNativeRigidHistory(car,history,row.Derailed!=0);
            else if(row.OffTrack is {} offTrack)RestoreNativeOffTrack(car,offTrack);
        }
        _cloneIdentityBase = snapshot.World.CloneIdentityBase;
        _cloneMembershipSerial = snapshot.World.CloneMembershipSerial;
        _frameTime.Set(snapshot.World.FrameTimeSeconds);
        _worldPermission.Active = snapshot.World.PermissionActive;
        _worldPermission.Unrestricted = snapshot.World.PermissionUnrestricted;
        _worldPermission.References = snapshot.World.PermissionReferences;
        _worldDriverMode.Receiver(snapshot.World.DriverMode??0);
        _worldCoordinates.Receiver(snapshot.World.CoordinateSector??0);
        DriverMessageEvents.Restore(snapshot.World.DriverMessages??[]);
        DriverMessageEvents.History.Restore(snapshot.World.DriverMessageHistory??new(0,[]));
        _worldDriverView.RestoreView(snapshot.World.DriverViewPresent,
            snapshot.World.DriverViewTarget, snapshot.World.DriverViewSelection,
            snapshot.World.DriverViewManager, snapshot.World.DriverViewExternalOwner);
        _worldRegistrationList.RestoreCursors(snapshot.World.RegistrationKind0Cursor,
            snapshot.World.RegistrationKind1Cursor, snapshot.World.RegistrationUsedSlots);
        RestoreQuickDriveWorldLinks(snapshot.World.QuickDriveWorldLinks,snapshot);
        // Active split managers: rebuild the clone record over the pre-split roster the
        // candidate composed, move the saved members into it and activate it as a first-class
        // manager. This must run before the message queues are restored because the clone's own
        // router is created with its chain.
        _ = RestoreSplitManagers(snapshot);
        foreach(var train in Trains)
        {
            var row=snapshot.Managers.Single(r=>r.ConsistIndex==train.ConsistIndex);
            if(row.FollowupCurrent is null)continue;
            // A consumed/empty application container is provenance only and
            // correctly has no rebuilt active chain. Older additive saves may
            // carry its pre-retirement record; it cannot run again.
            if(!_managerChains.TryGetValue(train,out var chain))
            {
                if(train.Consumed||train.Vehicles.Count==0)continue;
                throw new InvalidDataException("Live saved manager has no native followup owner.");
            }
            var followup=chain.FollowupOwner;
            followup.Current.Restore(row.FollowupCurrent);followup.Target.Restore(row.FollowupTarget!);
            followup.Rate=row.FollowupRate!.Value;
        }
        foreach(var clone in _activeCloneManagers)
        {
            var row=snapshot.Clones.Single(r=>r.ManagerIdentity==clone.ManagerIdentity).State
                ??throw new InvalidDataException("Saved clone has no manager continuation state.");
            if(row.FollowupCurrent is null)continue;
            if(!_cloneChains.TryGetValue(clone,out var chain))
            {
                if(clone.Members.Count==0)continue;
                throw new InvalidDataException("Live saved clone has no native followup owner.");
            }
            var followup=chain.FollowupOwner;
            followup.Current.Restore(row.FollowupCurrent);followup.Target.Restore(row.FollowupTarget!);
            followup.Rate=row.FollowupRate!.Value;
        }
        LiveVehicleContacts?.Restore(snapshot.PhysicalContacts);
        RestoreNativeCabControls(snapshot.World.CabControls);
        RestoreNativeVehicleAnimations(snapshot.Vehicles);
        // Restore the explicit shared context once, after all clone senders
        // exist. Legacy saves keep the per-owner branch below unchanged.
        if(snapshot.World.SourceScriptRouter is {} sourceRouter)
        {
            if(snapshot.MessageQueues.Count!=0)
                throw new InvalidDataException("Saved source router also carries legacy private queues.");
            InitializeSourcePostedRouter(sourceRouter);
        }
        // Posted-message queues. An unknown owner name is a refused restore, not a drop.
        var worldQueues = new Dictionary<string, SnapshotNativeMessageQueue>(StringComparer.Ordinal);
        foreach (SnapshotNativeMessageQueue queue in snapshot.MessageQueues)
            if (!worldQueues.TryAdd(queue.Owner, queue))
                throw new InvalidDataException("Saved native continuation repeats message queue '" +
                    queue.Owner + "'");
        foreach (SnapshotNativeMessageQueue queue in snapshot.MessageQueues)
        {
            NativePostedMessages? messages = null;
            if (queue.Owner == "world") messages = _worldMessageRouter;
            else if (queue.Owner.StartsWith("train:", StringComparison.Ordinal) &&
                int.TryParse(queue.Owner.AsSpan(6), out int consist))
            {
                Train? train = Trains.FirstOrDefault(t => t.ConsistIndex == consist);
                if (train is not null)
                {
                    if (!_messageRoutersPosted.TryGetValue(train, out messages))
                    {
                        // A manager released before the save has no composed chain in the new
                        // process, but its per-manager posted-message router is a live world
                        // owner: the queued messages it held at save time (for example the
                        // release receiver's Cleanup commit) must continue. Rebuild the router
                        // and its storage; do NOT re-run the release or re-send the message.
                        var routerOwner = new NativeMessageRouter();
                        _messageRouters[train] = routerOwner;
                        messages = new NativePostedMessages(routerOwner.Services);
                        _messageRoutersPosted[train] = messages;
                    }
                }
            }
            else if (queue.Owner.StartsWith("clone:", StringComparison.Ordinal) &&
                uint.TryParse(queue.Owner.AsSpan(6), out uint identity))
            {
                NativeManagerClone? clone = _activeCloneManagers.Concat(QuickDriveRetainedCloneTombstones)
                    .FirstOrDefault(c => c.ManagerIdentity == identity);
                if (clone is not null) _cloneMessageRoutersPosted.TryGetValue(clone, out messages);
            }
            if (messages is null)
                throw new NotSupportedException(
                    "Saved native continuation names a message router ('" + queue.Owner +
                    "') that the restored composition does not own.");
            messages.RestoreQueued(queue.Enabled, queue.ClockWord,
                queue.Ready.Select(FromSnapshot).ToArray(),
                queue.Delayed.Select(FromSnapshot).ToArray());
        }
        // The world+0xcc0 deferred-owner set and its manager-release context: reconstruct the
        // elements and their saved age/flags without re-running a deferral or a Cleanup send.
        _ = RestoreDeferredOwnerContext(snapshot);
    }

    private static NativePostedMessages.Message FromSnapshot(SnapshotNativeMessage message)
        => new(message.Source, message.Destination, message.Major, message.Minor, 0, 0,
            message.RawDelay, message.TimeWord, message.Flags);
}
