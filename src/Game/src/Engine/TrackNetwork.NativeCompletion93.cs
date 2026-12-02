using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class TrackNetwork
{
    private TrackNetwork(NativeRuntimeConversion93 conversion, bool smoothSampling)
    {
        _track = conversion.Rail.Track;
        _smoothSampling = smoothSampling;
        _explicitConnectorPolicy = conversion.Original.ExplicitConnectorPolicy;
        _primaryVertexCanonical = (int[])conversion.Vertices.PrimaryCanonical.Clone();
        var vertices = new List<Vector3>(conversion.Graphs.Values.Sum(graph => graph.Track.VertexCount));
        for (int v = 0; v < _track.VertexCount; v++) vertices.Add(_track.Vertex(v));
        var knots=new Dictionary<uint,int>();
        for(int v=0;v<conversion.Rail.NativeVertexOwners.Count;v++)
            if(conversion.Rail.NativeVertexOwners[v]!=uint.MaxValue)knots.TryAdd(conversion.Rail.NativeVertexOwners[v],_primaryVertexCanonical[v]);
        int edgeCapacity = conversion.Graphs.Values.Sum(graph => graph.Track.EdgeCount);
        var edges = new List<EdgeInfo>(edgeCapacity);
        _sourceEdgeUnion.EnsureCapacity(edgeCapacity);
        foreach(var item in new[]{(Name:"rail",Class:(byte)0),(Name:"road",Class:(byte)1),(Name:"fence",Class:(byte)2),(Name:"wire",Class:(byte)3),(Name:"trees",Class:(byte)4)})
        {
            var graph=conversion.Graphs[item.Name];var data=graph.Track;var map=new int[data.VertexCount];
            for(int v=0;v<map.Length;v++)
            {
                if(item.Class==0){map[v]=_primaryVertexCanonical[v];continue;}
                var p=data.Vertex(v);uint owner=graph.NativeVertexOwners[v];
                if(owner!=uint.MaxValue&&knots.TryGetValue(owner,out int existing))
                {if((vertices[existing]-p).Length>.001f)throw new InvalidDataException("Current native union has conflicting positions for one actual knot owner.");map[v]=existing;}
                else
                {map[v]=vertices.Count;vertices.Add(p);if(owner!=uint.MaxValue)knots.Add(owner,map[v]);}
            }
            for(int e=0;e<data.EdgeCount;e++)
            {
                int a=map[(int)data.Edges[e*2]],b=map[(int)data.Edges[e*2+1]];float length=(vertices[a]-vertices[b]).Length;
                if (a == b || !float.IsFinite(length) || length <= 0)
                    throw new InvalidDataException($"Current {item.Name} source edge {e} collapsed in typed native knot union.");
                _sourceEdgeUnion.Add((item.Class,e),edges.Count);edges.Add(new(){A=a,B=b,Class=item.Class,Length=length});
            }
        }
        _vertices = vertices.ToArray();
        _edges = edges.ToArray();
        _incident = BuildIncidence(_vertices.Length, _edges, out _degree);
        _junctionNumber = new Dictionary<int, int>();
        for (int i = 0; i < _track.Junctions.Length; i++)
            _junctionNumber.TryAdd(_primaryVertexCanonical[(int)_track.Junctions[i]], i + 1);
        _connectorBlocked=new bool[_edges.Length];_driveOnly=new bool[_edges.Length];_linkBindings=new List<LinkBinding>();var forced=new List<int>();
        foreach(var source in conversion.LinkBindings)
        {
            byte cls=source.Class switch{"rail"=>0,"road"=>1,"fence"=>2,"wire"=>3,"trees"=>4,_=>throw new InvalidDataException("Unknown current native policy source class.")};
            string verdict=source.Verdict.ToLowerInvariant();if(verdict is not("rail" or "drive" or "keep"))throw new InvalidDataException("Unknown original native route policy verdict.");
            var union=source.SourceEdges.Select(e=>_sourceEdgeUnion[(cls,e)]).ToArray();
            foreach(int edge in union){if(verdict=="keep")_connectorBlocked[edge]=true;else forced.Add(edge);if(verdict=="drive")_driveOnly[edge]=true;}
            _linkBindings.Add(new(){Handle=source.Handle,Class=source.Class,Kuid=source.Kuid,Verdict=source.Verdict,SourceEdges=(int[])source.SourceEdges.Clone(),UnionEdges=union});
        }
        _drivable=ComputeDrivable(forced);BuildDrivableIncidence();
    }

    public static TrackNetwork CreateNativeCompletion93(SceneAssets assets,bool smoothSampling=true)
    {
        var conversion=assets.NativeCompletion93??throw new InvalidDataException("Native completion network requires its exact effective scene source.");
        NativeSourceSplineGeometry.Prepare(assets);
        var network=new TrackNetwork(conversion,smoothSampling);network._silentRail=new bool[network.EdgeCount];
        foreach(var pair in conversion.Rail.PathEdges)
        {
            string kuid=conversion.Geometry.Links[pair.Key].Kuid;
            if(assets.SplineAssets.TryGetValue(kuid,out var profile)&&profile.Silent)foreach(int edge in pair.Value)network._silentRail[edge]=true;
        }
        network.BindDriverMapVisibility98(assets);
        network.AuthoredRoute=assets.AuthoredRoute;network.AuthoredTerrain=assets.AuthoredTerrain;network.ApplySmoothPath(assets);NativeSourceSplineGeometry.BindNetwork(assets,network);return network;
    }
}
