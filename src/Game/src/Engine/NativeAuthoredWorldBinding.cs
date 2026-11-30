using System.Collections.Frozen;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public enum AuthoredSeedCoordinateKind { Raw, Resolved }
public sealed record NativeAuthoredVehicleBinding(TrainVehicle Vehicle,
    NativeSourceVehicleGeometry.Vehicle Geometry,AuthoredSeedCoordinateKind CoordinateKind);

/// <summary>Actual durable production vehicles own the authored geometry graph.
/// This is an explicit, unscheduled binding. Resource/branch services, physical
/// peers and state come from their owners; fitted poses are never converted.</summary>
public sealed class NativeAuthoredWorldBinding
{
    private readonly TrainSim _world;
    private readonly Dictionary<TrainVehicle,NativeSourceVehicleGeometry.Vehicle> _owners;
    public NativeAuthoredRouteBinding Route { get; }
    public NativeSourceVehicleGeometry Geometry { get; }
    public int VehicleCount=>_owners.Count;

    internal NativeAuthoredWorldBinding(TrainSim world,NativeAuthoredRouteBinding route,
        IReadOnlyList<NativeAuthoredVehicleBinding> inputs,bool restored=false,IReadOnlySet<string>? detachedSources=null)
    {
        if(world.Network.AuthoredRoute is not {} source||source.Sha256!=route.Source.Sha256)
            throw new InvalidDataException("Source geometry belongs to another route domain.");
        var actual=world.Trains.SelectMany(t=>t.Vehicles).ToArray();
        if(actual.Length==0&&world.RouteQuickDriveDomain115 is null&&inputs.Count!=0||actual.Distinct().Count()!=actual.Length||actual.Select(v=>v.SourceKey).Distinct().Count()!=actual.Length||inputs.Count!=actual.Length||
            inputs.Select(i=>i.Vehicle).Distinct().Count()!=actual.Length||
            !inputs.Select(i=>i.Vehicle).ToHashSet().SetEquals(actual)||
            inputs.Select(i=>i.Geometry).Distinct().Count()!=actual.Length||
            inputs.Select(i=>i.Geometry.Motion).Distinct().Count()!=actual.Length)
            throw new InvalidDataException("Missing, duplicate or foreign production geometry owner.");
        foreach(var input in inputs)
        {
            var vehicle=input.Vehicle;var geometry=input.Geometry;
            if(vehicle.SourceGeometry is not null||geometry.Motion.Id!=vehicle.SourceKey)
                throw new InvalidDataException("Geometry requires a unique unbound durable vehicle owner.");
            var seed=vehicle.AuthoredSeed;
            if(seed is not null)source.ValidateSeed(seed);
            else if(!restored||!world.ValidateQuickDriveVehicleOrigin(vehicle))
                throw new InvalidDataException("Geometry requires a validated authored seed or restored original-template identity.");
            if(restored)
            {
                // I4 continuation: the geometry carries the save's CURRENT authored coordinate,
                // not the initial seed. The coordinate must still resolve inside the same
                // authored handle/arc domain, and the immutable spans must be the loaded ones;
                // nothing here re-applies the seed.
                bool detached=detachedSources?.Contains(vehicle.SourceKey)==true&&geometry.Coordinate.Edge==-1&&
                    BitConverter.SingleToUInt32Bits(geometry.Coordinate.Distance)==0&&!geometry.Coordinate.Flipped;
                if(!detached&&(!route.Route.TryLength(geometry.Coordinate.Edge,out float length)||
                    !float.IsFinite(geometry.Coordinate.Distance)||geometry.Coordinate.Distance<-0.001f||
                    geometry.Coordinate.Distance>length+0.001f))
                    throw new InvalidDataException("Saved source geometry coordinate is outside the authored route.");
            }
            else
            {
                if(seed is null)throw new InvalidDataException("Fresh authored geometry requires its actual source seed.");
                var expected=input.CoordinateKind switch
                {
                    AuthoredSeedCoordinateKind.Raw=>new NativeTrackCoordinate((int)seed.Handle,BitConverter.UInt32BitsToSingle(seed.DistanceBits),seed.Forward),
                    AuthoredSeedCoordinateKind.Resolved=>new NativeTrackCoordinate((int)seed.ResolvedHandle,BitConverter.UInt32BitsToSingle(seed.ResolvedDistanceBits),seed.ResolvedForward),
                    _=>throw new InvalidDataException("Unsupported source seed coordinate selection.")
                };
                if(geometry.Coordinate.Edge!=expected.Edge||geometry.Coordinate.Flipped!=expected.Flipped||
                    BitConverter.SingleToUInt32Bits(geometry.Coordinate.Distance)!=BitConverter.SingleToUInt32Bits(expected.Distance)||
                    new[]{geometry.Offsets.FrontCoupler,geometry.Offsets.RearCoupler,geometry.Offsets.Bogie0,geometry.Offsets.Bogie1}.Any(v=>!float.IsFinite(v)))
                    throw new InvalidDataException("Initial geometry differs from its declared source coordinate or has invalid spans.");
            }
            if(new[]{geometry.Offsets.FrontCoupler,geometry.Offsets.RearCoupler,geometry.Offsets.Bogie0,geometry.Offsets.Bogie1}.Any(v=>!float.IsFinite(v)))
                throw new InvalidDataException("Source geometry spans are not finite.");
        }
        // Validate the complete graph before publishing anything to the world.
        // The constructor does not invoke registration/body publication callbacks.
        var motions=inputs.Select(i=>i.Geometry.Motion).ToHashSet();
        if(motions.Any(m=>m.Front is {} front&&!motions.Contains(front)||m.Rear is {} rear&&!motions.Contains(rear)))
            throw new InvalidDataException("Source geometry is missing a physical peer owner.");
        Geometry=route.CreateGeometry(inputs.Select(i=>i.Geometry).ToArray(),detachedSources);
        Route=route;_world=world;_owners=inputs.ToDictionary(i=>i.Vehicle,i=>i.Geometry);
    }

