using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Assets;

/// <summary>Original mesh attachment coordinates, keyed by exact exported mesh
/// identity. Native precaching substitutes each absent bogie contact separately.</summary>
public static class OriginalVehicleContacts
{
    /// <summary>TrainCarSpec::PrecacheMesh's independent limit stores:
    /// front +0x1120 = -attachment Y; rear +0x1124 = attachment Y.
    /// Absent attachments retain the constructor's independent 1 m defaults.</summary>
    public static (float Front,float Rear) ResolveLimits(JsonElement attachments)
        => (attachments.TryGetProperty("a.limfront",out var front)?-front[1].GetSingle():1f,
            attachments.TryGetProperty("a.limback",out var rear)?rear[1].GetSingle():1f);

    public static (Vector3 Contact0,Vector3 Contact1) Resolve(JsonElement attachments)
    {
        Vector3 Contact(string bogie,string limit,float defaultZ)
        {
            if(attachments.TryGetProperty(bogie,out var b))
                return new(b[0].GetSingle(),b[2].GetSingle(),-b[1].GetSingle());
            // 0x5cc0e4 copies +0x1120; 0x5cc2e0 negates +0x1124.
            // Only the longitudinal limit enters the native contact cache.
            float z=attachments.TryGetProperty(limit,out var l)?-l[1].GetSingle():defaultZ;
            return new(0,0,z);
        }
        return (Contact("a.bog0","a.limfront",1),Contact("a.bog1","a.limback",-1));
    }

    public static void Bind(string assetsDir,IReadOnlyList<MeshData> meshes,
        IReadOnlyList<ConsistInfo> consists)
    {
        string path=Path.Combine(assetsDir,"physics","original_contacts.json");
        if(!File.Exists(path))return;
        using var doc=JsonDocument.Parse(File.ReadAllText(path));
        var metadata=doc.RootElement.GetProperty("meshes");
        foreach(var vehicle in consists.SelectMany(c=>c.Vehicles))
            foreach(var part in vehicle.Parts)
            {
                if(part.IsBogey || !metadata.TryGetProperty(meshes[part.MeshId].Name,out var entry))continue;
                var (a,b)=Resolve(entry.GetProperty("attachments"));
                part.OriginalContact0=a;
                part.OriginalContact1=b;
                var limits=ResolveLimits(entry.GetProperty("attachments"));
                part.OriginalCouplerFront=limits.Front;
                part.OriginalCouplerRear=limits.Rear;
            }
    }
}
