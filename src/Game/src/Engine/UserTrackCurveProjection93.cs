using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed record UserTrackCurveProjection93(uint Handle,uint Sector,float Length,IReadOnlyList<uint> Words,IReadOnlyList<Vector3> Samples);

/// <summary>Same real resource/sector/port-curve constructors as the already
/// consumed SurveyorSourceGeometry20, without allocating unused render meshes.</summary>
public static class UserTrackCurveBuilder93
{
    public static IReadOnlyDictionary<uint,UserTrackCurveProjection93> Build(SceneAssets actualOriginal,AuthoredRouteData source,AuthoredTerrainData terrain,byte[] raw)
    {
        var resources=new NativeRouteResourceOwner(source);
        var baseline=actualOriginal.SourceBridgeSpecifications??throw new InvalidDataException("Actual original BridgeSpec registry required.");
        // Authenticate original policy inputs against the ORIGINAL source before
        // building either curve set. No registry hash is rewritten for current.
        _=baseline.Bind(actualOriginal.MapId,actualOriginal.AuthoredRoute!);
        var bridges=new Dictionary<uint,NativeSourceBridgeProjection>();
        foreach(var link in source.Links.Values.Where(l=>l.Kind=="rBkt"))
        {
            if(!baseline.Specifications.TryGetValue(link.Kuid,out var spec)||spec.Kind!="bridge")throw new InvalidDataException("Current source bridge has no actual original typed specification.");
            bridges.Add(link.Id,new(spec.Height,true));
        }
        try
        {
            var acquired=NativeRouteResourceAcquisition.Initialize(resources,actualOriginal);if(!acquired.Complete)throw new InvalidDataException("Actual current route resource acquisition is incomplete.");
            var sectors=new NativeRouteSectorOwner(source,terrain);if(!NativeRouteSectorAdmission.AdmitAll(sectors,terrain).Complete)throw new InvalidDataException("Actual current terrain grids were not admitted.");
            var projection=new NativeSourceProjection(source,terrain,bridges,sectors.LoadedSectors);
            var owners=source.Links.Values.ToDictionary(l=>l.Id,l=>new NativeBridgePortOwner(l.Kind=="rBkt"?bridges[l.Id].Height:null,source.CompositeParents.TryGetValue(l.Id,out uint parent)?bridges[parent].Height:null));
            var branches=NativeRouteJunctionOwner.ReadInitialBranches(source,raw);
            var links=source.Links.ToDictionary(p=>p.Key,p=>new NativePortLink(p.Key,p.Value.Start,p.Value.End,resources.Snapshot(p.Key)));
            var knots=source.Knots.ToDictionary(p=>p.Key,p=>p.Value with{SelectedBranch=branches[p.Key]});
            var catalog=new NativePortCurveCatalog(links,knots,owners,new HashSet<uint>(),resources);var result=new Dictionary<uint,UserTrackCurveProjection93>();
            foreach(var link in source.Links.Values.OrderBy(l=>l.Id))
            {
                var state=catalog.Build(link.Id);var curve=state.Curve??throw new InvalidDataException("Current actual native curve did not initialize.");
                if(!float.IsFinite(curve.Length)||curve.Length<=0)throw new InvalidDataException("Current native curve has no finite positive source length.");
                uint[] words=new[]{state.Sector,BitConverter.SingleToUInt32Bits(state.TraversalLength)}.Concat(curve.Coefficients.Select(BitConverter.SingleToUInt32Bits)).ToArray();
                int count=actualOriginal.SourceLinkPaths.TryGetValue(link.Id,out var path)?path.Length:0;var samples=new Vector3[count];
                for(int i=0;i<count;i++)
                {
                    var p=curve.Evaluate(count<=1?0:i/(float)(count-1));samples[i]=World(state.Sector,p);
                    if(!float.IsFinite(samples[i].X)||!float.IsFinite(samples[i].Y)||!float.IsFinite(samples[i].Z))throw new InvalidDataException("Nonfinite actual native curve sample.");
                }
                result.Add(link.Id,new(link.Id,state.Sector,state.TraversalLength,Array.AsReadOnly(words),Array.AsReadOnly(samples)));
            }
            return result;
        }
        finally{foreach(uint id in source.Links.Keys){var entry=resources[id];if(entry.Initialized)entry.Remove(entry.Asset,null);}}
    }
    internal static Vector3 World(uint sector,Vector3 p)=>new(p.X+(short)sector*720f,p.Z,-(p.Y+(short)(sector>>16)*720f));
}

