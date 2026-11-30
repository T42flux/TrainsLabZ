using OpenTK.Mathematics;
using System.Text.Json;

namespace TrainzLab.Engine;

public readonly record struct RailyardMaterialTerms(Vector3 Ambient,Vector3 Diffuse,
    Vector3 Emissive,Vector3 Specular,float Shininess,float Opacity);

/// <summary>Showroom-only source environment: 26cb44 default keys, 26a7bc
/// interpolation, 3ed688 multiplier .9, 26cd98 Jet ambient/parallel receivers.
/// Reflections, specular and source lightmap pass selection remain separate.</summary>
public static class NativeRailyardLighting
{
    public static readonly float Phase=BitConverter.Int32BitsToSingle(0x3f6aaaaa);
    public static readonly Vector3 FirstPacket=new(.9f);
    public static readonly Vector3 SecondPacket=SampleSecondPacket();
    public static readonly Vector3 Ambient=(SecondPacket+FirstPacket*.5f)*.375f;
    public static readonly Vector3 ParallelAmbient=SecondPacket*.375f;
    public static readonly Vector3 ParallelDiffuse=FirstPacket*.375f;
    // World base geography ctor18eea0 defaults latitude to0. At phase22/24,
    // original26cd98 yields source(0,3000.00073,5196.15186), then x,z,-y.
    public static readonly Vector3 DirectionToLight=Vector3.Normalize(new(0,5196.15185546875f,-3000.000732421875f));
    private static Vector3 SampleSecondPacket()
    {
        float t=(Phase-.78f)/(1f-.78f);
        return (new Vector3(1,.9f,.7f)+t*(Vector3.One-new Vector3(1,.9f,.7f)))*.9f;
    }
    public static Dictionary<int,RailyardMaterialTerms> Load(string path,IReadOnlyList<TrainzLab.Assets.MeshData> meshes)
    {
        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));
        if(doc.RootElement.GetProperty("schema").GetString()!="trainzlab-original-railyard-materials/2")
            throw new InvalidDataException("Unsupported original Railyard material terms.");
        var result=new Dictionary<int,RailyardMaterialTerms>();
        foreach(var row in doc.RootElement.GetProperty("parts").EnumerateArray())
        {
            int id=row.GetProperty("meshId").GetInt32();
            if(id<0||id>=meshes.Count||meshes[id].Name!=row.GetProperty("mesh").GetString())
                throw new InvalidDataException("Railyard material/mesh identity differs.");
            var terms=row.GetProperty("terms");
            Vector3 Color(string key){var v=terms.GetProperty(key);return new(v[0].GetSingle(),v[1].GetSingle(),v[2].GetSingle());}
            result.Add(id,new(Color("ambient"),Color("diffuse"),Color("emissive"),Color("specular"),
                // The captured mobile renderer realizes source m.reflect as
                // OneTextureMaterial. Retain source map provenance, but do not
                // activate the embedded desktop reflective GLSL branch.
                terms.GetProperty("shininess").GetSingle(),terms.GetProperty("opacity").GetSingle()));
        }
        return result;
    }
}
