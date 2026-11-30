namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    // Train.Vehicles loses split members immediately; native clones remain real
    // trains and must protect the points as well. Use one current membership owner.
    internal IEnumerable<TrainVehicle> CurrentJunctionMembers93()
        => NativeWorld is { } world ? world.Managers.SelectMany(m => m.Members) :
            Trains.Where(t => !t.Consumed).SelectMany(t => t.Vehicles);

    /// <summary>Existing connected-track/half-body protection with current native
    /// membership, including split clones. Retains the existing approximate radius.</summary>
    public bool IsVertexLockedByCurrentMembers93(int vertex, float radius = 12f)
        => JunctionOccupancy93.IsLocked(Network, CurrentJunctionMembers93(), vertex, radius);
}

public static class JunctionOccupancy93
{
    public static bool IsLocked(TrackNetwork network, IEnumerable<TrainVehicle> members,
        int vertex, float radius = 12f)
    {
        if (vertex < 0 || vertex >= network.VertexCount) return false;
        float reach = Math.Max(0, radius) + members
            .Select(v => v.Length * .5f).DefaultIfEmpty(0).Max();
        var distance = new Dictionary<int, float> { [vertex] = 0 };
        var pending = new PriorityQueue<int, float>(); pending.Enqueue(vertex, 0);
        while (pending.TryDequeue(out int at, out float d))
        {
            if (d > distance[at]) continue;
            foreach (int edge in network.IncidentEdges(at))
            {
                if (!network.IsDrivable(edge)) continue;
                var e = network.Edge(edge); int next = e.A == at ? e.B : e.A;
                float nd = d + e.Length;
                if (nd > reach || (distance.TryGetValue(next, out float old) && old <= nd)) continue;
                distance[next] = nd; pending.Enqueue(next, nd);
            }
        }
        foreach (var vehicle in members)
        {
            var e = network.Edge(vehicle.Pose.Edge);
            float d = float.PositiveInfinity;
            if (distance.TryGetValue(e.A, out float a)) d = a + vehicle.Pose.S;
            if (distance.TryGetValue(e.B, out float b)) d = Math.Min(d, b + e.Length - vehicle.Pose.S);
            if (d <= radius + vehicle.Length * .5f) return true;
        }
        return false;
    }
}
