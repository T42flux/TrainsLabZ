using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>
/// report 42: targeted traversal checks for the route-reviewed
/// rail-&gt;hedge-&gt;road-&gt;rail passage (raw handles 326 -&gt; 49 -&gt; 221 -&gt; 325,
/// knots 476-&gt;810-&gt;856-&gt;1168-&gt;614). The links are resolved from their raw
/// handles and authored endpoints (never TLTR vertex offsets), then a train is
/// driven through in BOTH directions with the real occupancy gate, recording
/// the link order and the occupancy hold. A green selftest alone is not
/// evidence for this passage (v19 counted 49 connector edges but omitted road
/// 221); this check is the evidence.
/// </summary>
public static class PassageCheck
{
    private static readonly uint[] DefaultChainHandles = { 326, 49, 221, 325 };
    private const float FixedDt = 1f / 60f;

    public static int Run(string assetsDir, uint[]? chainHandles = null,
        string? mapId = null)
    {
        try
        {
            chainHandles ??= DefaultChainHandles;
            if (chainHandles.Length < 2 || chainHandles.Distinct().Count() !=
                    chainHandles.Length)
                throw new ArgumentException(
                    "passage requires at least two distinct raw handles");
            Console.WriteLine("passage: loading assets (raw-handle traversal test)");
            SceneAssets assets = AssetLoader.Load(assetsDir, mapId);
            TrackNetwork network = TrackNetwork.CreateSimNetwork(assets);
            Console.WriteLine($"passage: sim network {network.EdgeCount} edges, " +
                              $"{network.LinkBindings.Count} link bindings, " +
                              $"{network.UnreviewedConnectors.Count} unreviewed " +
                              "connectors");

            var links = new List<Link>();
            foreach (uint handle in chainHandles)
            {
                int[] source = TrackNetwork.ResolveHandleSourceEdges(assets, handle,
                    out LinkHandle record);
                HashSet<int> union = UnionEdges(network, record.Class, source, handle);
                if (union.Count != source.Length)
                    throw new InvalidOperationException(
                        $"handle {handle}: union lost edges " +
                        $"({union.Count} of {source.Length})");
                float length = 0f;
                bool drivable = true;
                foreach (int e in union)
                {
                    length += network.Edge(e).Length;
                    drivable &= network.IsDrivable(e);
                }
                links.Add(new Link
                {
                    Handle = handle,
                    Class = record.Class,
                    Kuid = record.Kuid,
                    Edges = union,
                    Length = length,
                    Drivable = drivable,
                });
                Console.WriteLine($"passage: h{handle} {record.Class} {record.Kuid} " +
                                  $"knot {record.KnotA}->{record.KnotB}, " +
                                  $"{union.Count} edges, {length:F2} m, " +
                                  $"drivable {(drivable ? "yes" : "NO")}");
            }

            int errors = 0;
            errors += WalkGraph(network, links, forward: true);
            errors += WalkGraph(network, links, forward: false);

            List<ResolvedConsist> resolved = ConsistLayout.Resolve(
                assets.Consists, assets.Meshes);
            errors += DriveTrain(network, links, resolved, forward: true);
            errors += DriveTrain(network, links, resolved, forward: false);
            errors += FollowTrain(network, links, resolved);

            Console.WriteLine(errors == 0
                ? $"passage: OK - {string.Join(" <-> ", chainHandles)} " +
                  "traversable both directions, occupancy holds"
                : $"passage: {errors} ERRORS");
            return errors == 0 ? 0 : 1;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("passage: FAILED");
            Console.Error.WriteLine(e);
            return 1;
        }
    }

    private sealed class Link
    {
        public required uint Handle { get; init; }
        public required string Class { get; init; }
        public required string Kuid { get; init; }
        public required HashSet<int> Edges { get; init; }
        public float Length { get; init; }
        public bool Drivable { get; init; }
    }

    private static HashSet<int> UnionEdges(TrackNetwork network, string cls,
        int[] source, uint handle)
    {
        if (cls == "rail")
            return new HashSet<int>(source);
        foreach (TrackNetwork.LinkBinding b in network.LinkBindings)
            if (b.Handle == handle)
                return new HashSet<int>(b.UnionEdges);
        throw new InvalidOperationException(
            $"handle {handle}: no sim-network binding was resolved");
    }

    private static int Check(bool condition, string message)
    {
        if (condition)
            return 0;
        Console.Error.WriteLine("  ERROR: " + message);
        return 1;
    }