    internal NativeQuickDriveAdmissionStep PrepareQuickDriveAppend(NativeQuickDrivePlacementPlan plan)
    {
        var inputs=plan.Bindings.ToArray();
        foreach(var input in inputs)
        {
            var car=input.Vehicle;var owner=input.Geometry;var o=owner.Offsets;
            if(_owners.ContainsKey(car)||car.SourceGeometry is not null||car.AuthoredSeed is not null||
                car.SourceKey!=owner.Motion.Id||!Route.Route.TryLength(owner.Coordinate.Edge,out float length)||
                !float.IsFinite(owner.Coordinate.Distance)||owner.Coordinate.Distance<0||owner.Coordinate.Distance>length||
                new[]{o.FrontCoupler,o.RearCoupler,o.Bogie0,o.Bogie1}.Any(v=>!float.IsFinite(v))||
                o!=NativeProductionVehicleInputs.Spans(car))
                throw new InvalidDataException("Invalid new original-template geometry owner.");
        }
        var geometry=Geometry.PrepareQuickDriveAppend(inputs.Select(i=>i.Geometry).ToArray());
        return new(()=>
        {
            geometry.Commit();
            foreach(var i in inputs){_owners.Add(i.Vehicle,i.Geometry);i.Vehicle.SourceGeometry=i.Geometry;}
        },()=>
        {
            foreach(var i in inputs){_owners.Remove(i.Vehicle);i.Vehicle.SourceGeometry=null;}
            geometry.Rollback();
        });
    }