public static class UserTrackGraphProjector93
{
    private static Vector3 Knot(UserTrackKnotProof93 proof,uint id){var p=proof.CurrentRoute.Knots[id].Point;return UserTrackCurveBuilder93.World(p.Sector,p.Position);}
    public static TrackData Track(SceneAssets original,UserTrackKnotProof93 proof,IReadOnlyDictionary<uint,UserTrackCurveProjection93> baseline,IReadOnlyDictionary<uint,UserTrackCurveProjection93> projected)
    {
        var t=original.Track;float[] vertices=(float[])t.Vertices.Clone();var assigned=new Dictionary<int,Vector3>();
        foreach(var handle in original.LinkHandles.Where(h=>h.Class=="rail"))
        {
            if(!original.SourceLinkPaths.TryGetValue(handle.Handle,out var ids)||ids.Length<2||!projected.TryGetValue(handle.Handle,out var current)||current.Samples.Count!=ids.Length||baseline[handle.Handle].Samples.Count!=ids.Length)throw new InvalidDataException("Current native rail has no exact retained source path/tessellation.");
            var old=baseline[handle.Handle];bool reverse=(old.Samples[0]-t.Vertex(ids[0])).LengthSquared>(old.Samples[^1]-t.Vertex(ids[0])).LengthSquared;
            for(int i=0;i<ids.Length;i++)
            {
                int at=reverse?ids.Length-1-i:i;Vector3 p=current.Samples[at];
                if(at==0)p=Knot(proof,proof.CurrentRoute.Links[handle.Handle].Start);else if(at==ids.Length-1)p=Knot(proof,proof.CurrentRoute.Links[handle.Handle].End);
                int index=ids[i];if(index<0||index>=t.VertexCount||assigned.TryGetValue(index,out var prior)&&(prior-p).Length>.001f)throw new InvalidDataException("Current native rail source path has conflicting shared vertices.");assigned[index]=p;
            }
        }
        if(assigned.Count!=t.VertexCount)throw new InvalidDataException("Current native route must cover every existing rail vertex; no base fragment fallback.");
        foreach(var pair in assigned){vertices[pair.Key*3]=pair.Value.X;vertices[pair.Key*3+1]=pair.Value.Y;vertices[pair.Key*3+2]=pair.Value.Z;}
        float total=0,min=float.PositiveInfinity,max=0;
        for(int i=0;i<t.Edges.Length;i+=2){int a=checked((int)t.Edges[i])*3,b=checked((int)t.Edges[i+1])*3;float length=(new Vector3(vertices[a],vertices[a+1],vertices[a+2])-new Vector3(vertices[b],vertices[b+1],vertices[b+2])).Length;total+=length;min=Math.Min(min,length);max=Math.Max(max,length);}
        return new TrackData{Vertices=vertices,Edges=(uint[])t.Edges.Clone(),Junctions=(uint[])t.Junctions.Clone(),TotalLength=total,MinEdgeLength=min,MaxEdgeLength=max};
    }
    public static List<LinkHandle> Links(SceneAssets original,UserTrackKnotProof93 proof,IReadOnlyDictionary<uint,UserTrackCurveProjection93> projected)
        =>original.LinkHandles.Select(h=>
        {
            if(!proof.CurrentRoute.Links.TryGetValue(h.Handle,out var link)||link.Start!=unchecked((uint)h.KnotA)||link.End!=unchecked((uint)h.KnotB)||link.Kuid!=h.Kuid||link.Kind!=h.Kind)throw new InvalidDataException("Source handle identity/endpoint/KUID metadata differs from actual native graph.");
            var a=Knot(proof,link.Start);var b=Knot(proof,link.End);return new LinkHandle{Handle=h.Handle,Kind=h.Kind,Class=h.Class,Kuid=h.Kuid,KnotA=h.KnotA,KnotB=h.KnotB,A=new[]{a.X,a.Y,a.Z},B=new[]{b.X,b.Y,b.Z},LengthM=projected[h.Handle].Length};
        }).ToList();
}
