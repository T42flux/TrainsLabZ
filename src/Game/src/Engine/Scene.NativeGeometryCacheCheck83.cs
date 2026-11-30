using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    public sealed record GeometryCacheComparison83(int Actors,int Parts,int Mismatches,string[] Differences,
        long HitsBefore,long HitsAfter,long RebuildsBefore,long RebuildsAfter);
    private sealed record PartGeometryCheck83(Matrix4 Model,Matrix4 Bone,Vector3 Min,Vector3 Max,bool Hidden);

    /// <summary>Diagnostic only: compare the current cached publication with a
    /// fresh track/bogie walk at the same actual world state. This exercises the
    /// ordinary renderer consumers, including current animation bones and bounds.</summary>
    internal GeometryCacheComparison83 CompareNativeGeometryCache83()
    {
        if(nativePartBatch83)throw new InvalidOperationException("Complete the native publication batch before comparing geometry.");
        long hits=NativeActorGeometryCacheHits83,rebuilds=NativeActorGeometryRebuilds83;
        var differences=new List<string>();int actors=0,parts=0;
        foreach(var entry in _nativeActorGeometry83.ToArray())
        {
            var id=entry.Key;var key=entry.Value.Key;
            if((uint)id.Consist>=(uint)Consists.Count)continue;
            var consist=Consists[id.Consist];
            if((uint)id.Vehicle>=(uint)consist.VehicleCount)continue;
            int start=consist.VehiclePartStarts[id.Vehicle],count=consist.VehiclePartCounts[id.Vehicle];
            bool visible=_nativeActors.TryGetValue(id,out var actor)&&actor.Admission.RequestMask!=0;
            void Publish()=>PublishNativeActor(id.Consist,id.Vehicle,key.Body,key.Orientation,key.RailOrientation,key.Pose,visible);
            PartGeometryCheck83[] Snapshot()=>consist.Parts.Skip(start).Take(count)
                .Select(p=>new PartGeometryCheck83(p.Model,p.BoneMatrix,p.WorldMin,p.WorldMax,p.Hidden)).ToArray();
            Publish();var cached=Snapshot();var cachedFrame=_nativeActorGeometry83[id].Frame;
            var cachedBogies=_nativeActorGeometry83[id].Bogies.ToArray();
            _nativeActorGeometry83.Remove(id);
            Publish();var fresh=Snapshot();var freshFrame=_nativeActorGeometry83[id].Frame;
            actors++;parts+=count;
            if(cachedFrame!=freshFrame)differences.Add($"actor {id.Consist}:{id.Vehicle} body frame");
            for(int part=0;part<count;part++)
            {
                if(cachedBogies[part]!=_nativeActorGeometry83[id].Bogies[part])
                    differences.Add($"actor {id.Consist}:{id.Vehicle} bogie {part}");
                if(cached[part]!=fresh[part])differences.Add($"actor {id.Consist}:{id.Vehicle} part {part}");
            }
        }
        return new(actors,parts,differences.Count,differences.Take(32).ToArray(),hits,NativeActorGeometryCacheHits83,
            rebuilds,NativeActorGeometryRebuilds83);
    }
}
