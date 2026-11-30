#if TRAINZLAB_SURVEYOR_90S1
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorJunctionResource27
{
    // Stateless original-resource proof, NOT an exclusive-editor grant and NOT
    // the authoring factory. Uses the provider's actual existing original guards.
    public static NativeRuntimeJunctionResource93 InspectNativeRuntime93(byte[] routeConfig,string resources,string assemblyFile,IReadOnlyList<MeshData> meshes)
    {
        var route=new SurveyorNativeConfig(routeConfig);var region=route.ReadKuid("region");var regionConfig=new SurveyorNativeConfig(ReadOriginalRegion27(region));
        if(regionConfig.ReadKuid("kuid")!=region||regionConfig.ReadText("kind")!="region")throw new InvalidDataException("Original default-region resource proof differs.");
        var selected=regionConfig.ReadKuid("defaultjunction");if(selected!=new SurveyorNativeKuid(100553,uint.MaxValue))throw new NotSupportedException("Selected original MOJunction resource needs its actual runtime provider.");
        using var doc=JsonDocument.Parse(File.ReadAllBytes(assemblyFile));var asset=doc.RootElement.GetProperty("assets").GetProperty("-1:100553");const string dir="hash-40/kuid _1 100553";
        if(doc.RootElement.GetProperty("schema").GetString()!="source-scenery-assembly/1"||asset.GetProperty("directory").GetString()!=dir||asset.GetProperty("archive").GetString()!="Base.ja"||asset.GetProperty("nightMode").GetString()!="none"||asset.GetProperty("attachmentEntries").GetArrayLength()!=0||!asset.GetProperty("onDemand").EnumerateArray().Select(v=>v.GetString()).SequenceEqual(new[]{"mode1"}))throw new InvalidDataException("Runtime MOJunction original assembly/lifecycle differs.");
        byte[] config=File.ReadAllBytes(Path.Combine(resources,dir,"config.chump"));string hash=Convert.ToHexString(SHA256.HashData(config)).ToLowerInvariant();
        if(hash!="e943692f8785ee3839e13bc8ec3ba77b1c4931a3a7667a3f62834bf200670055")throw new InvalidDataException("Runtime MOJunction original config hash differs.");
        var typed=new SurveyorNativeConfig(config);if(typed.ReadKuid("kuid")!=selected||typed.ReadText("kind")!="mojunction")throw new InvalidDataException("Runtime MOJunction native type/key differs.");
        var modes=new List<int>();foreach(string file in new[]{"lever1.im","lever2.im"})
        {
            var rows=asset.GetProperty("meshes").EnumerateArray().Where(m=>m.GetProperty("file").GetString()==file).ToArray();if(rows.Length!=1||rows[0].GetProperty("parent").ValueKind!=JsonValueKind.Null||rows[0].GetProperty("nightMesh").GetBoolean())throw new InvalidDataException("Runtime original lever mode is unresolved/advanced.");
            int id=rows[0].GetProperty("meshId").GetInt32();if(id<0||id>=meshes.Count)throw new InvalidDataException("Runtime original lever mode lacks actual catalogue geometry.");
            RequireOriginalMode27(file,File.ReadAllBytes(Path.Combine(resources,dir,file)),Geometry(meshes[id]));modes.Add(id);
        }
        if(asset.GetProperty("meshes").GetArrayLength()!=2)throw new InvalidDataException("Runtime lever resource mode population differs.");
        return new(selected,hash,modes.AsReadOnly(),config);
    }
}
#endif
