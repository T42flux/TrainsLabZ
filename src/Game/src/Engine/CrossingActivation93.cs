using System.Text.Json;

namespace TrainzLab.Engine;

internal static class CrossingActivation93
{
    // Original MOCrossingSpec initializer, native35e1d0: config key
    // crossing-trigger-distance, default IEEE75443480000 =200metres.
    internal const float DefaultTriggerMetres=200f;
    internal static IReadOnlyDictionary<string,float> Load(string mapDirectory)
    {
        string path=Path.Combine(mapDirectory,"crossing_activation93.json");
        var result=new Dictionary<string,float>(StringComparer.Ordinal);
        if(!File.Exists(path))return result;
        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="original-crossing-activation93/1")
            throw new InvalidDataException("Unknown original crossing activation schema: "+path);
        foreach(var row in root.GetProperty("assets").EnumerateArray())
        {
            string key=row.GetProperty("kuid").GetString()??throw new InvalidDataException("Crossing activation has no source KUID");
            float metres=row.GetProperty("triggerDistanceMetres").GetSingle();
            if(!float.IsFinite(metres)||metres<0||!result.TryAdd(key,metres))
                throw new InvalidDataException("Invalid/duplicate original crossing trigger distance: "+key);
        }
        return result;
    }
    internal static float Distance(string kuid,IReadOnlyDictionary<string,float> overrides)
        =>overrides.TryGetValue(kuid,out float metres)?metres:DefaultTriggerMetres;
}
