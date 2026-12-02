#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class TrackNetwork
{
    internal static TrackNetwork CreateSurveyorTrainPreview93(SceneAssets assets,NativeTopologyGraph93 rail)
    {
        if(assets.SurveyorTrainRouteBytes93 is null||!ReferenceEquals(assets.AuthoredRoute,rail.Source.Source)&&!(rail.Source.Source is null&&rail.Source.Links.Count==0&&assets.AuthoredRoute is{Links.Count:0})||!ReferenceEquals(assets.Track,rail.Track))
            throw new InvalidDataException("Editor train preview graph differs from the published native source.");
        NativeSourceSplineGeometry.Prepare(assets);
        var network=new TrackNetwork(assets,rail);
        network.AuthoredRoute=assets.AuthoredRoute;network.AuthoredTerrain=assets.AuthoredTerrain;network.ApplySmoothPath(assets);NativeSourceSplineGeometry.BindNetwork(assets,network,rail);
        return network;
    }
    private TrackNetwork(SceneAssets assets,NativeTopologyGraph93 rail):this(rail.Track,false)
    {
        var vertices=new NativeTopologyVertexMap93(rail.Track,rail.NativeVertexOwners);_primaryVertexCanonical=(int[])vertices.PrimaryCanonical.Clone();
        for(int e=0;e<_edges.Length;e++){var edge=_edges[e];_edges[e]=new(){A=_primaryVertexCanonical[edge.A],B=_primaryVertexCanonical[edge.B],Length=edge.Length,Class=edge.Class};}
        var incident=Enumerable.Range(0,_vertices.Length).Select(_=>new List<int>()).ToArray();_degree=new int[incident.Length];
        for(int e=0;e<_edges.Length;e++){var edge=_edges[e];incident[edge.A].Add(e);incident[edge.B].Add(e);_degree[edge.A]++;_degree[edge.B]++;}
        _incident=incident.Select(list=>list.ToArray()).ToArray();BuildDrivableIncidence();
    }
}
#endif
