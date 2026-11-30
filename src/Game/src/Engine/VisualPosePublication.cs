using System.Collections;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

internal interface IDeferredDrawBounds
{
    (Vector3 Min,Vector3 Max) ResolveBounds();
}

/// <summary>Scene-owned, versioned current-frame local-pose/actor publication. GPU drawing need not build CPU
/// world arrays/bounds; picking, inspection and fallback still obtain exact old
/// CPU arithmetic on demand. No animation clock or gameplay callback is deferred.</summary>
internal sealed class VisualPosePublication : IDeferredDrawBounds
{
    internal IReadOnlyList<Matrix4> Local;
    internal Matrix4 Parent,Primary;
    internal Vector3 Min,Max;
    internal long Revision931 {get;private set;}
    internal readonly IReadOnlyList<Matrix4> Worlds;
    internal readonly IReadOnlyList<NativeVehicleRenderInstance> Render;
    private volatile Matrix4[]? _cpuWorlds;
    private bool _worldsReady931;
    private volatile bool _boundsReady;
    private Vector3 _minimum,_maximum;
    internal VisualPosePublication(IReadOnlyList<Matrix4> local,Matrix4 parent,Vector3 min,Vector3 max)
    {
        Local=local;Parent=parent;Min=min;Max=max;Primary=local[0]*parent;
        Worlds=new WorldList(this);Render=new RenderList(this);
        Revision931=1;
    }
    // Called only at the scene publication boundary, never while renderer jobs
    // consume this frame. GPU consumers include the revision, not reference alone.
    internal void Update931(IReadOnlyList<Matrix4> local,Matrix4 parent,Vector3 min,Vector3 max)
    {
        if(ReferenceEquals(Local,local)&&Parent==parent&&Min==min&&Max==max)return;
        Local=local;Parent=parent;Min=min;Max=max;Primary=local[0]*parent;
        _worldsReady931=false;_boundsReady=false;Revision931++;
    }
    private Matrix4 World(int index)
    {
        var local=Local[index]; // Retain the ordinary readonly collection's bounds refusal.
        return _worldsReady931&&_cpuWorlds is {} ready?ready[index]:index==0?Primary:local*Parent;
    }
    public (Vector3 Min,Vector3 Max) ResolveBounds()
    {
        if(_boundsReady)return(_minimum,_maximum);
        var worlds=_cpuWorlds;
        if(!_worldsReady931)
        {
            if(worlds is null||worlds.Length!=Local.Count)worlds=new Matrix4[Local.Count];
            for(int i=0;i<worlds.Length;i++)worlds[i]=i==0?Primary:Local[i]*Parent;
            _cpuWorlds=worlds;
            _worldsReady931=true;
        }
        Vector3 lo=new(float.PositiveInfinity),hi=new(float.NegativeInfinity);
        foreach(var world in worlds!)
        {
            var bounds=Scene.TransformAabb(Min,Max,world);
            lo=Vector3.ComponentMin(lo,bounds.Min);hi=Vector3.ComponentMax(hi,bounds.Max);
        }
        _minimum=lo;_maximum=hi;_boundsReady=true;return(lo,hi);
    }
    private sealed class WorldList(VisualPosePublication owner):IReadOnlyList<Matrix4>
    {
        public int Count=>owner.Local.Count;
        public Matrix4 this[int i]=>owner.World(i);
        public IEnumerator<Matrix4> GetEnumerator(){for(int i=0;i<Count;i++)yield return owner.World(i);}
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    }
    private sealed class RenderList(VisualPosePublication owner):IReadOnlyList<NativeVehicleRenderInstance>
    {
        public int Count=>owner.Local.Count;
        public NativeVehicleRenderInstance this[int i]=>new(owner.World(i),1);
        public IEnumerator<NativeVehicleRenderInstance> GetEnumerator(){for(int i=0;i<Count;i++)yield return this[i];}
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    }
}
