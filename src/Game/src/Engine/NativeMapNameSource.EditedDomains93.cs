namespace TrainzLab.Engine;

public sealed partial class NativeMapNameSource
{
    public IReadOnlyDictionary<string,string>? NativeDomainHashes93 {get;private set;}
    public NativeMapNameSource WithEditedDomains93(NativeDomainBundle93 source,NativeObsSceneProjection93 projection)
    {
        var result=new NativeMapNameSource();var names=new Dictionary<NativeDomainKey93,NativeMapNameRecord>();
        foreach(var actor in source.Obs.Actors.Values)
        {
            var family=actor.Tag==0x6a6e4f62?NativeMapNameFamily.Junction:actor.Tag is 0x73674f62 or 0x74734f32?NativeMapNameFamily.Trackside:actor.Tag==0x74744f62?NativeMapNameFamily.Turntable:NativeMapNameFamily.Generic;
            string kuid=NativeDomainBytes93.Kuid(actor.Resource);ulong flags=kuid=="-1:6131"?0x10000UL:kuid=="-1:6132"?0x4000UL:0;
            var name=new NativeMapNameRecord(actor.Name,actor.Key.Id,family,flags);names.Add(actor.Key,name);
            if(actor.Key.Member=="route/mapfile.obs")result._records.Add(actor.Key.Id,name);
            result._actors.Add("route:native:"+(actor.Key.Member.StartsWith("session/",StringComparison.Ordinal)?"session:":"route:")+actor.Key.Id,name);
#if TRAINZLAB_SURVEYOR_90S1
            if (actor.Tag == DriverIndustryRuntimeSource98.Tag && !source.Obs.TryOriginalLayerMergeActor98(actor, out _))
                result._actors.Add(DriverIndustryRuntimeSource98.MapKey(actor.Key),name);
#endif
        }
        // Preserve aliases not produced by placed OBS (topology/rule targets),
        // then replace exact source occurrence aliases from effective metadata.
        foreach(var pair in _actors)
        {
            // The legacy empty-crossing fallback has identity0, not a native
            // Actor0 join. Only a proven effective alias may retain that key.
            if(pair.Value.Identity==0&&pair.Value.Family==NativeMapNameFamily.Generic&&!projection.ActorAliases.ContainsKey(pair.Key))continue;
            var originalKey=new NativeDomainKey93("route/mapfile.obs",pair.Value.Identity);
            if (source.Obs.OriginalActors.ContainsKey(originalKey))
            {
                bool hasName = names.TryGetValue(originalKey, out var currentName);
                if (!hasName)
                {
                    var profileKey = new NativeDomainKey93("session/profile.obs", originalKey.Id);
                    if (source.Obs.Actors.TryGetValue(profileKey, out var actor) &&
                        source.Obs.TryOriginalLayerMergeActor98(actor, out var original) && original.Key == originalKey)
                        hasName = names.TryGetValue(profileKey, out currentName);
                }
                if (hasName) result._actors.TryAdd(pair.Key,currentName);
            }
            else result._actors.TryAdd(pair.Key,pair.Value);
        }
        foreach(var pair in projection.ActorAliases)result._actors[pair.Key]=names[pair.Value];
        // Retired route aliases were excluded above by their bank-qualified
        // source key. Never erase a surviving session alias by numeric ID alone.
        var grouped=projection.Actors.Values.Where(p=>p.ResolvedCoordinate is{Edge:>=0}).GroupBy(p=>new TrackKey(NativeDomainBytes93.Kuid(p.Actor.Resource),(uint)p.ResolvedCoordinate!.Value.Edge,BitConverter.SingleToInt32Bits(p.ResolvedCoordinate.Value.Distance)));
        foreach(var group in grouped)
        {
            var values=group.Select(p=>names[p.Actor.Key]).Distinct().ToArray();
            // Ambiguous coordinates have no unique Track-name answer; every
            // exact Actor alias still retains its own authored name/identity.
            if(values.Length==1)result._tracks.Add(group.Key,values[0]);
        }
        result.SourceHashes=SourceHashes;result.NativeDomainHashes93=projection.DocumentHashes;return result;
    }
}
