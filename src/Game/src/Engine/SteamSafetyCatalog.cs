using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Exact original safety clip and source body attachment candidates.
/// Body matrices are supplied by the scene; this reader never invents an
/// attachment or resolves differing LOD attachment positions by a guess.</summary>
public sealed class SteamSafetyCatalog
{
    private readonly Dictionary<(string Kuid,string Name),Vector3[]> _offsets=[];
    public string ClipPath {get;}
    public SteamSafetyCatalog(string assetsDir)
    {
        string folder=Path.Combine(assetsDir,"effects");
        if(!File.Exists(Path.Combine(folder,"steam-safety.json")))folder=Path.Combine(assetsDir,"local","effects");
        using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder,"steam-safety.json")));var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="trainzlab-original-steam-safety/1")throw new InvalidDataException("Unknown source safety schema.");
        var clip=root.GetProperty("clip");
        if(clip.GetProperty("sha256").GetString()!=NativeSteamSafetySound.SourceSha256||clip.GetProperty("entry").GetString()!=NativeSteamSafetySound.SourceClip||clip.GetProperty("file").GetString()!="original-steam-safety.wav")
            throw new InvalidDataException("Original safety clip identity differs.");
        ClipPath=Path.GetFullPath(Path.Combine(folder,"original-steam-safety.wav"));
        string actual=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ClipPath))).ToLowerInvariant();
        if(actual!=NativeSteamSafetySound.SourceSha256)throw new InvalidDataException("Original safety clip SHA differs.");
        foreach(var vehicle in root.GetProperty("vehicles").EnumerateArray())
        {
            string kuid=vehicle.GetProperty("kuid").GetString()!;
            foreach(var attachment in vehicle.GetProperty("attachments").EnumerateObject())
            {
                var candidates=new List<Vector3>();
                foreach(var item in attachment.Value.EnumerateArray())
                {
                    var t=item.GetProperty("positionTrainz");var p=new Vector3(t[0].GetSingle(),t[2].GetSingle(),-t[1].GetSingle());
                    if(!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z))throw new InvalidDataException("Nonfinite safety attachment.");
                    candidates.Add(p);
                }
                _offsets.Add((kuid,attachment.Name),candidates.ToArray());
            }
        }
    }
    public Vector3 AttachmentOffset(string kuid,string name)
    {
        if(!_offsets.TryGetValue((kuid,name),out var values)||values.Length!=1)
            throw new InvalidDataException("Original safety attachment absent or ambiguous: "+kuid+"/"+name);
        return values[0];
    }
    public bool HasExactAttachment(string kuid,string name)=>_offsets.TryGetValue((kuid,name),out var values)&&values.Length==1;
}