    private static int FindJoint(TrackNetwork network, Link a, Link b,
        out int edgeA, out int edgeB, out int vertex)
    {
        edgeA = edgeB = vertex = -1;
        foreach (int ea in a.Edges)
        {
            TrackNetwork.EdgeInfo e = network.Edge(ea);
            foreach (int eb in b.Edges)
            {
                TrackNetwork.EdgeInfo f = network.Edge(eb);
                if (e.A == f.A || e.A == f.B)
                {
                    edgeA = ea;
                    edgeB = eb;
                    vertex = e.A;
                    return 0;
                }
                if (e.B == f.A || e.B == f.B)
                {
                    edgeA = ea;
                    edgeB = eb;
                    vertex = e.B;
                    return 0;
                }
            }
        }
        return 1;
    }

    /// <summary>The two chain-end vertices of a link's edge set (each appears
    /// in exactly one edge of the set).</summary>
    private static (int First, int Second) ChainEnds(TrackNetwork network, Link link)
    {
        var count = new Dictionary<int, int>();
        foreach (int e in link.Edges)
        {
            TrackNetwork.EdgeInfo info = network.Edge(e);
            count[info.A] = count.GetValueOrDefault(info.A) + 1;
            count[info.B] = count.GetValueOrDefault(info.B) + 1;
        }
        int first = -1, second = -1;
        foreach ((int v, int n) in count)
            if (n == 1)
            {
                if (first < 0)
                    first = v;
                else
                    second = v;
            }
        return (first, second);
    }

    /// <summary>Pose at the free end of a link facing into it.</summary>
    private static int EntryPose(TrackNetwork network, Link link, int freeEnd,
        out TrackPose pose)
    {
        pose = default;
        foreach (int e in link.Edges)
        {
            TrackNetwork.EdgeInfo info = network.Edge(e);
            if (info.A != freeEnd && info.B != freeEnd)
                continue;
            bool dirPositive = info.A == freeEnd;
            pose = new TrackPose
            {
                Edge = e,
                Dir = dirPositive ? (sbyte)1 : (sbyte)-1,
                S = dirPositive ? 0f : info.Length,
            };
            return 0;
        }
        return 1;
    }

    private static int LinkOf(List<Link> links, int edge)
    {
        for (int i = 0; i < links.Count; i++)
            if (links[i].Edges.Contains(edge))
                return i;
        return -1;
    }

    private static int WalkGraph(TrackNetwork network, List<Link> links, bool forward)
    {
        int errors = 0;
        string label = forward
            ? $"{links[0].Handle}->{links[^1].Handle}"
            : $"{links[^1].Handle}->{links[0].Handle}";
        Console.WriteLine($"passage[graph {label}]:");
        for (int i = 0; i + 1 < links.Count; i++)
        {
            int a = forward ? i : links.Count - 1 - i;
            int b = forward ? i + 1 : links.Count - 2 - i;
            if (FindJoint(network, links[a], links[b], out int edgeA, out _,
                    out int vertex) != 0)
            {
                errors += Check(false,
                    $"h{links[a].Handle} and h{links[b].Handle} share no knot");
                continue;
            }
            Vector3 p = network.Vertex(vertex);
            TrackPose atJoint = TrackPoseOnEdgeAt(network, edgeA, vertex);
            TrackPose after = network.Advance(atJoint, 2f);
            bool entered = links[b].Edges.Contains(after.Edge);
            errors += Check(entered,
                $"advancing 2 m from h{links[a].Handle} at knot vertex " +
                $"({p.X:F1},{p.Y:F1},{p.Z:F1}) entered link " +
                $"{LinkOf(links, after.Edge)} instead of h{links[b].Handle}");
            Console.WriteLine($"  knot {vertex} ({p.X:F1},{p.Y:F1},{p.Z:F1}): " +
                              $"h{links[a].Handle} -> h{links[b].Handle} " +
                              $"via e{after.Edge} (continuation OK)");
        }

        int start = forward ? 0 : links.Count - 1;
        int end = forward ? links.Count - 1 : 0;
        int step = forward ? 1 : -1;
        if (FindJoint(network, links[start], links[start + step], out _,
                out _, out int firstJoint) != 0)
            return errors + 1;
        (int e1, int e2) = ChainEnds(network, links[start]);
        int freeEnd = e1 == firstJoint ? e2 : e1;
        if (EntryPose(network, links[start], freeEnd, out TrackPose pose) != 0)
            return errors + 1;

        var order = new List<int>();
        float travelled = 0f;
        int lastLink = LinkOf(links, pose.Edge);
        order.Add(lastLink);
        for (int guard = 0; guard < 20000; guard++)
        {
            pose = network.Advance(pose, 5f);
            travelled += 5f;
            int link = LinkOf(links, pose.Edge);
            if (link < 0)
            {
                errors += Check(false,
                    $"graph walk left the passage at {travelled:F0} m " +
                    $"(edge {pose.Edge}, class {network.Edge(pose.Edge).Class})");
                break;
            }
            if (link != lastLink)
            {
                if (link - lastLink != step)
                    errors += Check(false,
                        $"graph walk jumped h{links[lastLink].Handle} -> " +
                        $"h{links[link].Handle} at {travelled:F0} m");
                order.Add(link);
                lastLink = link;
            }
            if (link == end)
            {
                TrackNetwork.EdgeInfo fe = network.Edge(pose.Edge);
                float remain = forward ? fe.Length - pose.S : pose.S;
                if (remain < 2f)
                    break;
            }
        }
        string orderText = string.Join(" -> ",
            order.ConvertAll(i => "h" + links[i].Handle));
        Console.WriteLine($"  walk {label}: {travelled:F1} m, order {orderText}");
        errors += Check(order.Count == links.Count,
            $"graph walk {label} visited {order.Count} of {links.Count} links " +
            $"({orderText})");
        return errors;
    }

