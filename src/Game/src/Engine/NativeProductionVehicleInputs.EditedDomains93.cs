using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class NativeProductionVehicleInputs
{
    public static NativeProductionVehicleInputs CreateEditedDomains93(TrainSim world,NativeVehicleSceneProjection93 source,AuthoredSeedCoordinateKind kind,Func<TrainVehicle,NativeMotionVehicle> motionFactory,bool authoredSubset=false)
    {
        if(kind is not(AuthoredSeedCoordinateKind.Raw or AuthoredSeedCoordinateKind.Resolved))throw new InvalidDataException("Unknown native edited vehicle coordinate kind.");
        var actual=world.Trains.SelectMany(t=>t.Vehicles).ToArray();
        if (actual.Distinct().Count() != actual.Length ||
            actual.Select(car => car.SourceKey).Distinct(StringComparer.Ordinal).Count() != actual.Length ||
            actual.Any(car => car.SourceGeometry is not null))
            throw new InvalidDataException("Current edited vehicle owners must be unique and unbound.");
        if (authoredSubset)
        {
            if (actual.Any(car => car.AuthoredSeed is null && !world.ValidateQuickDriveVehicleOrigin(car)))
                throw new InvalidDataException("An edited-session QuickDrive vehicle has no validated original template.");
            actual = actual.Where(car => car.AuthoredSeed is not null).ToArray();
        }
        if (actual.Length != source.Members.Count)
            throw new InvalidDataException("The edited source still requires its complete authored vehicle roster.");
        var map=actual.ToDictionary(c=>(c.SourceConsistIndex,c.SourceVehicleIndex));var groups=new List<TrainVehicle[]>();var orientation=new Dictionary<TrainVehicle,byte>();var hoses=new Dictionary<TrainVehicle,(bool Front,bool Rear)>();var spans=new Dictionary<TrainVehicle,NativeVehicleTrackOffsets>();
        foreach(var train in source.Members.GroupBy(m=>m.Consist).OrderBy(g=>g.Key))
        {
            var group=new List<TrainVehicle>();
            foreach(var member in train.OrderBy(m=>m.Vehicle))
            {
                if(!map.TryGetValue((member.Consist,member.Vehicle),out var car)||car.AuthoredSeed!=member.Seed||car.SourceTraincarKuid!=member.Model.Kuid||car.Name!=member.Source.Name)throw new InvalidDataException("Native edited vehicle/model/source identity differs at runtime publication.");
                member.Seed.Validate();var offsets=Spans(car);if(offsets!=member.Model.Offsets)throw new InvalidDataException("Current native vehicle lost its actual original contact geometry.");
                orientation.Add(car,member.Source.Reversed?(byte)1:(byte)0);hoses.Add(car,(member.Source.FrontConnected,member.Source.RearConnected));spans.Add(car,offsets);group.Add(car);
            }
            groups.Add(group.ToArray());
        }
        // Reuse the existing reciprocal physical-graph validation and real
        // motion allocator. Empty current populations are legal, not base trains.
        return Publish(actual,groups,orientation,hoses,spans,kind,motionFactory);
    }
}