    public IReadOnlyDictionary<Train,IReadOnlyList<NativeSourceVehicleGeometry.Vehicle>> CaptureMembership()
    {
        var seen=new HashSet<TrainVehicle>();var result=new Dictionary<Train,IReadOnlyList<NativeSourceVehicleGeometry.Vehicle>>();
        foreach(var train in _world.Trains)
        {
            var members=new List<NativeSourceVehicleGeometry.Vehicle>();
            foreach(var vehicle in train.Vehicles)
            {
                if(!seen.Add(vehicle)||!_owners.TryGetValue(vehicle,out var owner)||!ReferenceEquals(vehicle.SourceGeometry,owner))
                    throw new InvalidDataException("Changed or duplicate source geometry identity in current membership.");
                members.Add(owner);
            }
            result.Add(train,members.AsReadOnly());
        }
        if(seen.Count!=_owners.Count)throw new InvalidDataException("Vehicle retirement needs the owning geometry lifecycle.");
        return result;
    }

    internal sealed record PhysicalManager(object Manager,IReadOnlyList<TrainVehicle> Members,
        NativeEngineControlTick.Controls Controls,bool Retired);

    /// <summary>The complete durable physical partition. An original split
    /// moves cars out of Train.Vehicles into its actual native manager; their
    /// geometry remains owned by this world. Deleted cars remain explicit
    /// blocked owners in their retained Train or clone tombstone.</summary>
    internal IReadOnlyList<PhysicalManager> CapturePhysicalMembership()
    {
        var seen=new HashSet<TrainVehicle>();var managers=new HashSet<object>();
        var result=new List<PhysicalManager>();
        foreach(var train in _world.Trains)Add(train,train.Vehicles,train.Consumed);
        foreach(var clone in _world.ActiveCloneManagers.Where(_world.IsSplitCloneActive))Add(clone,clone.Members,false);
        foreach(var clone in _world.QuickDriveRetainedCloneTombstones)Add(clone,clone.Members,true);
        if(seen.Count!=_owners.Count)
            throw new InvalidDataException("Current Train/native-clone partition does not cover every retained geometry owner.");
        return result.AsReadOnly();

        void Add(object manager,IReadOnlyList<TrainVehicle> members,bool retired)
        {
            if(!managers.Add(manager))throw new InvalidDataException("Duplicate current physical manager.");
            var order=members.ToArray();
            foreach(var car in order)
                if(!seen.Add(car)||!_owners.TryGetValue(car,out var owner)||!ReferenceEquals(car.SourceGeometry,owner)||
                    retired&&owner.Motion.MotionBlockerWord<1)
                    throw new InvalidDataException("Missing, duplicate, foreign or unretired current physical geometry owner.");
            result.Add(new(manager,Array.AsReadOnly(order),_world.PhysicalManagerControls(manager),retired));
        }
    }

    internal NativeEngineControlTick.Controls? ComposedMemberControls(TrainVehicle car)
        =>_world.ComposedPhysicalMemberControls(car);

    internal void Publish()
    {foreach(var pair in _owners)pair.Key.SourceGeometry=pair.Value;}
}

public sealed partial class TrainSim
{
    public NativeAuthoredWorldBinding? AuthoredGeometry { get; private set; }
    public NativeProductionVehicleInputs? AuthoredInitialInputs { get; private set; }
    public NativePhysicalMembership? PhysicalMembership { get; private set; }

    /// <summary>Read the actual manager graph, never a clone's provenance Source.</summary>
    internal NativeEngineControlTick.Controls PhysicalManagerControls(object manager)=>manager switch
    {
        Train train when Trains.Contains(train)=>train.Physics.EngineControls.Controls,
        NativeManagerClone clone when _cloneChains.TryGetValue(clone,out var owner)=>owner.Graph.EngineControls,
        _=>throw new InvalidDataException("Current physical manager has no retained control graph."),
    };

    internal NativeEngineControlTick.Controls? ComposedPhysicalMemberControls(TrainVehicle car)
    {
        if(NativeWorld is null)return null;
        return _controlOwners.TryGetValue(car,out var owner)&&owner.SharedControls is{} shared?shared:
            throw new InvalidDataException("Current physical member has no composed control owner.");
    }

