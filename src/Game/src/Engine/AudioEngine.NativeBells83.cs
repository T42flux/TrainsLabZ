using System.Text.Json;
namespace TrainzLab.Engine;

public sealed partial class AudioEngine
{
    private readonly Dictionary<string,string> _nativeBells83=new(StringComparer.Ordinal);
    private void LoadNativeBells83()
    {
        string path=Path.Combine(_root,"bell_playback-v1.json");
        if(!File.Exists(path))return;
        using var doc=JsonDocument.Parse(File.ReadAllText(path));
        if(doc.RootElement.GetProperty("schema").GetString()!="trainzlab-native-bells/1")
            throw new InvalidDataException("Unsupported original bell catalog.");
        foreach(var profile in doc.RootElement.GetProperty("horns").EnumerateObject())
        {
            var row=profile.Value;
            if(row.GetProperty("clip").ValueKind==JsonValueKind.Null)continue;
            string id=row.GetProperty("clip").GetString()!;
            _files[id]=row.GetProperty("file").GetString()!;
            _gains[id]=1;_logical[id]=id;_nativeBells83[profile.Name]=id;
        }
    }
    /// <summary>Car +708 binds the car's exact HornSoundSpec folder. Missing idle1
    /// is silent in the original; the tutorial guard bell is never a substitute.</summary>
    public string? ResolveBellForTraincar83(string traincar)
    {
        string? horn=ResolveHornForTraincar(traincar);
        return horn is not null&&_horns.TryGetValue(horn,out var spec)
            ?_nativeBells83.GetValueOrDefault(spec.HornsoundKuid):null;
    }
}
