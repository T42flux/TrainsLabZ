using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Original steam spec/bogie data. Steam initializer0x885720 sets
/// core+0x18 (=member+0x420) on successful binding. The direct travel-to-animation
/// phase mapping remains a desktop adapter until Animation.Update is recovered.</summary>
public sealed class NativeSteamRuntimeCatalog
{
    private sealed record Bogie(byte DirectDrive,float AnimationDistance);
    private readonly Dictionary<string,Dictionary<string,Bogie>> _parts=new(StringComparer.Ordinal);
    private readonly Dictionary<string,float> _wheelDiameters=new(StringComparer.Ordinal);
    public NativeSteamRuntimeCatalog(string assetsDir)
    {
        string path=Path.Combine(assetsDir,"physics","steam_runtime_metadata.json");
        if(!File.Exists(path))return;
        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="trainzlab-original-steam-runtime/1")
            throw new InvalidDataException("Unknown original steam runtime metadata.");
        foreach(var car in root.GetProperty("vehicles").EnumerateArray())
        {
            var parts=new Dictionary<string,Bogie>(StringComparer.Ordinal);
            float diameter=0;
            foreach(var b in car.GetProperty("bogies").EnumerateArray())
            {
                var bogie=new Bogie(b.GetProperty("directDrive").GetByte(),b.GetProperty("animationDistance").GetSingle());
                if(!float.IsFinite(bogie.AnimationDistance)||bogie.AnimationDistance<=0)
                    throw new InvalidDataException("Steam bogie lacks its original animation distance.");
                // Original TrainCarSpec5cb160 takes the first direct-drive
                // bogie's binary32 animdist/PI when the cache is still zero.
                if(diameter==0&&bogie.DirectDrive!=0)diameter=bogie.AnimationDistance/MathF.PI;
                foreach(var name in b.GetProperty("partNames").EnumerateArray())parts.Add(name.GetString()!,bogie);
            }
            _parts.Add(car.GetProperty("kuid").GetString()!,parts);
            _wheelDiameters.Add(car.GetProperty("kuid").GetString()!,diameter);
        }
    }
    internal void IncludePrepared98(IEnumerable<TrainzLab.Assets.PreparedLocalVehicle98> prepared)
    {
        foreach (var vehicle in prepared.Where(vehicle => vehicle.Template.Spec.PreparedSteam98 is not null ||
            vehicle.HighlandC41Audio98 is not null || vehicle.Template.Spec.NumberedSteamAudio98 is not null))
        {
            var parts = new Dictionary<string, Bogie>(StringComparer.Ordinal);
            var directDrive = vehicle.Animation.Bogies.Single(bogey => bogey.DirectDrive != 0);
            foreach (var bogey in vehicle.Animation.Bogies)
            {
                // The C-41 source explicitly mounts one static dummy without a KIN clock.
                float distance = bogey.AnimationDistance ?? (bogey is { Animation: null, DirectDrive: 0 } ? 0f :
                    throw new InvalidDataException("An authored steam animation lacks its travel period."));
                var data = new Bogie(bogey.DirectDrive, distance);
                foreach (int part in bogey.Parts) parts.Add(vehicle.Template.Parts[part].Name, data);
            }
            _parts.Add(vehicle.Template.Kuid, parts);
            _wheelDiameters.Add(vehicle.Template.Kuid, directDrive.AnimationDistance!.Value / MathF.PI);
        }
    }

    public float WheelDiameter(string traincarKuid)=>_wheelDiameters.TryGetValue(traincarKuid,out float value)?value:
        throw new InvalidDataException("Original steam wheel metadata absent for "+traincarKuid);
    public void Bind(TrainVehicle car,NativeMemberBogeyList list)
    {
        if(car.Spec.Engine?.Kind!="steam-engine")return;
        if(!_parts.TryGetValue(car.Spec.Traincar,out var parts))
            throw new InvalidDataException("Original steam bogie metadata absent for "+car.Spec.Traincar);
        foreach(var item in list.Items)
        {
            if(!parts.TryGetValue(item.Name,out var data))
                throw new InvalidDataException("Original steam bogie part absent: "+item.Name);
            item.SteamChuff=data.DirectDrive;item.AnimationDistance=data.AnimationDistance;
        }
    }
    public static void PublishAnimationPhaseAdapter(TrainVehicle car,NativeMemberBogeyList list)
    {
        // Native 0x534f14 proves the speed/animdist rate and phase owner. This
        // direct phase mapping is a deterministic desktop adapter; native
        // animation wrap/reverse/restore scheduling has not yet been proved.
        double distance=car.SourceGeometry?.State.TotalRequestedDistance??0;
        foreach(var item in list.Items)
            if(item.SteamChuff!=0&&item.AnimationDistance>0)
            {
                double cycles=distance/item.AnimationDistance;
                item.AnimationPhase=(float)(cycles-Math.Floor(cycles));
            }
    }
    /// <summary>Original SteamEngineSpec parser0x5ddaa8: number-cylinders,
    /// number-power-strokes and equal angular-offset pair correction. Tag
    /// identities independently recovered in initializer0x5d94fc.</summary>
    public static NativeMemberSteamSound.Engine EngineTuple(EngineData engine)
    {
        if(engine.Kind!="steam-engine"||engine.TrainzBuild is not {} build)
            throw new InvalidDataException("A source steam spec and trainz-build are required.");
        float Scalar(string name,float fallback)=>engine.SteamParameters.TryGetValue(name,out var v)&&v.Length>0?v[0]:fallback;
        int cylinders=(int)Scalar("number-cylinders",2);
        int strokes=(int)Scalar("number-power-strokes",build<2.8f?1:2);
        int duplicate=0;
        if(engine.SteamParameters.TryGetValue("piston-angular-offsets",out var offsets))
            for(int a=0;a<offsets.Length;a++)for(int b=a+1;b<offsets.Length;b++)
                if(offsets[a]==offsets[b])duplicate=unchecked(duplicate+strokes);
        return new(cylinders,strokes,duplicate);
    }
}
