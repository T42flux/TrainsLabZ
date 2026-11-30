namespace TrainzLab.Engine;

/// <summary>Authenticated original metadata is a trust anchor, never rewritten
/// with a current hash. Effective projections are a separate document set.</summary>
public sealed class NativeOriginalDocuments93
{
    private readonly Dictionary<string,byte[]> documents=new(StringComparer.Ordinal);
    public IReadOnlyDictionary<string,string> Hashes {get;}
    public string MapDirectory93 {get;}
    public NativeOriginalDocuments93(string actualMapDirectory,IReadOnlyDictionary<string,string> authenticatedAbsolutePins)
    {
        string root=Path.GetFullPath(actualMapDirectory);MapDirectory93=root;var pins=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var pin in authenticatedAbsolutePins)if(!pins.TryAdd(Path.GetFullPath(pin.Key),pin.Value))throw new InvalidDataException("Original document proof contains aliased dependency paths.");
        foreach(string name in new[]{"source_scenery.json","source_attachments.json","trackside_scripts.json","speedboards.json","crossing_data.json","special_records.json"})
        {
            string path=Path.Combine(root,name);if(!File.Exists(path)){if(name is "source_scenery.json" or "source_attachments.json" or "trackside_scripts.json")throw new FileNotFoundException("Required original native metadata is absent.",path);continue;}
            if(!pins.TryGetValue(path,out var sha))throw new InvalidDataException("Native metadata has no original authenticated package pin: "+name);
            byte[] bytes=File.ReadAllBytes(path);if(bytes.Length>32*1024*1024||!NativeDomainBytes93.Hash(bytes).Equals(sha,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Native metadata differs from its original package pin: "+name);
            documents.Add(name,bytes);
        }
        Hashes=new System.Collections.ObjectModel.ReadOnlyDictionary<string,string>(documents.ToDictionary(p=>p.Key,p=>NativeDomainBytes93.Hash(p.Value),StringComparer.Ordinal));
    }
    public IReadOnlyDictionary<string,byte[]> Capture()=>documents.ToDictionary(p=>p.Key,p=>(byte[])p.Value.Clone(),StringComparer.Ordinal);
}
