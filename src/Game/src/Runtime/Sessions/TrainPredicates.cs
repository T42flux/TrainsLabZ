using TrainzLab.Engine;

namespace TrainzLab.Runtime.Sessions;

/// <summary>Named C# train/consist predicates over the actual manager readback.
/// No temporary script objects, virtual slots, operand stacks or instruction PCs.</summary>
public static class TrainPredicates
{
    public static bool MatchesTrain(SourceAuthoredTrainFilter83 filter,IReadOnlyList<SourceAuthoredVehicleFilterInput83>? members)
    {
        if(members is null)return false;
        Validate(members);
        if(!filter.Filter)return true;
        // The original vehicle and vehicle-type loops accept a present train with no members.
        if(members.Count==0)return filter.Drivers.Count==0;
        return Any(filter.Vehicles,members.Select(v=>v.Name))&&
            Any(filter.VehicleTypes,members.Select(v=>v.TypeName))&&DriverMatches(filter.Drivers,members);
    }

    public static bool MatchesConsist(SourceAuthoredTrainFilter83 filter,IReadOnlyList<SourceAuthoredVehicleFilterInput83>? members,bool strict)
    {
        if(members is null)return false;
        Validate(members);
        var names=members.Select(v=>v.Name).ToArray();
        var types=members.Select(v=>v.TypeName).Distinct(StringComparer.Ordinal).ToArray();
        return ContainsAll(filter.Vehicles,names,strict)&&
            (filter.VehicleTypes.Count==0||ContainsAll(filter.VehicleTypes,types,strict))&&
            ((strict&&members.Count==0)||DriverMatches(filter.Drivers,members));
    }

    private static bool Any(IReadOnlyList<string> required,IEnumerable<string> actual)
        =>required.Count==0||actual.Any(value=>required.Contains(value,StringComparer.Ordinal));

    private static bool ContainsAll(IReadOnlyList<string> required,IReadOnlyList<string> actual,bool strict)
    {
        if(strict&&required.Count!=actual.Count)return false;
        if(!required.All(value=>actual.Contains(value,StringComparer.Ordinal)))return false;
        return !strict||actual.All(value=>required.Contains(value,StringComparer.Ordinal));
    }

    private static bool DriverMatches(IReadOnlyList<string> required,IReadOnlyList<SourceAuthoredVehicleFilterInput83> members)
    {
        if(required.Count==0)return true;
        var driver=members.FirstOrDefault(v=>v.DriverAssetName is not null&&members.Any(car=>car.Key==v.DriverVehicleKey));
        return driver?.DriverAssetName is{}name&&required.Contains(name,StringComparer.Ordinal);
    }

    private static void Validate(IReadOnlyList<SourceAuthoredVehicleFilterInput83> members)
    {
        if(members.Any(v=>v is null))throw new InvalidDataException("A train predicate received a missing vehicle.");
    }
}
