using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed class ClassicImportedRailPath98
{
    private readonly SmoothRailPath path;
    private readonly int[] edges;
    private readonly bool[] forwards;
    private readonly float[] arc;

    internal ClassicImportedRailPath98(SmoothRailPath path, TrackData source,
        int[] sourceVertices, int[] sourceEdges, bool reverseSource)
    {
        this.path = path;
        edges = new int[sourceEdges.Length];
        forwards = new bool[sourceEdges.Length];
        arc = new float[sourceEdges.Length + 1];
        int j = 0;
        for (int i = 1; i < sourceVertices.Length; i++)
        {
            int from = sourceVertices[i - 1], to = sourceVertices[i];
            if ((source.Vertex(from) - source.Vertex(to)).Length < 1e-5f) continue;
            int edge = sourceEdges[j];
            int slot = reverseSource ? edges.Length - 1 - j : j;
            edges[slot] = edge;
            // Rail edges retain their indices and stored direction even when the
            // network replaces their endpoint IDs with welded canonical IDs.
            bool sourceForward = source.Edges[edge * 2] == from;
            forwards[slot] = sourceForward != reverseSource;
            j++;
        }
        for (int i = 0; i < edges.Length; i++)
            arc[i + 1] = arc[i] + path.EdgeLength(edges[i]);
    }

    internal float Length => arc[^1];

    internal void Sample(float distance, out Vector3 position, out Vector3 direction)
    {
        int index = Array.BinarySearch(arc, distance);
        int slot = Math.Min(edges.Length - 1, index < 0 ? ~index - 1 : index);
        int edge = edges[slot];
        float localArc = distance - arc[slot];
        if (!forwards[slot]) localArc = path.EdgeLength(edge) - localArc;
        position = path.PositionAt(edge, localArc);
        direction = path.TangentAt(edge, localArc);
        if (!forwards[slot]) direction = -direction;
    }
}
