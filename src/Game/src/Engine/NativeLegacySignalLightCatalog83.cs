using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Independent old-format assets; modern mask/catalog/profile bytes
/// remain unchanged. Paths are real reused source flare PNGs.</summary>
public sealed class NativeLegacySignalLightCatalog83
{
    public const string SidecarSha256="9c84f32144c3fa5752a76b52daa5fcd5980536302136e69646550c1b2564ffef";
    public sealed record Light(string Name,uint Policy,Vector3 Position,Vector3 Facing,string Texture);
    public sealed record Instance(string Kuid,int RecordId,int Placement,IReadOnlyList<string> Records,IReadOnlyList<Light> Lights);
    private readonly Dictionary<string,Instance> records=new(StringComparer.Ordinal);
    public IReadOnlyList<Instance> Instances {get;}
    private NativeLegacySignalLightCatalog83(IReadOnlyList<Instance> instances)
    {
        Instances=instances;
        foreach(var instance in instances)
            foreach(string key in instance.Records)
                if(!records.TryAdd(key,instance))throw new InvalidDataException("Duplicate legacy light record: "+key);
    }
    public bool TryFind(IReadOnlyList<string> keys,out Instance instance)
    {
        instance=null!;
        foreach(string key in keys)
            if(records.TryGetValue(key,out var found))
            {
                if(instance is not null&&!ReferenceEquals(instance,found))
                    throw new InvalidDataException("Signal spans multiple legacy physical source records.");
                instance=found;
            }
        return instance is not null;
    }
    private static string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
    public static NativeLegacySignalLightCatalog83? LoadOptional(SceneAssets assets)
    {
        string directory=assets.AssetsDir;
        string path=Path.Combine(directory,"lighting","legacy-dwarfs83-v1.json");
        if(!File.Exists(path))return null; // Actual historical input absence.
        if(Hash(path)!=SidecarSha256)throw new InvalidDataException("Legacy signal light sidecar differs from its admitted source.");
        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="simulator-legacy-signal-lighting/1"||
            root.GetProperty("catalogSha256").GetString()!=Hash(Path.Combine(directory,"lighting","catalog.json"))||
            root.GetProperty("profilesSha256").GetString()!=Hash(Path.Combine(directory,"lighting","profiles-v2.json")))
            throw new InvalidDataException("Legacy signal assets differ from their unchanged modern lighting inputs.");
        string Inside(string relative)
        {
            string absolute=Path.GetFullPath(Path.Combine(directory,relative.Replace('/',Path.DirectorySeparatorChar)));
            if(!absolute.StartsWith(Path.GetFullPath(directory)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Legacy signal texture escapes assets.");
            return absolute;
        }
        var textures=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var texture in root.GetProperty("textures").EnumerateObject())
        {
            string file=Inside(texture.Value.GetProperty("path").GetString()!);
            if(Hash(file)!=texture.Value.GetProperty("pngSha256").GetString())
                throw new InvalidDataException("Legacy signal flare differs from original converted PNG.");
            textures.Add(texture.Name,file);
        }
        var sources=new Dictionary<string,Light[]>(StringComparer.Ordinal);
        foreach(var asset in root.GetProperty("assets").EnumerateObject())
        {
            var row=asset.Value;
            if(asset.Name is not("-12:300"or"-12:301")||row.GetProperty("nativeSpecType").GetString()!="MOSignalSpec"||
                row.GetProperty("nativeSpecMode").GetInt32()!=0||row.GetProperty("rawUid").GetProperty("version").GetInt32()!=127||
                row.GetProperty("indexVersion").GetInt32()!=0)
                throw new InvalidDataException("Unsupported native legacy signal light family.");
            var points=new List<Light>();
            foreach(var light in row.GetProperty("lights").EnumerateObject())
            {
                var p=light.Value.GetProperty("position");Vector3 position=new(p[0].GetSingle(),p[1].GetSingle(),p[2].GetSingle());
                float[] orientation=light.Value.GetProperty("orientation").EnumerateArray().Select(x=>x.GetSingle()).ToArray();
                points.Add(new(light.Name,light.Value.GetProperty("nativePolicy").GetUInt32(),position,
                    NativeLighting.AttachmentFacing(position,orientation),textures[light.Value.GetProperty("texture").GetString()!]));
            }
            if(points.Count!=3||points.Select(p=>p.Policy).Order().SequenceEqual(new uint[]{0,1,2})is false)
                throw new InvalidDataException("Legacy signal needs its exact three native policy attachments.");
            sources.Add(asset.Name,points.ToArray());
        }
        var instances=new List<Instance>();
        if(root.GetProperty("instances").TryGetProperty(assets.MapId,out var map))
            foreach(var source in map.EnumerateObject())
            {
                var row=source.Value;int placement=row.GetProperty("primaryPlacementIndex").GetInt32();
                if(placement<0||placement>=assets.Placements.Count)
                    throw new InvalidDataException("Legacy signal placement is outside actual scene.");
                int[] meshes=row.GetProperty("meshIds").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
                if(!meshes.Contains(assets.Placements[placement].MeshId))
                    throw new InvalidDataException("Legacy signal housing does not join its source mesh.");
                string kuid=row.GetProperty("kuid").GetString()!;
                instances.Add(new(kuid,row.GetProperty("recordId").GetInt32(),placement,
                    row.GetProperty("scriptRecordIds").EnumerateArray().Select(x=>x.GetString()!).ToArray(),sources[kuid]));
            }
        return new(instances);
    }
}