    /// <summary>Initialize from the scene's validated portable source inputs.
    /// Actual route resources/junction services are still required by the
    /// caller. This publishes geometry/physical peers, never installs an
    /// incomplete world scheduler or converts current fitted positions.</summary>
    public NativeAuthoredWorldBinding BindAuthoredInitialGeometry(SceneAssets assets,
        NativeAuthoredRouteBinding route,AuthoredSeedCoordinateKind kind)
    {
        if(AuthoredGeometry is not null)throw new InvalidOperationException("Retain current geometry; do not initialize it again.");
        if(Trains.Any(t=>t.Distance!=0 || t.Speed!=0))
            throw new InvalidOperationException("Initial source geometry cannot replace a world which has already moved.");
        var sidecar=assets.NativeVehicleInitialInputs;
        if (assets.HighlandProfile498 is null)
        {
            if(assets.NativeRemainingPlan93 is{}edited93){if(edited93.Vehicles.Members.Count!=Trains.Sum(t=>t.Vehicles.Count))throw new InvalidDataException("Current native fleet and actual world differ.");}
            else if(assets.RouteQuickDrive115 is null)(sidecar??throw new InvalidDataException("Actual authored vehicle inputs are unavailable.")).ValidateScene(assets);
            else assets.RouteQuickDrive115.Validate(assets);
        }
        if(Network.AuthoredRoute is null||assets.AuthoredRoute is null||
            Network.AuthoredRoute.Sha256!=assets.AuthoredRoute.Sha256)
            throw new InvalidDataException("Scene and production world have different route owners.");
        var inputs=assets.HighlandProfile498 is { } highland
            ? NativeProductionVehicleInputs.CreateHighlandProfile498(this, highland, kind)
            : assets.NativeRemainingPlan93 is{}current93?NativeProductionVehicleInputs.CreateEditedDomains93(this,current93.Vehicles,kind,v=>new(){Id=v.SourceKey,MassKg=v.Spec.MassKg,SlackMeters=v.Spec.MaxCouplerGap,HasControls=v.Dynamics is not null,HasPhysics=v.Dynamics is not null,HasManager=true}):assets.RouteQuickDrive115 is not null?NativeProductionVehicleInputs.RouteOnlyBase115(this,assets):NativeProductionVehicleInputs.CreateFromSidecar(this,assets.Meshes,sidecar!,kind,
            v=>new(){Id=v.SourceKey,MassKg=v.Spec.MassKg,SlackMeters=v.Spec.MaxCouplerGap,
                HasControls=v.Dynamics is not null,HasPhysics=v.Dynamics is not null,HasManager=true});
        var result=BindAuthoredGeometry(route,inputs.Bindings);
        AuthoredInitialInputs=inputs;PhysicalMembership=new(result,inputs);
        BindAuthoredControlOwners();return result;
    }

    public NativeAuthoredWorldBinding BindAuthoredGeometry(NativeAuthoredRouteBinding route,
        IReadOnlyList<NativeAuthoredVehicleBinding> inputs,bool restored=false)
    {
        if(AuthoredGeometry is not null)throw new InvalidOperationException("Authored geometry is already bound; retain its current owners.");
        var candidate=new NativeAuthoredWorldBinding(this,route,inputs,restored);
        candidate.Publish();AuthoredGeometry=candidate;return candidate;
    }

