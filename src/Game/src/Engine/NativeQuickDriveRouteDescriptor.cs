using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Captured VehicleDescriptor load properties. -1 is the original
/// LoadUp request for the first queue's full capacity, not a saved quantity.</summary>
public sealed record QuickDriveRouteLoad(string Queue,string? ProductKuid,int Amount);
public sealed record QuickDriveRouteVehicle(string SourceVehicleKey,string Kuid,bool Facing,
    IReadOnlyList<QuickDriveRouteLoad> Loads);

/// <summary>A route capture has no installed consist asset KUID. Parent car
/// keys identify immutable installed model owners, never the new manager.</summary>
public sealed record NativeQuickDriveRouteOrigin(uint SourceManagerIdentity,string Name,
    IReadOnlyList<QuickDriveRouteVehicle> Vehicles,string DescriptorSha256)
{
    public string ComputeSha256()=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
        new{SourceManagerIdentity,Name,Vehicles}))).ToLowerInvariant();

    public void Validate(int childSourceConsistIndex)
    {
        if(SourceManagerIdentity is 0 or uint.MaxValue||Name is not{Length:>0 and <=512}||Vehicles is not{Count:>0 and <=4096}||
            DescriptorSha256 is not{Length:64}||DescriptorSha256!=ComputeSha256()||
            Vehicles.Any(v=>v is null||v.SourceVehicleKey is not{Length:>0 and <=256})||
            Vehicles.Select(v=>v.SourceVehicleKey).Distinct(StringComparer.Ordinal).Count()!=Vehicles.Count)
            throw new InvalidDataException("Invalid captured route-consist descriptor provenance.");
        foreach(var vehicle in Vehicles)
        {
            var key=vehicle.SourceVehicleKey.Split(':');
            if(key.Length!=2||!int.TryParse(key[0],out int source)||source<0||source>=childSourceConsistIndex||
                !int.TryParse(key[1],out int index)||index<0||vehicle.Kuid is not{Length:>0 and <=256}||
                vehicle.Loads is not{Count:<=1024}||vehicle.Loads.Select(l=>l.Queue).Distinct(StringComparer.Ordinal).Count()!=vehicle.Loads.Count||
                vehicle.Loads.Where((load,i)=>load.Queue is not{Length:>0 and <=1024}||load.Amount< -1||
                    load.Amount== -1&&i!=0||load.ProductKuid is not(null or{Length:>0 and <=256})).Any())
                throw new InvalidDataException("Captured route descriptor has an invalid or cyclic parent/load identity.");
        }
    }
}

/// <summary>Live UI target. World and manager references are deliberately not
/// saved or substituted with a split clone's provenance Source Train.</summary>
public sealed record NativeQuickDriveRouteTarget(TrainSim World,object Manager,uint ManagerIdentity);
public sealed record NativeQuickDriveRouteDescriptor(NativeQuickDriveRouteTarget Target,
    NativeQuickDriveRouteOrigin Origin,IReadOnlyList<QuickDriveVehicleTemplate> Templates);
