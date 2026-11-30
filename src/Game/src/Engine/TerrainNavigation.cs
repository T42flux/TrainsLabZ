using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Pick the nearest terrain triangle, then move a terrain-bound
/// navigation target while preserving camera heading and height above it.</summary>
internal sealed class TerrainNavigation
{
    private readonly TerrainData _terrain;
    private readonly (int Start,int Count,Vector3 Min,Vector3 Max)[] _bounds;
    private readonly record struct Triangle83(int Ordinal,Vector3 A,Vector3 Ab,Vector3 Ac,Vector3 Min,Vector3 Max);
    private readonly record struct Node83(Vector3 Min,Vector3 Max,int Start,int Count,int Left,int Right);
    private readonly Triangle83[] _triangles83;
    private readonly int[] _triangleOrder83,_sectionRoots83;
    private readonly Node83[] _nodes83;
    public TerrainNavigation(TerrainData terrain)
    {
        _terrain=terrain;
        _bounds=terrain.Sections.Select((s,i)=>
        {
            Vector3 min=new(float.PositiveInfinity),max=new(float.NegativeInfinity);
            for(int v=s.VertexStart;v<s.VertexStart+s.VertexCount;v++)
            { Vector3 p=Vertex(v);min=Vector3.ComponentMin(min,p);max=Vector3.ComponentMax(max,p); }
            int end=i+1<terrain.Sections.Count?terrain.Sections[i+1].IndexStart:terrain.Indices.Length;
            return (s.IndexStart,end-s.IndexStart,min,max);
        }).ToArray();
        // The scene's terrain mesh is immutable for this navigation owner's
        // lifetime, just like the existing section bounds. A new scene builds
        // a new owner. Cache exact source edge differences, never fitted heights.
        var triangles=new List<Triangle83>();var nodes=new List<Node83>();
        var ranges=new List<(int Start,int Count)>();
        foreach(var section in _bounds)
        {
            int start=triangles.Count;
            for(int i=section.Start;i+2<section.Start+section.Count;i+=3)
            {
                Vector3 a=Vertex((int)terrain.Indices[i]),b=Vertex((int)terrain.Indices[i+1]),c=Vertex((int)terrain.Indices[i+2]);
                triangles.Add(new(triangles.Count,a,b-a,c-a,Vector3.ComponentMin(a,Vector3.ComponentMin(b,c)),Vector3.ComponentMax(a,Vector3.ComponentMax(b,c))));
            }
            ranges.Add((start,triangles.Count-start));
        }
        _triangles83=triangles.ToArray();_triangleOrder83=Enumerable.Range(0,triangles.Count).ToArray();
        int Build(int start,int count)
        {
            if(count==0)return -1;
            Vector3 min=new(float.PositiveInfinity),max=new(float.NegativeInfinity);
            for(int i=start;i<start+count;i++){var t=_triangles83[_triangleOrder83[i]];min=Vector3.ComponentMin(min,t.Min);max=Vector3.ComponentMax(max,t.Max);}
            int index=nodes.Count;nodes.Add(default);
            if(count<=12){nodes[index]=new(min,max,start,count,-1,-1);return index;}
            Vector3 span=max-min;int axis=span.X>=span.Y&&span.X>=span.Z?0:span.Y>=span.Z?1:2;
            Array.Sort(_triangleOrder83,start,count,Comparer<int>.Create((a,b)=>
            {
                var x=_triangles83[a];var y=_triangles83[b];
                int order=(x.Min[axis]+x.Max[axis]).CompareTo(y.Min[axis]+y.Max[axis]);
                return order!=0?order:a.CompareTo(b);
            }));
            int half=count/2,left=Build(start,half),right=Build(start+half,count-half);
            nodes[index]=new(min,max,start,count,left,right);return index;
        }
        _sectionRoots83=ranges.Select(range=>Build(range.Start,range.Count)).ToArray();_nodes83=nodes.ToArray();
    }
    private Vector3 Vertex(int v)
    { int p=v*TerrainData.VertexStrideFloats;return new(_terrain.Vertices[p],_terrain.Vertices[p+1],_terrain.Vertices[p+2]); }
    internal static bool UsesDragButton(bool right,bool swap) => right!=swap;
    public bool Pick(Vector3 origin,Vector3 direction,float far,out Vector3 hit)
    {
        // Preserve legacy exceptional floating inputs without asking a spatial
        // partition to order NaNs/infinities. Ordinary finite picks use the BVH.
        if(!float.IsFinite(origin.X)||!float.IsFinite(origin.Y)||!float.IsFinite(origin.Z)||
            !float.IsFinite(direction.X)||!float.IsFinite(direction.Y)||!float.IsFinite(direction.Z)||!float.IsFinite(far))
            return PickBruteForce83(origin,direction,far,out hit);
        hit=default;if(direction.LengthSquared<1e-8f)return false;
        direction=Vector3.Normalize(direction);float nearest=far;int chosen=int.MaxValue;bool found=false;
        bool Intersects(Vector3 min,Vector3 max,bool conservative)
        {
            // A loose child box is only a rejection accelerator. The original
            // exact section box still gates every section, and original binary32
            // triangle math alone decides hits. Padding never changes height.
            if(conservative){min-=new Vector3(.001f);max+=new Vector3(.001f);}
            float low=0,high=nearest;
            for(int axis=0;axis<3&&high>=low;axis++)
            {
                if(MathF.Abs(direction[axis])<1e-7f){if(origin[axis]<min[axis]||origin[axis]>max[axis])high=-1;}
                else{float a=(min[axis]-origin[axis])/direction[axis],b=(max[axis]-origin[axis])/direction[axis];low=Math.Max(low,Math.Min(a,b));high=Math.Min(high,Math.Max(a,b));}
            }
            return !(high<low);
        }
        void Visit(int index)
        {
            if(index<0)return;var node=_nodes83[index];if(!Intersects(node.Min,node.Max,true))return;
            if(node.Left>=0){Visit(node.Left);Visit(node.Right);return;}
            for(int i=node.Start;i<node.Start+node.Count;i++)
            {
                var t=_triangles83[_triangleOrder83[i]];
                Vector3 p=Vector3.Cross(direction,t.Ac);float determinant=Vector3.Dot(t.Ab,p);
                if(MathF.Abs(determinant)<1e-7f)continue;
                float inverse=1/determinant;Vector3 offset=origin-t.A;
                float u=Vector3.Dot(offset,p)*inverse;if(u<0||u>1)continue;
                Vector3 q=Vector3.Cross(offset,t.Ab);float v=Vector3.Dot(direction,q)*inverse;if(v<0||u+v>1)continue;
                float distance=Vector3.Dot(t.Ac,q)*inverse;
                if(distance<0||distance>nearest||distance==nearest&&(!found||t.Ordinal>=chosen))continue;
                nearest=distance;chosen=t.Ordinal;found=true;
            }
        }
        for(int s=0;s<_bounds.Length;s++)
            if(Intersects(_bounds[s].Min,_bounds[s].Max,false))Visit(_sectionRoots83[s]);
        if(found)hit=origin+direction*nearest;return found;
    }
    // Retained exact pre-index picker for differential acceptance, not a
    // second surface/height implementation or an alternate gameplay mode.
    internal bool PickBruteForce83(Vector3 origin,Vector3 direction,float far,out Vector3 hit)
    {
        hit=default;if(direction.LengthSquared<1e-8f)return false;
        direction=Vector3.Normalize(direction);float nearest=far;bool found=false;
        foreach(var bound in _bounds)
        {
            float low=0,high=nearest;
            for(int axis=0;axis<3 && high>=low;axis++)
            {
                if(MathF.Abs(direction[axis])<1e-7f)
                { if(origin[axis]<bound.Min[axis] || origin[axis]>bound.Max[axis])high=-1; }
                else
                {
                    float a=(bound.Min[axis]-origin[axis])/direction[axis],b=(bound.Max[axis]-origin[axis])/direction[axis];
                    low=Math.Max(low,Math.Min(a,b));high=Math.Min(high,Math.Max(a,b));
                }
            }
            if(high<low)continue;
            for(int i=bound.Start;i+2<bound.Start+bound.Count;i+=3)
            {
                Vector3 a=Vertex((int)_terrain.Indices[i]),b=Vertex((int)_terrain.Indices[i+1]),c=Vertex((int)_terrain.Indices[i+2]);
                Vector3 ab=b-a,ac=c-a,p=Vector3.Cross(direction,ac);float determinant=Vector3.Dot(ab,p);
                if(MathF.Abs(determinant)<1e-7f)continue;
                float inverse=1/determinant;Vector3 offset=origin-a;
                float u=Vector3.Dot(offset,p)*inverse;if(u<0 || u>1)continue;
                Vector3 q=Vector3.Cross(offset,ab);float v=Vector3.Dot(direction,q)*inverse;if(v<0 || u+v>1)continue;
                float distance=Vector3.Dot(ac,q)*inverse;
                if(distance<0 || distance>=nearest)continue;
                nearest=distance;found=true;
            }
        }
        if(found)hit=origin+direction*nearest;
        return found;
    }
    public Vector3 SurfacePoint(Vector3 p,float lift=.15f)
        =>new(p.X,(_terrain.SampleSurfaceHeight(p.X,p.Z)??p.Y)+lift,p.Z);
    public void MoveToward(Camera camera,Vector3 target,float seconds)
    {
        if(!float.IsFinite(seconds) || seconds<=0 || _terrain.SampleSurfaceHeight(target.X,target.Z) is null)return;
        Vector3 direction=new(target.X-camera.Position.X,0,target.Z-camera.Position.Z);
        float distance=direction.Length;
        if(distance<.001f)return;
        // A held pointer selects a world destination, not a mouse-delta pan.
        // Keep pitch and clearance, but turn horizontally toward that section.
        float desired=MathF.Atan2(direction.Z,direction.X);
        float difference=MathF.Atan2(MathF.Sin(desired-camera.Yaw),MathF.Cos(desired-camera.Yaw));
        float dt=Math.Min(seconds,.1f);
        camera.Yaw+=difference*(1-MathF.Exp(-6*dt));
        Vector3 next=camera.Position+direction*(Math.Min(distance,camera.MoveSpeed*dt)/distance);
        float? oldGround=_terrain.SampleSurfaceHeight(camera.Position.X,camera.Position.Z);
        if(_terrain.SampleSurfaceHeight(next.X,next.Z) is float floor)
            next.Y=oldGround is float previous?floor+Math.Max(1,camera.Position.Y-previous):Math.Max(next.Y,floor+1);
        camera.Position=next;
    }
    public void Pan(Camera camera,ref Vector3 target,float dx,float dy,float scale)
    {
        Vector3 delta=(-camera.Right*dx+new Vector3(MathF.Cos(camera.Yaw),0,MathF.Sin(camera.Yaw))*dy)*scale;
        Vector3 next=target+delta;
        float? height=_terrain.SampleSurfaceHeight(next.X,next.Z);
        // A drag must not invent a ground plane outside the loaded route.
        if(height is null)return;
        next.Y=height.Value;delta.Y=next.Y-target.Y;
        target=next;camera.Move(delta);
        if(_terrain.SampleSurfaceHeight(camera.Position.X,camera.Position.Z) is float floor && camera.Position.Y<floor+1)
            camera.Position=new(camera.Position.X,floor+1,camera.Position.Z);
    }
}