    /// <summary>I4 continuation: build the authored geometry owner from the save's CURRENT
    /// coordinates. The sidecar still supplies the immutable spans/topology and the durable
    /// seed provenance (validated), but no initial seed coordinate is applied to a restored car.
    /// The saved block is validated against the freshly created inputs before any store.</summary>
    public NativeAuthoredWorldBinding BindAuthoredRestoredGeometry(SceneAssets assets,
        NativeAuthoredRouteBinding route,SnapshotNativeContinuation snapshot)
    {
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(snapshot);
        if(AuthoredGeometry is not null)throw new InvalidOperationException("Authored geometry is already bound; retain its current owners.");
        if(AuthoredInitialInputs is not null)throw new InvalidOperationException("Authored initial inputs are already bound.");
        var sidecar=assets.NativeVehicleInitialInputs;
        if (assets.HighlandProfile498 is null)
        {
            if(assets.NativeRemainingPlan93 is{}edited93){(snapshot.EditedDomains93??throw new InvalidDataException("Saved edited train source checkpoint is missing.")).RequireReconstructed(edited93);}
            else if(assets.RouteQuickDrive115 is null)(sidecar??throw new InvalidDataException("Actual authored vehicle inputs are unavailable.")).ValidateScene(assets);
            else assets.RouteQuickDrive115.Validate(assets);
        }
        if(snapshot.VehicleInputsSha256.Length>0&&
            !string.Equals(snapshot.VehicleInputsSha256,assets.HighlandProfile498 is not null ? HighlandProfile4Session98.InputFingerprint :
                assets.NativeRemainingPlan93?.Vehicles.SourceSha256??sidecar?.Sha256,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Saved native continuation was written from another source vehicle sidecar.");
        if(Network.AuthoredRoute is null||assets.AuthoredRoute is null||
            Network.AuthoredRoute.Sha256!=assets.AuthoredRoute.Sha256)
            throw new InvalidDataException("Scene and production world have different route owners.");
        var inputs=assets.HighlandProfile498 is { } highland
            ? NativeProductionVehicleInputs.CreateHighlandProfile498(this, highland, AuthoredSeedCoordinateKind.Raw,
                restoredSubset: snapshot.QuickDriveOrigins.Count > 0)
            : assets.NativeRemainingPlan93 is{}current93?NativeProductionVehicleInputs.CreateEditedDomains93(this,current93.Vehicles,AuthoredSeedCoordinateKind.Raw,v=>new(){Id=v.SourceKey,MassKg=v.Spec.MassKg,SlackMeters=v.Spec.MaxCouplerGap,HasControls=v.Dynamics is not null,HasPhysics=v.Dynamics is not null,HasManager=true},
            authoredSubset:snapshot.QuickDriveOrigins.Count>0):assets.RouteQuickDrive115 is not null?NativeProductionVehicleInputs.RouteOnlyBase115(this,assets):NativeProductionVehicleInputs.CreateFromSidecar(this,assets.Meshes,sidecar!,
            AuthoredSeedCoordinateKind.Raw,
            v=>new(){Id=v.SourceKey,MassKg=v.Spec.MassKg,SlackMeters=v.Spec.MaxCouplerGap,
                HasControls=v.Dynamics is not null,HasPhysics=v.Dynamics is not null,HasManager=true},
            authoredSubset:snapshot.QuickDriveOrigins.Count>0);
        if(snapshot.QuickDriveOrigins.Count>0)
            inputs=inputs.WithRestoredQuickDriveBindings(CreateRestoredQuickDriveBindings(snapshot),snapshot);
        var detached=new HashSet<string>(StringComparer.Ordinal);
        foreach(var row in snapshot.Vehicles)
        {
            if(row.Derailed>1)throw new InvalidDataException("Invalid saved derail admission byte.");
            if(row.Derailed==0)continue;
            if(row.Coordinate.Edge!=-1||BitConverter.SingleToUInt32Bits(row.Coordinate.Distance)!=0||
                row.Coordinate.Flipped||row.RigidHistory is null&&row.OffTrack is null)
                throw new InvalidDataException("Detached source geometry has no saved rigid owner.");
            _=row.RigidHistory?.Restore();_=row.OffTrack?.Restore();
            detached.Add(row.Id);
        }
        NativeContinuation.ApplyGeometry(inputs.Bindings,snapshot);
        var result=new NativeAuthoredWorldBinding(this,route,inputs.Bindings,restored:true,detachedSources:detached);
        result.Publish();AuthoredGeometry=result;
        AuthoredInitialInputs=inputs;PhysicalMembership=new(result,inputs);
        BindAuthoredControlOwners();return result;
    }
}
