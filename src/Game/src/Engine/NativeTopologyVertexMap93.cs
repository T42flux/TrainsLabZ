using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Only equal native knot IDs alias. Coincident but distinct knots and
/// all interior samples stay distinct, including style-boundary duplicates.</summary>
public sealed class NativeTopologyVertexMap93
{
    private readonly Dictionary<uint,(int Vertex,Vector3 Position)> knots=new();
    public int[] PrimaryCanonical {get;}
    public NativeTopologyVertexMap93(TrackData track,IReadOnlyList<uint> owners)
    {
        if(owners.Count!=track.VertexCount)throw new InvalidDataException("Native vertex owner count differs from graph.");
        PrimaryCanonical=new int[owners.Count];
        for(int v=0;v<owners.Count;v++)
        {
            uint owner=owners[v];var p=track.Vertex(v);if(!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z))throw new InvalidDataException("Current graph vertex is not finite.");
            if(owner==uint.MaxValue){PrimaryCanonical[v]=v;continue;}
            if(knots.TryGetValue(owner,out var existing))
            {if((existing.Position-p).Length>.001f)throw new InvalidDataException("One native knot has conflicting endpoint positions.");PrimaryCanonical[v]=existing.Vertex;}
            else{knots.Add(owner,(v,p));PrimaryCanonical[v]=v;}
        }
    }
    public bool TryKnot(uint owner,out int vertex)
    {if(knots.TryGetValue(owner,out var value)){vertex=value.Vertex;return true;}vertex=-1;return false;}
}