    /// <summary>Pose on an edge at the given vertex (spine points away from it).</summary>
    private static TrackPose TrackPoseOnEdgeAt(TrackNetwork network, int edge,
        int vertex)
    {
        TrackNetwork.EdgeInfo info = network.Edge(edge);
        bool atA = info.A == vertex;
        return new TrackPose
        {
            Edge = edge,
            Dir = atA ? (sbyte)-1 : (sbyte)1,
            S = atA ? 1f : info.Length - 1f,
        };
    }

    private static int DriveTrain(TrackNetwork network, List<Link> links,
        List<ResolvedConsist> resolved, bool forward)
    {
        int errors = 0;
        string label = forward
            ? $"{links[0].Handle}->{links[^1].Handle}"
            : $"{links[^1].Handle}->{links[0].Handle}";
        int start = forward ? 0 : links.Count - 1;
        int end = forward ? links.Count - 1 : 0;
        int step = forward ? 1 : -1;
        if (FindJoint(network, links[start], links[start + step], out _,
                out _, out int firstJoint) != 0)
            return 1;
        (int e1, int e2) = ChainEnds(network, links[start]);
        int freeEnd = e1 == firstJoint ? e2 : e1;
        if (EntryPose(network, links[start], freeEnd, out TrackPose front) != 0)
            return 1;

        TrainSim sim = TrainSim.Build(network, resolved, 0);
        Train train = sim.Trains[0];
        if (train.Direction < 0)
            train.Reverse();
        // report 55: start the leading coupler L/2 + 3 m inside the first
        // link so the front vehicle's centre and coupler both lie inside the
        // chain. Parked exactly on the authored free-end knot, the derived
        // FrontPose representation can hop onto a surrounding branch when a
        // junction sits between centre and coupler, and the train then
        // drives out of the passage (the 552->473 reverse walk).
        float lead = train.Vehicles[^1].Length * 0.5f + 3f;
        train.PlaceFrontAt(network.Advance(front, lead));
        train.Throttle = true;

        var order = new List<int>();
        var covered = new HashSet<int>();
        for (int i = 0; i < links.Count; i++)
            foreach (int e in links[i].Edges)
                if (train.OccupiesEdge(e))
                    covered.Add(i);
        order.Add(LinkOf(links, train.FrontPose.Edge));
        int frames = 0, blockedFrames = 0, stallFrames = 0;
        float minSpeed = float.MaxValue, maxSpeed = 0f;
        bool leftPassage = false;
        bool nan = false;
        // Report 76 P03 integration: the recovered physics climbs the reverse
        // walk (~515 m) at its real tractive/grade equilibrium (~3 m/s for the
        // 325 t SAR rake), so the old 120 s window did not reach the end. The
        // budget is a traversal bound, not a performance gate.
        const int maxFrames = 21600;
        for (; frames < maxFrames; frames++)
        {
            sim.Advance(FixedDt);
            float speed = MathF.Abs(train.Speed);
            if (float.IsNaN(speed) || float.IsInfinity(speed))
                nan = true;
            minSpeed = MathF.Min(minSpeed, speed);
            maxSpeed = MathF.Max(maxSpeed, speed);
            blockedFrames = Math.Max(blockedFrames, train.BlockedFrames);
            Vector3 pos = train.FrontPosition;
            if (!float.IsFinite(pos.X) || !float.IsFinite(pos.Y) ||
                !float.IsFinite(pos.Z))
                nan = true;
            int link = LinkOf(links, train.FrontPose.Edge);
            if (link >= 0)
            {
                if (order[^1] != link)
                {
                    if (link - order[^1] != step)
                        errors += Check(false,
                            $"sim walk {label} jumped h{links[order[^1]].Handle} " +
                            $"-> h{links[link].Handle} at frame {frames}");
                    order.Add(link);
                }
                covered.Add(link);
                // a stall strictly inside the passage is a broken continuation
                if (link != start && speed < 0.5f)
                    stallFrames++;
                if (link == end)
                {
                    TrackNetwork.EdgeInfo fe = network.Edge(train.FrontPose.Edge);
                    float remain = forward
                        ? fe.Length - train.FrontPose.S
                        : train.FrontPose.S;
                    if (remain < 1f)
                        break;
                }
            }
            else if (order[^1] == end)
            {
                leftPassage = true;
                break;
            }
        }
        string orderText = string.Join(" -> ",
            order.ConvertAll(i => "h" + links[i].Handle));
        Console.WriteLine($"passage[sim {label}]: {frames} frames " +
                          $"({frames * FixedDt:F1} s), {orderText}, " +
                          $"speed {minSpeed:F2}..{maxSpeed:F2} m/s, " +
                          $"blocked {blockedFrames} frame(s), " +
                          $"stall {stallFrames} frame(s) inside, " +
                          $"occupied links [{string.Join(",", covered)}]" +
                          (leftPassage ? ", exited" : ""));
        errors += Check(!leftPassage && order.Count == links.Count,
            $"sim walk {label} order {orderText} (exited early {leftPassage})");
        errors += Check(blockedFrames == 0,
            $"sim walk {label} blocked {blockedFrames} frames mid-passage");
        // Report 76 P03: the old >5 m/s assumption came from the uniform
        // placeholder. A loaded uphill walk can have a real equilibrium near
        // 3 m/s; the check only needs to prove the train moved under its own
        // recovered power (the traversal/order check above is the real gate).
        errors += Check(maxSpeed > 1f,
            $"sim walk {label} never accelerated (max {maxSpeed:F2} m/s)");
        errors += Check(stallFrames == 0,
            $"sim walk {label} stalled {stallFrames} frames inside the passage");
        errors += Check(!nan, $"sim walk {label} has NaN");
        errors += Check(covered.Count == links.Count,
            $"sim walk {label}: occupancy span covered {covered.Count} of " +
            $"{links.Count} links");
        return errors;
    }

