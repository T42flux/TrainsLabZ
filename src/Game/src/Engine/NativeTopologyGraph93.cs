using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Backend20;

namespace TrainzLab.Engine;

public sealed class NativeTopologyGraph93
{
    internal static string SourceClass93(SceneAssets original,AuthoredRouteLink link,SplineAssetInfo asset)
    {
        if(asset.Class!="bridge")return asset.Class;
        // A bridge SHAPE class is not its physical rail/road graph class. Use
        // the authenticated original per-handle join, or the same original
        // resource's unambiguous admitted class for a newly created handle.
        var exact=original.LinkHandles.Where(h=>h.Handle==link.Id&&h.Kuid==link.Kuid&&h.Kind==link.Kind).ToArray();
        if(exact.Length==1)return exact[0].Class;
        var classes=original.LinkHandles.Where(h=>h.Kuid==link.Kuid&&h.Kind==link.Kind).Select(h=>h.Class).Distinct(StringComparer.Ordinal).ToArray();
        if (classes.Length == 1 && classes[0] is "rail" or "road") return classes[0];
#if TRAINZLAB_SURVEYOR_90S1
        // A bridge first placed by Surveyor has no prior handle with this
        // KUID. The original BridgeSpec resolves its carried track resource.
        if (classes.Length == 0 && link.Kind == "rBkt" &&
            BridgeGuideGeometry97f11.AuthoringPlan(original, asset) is { } bridge)
        {
            if (bridge.Offsets.Length == 0) return "other";
            string carriedKuid = asset.LocalBridge98 is null ? $"{bridge.Carried.User}:{bridge.Carried.Content}" :
                LocalBridgeDefinition98.Wire(bridge.Carried);
            string carriedClass = original.SplineAssets[carriedKuid].Class;
            if (carriedClass is "rail" or "road" or "wire" or "other") return carriedClass;
        }
#endif
        throw new NotSupportedException("Bridge resource requires an admitted carried spline class: "+link.Kuid);
    }
    public TrackData Track {get;}
    public IReadOnlyDictionary<uint,int[]> Paths {get;}
    public IReadOnlyDictionary<uint,int[]> PathEdges {get;}
    public IReadOnlyDictionary<uint,int> KnotVertices {get;}
    public IReadOnlyList<LinkHandle> Handles {get;}
    public IReadOnlyList<SplineStyleRun> Styles {get;}
    public IReadOnlyList<uint> NativeVertexOwners {get;}
    public SurveyorSourcePacket20 Source {get;}
    public NativeTopologyGraph93(SceneAssets actualOriginal,byte[] currentRouteTrk,SurveyorSourcePacket20 exactCurrent,string splineClass="rail")
    {
        Source=exactCurrent;
        if(exactCurrent.Source is null&&exactCurrent.Links.Count==0) // build97-fix1: a new route before its first track
        {Track=new(){Vertices=[],Edges=[],Junctions=[]};Paths=new Dictionary<uint,int[]>();PathEdges=new Dictionary<uint,int[]>();KnotVertices=new Dictionary<uint,int>();Handles=[];Styles=[];NativeVertexOwners=[];return;}
        var source=exactCurrent.Source??throw new InvalidDataException("Current source graph is empty.");
        if(source.Sha256!=NativeEditedSnapshot93.Hash(currentRouteTrk)||exactCurrent.TrkSha256!=source.Sha256)throw new InvalidDataException("Native current graph/source packet bytes disagree.");
        var vertices=new List<float>();var edges=new List<uint>();var paths=new Dictionary<uint,int[]>();var pathEdges=new Dictionary<uint,int[]>();var nodes=new Dictionary<uint,int>();var styleNodes=new Dictionary<(uint,string),int>();var nativeOwners=new List<uint>();var handles=new List<LinkHandle>();var styles=new List<SplineStyleRun>();
        // Spell the native coordinate transform without source-world rounding.
        Vector3 Knot(uint knot){var p=source.Knots[knot].Point;return new(p.Position.X+(short)p.Sector*720f,p.Position.Z,-(p.Position.Y+(short)(p.Sector>>16)*720f));}
        bool MixedRoadProjection(uint knot)
        {
            bool elevated = false, draped = false;
            foreach (uint handle in source.Knots[knot].Handles)
            {
                if (!source.Links.TryGetValue(handle, out var incident) ||
                    !actualOriginal.SplineAssets.TryGetValue(incident.Kuid, out var style) ||
                    SourceClass93(actualOriginal, incident, style) != "road") continue;
                if (exactCurrent.Projection!.Owners[handle].PreservesCurve) elevated = true;
                else draped = true;
            }
            return elevated && draped;
        }

        int Node(uint knot,string resource,Vector3 p)
        {if(styleNodes.TryGetValue((knot,resource),out int old)){if((new Vector3(vertices[old*3],vertices[old*3+1],vertices[old*3+2])-p).Length<=.5f)return old;int apart97=vertices.Count/3;vertices.AddRange(new[]{p.X,p.Y,p.Z});nativeOwners.Add(knot);return apart97;} /* build97: weld small per-link projection gaps (Outback bridges), keep big ones apart */int index=vertices.Count/3;vertices.AddRange(new[]{p.X,p.Y,p.Z});nativeOwners.Add(knot);styleNodes.Add((knot,resource),index);nodes.TryAdd(knot,index);return index;}
        foreach(var link in source.Links.Values.OrderBy(l=>l.Id))
        {
            if(!actualOriginal.SplineAssets.TryGetValue(link.Kuid,out var asset))throw new InvalidDataException("Current native link has no actual original spline resource: "+link.Kuid);
            string actualClass=SourceClass93(actualOriginal,link,asset);
            var curve=exactCurrent.NativeCurves[link.Id];var native=curve.Curve??throw new InvalidDataException("Current link lost actual native curve.");
            var a=Knot(link.Start);var b=Knot(link.End);
            if(actualClass!="rail") // build97: rail bridges keep their exact knots (their middle samples are not projected either)
            {
                uint sa=curve.Sector,sb=curve.Sector;var pa=exactCurrent.Projection!.Projection.Project(link.Id,ref sa,native.PositionAt(0));var pb=exactCurrent.Projection.Projection.Project(link.Id,ref sb,native.PositionAt(native.Length));
                // Both stretches share this saved topology owner. The ordinary stretch
                // still uses its individual terrain projection for interior samples.
                if (actualClass != "road" || !MixedRoadProjection(link.Start))
                    a = new(pa.X + (short)sa * 720f, pa.Z, -(pa.Y + (short)(sa >> 16) * 720f));
                if (actualClass != "road" || !MixedRoadProjection(link.End))
                    b = new(pb.X + (short)sb * 720f, pb.Z, -(pb.Y + (short)(sb >> 16) * 720f));
            }
            bool collapsedRail = actualClass == "rail" && a == b &&
                source.CompositeParents.ContainsKey(link.Id) && exactCurrent.HasPointLink97f11(link.Id);
            handles.Add(new(){Handle=link.Id,Kind=link.Kind,Class=actualClass,Kuid=link.Kuid,KnotA=checked((int)link.Start),KnotB=checked((int)link.End),A=new[]{a.X,a.Y,a.Z},B=new[]{b.X,b.Y,b.Z},LengthM=curve.TraversalLength,IsCollapsedRailConnector98=collapsedRail});
            if (actualClass != splineClass) continue;
            if (collapsedRail || (actualClass is "road" or "wire" && link.Kind == "tSkt" &&
                native.Length == 0 && curve.TraversalLength == 0 && a == b))
            {
                // Keep the original socket IDs and ordered source path. The
                // native traversal refuses a rail span with zero length.
                paths.Add(link.Id, [Node(link.Start, link.Kuid, a), Node(link.End, link.Kuid, b)]);
                pathEdges.Add(link.Id, []);
                continue;
            }
            int count=Math.Max(32,(int)MathF.Ceiling(native.Length/2));if(count>1_000_000)throw new InvalidDataException("Current native rail tessellation exceeds existing source-owner bound.");
            var ids=new int[count+1];ids[0]=Node(link.Start,link.Kuid,a);ids[^1]=Node(link.End,link.Kuid,b);
            for(int i=1;i<count;i++)
            {
                var p=splineClass=="rail"?native.Evaluate(i/(float)count):native.PositionAt(native.Length*i/count);uint sector=curve.Sector;
                if(splineClass!="rail")p=exactCurrent.Projection!.Projection.Project(link.Id,ref sector,p);
                ids[i]=vertices.Count/3;vertices.AddRange(new[]{p.X+(short)sector*720f,p.Z,-(p.Y+(short)(sector>>16)*720f)});nativeOwners.Add(uint.MaxValue);
            }
            // Duplicate style endpoints retain their actual native knot owner;
            // the typed network must weld by THIS identity, never world-nearest.
            int firstEdge=edges.Count/2;for(int i=0;i<count;i++){edges.Add((uint)ids[i]);edges.Add((uint)ids[i+1]);}pathEdges.Add(link.Id,Enumerable.Range(firstEdge,count).ToArray());
            paths.Add(link.Id,ids);
        }
        var styleAt=new Dictionary<int,string>();
        foreach(var pair in paths)foreach(int vertex in pair.Value)
        {string kuid=source.Links[pair.Key].Kuid;if(styleAt.TryGetValue(vertex,out var existing)&&existing!=kuid)throw new NotSupportedException("Joined rail resources require the existing separate endpoint/style owner, not a borrowed adjacent KUID.");styleAt[vertex]=kuid;}
        int cursor=0;while(cursor<vertices.Count/3)
        {
            string kuid=styleAt[cursor];int end=cursor+1;while(end<vertices.Count/3&&styleAt[end]==kuid)end++;var parts=kuid.Split(':');styles.Add(new(){VertexStart=cursor,VertexCount=end-cursor,KuidUser=int.Parse(parts[0],System.Globalization.CultureInfo.InvariantCulture),KuidContent=unchecked((int)uint.Parse(parts[1],System.Globalization.CultureInfo.InvariantCulture))});cursor=end;
        }
        Track=new(){Vertices=vertices.ToArray(),Edges=edges.ToArray(),Junctions=nodes.Where(p=>source.Knots[p.Key].Handles.Count(h=>h!=uint.MaxValue)>=3).Select(p=>(uint)p.Value).ToArray()};
        Paths=paths;PathEdges=pathEdges;KnotVertices=nodes;Handles=handles.AsReadOnly();Styles=styles.AsReadOnly();NativeVertexOwners=nativeOwners.AsReadOnly();
    }
}
