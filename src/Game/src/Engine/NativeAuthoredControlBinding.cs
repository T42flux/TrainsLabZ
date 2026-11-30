using System.Collections.Frozen;

namespace TrainzLab.Engine;

/// <summary>Persistent source-vehicle control owners backed by the normal
/// loaded engine specification and actual per-car impulse/effort/air storage.
/// This binding does not tick controls or inject an aggregate train speed.</summary>
public sealed class NativeAuthoredControlBinding
{
    private readonly Dictionary<TrainVehicle,NativeVehicleControlOwner> _owners;
    public IReadOnlyDictionary<TrainVehicle,NativeVehicleControlOwner> Owners=>_owners;

    internal NativeAuthoredControlBinding(TrainSim world)
    {
        var geometry=world.AuthoredGeometry??throw new InvalidOperationException("Bind authored geometry before controls.");
        var membership=world.PhysicalMembership??throw new InvalidOperationException("Missing current physical membership owner.");
        _=geometry.CaptureMembership();
        var cars=world.Trains.SelectMany(t=>t.Vehicles).ToArray();
        if(cars.Any(v=>v.Dynamics is null||v.SourceGeometry is null)||
            cars.Select(v=>v.SourceKey).Distinct(StringComparer.Ordinal).Count()!=cars.Length)
            throw new InvalidDataException("Control binding needs complete actual source vehicle owners.");
        foreach(var car in cars)
            if(car.Dynamics!.Air?.NativeTick is {} tick&&
                (!ReferenceEquals(tick.Impulses,car.Dynamics.NativeForce.Pipeline.Motion)||
                 !ReferenceEquals(tick.Effort,car.Dynamics.NativeForce.Effort)))
                throw new InvalidDataException("Retain the actual per-car momentum and effort owners.");
        var owners=new Dictionary<TrainVehicle,NativeVehicleControlOwner>();
        foreach(var car in cars)
        {
            var dynamics=car.Dynamics!;
            var air=dynamics.Air??=new PneumaticBrake(dynamics.Spec.Engine);
            var engine=dynamics.Spec.Engine
                ??throw new InvalidDataException("Control binding needs the per-car engine specification.");
            var tick=air.BindNativeControl(dynamics.NativeForce);
            owners.Add(car,new(car.SourceKey,air.NativeQuantities,air.NativeAtmosphere,tick,
                offset=>GameplayControlSpecification.Read(engine,offset)));
        }
        _owners=owners;
        membership.BindControls(Owners);
        // Contact publication reloads the current manager after any migration.
        // Source query providers share Graph.Length rather than a private cache.
        membership.InvalidateManagerLength=world.InvalidateNativeContactLength;
    }

    internal NativeQuickDriveAdmissionStep PrepareQuickDriveAppend(NativeQuickDrivePlacementPlan plan,
        out IReadOnlyDictionary<TrainVehicle,NativeVehicleControlOwner> added)
    {
        var rows=new Dictionary<TrainVehicle,NativeVehicleControlOwner>();
        foreach(var car in plan.Train.Vehicles)
        {
            if(_owners.ContainsKey(car)||car.Dynamics is not {} dynamics||dynamics.Spec.Engine is not {} engine)
                throw new InvalidDataException("New vehicle lacks unique loaded native control inputs.");
            var air=dynamics.Air??=new PneumaticBrake(engine);
            var tick=air.BindNativeControl(dynamics.NativeForce);
            rows.Add(car,new(car.SourceKey,air.NativeQuantities,air.NativeAtmosphere,tick,
                offset=>GameplayControlSpecification.Read(engine,offset)));
        }
        added=rows;
        return new(()=>{foreach(var row in rows)_owners.Add(row.Key,row.Value);},
            ()=>{foreach(var row in rows)_owners.Remove(row.Key);});
    }
}

public sealed partial class TrainSim
{
    public NativeAuthoredControlBinding? AuthoredControls { get; private set; }
    public NativeAuthoredControlBinding BindAuthoredControlOwners()
    {
        if(AuthoredControls is not null)throw new InvalidOperationException("Retain current native controls; do not bind replacement owners.");
        var binding=new NativeAuthoredControlBinding(this);AuthoredControls=binding;return binding;
    }
}
