namespace TrainzLab.Engine;

public sealed partial class NativeJunctionController
{
    private bool TryMapSourceRailTopology98(TrackNetwork track)
    {
        if (_assets is not { SourceRailTopology98: true } assets) return false;
        foreach (var record in records)
        {
            int vertex = track.CanonicalTrackVertex(record.JunctionNode);
            if ((uint)vertex >= (uint)track.VertexCount || !track.IsSwitch(vertex) ||
                (track.Vertex(vertex) - record.WorldPosition).LengthSquared > VertexMatchRadius * VertexMatchRadius ||
                !Source.Knots.TryGetValue(record.Knot, out var knot))
                throw new InvalidDataException($"Source junction {record.Id} has no exact fitted vertex.");

            var ports = knot.Handles.Where(handle => handle != uint.MaxValue).ToArray();
            if (ports.Length < 3 || record.IncidentEdges.Length != ports.Length)
                throw new InvalidDataException($"Source junction {record.Id} has incomplete incident edges.");
            for (int i = 0; i < ports.Length; i++)
                if (!track.TryAuthoredIncidentEdge(assets, ports[i], vertex, out int edge) ||
                    record.IncidentEdges[i] != edge)
                    throw new InvalidDataException($"Source junction {record.Id} does not bind its saved port {i}.");
            if (!byVertex.TryAdd(vertex, record))
                throw new InvalidDataException($"Source junction {record.Id} aliases another fitted vertex.");
            Mapped++;
        }
        return true;
    }
}
