using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Assets;

/// <summary>Immutable CRC-derived model identities. Mutable clocks are never
/// shared through this catalogue. Readiness belongs to the actual Scene/GPU.</summary>
public sealed class VehicleAnimationCatalogue
{
    public sealed record Bone(string Name,int Parent,Vector3 Translation,Quaternion SourceQuaternion);
    public sealed record Attachment(string Name,Vector3 Position,float[] Orientation);
    public sealed record Model(string Source,string Sha256,IReadOnlyList<Bone> Bones,IReadOnlyList<Attachment> Attachments);
    public sealed record Part(int Ordinal,int MeshId,string Name,bool Bogey,int BogieOrdinal,
        string Model,string? Parent,string GeometrySha256)
    {
        public Matrix4? GeometryToBone { get; init; }
    }
    public sealed record Bogie(int Ordinal,string SourceAsset,string? Animation,byte DirectDrive,
        float? AnimationDistance,IReadOnlyList<int> Parts)
    {
        public bool AdmitsLegacyClockAbsence { get; init; }
    }
    public sealed record Vehicle(string Kuid,IReadOnlyList<Part> Parts,IReadOnlyList<Bogie> Bogies)
    {
        internal IReadOnlyList<InstanceCargo98> InstanceCargo { get; init; } = [];
    }
    internal sealed record InstanceCargo98(string Queue, IReadOnlyList<string> AttachmentPoints,
        IReadOnlyList<Matrix4> Transforms, IReadOnlyList<IReadOnlyList<int>> VariantParts);
    private readonly Dictionary<string,Vehicle> _vehicles=new(StringComparer.Ordinal);
    private readonly Dictionary<string,Model> _models=new(StringComparer.Ordinal);
    private readonly Dictionary<string,NativeKinAnimation> _animations=new(StringComparer.Ordinal);
    private VehicleBoneCatalogue? _boneResources;
    public IReadOnlyDictionary<string,Vehicle> Vehicles=>_vehicles;
    public IReadOnlyDictionary<string,Model> Models=>_models;
    public IReadOnlyDictionary<string,NativeKinAnimation> Animations=>_animations;
    public string MetadataSha256 {get;private set;}="";
    public VehicleMeshSlotCatalogue MeshSlots {get;private set;}=new();

