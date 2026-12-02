using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>MenuCollect37c6f8's three distinct resource predicates, joined to
/// the installed original light/attachment/horn catalogues. No engine flag
/// grants a control. Mutable preview state is independent of route vehicles.</summary>
public sealed class NativeRailyardVehicleControls78
{
    public sealed record Emitter(int Index,Vector3 Position,Vector3 Facing,bool Ditch);
    public sealed record Definition(string Kuid,IReadOnlyList<Emitter> Emitters,
        Vector3 LightColor,Vector3 DitchColor,float[] LowBeam,float[] HighBeam,
        float FlashScale,bool RequiresFuel,double Fuel,string? Horn,bool HasPantograph)
    {
        public bool HasLights=>Emitters.Count!=0;
        public bool HasHorn=>Horn is not null;
    }
    private readonly Dictionary<string,Definition> _vehicles=new(StringComparer.Ordinal);
    public IReadOnlyDictionary<string,Definition> Vehicles=>_vehicles;
    public static NativeRailyardVehicleControls78 Load(string assetsDir,IReadOnlyList<RailyardEntry> entries,VehicleAnimationCatalogue animation)
    {
        var result=new NativeRailyardVehicleControls78();
        using var metadata=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assetsDir,"catalog","railyard_vehicle_controls78.json")));
        var root=metadata.RootElement;
        static string Hash(string file)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant();
        if(root.GetProperty("schema").GetString()!="trainzlab-original-railyard-vehicle-controls/1"||
           root.GetProperty("animationCatalogSha256").GetString()!=animation.MetadataSha256||
           root.GetProperty("vehicleMetadataSha256").GetString()!=Hash(Path.Combine(assetsDir,"catalog","railyard_vehicle_metadata.json"))||
           root.GetProperty("hornMappingSha256").GetString()!=Hash(Path.Combine(assetsDir,"sounds","horn_mapping.json")))
            throw new InvalidDataException("Original Railyard vehicle control resources differ.");
        static Vector3 V(JsonElement e)=>new(e[0].GetSingle(),e[1].GetSingle(),e[2].GetSingle());
        static float[] Values(JsonElement e,string key)=>e.GetProperty(key).EnumerateArray().Select(x=>x.GetSingle()).ToArray();
        var installed=entries.ToDictionary(e=>e.Kuid,StringComparer.Ordinal);
        foreach(var vehicle in root.GetProperty("vehicles").EnumerateArray())
        {
            string kuid=vehicle.GetProperty("kuid").GetString()!;
            if(!installed.TryGetValue(kuid,out var entry)||animation.Find(kuid) is not {} original)
                throw new InvalidDataException("Original Railyard attachment identity missing: "+kuid);
            string[] models=vehicle.GetProperty("models").EnumerateArray().Select(x=>x.GetString()!).ToArray();
            if(!models.SequenceEqual(original.Parts.Select(p=>p.Model).Distinct(StringComparer.Ordinal)))
                throw new InvalidDataException("Original Railyard control models differ: "+kuid);
            var emitters=new List<Emitter>();
            foreach(var point in vehicle.GetProperty("lights").EnumerateArray())
            {
                var position=V(point.GetProperty("position"));float[] orientation=Values(point,"orientation");
                emitters.Add(new(point.GetProperty("index").GetInt32(),position,
                    NativeLighting.AttachmentFacing(position,orientation),point.GetProperty("kind").GetString()=="ditch"));
            }
            emitters=emitters.OrderBy(p=>p.Ditch).ThenBy(p=>p.Index).ToList();
            var profile=vehicle.GetProperty("profile");float[] low=Values(profile,"lowBeam"),high=Values(profile,"highBeam");
            if(low.Length!=20||high.Length!=20||emitters.Count>20||low.Concat(high).Any(v=>!float.IsFinite(v)||v<=0))
                throw new InvalidDataException("Original Railyard optical profile incomplete: "+kuid);
            // The cab/light catalogue filters attachment names. Query the
            // unfiltered original model resource, exactly as source3ee11c.
            bool pant=models.Any(m=>animation.Models[m].Attachments.Any(p=>p.Name=="a.pant0"));
            if(pant!=vehicle.GetProperty("hasPantograph").GetBoolean())throw new InvalidDataException("Original pantograph predicate differs.");
            result._vehicles.Add(kuid,new(kuid,emitters.AsReadOnly(),V(profile.GetProperty("lightColor")),V(profile.GetProperty("ditchColor")),
                low,high,profile.GetProperty("flashScale").GetSingle(),profile.GetProperty("requiresFuel").GetBoolean(),
                TrainPhysicsCatalog.ResolveTraincar(kuid,entry.Name).Engine?.FuelMassKg??0,vehicle.GetProperty("horn").GetString(),pant));
        }
        if(result._vehicles.Count!=installed.Count)throw new InvalidDataException("Original Railyard control coverage differs.");
        result.CoronaPath=Path.Combine(assetsDir,root.GetProperty("corona").GetString()!.Replace('/',Path.DirectorySeparatorChar));
        if(!File.Exists(result.CoronaPath)||Hash(result.CoronaPath)!=root.GetProperty("coronaSha256").GetString())
            throw new InvalidDataException("Original headlight corona differs.");
        return result;
    }
    internal void AddPreparedVehicle98(PreparedLocalVehicle98 vehicle)
    {
        AddPreparedWagon98(vehicle.Template.Kuid);
        if (vehicle.HornAudio is { } horn)
            _vehicles[horn.Traincar] = _vehicles[horn.Traincar] with { Horn = horn.HornId };
        if (vehicle.GarrattAudio is not null)
            _vehicles[vehicle.Template.Kuid] = _vehicles[vehicle.Template.Kuid] with
                { Horn = PreparedGarrattAudio98.HornId, HasPantograph = vehicle.MeshSlots.Length != 0 };
        if (vehicle.ElectricAudio is { } audio)
            _vehicles[audio.Key] = PreparedElectricLamps98.PreviewHeadlights(vehicle, _vehicles[audio.Key] with
                { Horn = vehicle.HornAudio?.HornId ?? audio.HornId, HasPantograph = vehicle.MeshSlots.Length != 0 });
    }

    internal void AddPreparedWagon98(string key) => _vehicles.Add(key,
        new(key, Array.Empty<Emitter>(), Vector3.Zero, Vector3.Zero, Array.Empty<float>(), Array.Empty<float>(),
            0, false, 0, null, false));

    public string CoronaPath {get;private set;}="";
    public Definition For(string kuid)=>_vehicles.TryGetValue(kuid,out var value)?value:
        throw new InvalidDataException("Railyard control identity outside installed catalogue: "+kuid);
    public static int NextPantographState(int current)=>current switch {0=>1,1=>3,3=>2,_=>0};
    /// <summary>Original37c6f8 cell fractions; context aspect is relative to
    /// its640x480 canvas. Full64x32 art retains its five transparent top rows.</summary>
    public static (float X,float Y,float W,float H) Cell(int slot,float width,float height)
    {
        if((uint)slot>2||!float.IsFinite(width)||!float.IsFinite(height)||width<=0||height<=0)
            throw new ArgumentOutOfRangeException(nameof(slot));
        float context=(width/height)/(640f/480f),span=.075f/context,gap=.009375f;
        float x=.7375f;for(int i=0;i<slot;i++)x=x+span+gap;
        return (x*width,.9166666865f*height,span*width,(.9666666985f-.9166666865f)*height);
    }
}
