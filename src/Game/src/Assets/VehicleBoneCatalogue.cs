using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Assets;

/// <summary>Original rigid GEOM.parent/SKEL identity for one exported part
/// occurrence. Shared mesh ids do not imply shared bones or animation owners.</summary>
public sealed record VehicleBoneBinding(string Parent,string SourceMesh,string SourceMeshSha256,
    string? Animation,Vector3 NativeTranslation,float[] NativeRotation,Matrix4 RenderRestMatrix);

/// <summary>Source rest transforms. Immutable resource records may be shared;
/// mutable animation state belongs to the car/draw occurrence, never this table.</summary>
public sealed class VehicleBoneCatalogue
{
    private sealed record Part(int MeshId,string Name,bool Bogey,VehicleBoneBinding? Binding);
    private readonly Dictionary<string,Part[]> vehicles=new(StringComparer.Ordinal);
    public int BoneParts {get;private set;}
    public static VehicleBoneCatalogue? LoadOptional(string assetsDir)
    {
        string folder=Path.Combine(assetsDir,"catalog");
        if(!File.Exists(Path.Combine(folder,"vehicle_bone_resources.json")))
            folder=Path.Combine(assetsDir,"local","catalog");
        string path=Path.Combine(folder,"vehicle_bone_resources.json");
        if(!File.Exists(path))return null; // historical payloads have no derived bone table
        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="trainzlab-original-vehicle-bone-resources/1")
            throw new InvalidDataException("Unknown original vehicle bone schema.");
        using(var stream=File.OpenRead(Path.Combine(folder,"meshes.bin")))
            if(Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant()!=root.GetProperty("catalogMeshSha256").GetString())
                throw new InvalidDataException("Original bone table does not match the loaded mesh catalog.");
        var result=new VehicleBoneCatalogue();
        var stockBogies = StockBogieAnimation98.Read(folder);
        foreach(var car in root.GetProperty("vehicles").EnumerateArray())
        {
            var parts=new List<Part>();
            string key = car.GetProperty("kuid").GetString()!;
            stockBogies.TryGetValue(key, out var stockBogie);
            foreach(var p in car.GetProperty("parts").EnumerateArray())
            {
                if(p.GetProperty("ordinal").GetInt32()!=parts.Count)throw new InvalidDataException("Original bone part ordinal changed.");
                VehicleBoneBinding? binding=null;var b=p.GetProperty("binding");
                if(b.ValueKind!=JsonValueKind.Null)
                {
                    float[] t=b.GetProperty("nativeTranslation").EnumerateArray().Select(v=>v.GetSingle()).ToArray();
                    float[] r=b.GetProperty("nativeRotation").EnumerateArray().SelectMany(v=>v.EnumerateArray()).Select(v=>v.GetSingle()).ToArray();
                    if(t.Length!=3||r.Length!=9||t.Concat(r).Any(v=>!float.IsFinite(v)))throw new InvalidDataException("Invalid original rigid bone pose.");
                    string hash=b.GetProperty("sourceMeshSha256").GetString()!;
                    if(hash.Length!=64||hash.Any(c=>!Uri.IsHexDigit(c)))throw new InvalidDataException("Bone mesh source identity is absent.");
                    Vector3 translation=new(t[0],t[1],t[2]);
                    binding=new(b.GetProperty("parent").GetString()!,b.GetProperty("sourceMesh").GetString()!,hash,
                        b.GetProperty("animation").ValueKind==JsonValueKind.String?b.GetProperty("animation").GetString():null,
                        translation,r,ToRenderMatrix(translation,r));result.BoneParts++;
                }
                int meshId = p.GetProperty("meshId").GetInt32();
                bool isBogie = p.GetProperty("bogey").GetBoolean();
                if (isBogie && stockBogie is not null)
                {
                    if (binding is not null || !stockBogie.Parts.TryGetValue(meshId, out var part))
                        throw new InvalidDataException("Stock bogie rest binding changed: " + key);
                    binding = new(part.Parent, stockBogie.SourceMesh, stockBogie.MeshSha256,
                        stockBogie.AnimationSha256, part.RestTranslation, part.RestRotation,
                        ToRenderMatrix(part.RestTranslation, part.RestRotation));
                    result.BoneParts++;
                }
                parts.Add(new(meshId,p.GetProperty("name").GetString()!,isBogie,binding));
            }
            result.vehicles.Add(key,parts.ToArray());
        }
        return result;
    }
    /// <summary>Native column-vector XYZ frame converted to the catalog's
    /// row-vector GL basis (x,z,-y). No inverse bind is applied to rigid local
    /// CHNK vertices: GEOM.parent names the frame containing those vertices.</summary>
    public static Matrix4 ToRenderMatrix(Vector3 t,IReadOnlyList<float> r)
    {
        if(r.Count!=9)throw new ArgumentException("A source3x3 rotation is required.",nameof(r));
        var native=new Matrix4(r[0],r[3],r[6],0,r[1],r[4],r[7],0,r[2],r[5],r[8],0,t.X,t.Y,t.Z,1);
        var basis=new Matrix4(1,0,0,0,0,0,-1,0,0,1,0,0,0,0,0,1);
        return Matrix4.Transpose(basis)*native*basis;
    }
    /// <summary>The fixed (x,z,-y) basis is a signed axis permutation. Ordinary
    /// finite inputs do not need two general matrix multiplications per bone.
    /// Preserve original arithmetic for NaN/infinity/subnormal input domains.</summary>
    public static Matrix4 ToRenderMatrix(Vector3 t,float r0,float r1,float r2,
        float r3,float r4,float r5,float r6,float r7,float r8)
    {
        if(Stable(t.X)&&Stable(t.Y)&&Stable(t.Z)&&Stable(r0)&&Stable(r1)&&Stable(r2)&&
            Stable(r3)&&Stable(r4)&&Stable(r5)&&Stable(r6)&&Stable(r7)&&Stable(r8))
            return new(Clean(r0),Clean(r6),Clean(-r3),0,
                Clean(r2),Clean(r8),Clean(-r5),0,
                Clean(-r1),Clean(-r7),Clean(r4),0,
                Clean(t.X),Clean(t.Z),Clean(-t.Y),1);
        var native=new Matrix4(r0,r3,r6,0,r1,r4,r7,0,r2,r5,r8,0,t.X,t.Y,t.Z,1);
        var basis=new Matrix4(1,0,0,0,0,0,-1,0,0,1,0,0,0,0,0,1);
        return Matrix4.Transpose(basis)*native*basis;

        static bool Stable(float value)=>float.IsFinite(value)&&!float.IsSubnormal(value);
        // Original affine matrix sums end with a +0 contribution. Preserve the
        // resulting positive zero, not a sign-flipped copied negative zero.
        static float Clean(float value)=>value==0?0f:value;
    }
    public void Bind(string kuid,IReadOnlyList<ConsistPartData> parts)
    {
        if(!vehicles.TryGetValue(kuid,out var source))return; // explicit non-catalog/legacy model
        if(parts.Count!=source.Length)throw new InvalidDataException("Original bone model part count differs: "+kuid);
        for(int i=0;i<parts.Count;i++)
        {
            var p=parts[i];var s=source[i];
            if(p.MeshId!=s.MeshId||p.Name!=s.Name||p.IsBogey!=s.Bogey)
                throw new InvalidDataException("Original bone occurrence identity differs: "+kuid+"/"+i);
            p.BoneBinding=s.Binding;p.BoneMatrix=s.Binding?.RenderRestMatrix??Matrix4.Identity;
        }
    }
}