    private static Vector3 V(JsonElement e)=>new(e[0].GetSingle(),e[1].GetSingle(),e[2].GetSingle());
    private static Quaternion Q(JsonElement e)=>new(e[0].GetSingle(),e[1].GetSingle(),e[2].GetSingle(),e[3].GetSingle());
    private static string S(JsonElement e,string name)=>e.GetProperty(name).GetString()??throw new InvalidDataException("Absent source identity: "+name);
    private static string Hash(ReadOnlySpan<byte> bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    public static VehicleAnimationCatalogue? LoadOptional(string assetsDir)
    {
        string folder=Path.Combine(assetsDir,"catalog");
        if(!File.Exists(Path.Combine(folder,"vehicle_animation_resources.json")))folder=Path.Combine(assetsDir,"local","catalog");
        string file=Path.Combine(folder,"vehicle_animation_resources.json");
        if(!File.Exists(file))return null; // immutable historical payload
        byte[] data=File.ReadAllBytes(file);using var doc=JsonDocument.Parse(data);var root=doc.RootElement;
        if(S(root,"schema")!="trainzlab-original-vehicle-animation-resources/1")throw new InvalidDataException("Unknown vehicle animation schema.");
        var result=new VehicleAnimationCatalogue{MetadataSha256=Hash(data),_boneResources=VehicleBoneCatalogue.LoadOptional(assetsDir)};
        foreach(var entry in root.GetProperty("models").EnumerateObject())
        {
            var b=entry.Value;var bones=new List<Bone>();var names=new HashSet<string>(StringComparer.Ordinal);
            foreach(var row in b.GetProperty("bones").EnumerateArray())
            {
                int parent=row.GetProperty("parent").GetInt32();string name=S(row,"name");
                if(parent< -1||parent>=bones.Count||!names.Add(name))throw new InvalidDataException("Invalid source skeleton hierarchy: "+entry.Name);
                Vector3 t=V(row.GetProperty("translation"));Quaternion q=Q(row.GetProperty("quaternion"));
                if(!Finite(t)||!Finite(q)||q.LengthSquared==0)throw new InvalidDataException("Invalid source skeleton transform.");
                bones.Add(new(name,parent,t,q));
            }
            var attachments=new List<Attachment>();
            foreach(var row in b.GetProperty("attachments").EnumerateArray())
            {
                float[] rotation=row.GetProperty("orientation").EnumerateArray().Select(x=>x.GetSingle()).ToArray();
                Vector3 t=V(row.GetProperty("position"));
                if(rotation.Length!=9||rotation.Any(x=>!float.IsFinite(x))||!Finite(t))throw new InvalidDataException("Invalid source attachment.");
                attachments.Add(new(S(row,"name"),t,rotation));
            }
            result._models.Add(entry.Name,new(S(b,"source"),S(b,"sha256"),bones.AsReadOnly(),attachments.AsReadOnly()));
        }
        foreach(var entry in root.GetProperty("animations").EnumerateObject())
        {
            var row=entry.Value;string relative=S(row,"file").Replace('/',Path.DirectorySeparatorChar);
            string raw=Path.GetFullPath(Path.Combine(folder,relative));string prefix=Path.GetFullPath(folder)+Path.DirectorySeparatorChar;
            if(!raw.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Animation path escapes catalogue.");
            var animation=NativeKinAnimation.Read(File.ReadAllBytes(raw),S(row,"sha256"));
            if(animation.FrameCount!=row.GetProperty("frames").GetInt32()||animation.FramesPerSecond!=row.GetProperty("fps").GetSingle())
                throw new InvalidDataException("Animation metadata differs from original bytes.");
            result._animations.Add(entry.Name,animation);
        }
        foreach(var entry in root.GetProperty("vehicles").EnumerateArray())
        {
            var parts=new List<Part>();var bogies=new List<Bogie>();
            foreach(var row in entry.GetProperty("parts").EnumerateArray())
            {
                int ordinal=row.GetProperty("ordinal").GetInt32();string model=S(row,"model");
                string? parent=row.GetProperty("parent").GetString();
                if(ordinal!=parts.Count||!result._models.TryGetValue(model,out var source)||
                    parent is not null&&!source.Bones.Any(b=>b.Name==parent))throw new InvalidDataException("Animation model occurrence differs.");
                parts.Add(new(ordinal,row.GetProperty("meshId").GetInt32(),S(row,"name"),row.GetProperty("bogey").GetBoolean(),
                    row.GetProperty("bogieOrdinal").GetInt32(),model,parent,S(row,"sourceGeometrySha256")));
            }
            foreach(var row in entry.GetProperty("bogies").EnumerateArray())
            {
                int ordinal=row.GetProperty("ordinal").GetInt32();string? animation=row.GetProperty("animation").GetString();
                int[] indices=row.GetProperty("parts").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
                float? distance=row.GetProperty("animationDistance").ValueKind==JsonValueKind.Null?null:row.GetProperty("animationDistance").GetSingle();
                if(bogies.Any(b=>b.Ordinal==ordinal)||indices.Length==0||indices.Any(i=>i<0||i>=parts.Count||!parts[i].Bogey||parts[i].BogieOrdinal!=ordinal)||
                    animation is not null&&(!result._animations.ContainsKey(animation)||distance is not >0))throw new InvalidDataException("Invalid physical bogie animation owner.");
                bogies.Add(new(ordinal,S(row,"sourceAsset"),animation,row.GetProperty("directDrive").GetByte(),distance,Array.AsReadOnly(indices)));
            }
            if(parts.Where(p=>p.Bogey).Any(p=>!bogies.Any(b=>b.Ordinal==p.BogieOrdinal&&b.Parts.Contains(p.Ordinal))))throw new InvalidDataException("Bogie occurrence is unowned.");
            string kuid=S(entry,"kuid");result._vehicles.Add(kuid,new(kuid,parts.AsReadOnly(),bogies.AsReadOnly()));
        }
        result.BindStockBogieAnimations98(folder);
        result.MeshSlots=VehicleMeshSlotCatalogue.LoadOptional(assetsDir,result);
        return result;
    }
    private void BindStockBogieAnimations98(string folder)
    {
        foreach (var (key, rig) in StockBogieAnimation98.Read(folder))
        {
            if (!_vehicles.TryGetValue(key, out var vehicle)) continue;
            var parts = vehicle.Parts.ToArray();
            var bogies = vehicle.Bogies.ToArray();
            if (bogies.Length != 2) throw new InvalidDataException("Stock bogie owner count changed: " + key);
            foreach (var part in parts)
            {
                if (!part.Bogey) continue;
                if (!rig.Parts.TryGetValue(part.MeshId, out var binding) ||
                    binding.GeometrySha256 != part.GeometrySha256 ||
                    _models[part.Model].Sha256 != rig.MeshSha256)
                    throw new InvalidDataException("Stock bogie geometry changed: " + key);
                _models[part.Model] = _models[part.Model] with { Bones = rig.Bones };
                parts[part.Ordinal] = part with { Parent = binding.Parent, GeometryToBone = binding.ToBone };
            }
            for (int i = 0; i < bogies.Length; i++)
            {
                var bogie = bogies[i];
                if (bogie.Parts.Count != rig.Parts.Count || bogie.AnimationDistance != rig.Distance ||
                    bogie.DirectDrive != rig.DirectDrive)
                    throw new InvalidDataException("Stock bogie source configuration changed: " + key);
                string animationKey = bogie.Animation ?? rig.SourceMesh;
                if (!_animations.TryGetValue(animationKey, out var animation))
                {
                    string file = Path.Combine(folder, "kin", rig.AnimationSha256 + ".kin");
                    animation = NativeKinAnimation.Read(File.ReadAllBytes(file), rig.AnimationSha256);
                    _animations.Add(animationKey, animation);
                }
                if (animation.Sha256 != rig.AnimationSha256 || animation.FrameCount != rig.Frames ||
                    animation.FramesPerSecond != rig.Fps || rig.Bones.Any(bone => !animation.Bones.Any(channel => channel.Name == bone.Name)))
                    throw new InvalidDataException("Stock bogie KIN differs from its source: " + key);
                bogies[i] = bogie with { Animation = animationKey, AdmitsLegacyClockAbsence = bogie.Animation is null };
            }
            _vehicles[key] = vehicle with { Parts = Array.AsReadOnly(parts), Bogies = Array.AsReadOnly(bogies) };
        }
    }

    private static bool Finite(Vector3 v)=>float.IsFinite(v.X)&&float.IsFinite(v.Y)&&float.IsFinite(v.Z);
    private static bool Finite(Quaternion q)=>float.IsFinite(q.X)&&float.IsFinite(q.Y)&&float.IsFinite(q.Z)&&float.IsFinite(q.W);
    internal static VehicleAnimationCatalogue? LoadForScene98(SceneAssets assets)
    {
        var catalogue = LoadOptional(assets.AssetsDir);
        return IncludePrepared98(catalogue, assets.PreparedVehicles98);
    }

    internal static VehicleAnimationCatalogue? IncludePrepared98(VehicleAnimationCatalogue? catalogue,
        IReadOnlyList<PreparedLocalVehicle98> vehicles)
    {
        if (vehicles.Count == 0) return catalogue;
        catalogue ??= new VehicleAnimationCatalogue();
        foreach (var vehicle in vehicles)
        {
            foreach (var (key, model) in vehicle.Skeletons) catalogue._models.Add(key, model);
            foreach (var (key, clip) in vehicle.Clips) catalogue._animations.Add(key, clip);
            catalogue._vehicles.Add(vehicle.Template.Kuid, vehicle.Animation);
            if (vehicle.MeshSlots.Length > 0)
                catalogue.MeshSlots.IncludePrepared98(vehicle.Template.Kuid, vehicle.ManifestSha256, vehicle.MeshSlots);
        }
        return catalogue;
    }

    public Vehicle? Find(string kuid)=>_vehicles.GetValueOrDefault(kuid);
    /// <summary>The source SKEL producer is required by CPU world admission,
    /// too. A Scene or QuickDrive catalogue is not required to have run first.</summary>
    public void BindOriginalParts(Vehicle source,IReadOnlyList<ConsistPartData> parts)
    {
        _boneResources?.Bind(source.Kuid,parts);
        ValidateParts(source,parts);
    }
    public void ValidateParts(Vehicle source,IReadOnlyList<ConsistPartData> parts,IReadOnlyList<MeshData>? meshes=null)
    {
        if(parts.Count!=source.Parts.Count)throw new InvalidDataException("Animation part count differs: "+source.Kuid);
        for(int i=0;i<parts.Count;i++)
        {
            var p=parts[i];var s=source.Parts[i];
            if(p.MeshId!=s.MeshId||p.Name!=s.Name||p.IsBogey!=s.Bogey||p.BoneBinding?.Parent!=s.Parent)
                throw new InvalidDataException("Animation part identity differs: "+source.Kuid+"/"+i);
            if(meshes is not null)
            {
                if((uint)p.MeshId>=(uint)meshes.Count)throw new InvalidDataException("Animation mesh is absent.");
                var m=meshes[p.MeshId];using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                hash.AppendData(MemoryMarshal.AsBytes(m.Vertices.AsSpan()));hash.AppendData(MemoryMarshal.AsBytes(m.Indices.AsSpan()));
                if(Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant()!=s.GeometrySha256)throw new InvalidDataException("Animation geometry differs from source occurrence.");
            }
        }
    }
}
