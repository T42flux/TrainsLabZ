using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Original HasDitchlight attachment capability, not an engine/type guess.
/// The same installed original model/control catalogue already owns MiscTools.</summary>
public sealed class NativeDitchCapabilities89
{
    private readonly Dictionary<string,bool> _capabilities=new(StringComparer.Ordinal);
    public int VehicleCount=>_capabilities.Count;
    public int CapableCount=>_capabilities.Values.Count(v=>v);
    public static NativeDitchCapabilities89 Load(string assetsDir)
    {
        byte[] animation=File.ReadAllBytes(Path.Combine(assetsDir,"catalog","vehicle_animation_resources.json"));
        using var models=JsonDocument.Parse(animation);
        using var controls=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assetsDir,"catalog","railyard_vehicle_controls78.json")));
        var root=controls.RootElement;
        if(root.GetProperty("schema").GetString()!="trainzlab-original-railyard-vehicle-controls/1"||
            root.GetProperty("animationCatalogSha256").GetString()!=Convert.ToHexString(SHA256.HashData(animation)).ToLowerInvariant())
            throw new InvalidDataException("Original ditch-light capability/model identity differs.");
        var result=new NativeDitchCapabilities89();
        foreach(var vehicle in root.GetProperty("vehicles").EnumerateArray())
        {
            bool attached=vehicle.GetProperty("models").EnumerateArray().Any(m=>
                models.RootElement.GetProperty("models").GetProperty(m.GetString()!).GetProperty("attachments").EnumerateArray()
                    .Any(a=>a.GetProperty("name").GetString()=="a.ditch0"));
            bool emitted=vehicle.GetProperty("lights").EnumerateArray().Any(l=>l.GetProperty("kind").GetString()=="ditch");
            if(attached!=emitted)throw new InvalidDataException("Original ditch attachment/emitter join differs.");
            result._capabilities.Add(vehicle.GetProperty("kuid").GetString()!,attached);
        }
        return result;
    }
    public bool Has(string traincar)=>_capabilities.TryGetValue(traincar,out bool has)?has:
        throw new InvalidDataException("Vehicle outside original ditch-light capability catalogue: "+traincar);
    public bool HasAny(IReadOnlyList<TrainVehicle> members)
    {
        foreach (var member in members)
        {
            var spec=member.Spec;
            if (spec.PreparedBodyAttachments98?.ContainsKey("a.ditch0") ?? Has(spec.Traincar)) return true;
        }
        return false;
    }
}
