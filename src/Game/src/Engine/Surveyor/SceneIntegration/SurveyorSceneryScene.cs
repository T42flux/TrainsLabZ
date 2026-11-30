using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.SceneIntegration;

public sealed record SurveyorSceneHit(SurveyorActorKey Actor,int PlacementIndex,int Triangle,float Distance,Vector3 Position,Vector3 Normal);

/// <summary>Real SceneryBatch/mesh consumer, without GL calls. Original actor ID
/// maps to every admitted day/night/animated mesh occurrence. Root must register
/// actual Scene-built slots, then seal. This never constructs a dummy World.</summary>
public sealed class SurveyorSceneryScene
{
    private int _thread=Environment.CurrentManagedThreadId;
    private bool _publicationAdopted;
    private readonly SurveyorSceneBindings _bindings;
    private sealed class Instance
    {
        internal required int Placement,Slot;
        internal required SceneryBatch Batch;
        internal required MeshData Mesh;
        internal Matrix4 BaseModel;
    }
    private sealed class ActorState
    {
        internal required SurveyorSceneActorBinding Binding;
        internal required SurveyorNativeActor Pose;
        internal byte Flags;
        internal Matrix4 Delta=Matrix4.Identity;
        internal readonly List<Instance> Instances=new();
    }
    private readonly Dictionary<SurveyorActorKey,ActorState> _actors=new();
    private readonly Dictionary<(SceneryBatch,int),ActorState> _slots=new();
    private readonly HashSet<int> _registered=new();
    private bool _sealed;
    public long Revision {get;private set;}
    public int BoundPlacements=>_registered.Count;
    public string OriginalObsSha256=>_bindings.ObsSha256;
    public string OriginalMappingSha256=>_bindings.MappingSha256;
    public SurveyorSceneryScene(SurveyorSceneBindings bindings,IEnumerable<SurveyorActorKey>? explicitEditScope=null)
    {
        _bindings=bindings;
        var scope=explicitEditScope?.ToHashSet();
        foreach(var a in bindings.Actors)if(scope is null||scope.Contains(a.Key))_actors.Add(a.Key,new(){Binding=a,Pose=a.Actor});
        if(scope is not null&&scope.Any(k=>!_actors.ContainsKey(k)))throw new InvalidDataException("Requested original actor scope is not admitted.");
    }
    private void Owner()
    {if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Surveyor scene consumer requires its owning scene thread.");}
    private void Ready(){Owner();if(!_sealed)throw new InvalidOperationException("Source actor mesh bindings are incomplete.");}
    public bool RegisterPlacement(int placement,SceneryBatch batch,int slot,MeshData mesh,byte originalLayerFlags)
    {
        Owner();if(_sealed)throw new InvalidOperationException("Bindings are sealed.");
        if(!_bindings.TryActor(placement,out var key)||!_actors.ContainsKey(key))return false;
        if(_registered.Contains(placement)||slot<0||slot>=batch.Count||batch.WorldMin.Length!=batch.Count||batch.WorldMax.Length!=batch.Count||_slots.ContainsKey((batch,slot)))throw new InvalidDataException("Duplicate/stale scenery instance binding.");
        if(mesh.Vertices.Length%MeshData.VertexStrideFloats!=0||mesh.Indices.Length%3!=0||mesh.Indices.Any(i=>i>=mesh.Vertices.Length/MeshData.VertexStrideFloats)||!SurveyorWorldRay.Finite(mesh.AabbMin)||!SurveyorWorldRay.Finite(mesh.AabbMax))throw new InvalidDataException("Invalid source mesh geometry/bounds.");
        if(!Finite(batch.Models[slot]))throw new InvalidDataException("Non-finite Scene instance model.");
        _=Matrix4.Invert(batch.Models[slot]);
        var actor=_actors[key];
        if(actor.Instances.Count>0&&actor.Flags!=originalLayerFlags)throw new InvalidDataException("One source actor is bound with inconsistent layer flags.");
        actor.Flags=originalLayerFlags;actor.Instances.Add(new(){Placement=placement,Batch=batch,Slot=slot,Mesh=mesh,BaseModel=batch.Models[slot]});_slots.Add((batch,slot),actor);_registered.Add(placement);return true;
    }
    public void SealBindings()
    {
        Owner();var missing=_actors.Values.SelectMany(a=>a.Binding.PlacementIndices.Where(p=>!_registered.Contains(p))).ToArray();
        if(missing.Length>0)throw new InvalidDataException("Missing original actor mesh occurrences: "+string.Join(",",missing));
        _sealed=true;
    }
    /// <summary>Explicit one-time completed-loader -> desktop owning-thread
    /// handoff. Root MUST await construction before this call. No implicit
    /// per-frame thread adoption or GL/context ownership claim is made.</summary>
    public void AdoptForDesktopPublication()
    {
        if(!_sealed||Revision!=0||_publicationAdopted)throw new InvalidOperationException("Only an unmodified completed loader may transfer this scene consumer once.");
        _thread=Environment.CurrentManagedThreadId;_publicationAdopted=true;
    }
    public bool RegisterPlacement(int placement,SceneryBatch batch,int slot,MeshData mesh,Func<byte,byte> effectiveOriginalLayerFlags)
    {
        Owner();if(!_bindings.TryActor(placement,out var key)||!_actors.TryGetValue(key,out var actor))return false;
        return RegisterPlacement(placement,batch,slot,mesh,effectiveOriginalLayerFlags(actor.Binding.Actor.Layer));
    }
    public bool IsVisible(SceneryBatch batch,int slot)
    {Ready();return !_slots.TryGetValue((batch,slot),out var actor)||(actor.Flags&4)==0;}
    public bool HasHidden(SceneryBatch batch)
    {Ready();return _slots.Any(p=>ReferenceEquals(p.Key.Item1,batch)&&(p.Value.Flags&4)!=0);}
    public bool Contains(SurveyorActorKey key)=>_actors.ContainsKey(key);
    public Matrix4 ApplyAnimatedPose(SceneryBatch batch,int slot,Matrix4 originalAnimationModel)
    {
        Owner();if(!_slots.TryGetValue((batch,slot),out var actor))return originalAnimationModel;
        if(!Finite(originalAnimationModel))throw new InvalidDataException("Non-finite source animation model.");
        var instance=actor.Instances.Single(i=>ReferenceEquals(i.Batch,batch)&&i.Slot==slot);instance.BaseModel=originalAnimationModel;Revision++;
        return originalAnimationModel*actor.Delta;
    }
    private static Vector3 World(SurveyorNativeCoordinate p)=>new((float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y));
    private static bool Finite(Matrix4 m)=>Enumerable.Range(0,4).All(r=>Enumerable.Range(0,4).All(c=>float.IsFinite(m[r,c])));
    private static Matrix4 Delta(SurveyorNativeActor baseline,SurveyorNativeActor pose)
    {
        if(pose.Id!=baseline.Id||pose.Tag!=baseline.Tag||pose.Asset!=baseline.Asset||pose.Rotation1Bits!=baseline.Rotation1Bits||pose.Rotation2Bits!=baseline.Rotation2Bits)throw new InvalidDataException("Source actor class/resource/pitch-roll identity changed; this scenery consumer only publishes admitted pose/layer edits.");
        var a=World(baseline.Position);var b=World(pose.Position);float oldYaw=BitConverter.UInt32BitsToSingle(baseline.YawBits),yaw=BitConverter.UInt32BitsToSingle(pose.YawBits);
        if(!SurveyorWorldRay.Finite(a)||!SurveyorWorldRay.Finite(b)||!float.IsFinite(oldYaw)||!float.IsFinite(yaw))throw new InvalidDataException("Non-finite original actor pose.");
        if(pose.YawBits!=baseline.YawBits&&(baseline.Rotation1Bits!=0||baseline.Rotation2Bits!=0))throw new NotSupportedException("Nonzero original pitch/roll rotation order needs its actual source consumer, not a guessed Euler transform.");
        if(pose.Position==baseline.Position&&pose.YawBits==baseline.YawBits)return Matrix4.Identity;
        // Original exporter: native XYZ -> GL(X,Z,-Y); original raw yaw is
        // RADIANS (build_v2_assets.py converts it to placement degrees).
        return Matrix4.CreateTranslation(-a)*Matrix4.CreateRotationY(yaw-oldYaw)*Matrix4.CreateTranslation(b);
    }
    private static (Vector3 Min,Vector3 Max) Bounds(MeshData mesh,Matrix4 model)
    {
        Vector3 min=new(float.PositiveInfinity),max=new(float.NegativeInfinity);
        for(int n=0;n<8;n++)
        {var p=new Vector3((n&1)==0?mesh.AabbMin.X:mesh.AabbMax.X,(n&2)==0?mesh.AabbMin.Y:mesh.AabbMax.Y,(n&4)==0?mesh.AabbMin.Z:mesh.AabbMax.Z);p=Vector3.TransformPosition(p,model);min=Vector3.ComponentMin(min,p);max=Vector3.ComponentMax(max,p);}
        return (min,max);
    }
    public sealed class Update
    {
        private readonly SurveyorSceneryScene _owner;
        private readonly long _revision;
        private readonly List<(ActorState Actor,SurveyorNativeActor Pose,byte Flags,Matrix4 Delta)> _actors=new();
        private readonly List<(Instance Instance,Matrix4 Before,Matrix4 Model,Vector3 BeforeMin,Vector3 BeforeMax,Vector3 Min,Vector3 Max)> _rows=new();
        private bool _done;
        internal Update(SurveyorSceneryScene owner,IEnumerable<(SurveyorActorKey Key,SurveyorNativeActor Pose,byte Flags)> poses)
        {
            _owner=owner;_revision=owner.Revision;var seen=new HashSet<SurveyorActorKey>();
            foreach(var (key,pose,flags) in poses)
            {
                if(!seen.Add(key)||!owner._actors.TryGetValue(key,out var actor))throw new InvalidDataException("Missing/duplicate admitted original actor binding.");
                Matrix4 delta=Delta(actor.Binding.Actor,pose);_actors.Add((actor,pose,flags,delta));
                foreach(var row in actor.Instances)
                {
                    Matrix4 model=delta==Matrix4.Identity?row.BaseModel:row.BaseModel*delta;if(!Finite(model))throw new InvalidDataException("Non-finite scene edit transform.");_=Matrix4.Invert(model);
                    var bounds=Bounds(row.Mesh,model);if(!SurveyorWorldRay.Finite(bounds.Min)||!SurveyorWorldRay.Finite(bounds.Max))throw new InvalidDataException("Non-finite scene edit bounds.");
                    _rows.Add((row,row.Batch.Models[row.Slot],model,row.Batch.WorldMin[row.Slot],row.Batch.WorldMax[row.Slot],bounds.Min,bounds.Max));
                }
            }
        }
        public void Commit()
        {
            _owner.Ready();if(_done||_owner.Revision!=_revision)throw new InvalidOperationException("Stale/already consumed scene edit.");
            foreach(var r in _rows)if(r.Instance.Batch.Models[r.Instance.Slot]!=r.Before||r.Instance.Batch.WorldMin[r.Instance.Slot]!=r.BeforeMin||r.Instance.Batch.WorldMax[r.Instance.Slot]!=r.BeforeMax)throw new InvalidOperationException("Scene instance changed after edit staging.");
            // All transform/resource/bounds checks happen before the first write.
            foreach(var r in _rows){r.Instance.Batch.Models[r.Instance.Slot]=r.Model;r.Instance.Batch.WorldMin[r.Instance.Slot]=r.Min;r.Instance.Batch.WorldMax[r.Instance.Slot]=r.Max;}
            foreach(var a in _actors){a.Actor.Pose=a.Pose;a.Actor.Flags=a.Flags;a.Actor.Delta=a.Delta;}
            _owner.Revision++;_done=true;
        }
    }
    public Update Stage(IEnumerable<(SurveyorActorKey Key,SurveyorNativeActor Pose,byte Flags)> poses)
    {Ready();return new(this,poses);}
    public SurveyorSceneHit? Pick(SurveyorWorldRay input,bool includeLocked=true,float maxDistance=100000)
    {
        Ready();var ray=input.Normalized();SurveyorSceneHit? best=null;
        foreach(var entry in _actors.OrderBy(p=>p.Key.Session).ThenBy(p=>p.Key.Id))
        {
            var actor=entry.Value;if((actor.Flags&4)!=0||(!includeLocked&&(actor.Flags&2)!=0))continue;
            foreach(var row in actor.Instances.OrderBy(i=>i.Placement))
            {
                if(!Aabb(ray,row.Batch.WorldMin[row.Slot],row.Batch.WorldMax[row.Slot],best?.Distance??maxDistance))continue;
                var model=row.Batch.Models[row.Slot];var inverse=Matrix4.Invert(model);
                var origin=Vector3.TransformPosition(ray.Origin,inverse);var direction=Vector3.TransformVector(ray.Direction,inverse);
                Vector3 P(uint vertex){int p=checked((int)vertex*MeshData.VertexStrideFloats);return new(row.Mesh.Vertices[p],row.Mesh.Vertices[p+1],row.Mesh.Vertices[p+2]);}
                for(int i=0;i<row.Mesh.Indices.Length;i+=3)
                {
                    var a=P(row.Mesh.Indices[i]);var b=P(row.Mesh.Indices[i+1]);var c=P(row.Mesh.Indices[i+2]);float? t=Triangle(origin,direction,a,b,c);
                    if(t is not {} distance||distance>maxDistance||(best is not null&&distance>=best.Distance))continue;
                    var wa=Vector3.TransformPosition(a,model);var wb=Vector3.TransformPosition(b,model);var wc=Vector3.TransformPosition(c,model);var cross=Vector3.Cross(wb-wa,wc-wa);
                    if(cross.LengthSquared<1e-12f)continue;best=new(entry.Key,row.Placement,i/3,distance,ray.Origin+ray.Direction*distance,Vector3.Normalize(cross));
                }
            }
        }
        return best;
    }
    private static bool Aabb(SurveyorWorldRay ray,Vector3 min,Vector3 max,float limit)
    {
        float enter=0,exit=limit;
        for(int axis=0;axis<3;axis++)
        {
            float o=ray.Origin[axis],d=ray.Direction[axis];if(MathF.Abs(d)<1e-12f){if(o<min[axis]||o>max[axis])return false;continue;}
            float a=(min[axis]-o)/d,b=(max[axis]-o)/d;if(a>b)(a,b)=(b,a);enter=MathF.Max(enter,a);exit=MathF.Min(exit,b);if(enter>exit)return false;
        }
        return true;
    }
    private static float? Triangle(Vector3 origin,Vector3 direction,Vector3 a,Vector3 b,Vector3 c)
    {
        var ab=b-a;var ac=c-a;var cross=Vector3.Cross(direction,ac);float determinant=Vector3.Dot(ab,cross);if(MathF.Abs(determinant)<1e-9f)return null;
        float inverse=1/determinant;var offset=origin-a;float u=Vector3.Dot(offset,cross)*inverse;if(u<0||u>1)return null;
        var q=Vector3.Cross(offset,ab);float v=Vector3.Dot(direction,q)*inverse;if(v<0||u+v>1)return null;float distance=Vector3.Dot(ac,q)*inverse;return distance>=0?distance:null;
    }
}