    private static int FollowTrain(TrackNetwork network, List<Link> links,
        List<ResolvedConsist> resolved)
    {
        int errors = 0;
        // leader: front 2 m before the first passage joint, +spine towards it,
        // so its whole rake stands on the reviewed railway; follower 60 m
        // behind it must stop at the leader's occupied edges
        if (FindJoint(network, links[0], links[1], out int edgeA,
                out _, out int joint) != 0)
            return 1;
        TrackNetwork.EdgeInfo je = network.Edge(edgeA);
        bool arriveAtB = je.B == joint;
        var leaderFront = new TrackPose
        {
            Edge = edgeA,
            Dir = arriveAtB ? (sbyte)1 : (sbyte)-1,
            S = arriveAtB ? je.Length - 2f : 2f,
        };

        TrainSim sim = TrainSim.Build(network, resolved);
        Train leader = sim.Trains[0];
        Train follower = sim.Trains[1];
        if (leader.Direction < 0)
            leader.Reverse();
        if (follower.Direction != leader.Direction)
            follower.Reverse();
        leader.PlaceFrontAt(leaderFront);
        leader.Throttle = false;
        TrackPose behind = network.Advance(leader.RearPose(), -60f);
        follower.PlaceFrontAt(behind);
        follower.Throttle = true;

        bool overlapAtSpawn = false;
        foreach (TrainVehicle vehicle in follower.Vehicles)
            if (leader.OccupiesEdge(vehicle.Pose.Edge))
                overlapAtSpawn = true;
        errors += Check(!overlapAtSpawn,
            "follower spawned on an edge already occupied by the leader");
        bool overlap = overlapAtSpawn;
        int steps = 0;
        for (; steps < 7200; steps++)
        {
            sim.Advance(FixedDt);
            foreach (TrainVehicle vehicle in follower.Vehicles)
                if (leader.OccupiesEdge(vehicle.Pose.Edge))
                    overlap = true;
            if (overlap)
                break;
            if (follower.BlockedFrames > 0 && MathF.Abs(follower.Speed) == 0f)
                break;
        }
        Console.WriteLine($"passage[occupancy]: follower stopped after " +
                          $"{steps * FixedDt:F1} s, {follower.BlockedFrames} " +
                          $"blocked frame(s), speed {MathF.Abs(follower.Speed):F3} " +
                          $"m/s, overlap {(overlap ? "YES" : "no")}");
        errors += Check(!overlap,
            "follower entered an edge occupied by the leader at the passage");
        errors += Check(follower.BlockedFrames > 0,
            "follower never hit the occupancy gate at the passage");
        errors += Check(MathF.Abs(follower.Speed) < 0.01f,
            $"follower did not stop (v {MathF.Abs(follower.Speed):F3})");
        return errors;
    }
}
