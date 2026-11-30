namespace TrainzLab.Engine;

public sealed partial class NativeMapNameSource
{
    public IReadOnlyDictionary<string,string>? NativeEffectiveHashes93 {get;private set;}
    public NativeMapNameSource WithNativeCompletion93(NativeJunctionProjection93 projection)
    {
        if(NativeEffectiveHashes93 is not null)throw new InvalidOperationException("Native name generation already adopted.");
        var result=new NativeMapNameSource();
        foreach(var pair in _tracks)result._tracks.Add(pair.Key,pair.Value);
        foreach(var pair in _actors)result._actors.Add(pair.Key,pair.Value);
        foreach(var pair in _records)result._records.Add(pair.Key,pair.Value);
        foreach(var row in projection.Current)
        {
            // This is the serialized native name/fallback identity, NOT an
            // allocated ScriptObject/MapObject/permission identity.
            var record=new NativeMapNameRecord("",row.Actor.Id,NativeMapNameFamily.Junction,0);
            if(!result._actors.TryAdd(row.ActorKey,record))throw new InvalidDataException("Added native junction actor alias already exists.");
            var a=row.Actor;string kuid=$"{unchecked((int)a.Asset.PackedUser)}:{a.Asset.Content}";
            if(!result._tracks.TryAdd(new(kuid,a.Handle,unchecked((int)a.DistanceBits)),record))throw new InvalidDataException("Added native junction track-coordinate name alias already exists.");
        }
        result.SourceHashes=SourceHashes;result.NativeEffectiveHashes93=projection.EffectiveHashes;return result;
    }
}
