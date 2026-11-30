using System.Collections.Frozen;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Immutable sampling/routing view. Capture/IsCurrent are OWNER-only;
/// Try* sampling never calls a live network, provider, routing or turntable.</summary>
public sealed class PreparedGeometry31
{
    private readonly Vector3[] vertices;
    private readonly TrackNetwork.EdgeInfo[] edges;
    private readonly int[][] incident;
    private readonly SmoothRailPath? smooth;
    private readonly FrozenDictionary<long,int> next;
    private readonly bool[] blockedEdges,blockedVertices;
    private readonly object? providerIdentity;
    public object OwnerIdentity {get;}
    public long RoutingRevision {get;}
    public int EdgeCount=>edges.Length;
    public int BlockedEdgeCount {get;}
    public int BlockedVertexCount {get;}

    private PreparedGeometry31(TrackNetwork owner,Vector3[] v,TrackNetwork.EdgeInfo[] e,
        int[][] inc,SmoothRailPath? s,Dictionary<long,int> routes,bool[] be,bool[] bv)
    {
        OwnerIdentity=owner;providerIdentity=owner.Turntables;RoutingRevision=owner.RoutingRevision83;
        vertices=v;edges=e;incident=inc;smooth=s;next=routes.ToFrozenDictionary();
        blockedEdges=be;blockedVertices=bv;BlockedEdgeCount=be.Count(x=>x);BlockedVertexCount=bv.Count(x=>x);
    }
    public static PreparedGeometry31? CaptureOwner(TrackNetwork network)
    {
        // Only this sealed implementation's complete static footprint is known.
        // Do not query an arbitrary provider or disable a whole table-bearing map.
        if(network.Turntables is not null&&network.Turntables is not TurntableNetwork)return null;
        var edges=Enumerable.Range(0,network.EdgeCount).Select(network.Edge).ToArray();
        var vertices=Enumerable.Range(0,network.VertexCount).Select(network.Vertex).ToArray();
        var blockedEdges=new bool[edges.Length];var blockedVertices=new bool[vertices.Length];
        void Vertex(int vertex){if((uint)vertex>=(uint)vertices.Length)throw new InvalidDataException("Turntable footprint has a foreign vertex.");blockedVertices[vertex]=true;}
        void Edge(int edge){if((uint)edge>=(uint)edges.Length)throw new InvalidDataException("Turntable footprint has a foreign edge.");blockedEdges[edge]=true;Vertex(edges[edge].A);Vertex(edges[edge].B);}
        if(network.Turntables is TurntableNetwork tables)
            foreach(var table in tables.Tables)
            {
                Vertex(table.StaticA);Vertex(table.StaticB);
                foreach(int edge in table.DeckEdges)Edge(edge);
                foreach(var outlet in table.Record.Outlets)foreach(int edge in outlet.NearEdges)Edge(edge);
            }
        var incident=new int[vertices.Length][];
        for(int vertex=0;vertex<incident.Length;vertex++)
            incident[vertex]=network.IncidentEdges(vertex).ToArray().Where(network.IsDrivable).ToArray();
        var next=new Dictionary<long,int>();
        for(int vertex=0;vertex<incident.Length;vertex++)
        {
            // In particular NEVER RouteAt the table's gates: it can change
            // LastTurntableReason. Such transitions are declined by workers.
            if(blockedVertices[vertex]||incident[vertex].Length<=2)continue;
            foreach(int incoming in incident[vertex])
                next[((long)vertex<<32)|(uint)incoming]=network.TryChooseNext(vertex,incoming,out int following,out _)?following:-1;
        }
        return new(network,vertices,edges,incident,network.Smooth,next,blockedEdges,blockedVertices);
    }
    /// <summary>OWNER consumption/cache check; never run from a worker job.</summary>
    public bool IsCurrentOwner(TrackNetwork network)=>ReferenceEquals(OwnerIdentity,network)&&
        RoutingRevision==network.RoutingRevision83&&ReferenceEquals(providerIdentity,network.Turntables);
    public bool IsAdmitted(TrackPose pose)
    {
        if((uint)pose.Edge>=(uint)edges.Length||pose.Dir is not(1 or -1)||!float.IsFinite(pose.S)||blockedEdges[pose.Edge])return false;
        var e=edges[pose.Edge];
        return !(pose.S<=1e-5f&&blockedVertices[e.A])&&!(pose.S>=e.Length-1e-5f&&blockedVertices[e.B]);
    }
    public bool TryPositionAt(TrackPose pose,out Vector3 position)
    {
        position=default;if(!IsAdmitted(pose))return false;var e=edges[pose.Edge];
        if(smooth is not null)position=smooth.PositionAt(pose.Edge,pose.S);
        else{float t=e.Length>1e-6f?Math.Clamp(pose.S/e.Length,0f,1f):0f;position=TrackNetwork.LerpSegment(vertices[e.A],vertices[e.B],t);}
        return true;
    }
    public bool TryDirectionAt(TrackPose pose,out Vector3 direction)
    {
        direction=default;if(!IsAdmitted(pose))return false;
        Vector3 d;if(smooth is not null)d=smooth.TangentAt(pose.Edge,pose.S);
        else{var e=edges[pose.Edge];d=vertices[e.B]-vertices[e.A];d=d.LengthSquared<1e-12f?Vector3.UnitZ:Vector3.Normalize(d);}
        direction=pose.Dir>0?d:-d;return true;
    }
    public bool TryAdvance(TrackPose pose,float ds,out TrackPose advanced)
    {
        advanced=pose;if(!IsAdmitted(pose)||!float.IsFinite(ds))return false;float remaining=ds;
        for(int guard=0;MathF.Abs(remaining)>1e-6f&&guard<4096;guard++)
        {
            var e=edges[pose.Edge];float edgeDs=remaining*pose.Dir;float limit=edgeDs>=0?e.Length-pose.S:pose.S;
            if(MathF.Abs(edgeDs)<=limit+1e-5f)
            {pose.S=Math.Clamp(pose.S+edgeDs,0f,e.Length);advanced=pose;return IsAdmitted(pose);}
            int vertex=edgeDs>=0?e.B:e.A;if(blockedVertices[vertex])return false;
            bool forward=remaining>0;remaining-=(edgeDs>=0?1f:-1f)*limit*pose.Dir;
            var inc=incident[vertex];int following=-1;
            if(inc.Length==2){int only=inc[0]==pose.Edge?inc[1]:inc[0];if(only!=pose.Edge)following=only;}
            else if(inc.Length>2)following=next[((long)vertex<<32)|(uint)pose.Edge];
            if(following<0){pose.S=edgeDs>=0?e.Length:0f;advanced=pose;return true;}
            if(blockedEdges[following])return false;
            var entered=edges[following];bool positive=forward?entered.A==vertex:entered.B==vertex;
            pose=new(){Edge=following,Dir=positive?(sbyte)1:(sbyte)-1,S=positive?(forward?0f:entered.Length):(forward?entered.Length:0f)};
            if(!IsAdmitted(pose))return false;
        }
        advanced=pose;return MathF.Abs(remaining)<=1e-6f&&IsAdmitted(pose);
    }
}
