using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Assets;

/// <summary>Original interior-local cabin.txt triples. Source6d65f0 appends
/// records in file order;6d7580 returns the first exact/wildcard match.</summary>
public sealed class CabSoundSources
{
    public sealed record Row(string Control,string Event,string Sample);
    public sealed record Sample(string Id,bool Missing,string? Path,string? Sha256);
    public sealed record Interior(string Kuid,string ConfigSha256,IReadOnlyList<Row> Rows,IReadOnlyDictionary<string,Sample> Samples)
    {
        public Row? Match(string control,string eventName)=>Rows.FirstOrDefault(r=>
            (r.Control==control||r.Control=="*")&&(r.Event==eventName||r.Event=="*"));
    }
    public IReadOnlyDictionary<string,Interior> Interiors {get;}
    public string Sha256 {get;}
    public CabSoundSources(string soundsDirectory)
    {
        byte[] bytes=File.ReadAllBytes(System.IO.Path.Combine(soundsDirectory,"cab","catalog.json"));
        Sha256=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        using var document=JsonDocument.Parse(bytes);var root=document.RootElement;
        if(root.GetProperty("schema").GetString()!="original-cab-sounds/1")throw new InvalidDataException("Unknown original cab sound source metadata.");
        var interiors=new Dictionary<string,Interior>(StringComparer.Ordinal);
        foreach(var entry in root.GetProperty("interiors").EnumerateObject())
        {
            var rows=new List<Row>();int lastLine=0;
            foreach(var r in entry.Value.GetProperty("rows").EnumerateArray())
            {
                int line=r.GetProperty("line").GetInt32();
                if(line<=lastLine)throw new InvalidDataException("Cab sound source row order changed.");
                lastLine=line;rows.Add(new(r.GetProperty("control").GetString()!,r.GetProperty("event").GetString()!,r.GetProperty("sample").GetString()!));
            }
            var samples=new Dictionary<string,Sample>(StringComparer.Ordinal);
            foreach(var s in entry.Value.GetProperty("samples").EnumerateObject())
            {
                bool missing=s.Value.GetProperty("missing").GetBoolean();
                samples.Add(s.Name,new(s.Name,missing,missing?null:s.Value.GetProperty("path").GetString(),missing?null:s.Value.GetProperty("sha256").GetString()));
            }
            if(rows.Any(r=>!samples.ContainsKey(r.Sample)))throw new InvalidDataException("Cab sound table references no source-local sample.");
            interiors.Add(entry.Name,new(entry.Name,entry.Value.GetProperty("config").GetProperty("sha256").GetString()!,rows,samples));
        }
        Interiors=interiors;
    }
}
