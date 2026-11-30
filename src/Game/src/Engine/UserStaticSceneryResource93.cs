using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.ManagedS1;

namespace TrainzLab.Engine;

/// <summary>Existing actual simple-scenery resource contract. This does not create
/// a native actor/resource or substitute geometry: it validates the original
/// config/assembly/files and current converted geometry consumed by Scene.</summary>
public sealed class UserStaticSceneryResource93
{
    public SurveyorNativeKuid Key {get;}
    private readonly byte[] config,assembly;
    private readonly Dictionary<string,string> originals;
    private readonly int[] meshIds;
    private readonly Dictionary<int,string> admittedGeometry=new();
    private UserStaticSceneryResource93(SurveyorNativeKuid key,byte[] cfg,byte[] asset,Dictionary<string,string> files,int[] ids)
    {Key=key;config=cfg;assembly=asset;originals=files;meshIds=ids;}
    public static UserStaticSceneryResource93 Read(SurveyorNativeKuid key,JsonElement assembly,string resourceDirectory,Func<string,string> actualPinnedPath,
        Func<SurveyorNativeKuid,string,UserScenerySoundResource93>? pairedSound=null)
    {
        string directory=assembly.GetProperty("directory").GetString()??throw new InvalidDataException("No original resource directory.");
        string configPath=actualPinnedPath(resourceDirectory+"/"+directory+"/config.chump");
        var cfg=File.ReadAllBytes(configPath);var parsed=new SurveyorNativeConfig(cfg);
        if(parsed.ReadText("kind")!="scenery")throw new NotSupportedException("Not an ordinary original scenery definition: "+key);
        var kuid=parsed.Fields.Single(f=>f.Name=="kuid");
        if(kuid.Kind==13)
        {if(parsed.ReadKuid("kuid")!=key)throw new InvalidDataException("Original full resource KUID/version differs.");}
        else if(kuid.Kind==1&&kuid.Value.Length==4)
        {
            var source=TrainzLab.Backend.JaDatabase.ParseKuidFromPath(directory+"/config.chump");
            if(source is null||unchecked((uint)source.Value.User)!=key.PackedUser||unchecked((uint)source.Value.Content)!=key.Content||
                System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(kuid.Value)!=key.Content)
                throw new InvalidDataException("Original compact config/directory resource identity differs.");
        }
        else throw new NotSupportedException("Unrecovered original config KUID type.");
#if TRAINZLAB_SURVEYOR_90S1
        // Reuse the actual reviewed lifecycle guard, not a resource-name allowlist.
        var missing=Surveyor.Backend24.SurveyorStaticResourceAdmission24.MissingOwners(parsed);
        if(missing.Any(m=>m.Field.Equals("soundscript",StringComparison.OrdinalIgnoreCase)))
        {
            if(missing.Any(m=>!m.Field.Equals("soundscript",StringComparison.OrdinalIgnoreCase))||pairedSound is null)
                throw new NotSupportedException("Sound-bearing resource requires every actual paired lifecycle owner, not visual-only relocation.");
            pairedSound(key,Hash(cfg)).RequireConfig(key,Hash(cfg));
            // Same original mesh-layout restrictions as RequireMeshOnly; only
            // its sound owner requirement is discharged by the concrete source plan.
            if(assembly.GetProperty("meshTable").ValueKind!=JsonValueKind.Null||assembly.GetProperty("nightMode").GetString()!="none"||
                assembly.GetProperty("attachmentEntries").GetArrayLength()!=0||assembly.GetProperty("onDemand").GetArrayLength()!=0)
                throw new NotSupportedException("Advanced mesh/night/attachment/on-demand resource still lacks its original owners.");
        }
        else Surveyor.Backend24.SurveyorStaticResourceAdmission24.RequireMeshOnly(parsed,assembly);
#else
        throw new NotSupportedException("Edited resource admission requires the compiled Surveyor lifecycle owner; no Hilux/audio bypass is allowed.");
#endif
        var originals=new Dictionary<string,string>(StringComparer.Ordinal){{configPath,Hash(cfg)}};var ids=new List<int>();
        foreach(var mesh in assembly.GetProperty("meshes").EnumerateArray())
        {
            string file=mesh.GetProperty("file").GetString()??throw new InvalidDataException("No original source mesh file.");
            if(mesh.GetProperty("parent").ValueKind!=JsonValueKind.Null||mesh.GetProperty("nightMesh").GetBoolean())
                throw new NotSupportedException("Parent/night transforms need their actual resource owners.");
            string path=actualPinnedPath(resourceDirectory+"/"+directory+"/"+file);
            byte[] bytes=File.ReadAllBytes(path);if(bytes.Length==0)throw new InvalidDataException("Empty original mesh source.");
            if(key==SurveyorS1Resource.Hilux&&file=="hilux.im"&&Hash(bytes)!="3b0f80771232b252e2fd35a530cdd9dce945a24ea2a2d40ec6319afeda76f85a")
                throw new InvalidDataException("Original Hilux mesh source hash changed.");
            originals[path]=Hash(bytes);int id=mesh.GetProperty("meshId").GetInt32();
            if(ids.Contains(id)||id<0)throw new InvalidDataException("Duplicate/invalid original mesh occurrence.");ids.Add(id);
        }
        if(ids.Count==0)throw new NotSupportedException("Original resource has no admitted mesh occurrences.");
        if(key==SurveyorS1Resource.Hilux&&Hash(cfg)!="db31ed88c2b66aff526dc23f4cd2d2d8e5fb34147e72fe39fe15160b2d17637c")
            throw new InvalidDataException("Original Hilux config hash changed.");
        return new(key,cfg,JsonSerializer.SerializeToUtf8Bytes(assembly),originals,ids.ToArray());
    }
    public IReadOnlySet<int> RequireGeometry(IReadOnlyList<MeshData> meshes)
    {
        foreach(var file in originals)
        {UserSessionRegistry93.NoLinks(file.Key);if(Hash(File.ReadAllBytes(file.Key))!=file.Value)throw new InvalidDataException("Original mesh source changed after admission.");}
        using var asset=JsonDocument.Parse(assembly);
        foreach(int id in meshIds)
        {
            if(id>=meshes.Count)throw new InvalidDataException("Original mesh occurrence is not in current scene catalogue.");var mesh=meshes[id];
            if(mesh.Vertices.Length==0||mesh.Vertices.Length%MeshData.VertexStrideFloats!=0||mesh.Indices.Length==0||mesh.Indices.Length%3!=0||
                mesh.Indices.Any(i=>i>=mesh.VertexCount)||mesh.Vertices.Any(v=>!float.IsFinite(v)))throw new InvalidDataException("Invalid actual converted resource geometry.");
            string hash=GeometryHash(mesh);
            if(admittedGeometry.TryGetValue(id,out string? prior)&&prior!=hash)throw new InvalidDataException("Actual converted resource geometry changed after admission.");
            if(Key==SurveyorS1Resource.Hilux)
            {
                string expected=id switch{160=>"cc0a17573f76291a6e62e833a00aa5b0a1a3e80596153efe4ff2632dfa37188a",161=>"bbd94c4d8923a9445b40a9f989951411a22eae04e389cb9ec7fdea344e59af09",_=>throw new InvalidDataException("Unproved original Hilux geometry occurrence.")};
                if(hash!=expected)throw new InvalidDataException("Original Hilux geometry hash changed.");
            }
            admittedGeometry[id]=hash;
        }
        return meshIds.ToHashSet();
    }
    private static string GeometryHash(MeshData mesh)
    {using var data=new MemoryStream();using(var writer=new BinaryWriter(data,Encoding.UTF8,true)){writer.Write(mesh.MaterialId);foreach(float f in mesh.Vertices)writer.Write(f);foreach(uint i in mesh.Indices)writer.Write(i);}return Hash(data.ToArray());}
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
