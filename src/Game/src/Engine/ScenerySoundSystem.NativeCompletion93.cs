using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class ScenerySoundSystem
{
    private readonly Dictionary<int,Instance> _nativeJunctions93=new();
    private string? _nativeOriginalCatalog93;
    public string OriginalNativeJunctionCatalog93=>_nativeOriginalCatalog93??OriginalEditedDomainCatalogue93??_catalogSha256;

    /// <summary>Adopt actual added native receivers before checkpoint restoration.
    /// Raw catalogue provenance remains separate from the effective continuation
    /// identity. No invented samples, ambient activation or editor-only grant.</summary>
    public void AdoptNativeJunctions93(NativeJunctionProjection93 projection,NativeEditedSnapshot93 snapshot,string actualCatalogue)
    {
        if(_nativeOriginalCatalog93 is not null)throw new InvalidOperationException("Current native sound receivers already adopted.");
        byte[] bytes=File.ReadAllBytes(actualCatalogue);
        if(NativeEditedSnapshot93.Hash(bytes)!=_catalogSha256)throw new InvalidDataException("Runtime sound catalogue differs from the actual loaded source.");
        using var doc=JsonDocument.Parse(bytes);var source=doc.RootElement.GetProperty("assets").GetProperty("-1:100553");
        const string config="e943692f8785ee3839e13bc8ec3ba77b1c4931a3a7667a3f62834bf200670055";
        const string sample="6bdc42dc0e1f2421da3e0a7e7f60f169c92d8b638b58e9b8f6dfcdd6e76ebc4b";
        if(source.GetProperty("configSource").GetProperty("sha256").GetString()!=config||source.GetProperty("files").GetProperty("points.wav").GetProperty("source").GetProperty("sha256").GetString()!=sample||source.GetProperty("missingSamples").GetArrayLength()!=0)throw new InvalidDataException("Original junction config/sample source differs.");
        if(!_assets.TryGetValue("-1:100553",out var asset)||asset.Kind!="mojunction"||asset.Groups.Length!=1)throw new InvalidDataException("Original junction sound owner is absent or has a changed group population.");
        var group=asset.Groups[0];
        if(group.Name!="toggle"||group.Trigger!="toggle"||!group.Samples.SequenceEqual(new[]{"points.wav"})||group.ReferenceDistance!=5||group.SourceMaximumDistance!=100||group.RepeatMinimum!=1||group.RepeatMaximum!=1||!group.NoStartDelay||!group.Positional||group.Volume!=1||group.Attachment.Length!=0||group.TriggerDelay!=0)throw new InvalidDataException("Original junction toggle delay/distance/sample policy differs.");
        var staged=new List<(int Vertex,Instance Owner)>();
        foreach(var row in projection.Current)
        {
            string key="native-junction:"+(row.Actor.Session?"session:":"route:")+row.Actor.Id;
            if(_instances.Any(i=>i.Key==key)||staged.Any(i=>i.Vertex==row.Vertex))throw new InvalidDataException("Current native lever has duplicate sound ownership.");
            var p=row.Actor.Position;var position=new Vector3((float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y));
            staged.Add((row.Vertex,NewInstance(asset,key,position,new[]{row.PlacementIndex})));
        }
        // Bind the complete edited native contribution, not only the additions;
        // continuation from a different graph/OBS/layer generation must refuse.
        byte[] effective=JsonSerializer.SerializeToUtf8Bytes(new{schema="native-junction-sound-effective/1",originalCatalogueSha256=_catalogSha256,configSha256=config,sampleSha256=sample,members=snapshot.CurrentHashes.OrderBy(p=>p.Key,StringComparer.Ordinal).ToArray(),projection=projection.EffectiveHashes.OrderBy(p=>p.Key,StringComparer.Ordinal).ToArray()});
        string hash=Convert.ToHexString(SHA256.HashData(effective)).ToLowerInvariant();
        foreach(var pair in staged){_instances.Add(pair.Owner);_nativeJunctions93.Add(pair.Vertex,pair.Owner);}
        _nativeOriginalCatalog93=_catalogSha256;_catalogSha256=hash;
    }

    /// <summary>Called once from the existing committed-point callback BEFORE
    /// its legacy fallback. True means this logical receiver owns the event,
    /// including an inaudible/out-of-range throw: never play a second fallback.</summary>
    public bool TryNativeJunctionToggle93(int vertex,sbyte before,sbyte after)
    {
        if(!_nativeJunctions93.TryGetValue(vertex,out var instance))return false;
        if(before!=after)
        {
            _events.TryAdd(instance.Key,instance);
            TriggerSceneryVoice11(instance,"toggle");
        }
        return true;
    }
}
