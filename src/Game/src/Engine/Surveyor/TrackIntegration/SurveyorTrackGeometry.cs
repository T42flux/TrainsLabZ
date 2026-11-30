using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.TrackIntegration;

public sealed record SurveyorTrackCurveInput(string SourceTrkSha256,NativePortCurveState State,bool PreservesCurve,Func<Vector3,float>? ActualTerrainProjector);
public sealed record SurveyorTrackMeshPacket(uint Handle,int Material,float[] Vertices,uint[] Indices,Vector3 Min,Vector3 Max);
public sealed record SurveyorTrackSnapshot(string SourceTrkSha256,AuthoredRouteData Authored,IReadOnlyDictionary<uint,sbyte> Branches,
    IReadOnlyDictionary<uint,Vector3> KnotWorld,IReadOnlyList<SurveyorTrackMeshPacket> Meshes,IReadOnlyList<uint> Handles,bool RetainsPriorGeometry);
public sealed record SurveyorTrackHit(uint Handle,int Surface,int Triangle,float Distance,Vector3 Position);
public sealed record SurveyorTrackPointHit(uint Knot,float ScreenDistanceSquared,float Depth,Vector3 Position);

/// <summary>Actual original ChunkyTrack profile and production native cubic
/// geometry consumers. Root supplies its real current resource/projection owner
/// factory; no fabricated loaded-shape/reference or coefficient default exists.</summary>
public sealed class SurveyorTrackGeometry
{
    private readonly Func<SurveyorTrackDocument,uint,SurveyorTrackCurveInput> _owners;
    private readonly Func<SurveyorNativeKuid,SourceChunkyTrackProfile?> _profiles;
    private readonly uint[] _handles;
    public SurveyorTrackGeometry(IEnumerable<uint> exactSourceHandles,Func<SurveyorTrackDocument,uint,SurveyorTrackCurveInput> actualCurrentOwners,Func<SurveyorNativeKuid,SourceChunkyTrackProfile?> actualSourceProfile)
    {
        _handles=exactSourceHandles.Distinct().Order().ToArray();if(_handles.Length==0)throw new ArgumentException("Declare actual original source handles, not nearest edges.");
        _owners=actualCurrentOwners??throw new ArgumentNullException(nameof(actualCurrentOwners));_profiles=actualSourceProfile??throw new ArgumentNullException(nameof(actualSourceProfile));
    }
    public bool Covers(uint handle)=>Array.BinarySearch(_handles,handle)>=0;
    public static Vector3 World(SurveyorNativeCoordinate p)=>new((float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y));
    public SurveyorTrackSnapshot Build(SurveyorTrackDocument document,SurveyorTrackSnapshot? retainGeometry=null)
    {
        var source=document.Authored;var points=source.Knots.ToDictionary(k=>k.Key,k=>World(document.Knot(k.Key).Position));
        var branches=source.Knots.Keys.ToDictionary(id=>id,id=>document.Branch(id));
        if(retainGeometry is not null)
        {
            // Original immediate branch receiver/refresh does NOT imply a curve
            // invalidation. Keep the already published geometry generation.
            if(!retainGeometry.Handles.SequenceEqual(_handles)||!retainGeometry.KnotWorld.Keys.ToHashSet().SetEquals(points.Keys)||points.Any(p=>retainGeometry.KnotWorld[p.Key]!=p.Value))throw new InvalidDataException("Cannot retain curve geometry across topology/point changes.");
            return new(document.Sha256,source,branches,points,retainGeometry.Meshes,_handles,true);
        }
        var meshes=new List<SurveyorTrackMeshPacket>();
        foreach(uint handle in _handles)
        {
            if(!source.Links.TryGetValue(handle,out var link)||link.Kind!="tSkt"||source.CompositeParents.ContainsKey(handle))throw new NotSupportedException("Original bridge/composite/moving-deck mesh ownership is separate.");
            var key=document.Links.Single(l=>l.Id==handle).Asset;var profile=_profiles(key)??throw new InvalidDataException("Missing ORIGINAL ChunkyTrack shape/profile/material owner for "+key);
            var input=_owners(document,handle);var state=input.State;
            if(input.SourceTrkSha256!=document.Sha256)throw new InvalidDataException("Actual native curve owner is from a stale/foreign source generation.");
            if(state.Curve is null||!float.IsFinite(state.TraversalLength)||state.TraversalLength<=0)throw new InvalidDataException("Actual native curve owner is not initialized.");
            Vector3 Local(NativeSectorPoint p)=>new(p.Position.X+((short)p.Sector-(short)state.Sector)*720f,p.Position.Y+((short)(p.Sector>>16)-(short)(state.Sector>>16))*720f,p.Position.Z);
            if((state.Curve.Evaluate(0)-Local(source.Knots[link.Start].Point)).Length>.002f||(state.Curve.Evaluate(1)-Local(source.Knots[link.End].Point)).Length>.002f)throw new InvalidDataException("Actual native curve does not terminate at current ORIGINAL source knots.");
            if(!input.PreservesCurve&&input.ActualTerrainProjector is null)throw new InvalidDataException("Actual source terrain projection owner is missing.");
            var geometry=NativeChunkyTrack.Generate(state.Curve,state.TraversalLength,profile.Period,profile.Profile,input.PreservesCurve?null:input.ActualTerrainProjector);
            void Add(NativeChunkyTrack.Surface surface,int material)
            {
                if(material<0)throw new InvalidDataException("Missing actual source material identity.");
                var vertices=(float[])surface.Vertices.Clone();Vector3 min=new(float.PositiveInfinity),max=new(float.NegativeInfinity);
                float east=(short)state.Sector*720f,north=(short)(state.Sector>>16)*720f;
                for(int i=0;i<vertices.Length;i+=8)
                {
                    var v=surface.Vertices;var p=new Vector3((v[i]+geometry.Origin.X)+east,v[i+2]+geometry.Origin.Z,-((v[i+1]+geometry.Origin.Y)+north));
                    if(!SurveyorWorldRay.Finite(p))throw new InvalidDataException("Non-finite source-generated track vertex.");
                    vertices[i]=p.X;vertices[i+1]=p.Y;vertices[i+2]=p.Z;vertices[i+3]=v[i+3];vertices[i+4]=v[i+5];vertices[i+5]=-v[i+4];min=Vector3.ComponentMin(min,p);max=Vector3.ComponentMax(max,p);
                }
                meshes.Add(new(handle,material,vertices,(uint[])surface.Indices.Clone(),min,max));
            }
            Add(geometry.Ballast,profile.BallastMaterialId);Add(geometry.Rails,profile.RailMaterialId);
        }
        return new(document.Sha256,source,branches,points,meshes,_handles,false);
    }
    public static SurveyorTrackHit? PickMesh(SurveyorTrackSnapshot scene,SurveyorWorldRay input,float limit=100000)
    {
        var ray=input.Normalized();SurveyorTrackHit? best=null;
        for(int surface=0;surface<scene.Meshes.Count;surface++)
        {
            var mesh=scene.Meshes[surface];Vector3 P(uint i){int p=checked((int)i*8);return new(mesh.Vertices[p],mesh.Vertices[p+1],mesh.Vertices[p+2]);}
            for(int i=0;i<mesh.Indices.Length;i+=3)
            {
                var a=P(mesh.Indices[i]);var ab=P(mesh.Indices[i+1])-a;var ac=P(mesh.Indices[i+2])-a;var cross=Vector3.Cross(ray.Direction,ac);float det=Vector3.Dot(ab,cross);if(MathF.Abs(det)<1e-9f)continue;
                float inv=1/det;var q=ray.Origin-a;float u=Vector3.Dot(q,cross)*inv;if(u<0||u>1)continue;var v=Vector3.Cross(q,ab);float w=Vector3.Dot(ray.Direction,v)*inv;if(w<0||u+w>1)continue;
                float t=Vector3.Dot(ac,v)*inv;if(t<0||t>limit||(best is not null&&t>=best.Distance))continue;best=new(mesh.Handle,surface,i/3,t,ray.Origin+ray.Direction*t);
            }
        }
        return best;
    }
    /// <summary>Point handles have no arbitrary metre-sized proxy sphere: use
    /// actual camera/viewport projection and a caller's original UI pixel radius.</summary>
    public static SurveyorTrackPointHit? PickPoint(SurveyorTrackSnapshot scene,Camera camera,Vector2 pointer,Vector2 viewport,float originalUiPixelRadius)
    {
        if(viewport.X<=0||viewport.Y<=0||!float.IsFinite(originalUiPixelRadius)||originalUiPixelRadius<=0)throw new ArgumentException("Actual viewport and point-handle UI radius required.");
        var viewProjection=camera.ViewMatrix*camera.ProjectionMatrix(viewport.X/viewport.Y);SurveyorTrackPointHit? best=null;
        foreach(var point in scene.KnotWorld.OrderBy(p=>p.Key))
        {
            var clip=Vector4.TransformRow(new Vector4(point.Value,1),viewProjection);if(clip.W<=0||!float.IsFinite(clip.W)||clip.Z/clip.W< -1||clip.Z/clip.W>1)continue;
            var pixel=new Vector2((clip.X/clip.W+1)*viewport.X*.5f,(1-clip.Y/clip.W)*viewport.Y*.5f);float d=(pixel-pointer).LengthSquared,depth=(point.Value-camera.Position).Length;
            if(d>originalUiPixelRadius*originalUiPixelRadius||best is not null&&(d>best.ScreenDistanceSquared||d==best.ScreenDistanceSquared&&depth>=best.Depth))continue;
            best=new(point.Key,d,depth,point.Value);
        }
        return best;
    }
}
