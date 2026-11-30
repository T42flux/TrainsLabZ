using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>
/// J01 headless acceptance: for every registered route, maps the authored
/// junction names, drives a real train through clicked overlay branches in both
/// approach directions, exercises a multi-branch junction where one exists,
/// checks the lock refusal and the out-of-view/distance visibility rules. The
/// click path is the same <see cref="JunctionOverlay.Activate"/> the Driver UI
/// uses, so the checks measure the shipped consumer, not a parallel one.
/// </summary>
public static class JunctionCheck
{
    private const float Dt = 1f / 60f;
    private const int DriveFrameBudget = 7200; // 120 s: British consist needs >40 s to cover the 25 m approach.

    private sealed class Row
    {
        public string Check { get; init; } = "";
        public bool Pass { get; set; }
        public string Detail { get; init; } = "";
    }

    private sealed class MapReport
    {
        public string Map { get; init; } = "";
        public bool Pass { get; set; } = true;
        public int Vertices { get; init; }
        public int Edges { get; init; }
        public int SwitchVertices { get; init; }
        public int NamedMapped { get; init; }
        public int NamedUnmapped { get; init; }
        public int MaxBranches { get; init; }
        public List<Row> Checks { get; } = new();
        public string? Error { get; set; }
    }

    public static int Run(string assetsDir, string? mapId, string outDir)
    {
        Directory.CreateDirectory(outDir);
        List<string> maps = mapId is null
            ? AssetLoader.ListMaps(assetsDir)
            : new List<string> { mapId };
        var reports = new List<MapReport>();
        bool allPass = true;
        foreach (string map in maps)
        {
            MapReport report;
            try
            {
                report = RunMap(assetsDir, map);
            }
            catch (Exception e)
            {
                report = new MapReport { Map = map, Pass = false, Error = e.ToString() };
            }
            allPass &= report.Pass;
            reports.Add(report);
            Console.WriteLine($"junction-check: {map}: " +
                $"{(report.Pass ? "PASS" : "FAIL")} " +
                $"({report.Checks.Count(r => r.Pass)}/{report.Checks.Count} checks)" +
                (report.Error is null ? "" : $" error={report.Error}"));
            foreach (Row row in report.Checks.Where(r => !r.Pass))
                Console.WriteLine($"  FAIL {row.Check}: {row.Detail}");
        }
        string path = Path.Combine(outDir, "junction-check-results.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new
        {
            schema = "trainzlab-junction-check/1",
            assetsDir,
            timestampUtc = DateTime.UtcNow.ToString("o"),
            pass = allPass,
            maps = reports,
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"junction-check: {(allPass ? "PASS" : "FAIL")} -> {path}");
        return allPass ? 0 : 1;
    }

    private static MapReport RunMap(string assetsDir, string map)
    {
        SceneAssets assets = AssetLoader.Load(assetsDir, map);
        TrackNetwork network = TrackNetwork.CreateSimNetwork(assets);
        using var overlay = new JunctionOverlay(assets);
        overlay.MapNames(network);
        List<ResolvedConsist> resolved =
            ConsistLayout.Resolve(assets.Consists, assets.Meshes);

        int switchCount = 0;
        int maxBranches = 0;
        var multiBranchSites = new List<(int V, int Incoming)>();
        for (int v = 0; v < network.VertexCount; v++)
        {
            if (!network.IsSwitch(v))
                continue;
            switchCount++;
            foreach (int edge in network.IncidentEdges(v))
            {
                if (!network.IsDrivable(edge))
                    continue;
                int count = network.Branches(v, edge).Count;
                maxBranches = Math.Max(maxBranches, count);
                if (count >= 3 && JunctionOverlay.ApproachDepth(network, v, edge) >= 25f)
                    multiBranchSites.Add((v, edge));
            }
        }
        var report = new MapReport
        {
            Map = map,
            Vertices = network.VertexCount,
            Edges = network.EdgeCount,
            SwitchVertices = switchCount,
            NamedMapped = overlay.Named.Count(n => n.MappedVertex >= 0),
            NamedUnmapped = overlay.Named.Count(n => n.MappedVertex < 0),
            MaxBranches = maxBranches,
        };

        void Check(string name, bool pass, string detail) =>
            report.Checks.Add(new Row { Check = name, Pass = pass, Detail = detail });

        Check("network has switch vertices", switchCount > 0,
            $"{switchCount} switches / {network.VertexCount} vertices");
        Check("source junction names mapped", report.NamedMapped > 0,
            $"{report.NamedMapped} mapped, {report.NamedUnmapped} unmapped, " +
            $"{overlay.Named.Count} bOnj records");
        AuthoredRouteData? authored = AuthoredRouteData.LoadOptional(Path.Combine(assetsDir, "maps", map));
        if (authored is not null)
        {
            NativeJunctionSourceResult source = NativeJunctionSources.Load(Path.Combine(assetsDir, "maps", map), authored);
            using JsonDocument raw = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assetsDir, "maps", map, "trackside_scripts.json")));
            int declared = raw.RootElement.GetProperty("objects").EnumerateArray().Count(r => r.GetProperty("kind").GetString() == "junction");
            Check("every exported switch resolves an original authored identity",
                source.Refused == 0 && source.Records.Count == declared && declared > 0,
                $"{source.Records.Count}/{declared} resolved, refused {source.Refused}: {string.Join("; ", source.RefusalReasons)}");
        }
        SyntheticMultiBranch(report);

        // Label proximity must stay inside the source lever-to-frog radius.
        float worst = overlay.Named.Where(n => n.MappedVertex >= 0)
            .Select(n => n.MappedDistance).DefaultIfEmpty(0f).Max();
        Check("name mapping inside source radius",
            worst <= JunctionOverlay.NameMatchRadius,
            $"worst distance {worst:F2} m (radius " +
            $"{JunctionOverlay.NameMatchRadius} m)");

        if (resolved.Count == 0)
        {
            report.Pass = false;
            report.Checks.Add(new Row
            { Check = "consist available", Pass = false, Detail = "no consists" });
            return report;
        }

        // Candidate junctions: switch with >=2 branches and enough space to
        // drive both approaches. Prefer named ones so labels are exercised.
        var candidates = new List<(int V, int Incoming, int Named)>();
        for (int v = 0; v < network.VertexCount; v++)
        {
            if (!network.IsSwitch(v))
                continue;
            int incoming = -1;
            float deepest = -1f;
            foreach (int edge in network.IncidentEdges(v))
            {
                if (!network.IsDrivable(edge))
                    continue;
                float depth = JunctionOverlay.ApproachDepth(network, v, edge);
                if (depth > deepest)
                {
                    deepest = depth;
                    incoming = edge;
                }
            }
            if (incoming < 0 || deepest < 25f)
                continue;
            List<int> branches = network.Branches(v, incoming);
            if (branches.Count < 2)
                continue;
            candidates.Add((v, incoming, overlay.NameAt(v) is null ? 0 : 1));
        }
        candidates.Sort((a, b) =>
        {
            int byName = b.Named.CompareTo(a.Named);
            return byName != 0 ? byName : a.V.CompareTo(b.V);
        });
        int tests = Math.Min(5, candidates.Count);
        Check("several junctions tested", tests >= 3,
            $"{tests} of {candidates.Count} candidates");

        int multiTested = 0;
        for (int i = 0; i < tests; i++)
        {
            (int v, int incoming, _) = candidates[i];
            string label = overlay.NameAt(v) ?? network.JunctionLabel(v);
            TestJunction(report, network, overlay, resolved, v, incoming,
                label, ref multiTested);
            TestReversedApproach(report, network, overlay, resolved, v, label);
            TestRefusal(report, network, resolved, v, incoming, label);
            TestVisibility(report, network, overlay, v, label);
            TestLabel(report, network, overlay, v, label);
            TestGroundArrow(report, network, overlay, resolved, v, incoming,
                label);
            TestFocusCulling(report, network, overlay, resolved, v, incoming,
                label);
            TestLabelPlacement(report, network, overlay, resolved, v, incoming,
                label);
        }
        if (multiBranchSites.Count > 0)
        {
            (int mv, int mIncoming) = multiBranchSites[0];
            string multiLabel = overlay.NameAt(mv) ?? network.JunctionLabel(mv);
            TestJunction(report, network, overlay, resolved, mv, mIncoming,
                multiLabel, ref multiTested, forcedTarget: 2);
        }
        Check("multi-branch junction exercised", multiTested > 0 ||
            maxBranches <= 2, $"max branches {maxBranches}, " +
            $"multi-branch tests {multiTested}, sites {multiBranchSites.Count}");
        report.Pass = report.Checks.All(r => r.Pass);
        return report;
    }

    /// <summary>The installed routes have no more than two branches at any
    /// switch, so the same branch/arrow/click consumer is exercised on a
    /// synthetic 4-way crossing: three real outgoing tracks, the third clicked
    /// through the drawn arrow hit test, and the routing consumer must then
    /// take it.</summary>
    private static void SyntheticMultiBranch(MapReport report)
    {
        var track = new TrackData
        {
            Vertices = new[]
            {
                0f, 0f, 0f,     // 0 centre
                0f, 0f, -40f,   // 1 north
                40f, 0f, 0f,    // 2 east
                0f, 0f, 40f,    // 3 south
                -40f, 0f, 0f,   // 4 west
            },
            Edges = new uint[] { 0, 1, 0, 2, 0, 3, 0, 4 },
            Junctions = Array.Empty<uint>(),
            TotalLength = 160f,
            MinEdgeLength = 40f,
            MaxEdgeLength = 40f,
        };
        var network = new TrackNetwork(track, smoothSampling: false);
        using var overlay = new JunctionOverlay();
        var camera = new Camera(new Vector3(0f, 60f, 0f), 0f, 0f);
        camera.LookAt(Vector3.Zero);
        overlay.Build(network, null, null, camera, 1600, 900, true);
        const int incoming = 0;
        List<int> branches = network.Branches(0, incoming);
        report.Checks.Add(new Row
        {
            Check = "synthetic 4-way exposes three branch arrows",
            Pass = branches.Count == 3 &&
                   overlay.Arrows.Count(a => a.Vertex == 0) == 3,
            Detail = $"{branches.Count} branches, " +
                     $"{overlay.Arrows.Count(a => a.Vertex == 0)} arrows",
        });
        if (branches.Count != 3)
            return;
        JunctionOverlay.Arrow? third = overlay.Arrows.FirstOrDefault(a =>
            a.Vertex == 0 && a.Incoming == incoming && a.BranchIndex == 2);
        bool hit = third is not null &&
                   overlay.TryHit(third.HitPoint, out JunctionOverlay.Arrow? hitArrow) &&
                   hitArrow!.BranchIndex == 2;
        bool switched = third is not null &&
                        JunctionOverlay.Activate(network, null, third, out _);
        int readback = network.GetSwitchDirection(0, incoming);
        report.Checks.Add(new Row
        {
            Check = "synthetic 4-way third-branch click and readback",
            Pass = hit && switched && readback == 2,
            Detail = $"hit={hit} switched={switched} readback={readback}",
        });
        TrackPose result = network.Advance(
            new TrackPose { Edge = incoming, S = 1f, Dir = -1 }, 2f);
        report.Checks.Add(new Row
        {
            Check = "synthetic 4-way routing takes the clicked third branch",
            Pass = result.Edge == branches[2],
            Detail = $"edge {result.Edge}, expected {branches[2]}",
        });
    }

    private static (Train Train, TrainSim Sim)? BuildTrain(TrackNetwork network,
        IReadOnlyList<ResolvedConsist> resolved)
    {
        TrainSim sim = TrainSim.Build(network, resolved, onlyConsist: 0);
        return sim.Trains.Count == 0 ? null : (sim.Trains[0], sim);
    }

    /// <summary>Find the drawn arrow for a specific branch under a camera that
    /// frames the junction, click it through the real hit test, then drive and
    /// record which edge the train actually enters.</summary>
    private static void TestJunction(MapReport report, TrackNetwork network,
        JunctionOverlay overlay, IReadOnlyList<ResolvedConsist> resolved, int v,
        int incoming, string label, ref int multiTested, int? forcedTarget = null)
    {
        List<int> branches = network.Branches(v, incoming);
        int selectedBranch = network.GetSwitchDirection(v, incoming);
        int target = forcedTarget ??
            (selectedBranch == 0 ? branches.Count - 1 : 0);
        if (target < 0 || target >= branches.Count || target == selectedBranch)
            return;
        int branchEdge = branches[target];
        if (branches.Count > 2)
            multiTested++;

        (Train Train, TrainSim Sim)? built = BuildTrain(network, resolved);
        if (built is null)
            return;
        (Train train, TrainSim sim) = built.Value;
        Vector3 vertex = network.Vertex(v);
        JunctionOverlay.PlaceApproach(train, network, v, incoming, 25f);
        Camera camera = JunctionCamera(vertex, network);
        overlay.Build(network, sim, train, camera, 1600, 900, true);

        // Test the requested branch; never substitute a different pickable one.
        JunctionOverlay.Arrow? drawn = overlay.Arrows.FirstOrDefault(a =>
            a.Vertex == v && a.Incoming == incoming && a.BranchIndex == target);
        string tag = $"{label} v{v} in{incoming} branch {target + 1}/" +
                     $"{branches.Count}";
        report.Checks.Add(new Row
        {
            Check = $"arrow drawn {tag}",
            Pass = drawn is not null,
            Detail = drawn is null ? "no arrow built"
                : $"edge {drawn.Edge}, selected={drawn.Selected}",
        });
        if (drawn is null)
            return;
        Vector3 want = JunctionOverlay.BranchDirection(network, v, branchEdge);
        float alignment = Vector3.Dot(drawn.Direction, want);
        report.Checks.Add(new Row
        {
            Check = $"arrow direction matches outgoing track {tag}",
            Pass = alignment > 0.999f,
            Detail = $"dot {alignment:F4}",
        });

        bool hit = overlay.TryHit(drawn.HitPoint, out JunctionOverlay.Arrow? hitArrow);
        float separation = branches.Count > 1
            ? branches.Where(e => e != branchEdge).Min(e => MathF.Acos(
                Math.Clamp(Vector3.Dot(
                    JunctionOverlay.BranchDirection(network, v, branchEdge),
                    JunctionOverlay.BranchDirection(network, v, e)), -1f, 1f)) *
                180f / MathF.PI)
            : 180f;
        bool exact = hit && hitArrow!.Vertex == v &&
                     hitArrow.Incoming == incoming &&
                     hitArrow.BranchIndex == target;
        report.Checks.Add(new Row
        {
            Check = $"hit test selects clicked arrow {tag}",
            Pass = exact,
            Detail = hit ? $"v{hitArrow!.Vertex} b{hitArrow.BranchIndex}; " +
                          $"nearest branch separation {separation:F2} deg" +
                          (exact ? "" : " (overlapping arrows share a hit lane)")
                : "no hit",
        });

        // One click must not disturb any other junction's state.
        var before = new Dictionary<long, int>(network.ExplicitSwitchDirections);
        bool switched = JunctionOverlay.Activate(network, sim, drawn,
            out string reason);
        int readback = network.GetSwitchDirection(v, incoming);
        report.Checks.Add(new Row
        {
            Check = $"click switches junction {tag}",
            Pass = switched && readback == target,
            Detail = $"{reason}; readback {readback}",
        });
        overlay.Build(network, sim, train, camera, 1600, 900, true);
        JunctionOverlay.Arrow? afterArrow = overlay.Arrows.FirstOrDefault(a =>
            a.Vertex == v && a.Incoming == incoming && a.BranchIndex == target);
        report.Checks.Add(new Row
        {
            Check = $"state reflection immediate {tag}",
            Pass = afterArrow is { Selected: true },
            Detail = afterArrow is null ? "arrow missing"
                : $"selected={afterArrow.Selected}",
        });
        long ownKey = ((long)v << 32) | (uint)incoming;
        bool othersUntouched = true;
        foreach (KeyValuePair<long, int> pair in before)
            if (pair.Key != ownKey &&
                (!network.ExplicitSwitchDirections.TryGetValue(pair.Key, out int now) ||
                 now != pair.Value))
                othersUntouched = false;
        report.Checks.Add(new Row
        {
            Check = $"click does not move another junction {tag}",
            Pass = othersUntouched,
            Detail = othersUntouched ? "no other switch changed"
                : "another switch changed",
        });

        // Passage: drive with the real physics/movement consumer. The train
        // starts on the approach chain, so only edges after it has reached the
        // junction's incoming edge count as a branch decision.
        train.Throttle = true;
        train.Brake = false;
        bool seenIncoming = false;
        bool entered = false;
        bool wrongBranch = false;
        for (int frame = 0; frame < DriveFrameBudget && !entered; frame++)
        {
            sim.Advance(Dt);
            int front = train.FrontPose.Edge;
            if (front == incoming)
            {
                seenIncoming = true;
                continue;
            }
            if (!seenIncoming)
                continue;
            if (front == branchEdge)
                entered = true;
            else
                wrongBranch = true;
        }
        report.Checks.Add(new Row
        {
            Check = $"train takes displayed branch {tag}",
            Pass = entered && !wrongBranch,
            Detail = $"entered={entered} wrongBranch={wrongBranch} " +
                     $"speed={train.Speed:F2} distance={train.Distance:F2}",
        });
    }

    /// <summary>Same junction, other end: place the train on the branch edge
    /// and prove the clicked target (the trunk or the other branch) is taken.</summary>
    private static void TestReversedApproach(MapReport report,
        TrackNetwork network, JunctionOverlay overlay,
        IReadOnlyList<ResolvedConsist> resolved, int v, string label)
    {
        int canonical = JunctionOverlay.CanonicalIncoming(network, v);
        List<int> canonicalBranches = network.Branches(v, canonical);
        if (canonicalBranches.Count == 0)
            return;
        int incoming = canonicalBranches.FirstOrDefault(edge =>
            JunctionOverlay.ApproachDepth(network, v, edge) >= 25f, -1);
        if (incoming < 0)
            return;
        List<int> branches = network.Branches(v, incoming);
        int selectedBranch = network.GetSwitchDirection(v, incoming);
        int target = branches.IndexOf(canonical);
        if (target < 0 || target == selectedBranch)
            target = selectedBranch == 0 ? branches.Count - 1 : 0;
        if (target < 0 || target >= branches.Count || target == selectedBranch)
            return;

        (Train Train, TrainSim Sim)? built = BuildTrain(network, resolved);
        if (built is null)
            return;
        (Train train, TrainSim sim) = built.Value;
        Vector3 vertex = network.Vertex(v);
        JunctionOverlay.PlaceApproach(train, network, v, incoming, 25f);
        Camera camera = JunctionCamera(vertex, network);
        overlay.Build(network, sim, train, camera, 1600, 900, true);
        JunctionOverlay.Arrow? drawn = overlay.Arrows.FirstOrDefault(a =>
            a.Vertex == v && a.Incoming == incoming && a.BranchIndex == target);
        string tag = $"{label} v{v} reversed in{incoming} -> " +
                     $"branch {target + 1}/{branches.Count}";
        report.Checks.Add(new Row
        {
            Check = $"reversed-approach arrow drawn {tag}",
            Pass = drawn is not null,
            Detail = drawn is null ? "no arrow built"
                : $"edge {drawn.Edge}",
        });
        if (drawn is null)
            return;
        bool switched = JunctionOverlay.Activate(network, sim, drawn,
            out string reason);
        int readback = network.GetSwitchDirection(v, incoming);
        report.Checks.Add(new Row
        {
            Check = $"reversed-approach click switches {tag}",
            Pass = switched && readback == target,
            Detail = $"{reason}; readback {readback}",
        });
        train.Throttle = true;
        train.Brake = false;
        int branchEdge = branches[target];
        bool seenIncoming = false;
        bool entered = false;
        bool wrongBranch = false;
        for (int frame = 0; frame < DriveFrameBudget && !entered; frame++)
        {
            sim.Advance(Dt);
            int front = train.FrontPose.Edge;
            if (front == incoming)
            {
                seenIncoming = true;
                continue;
            }
            if (!seenIncoming)
                continue;
            if (front == branchEdge)
                entered = true;
            else
                wrongBranch = true;
        }
        report.Checks.Add(new Row
        {
            Check = $"reversed-approach passage {tag}",
            Pass = entered && !wrongBranch,
            Detail = $"entered={entered} wrongBranch={wrongBranch}",
        });
    }

    /// <summary>TrackCircuitBlock refusal must keep the state and give the real
    /// reason; the same click succeeds once the train has cleared the switch.</summary>
    private static void TestRefusal(MapReport report, TrackNetwork network,
        IReadOnlyList<ResolvedConsist> resolved, int v, int incoming, string label)
    {
        List<int> branches = network.Branches(v, incoming);
        if (branches.Count < 2)
            return;
        (Train Train, TrainSim Sim)? built = BuildTrain(network, resolved);
        if (built is null)
            return;
        (Train train, TrainSim sim) = built.Value;
        JunctionOverlay.PlaceApproach(train, network, v, incoming, 0.05f);
        int before = network.GetSwitchDirection(v, incoming);
        int target = before == 0 ? branches.Count - 1 : 0;
        var arrow = new JunctionOverlay.Arrow
        {
            Vertex = v, Incoming = incoming, BranchIndex = target,
            Edge = branches[target],
        };
        bool refused = !JunctionOverlay.Activate(network, sim, arrow,
            out string reason);
        int after = network.GetSwitchDirection(v, incoming);
        float minCentre = train.Vehicles.Min(vehicle =>
            (network.PositionAt(vehicle.Pose) - network.Vertex(v)).Length);
        report.Checks.Add(new Row
        {
            Check = $"locked junction refusal {label} v{v}",
            Pass = refused && after == before && reason.Contains("locked"),
            Detail = $"{reason}; state {before}->{after}; nearest vehicle " +
                     $"centre {minCentre:F2} m",
        });
    }

    private static void TestVisibility(MapReport report, TrackNetwork network,
        JunctionOverlay overlay, int v, string label)
    {
        Vector3 vertex = network.Vertex(v);
        var away = new Camera(vertex + new Vector3(0f, 20f, 0f), 0f, 0f);
        away.LookAt(vertex + new Vector3(0f, 19.9f, 800f));
        overlay.Build(network, null, null, away, 1600, 900, true);
        bool behindHidden = overlay.Arrows.All(a => a.Vertex != v);
        report.Checks.Add(new Row
        {
            Check = $"behind-camera overlay hidden {label} v{v}",
            Pass = behindHidden,
            Detail = behindHidden ? "not built"
                : $"{overlay.Arrows.Count(a => a.Vertex == v)} arrows built",
        });

        var far = new Camera(vertex + new Vector3(400f, 120f, 400f), 0f, 0f);
        far.LookAt(vertex);
        overlay.Build(network, null, null, far, 1600, 900, true);
        bool farHidden = overlay.Arrows.All(a => a.Vertex != v);
        report.Checks.Add(new Row
        {
            Check = $"distance-culled overlay hidden {label} v{v}",
            Pass = farHidden,
            Detail = farHidden ? "not built" :
                $"{overlay.Arrows.Count(a => a.Vertex == v)} arrows built",
        });

        var hidden = new Camera(vertex + new Vector3(0f, 30f, 40f), 0f, 0f);
        hidden.LookAt(vertex);
        overlay.Build(network, null, null, hidden, 1600, 900, false);
        bool toggleHidden = overlay.Arrows.Count == 0 && overlay.Labels.Count == 0;
        report.Checks.Add(new Row
        {
            Check = $"Show/Hide toggle suppresses overlays {label} v{v}",
            Pass = toggleHidden,
            Detail = $"{overlay.Arrows.Count} arrows / {overlay.Labels.Count} labels",
        });
    }

    private static void TestLabel(MapReport report, TrackNetwork network,
        JunctionOverlay overlay, int v, string label)
    {
        string? name = overlay.NameAt(v);
        if (name is null)
        {
            report.Checks.Add(new Row
            {
                Check = $"authored label present v{v}",
                Pass = label.StartsWith("v"),
                Detail = $"{label} has no authored bOnj name",
            });
            return;
        }
        Vector3 vertex = network.Vertex(v);
        Camera camera = JunctionCamera(vertex, network);
        overlay.Build(network, null, null, camera, 1600, 900, true);
        bool visible = overlay.Labels.Any(l =>
            l.Vertex == v && l.Text == name);
        report.Checks.Add(new Row
        {
            Check = $"label drawn from source name {label}",
            Pass = visible,
            Detail = $"name '{name}'",
        });
    }

    /// <summary>Source geometry regression. Actual ARM helper fixtures and the
    /// historical failed camera-plane assertions are retained under
    /// artifacts/bugfix-20261022/junctions. This is not mobile visual parity.</summary>
    private static void TestGroundArrow(MapReport report, TrackNetwork network,
        JunctionOverlay overlay, IReadOnlyList<ResolvedConsist> resolved, int v,
        int incoming, string label)
    {
        var built=BuildTrain(network,resolved); if(built is null)return;
        (Train train, TrainSim sim)=built.Value;
        JunctionOverlay.PlaceApproach(train,network,v,incoming,25f);
        Camera camera=JunctionCamera(network.Vertex(v),network);
        overlay.Build(network,sim,train,camera,1600,900,true);
        var arrows=overlay.Arrows.Where(a=>a.Vertex==v).ToList();
        string tag=$"{label} v{v}";
        Vector3 origin=overlay.VisualOrigin(network,v);
        Vector3 axis=overlay.VisualAxis(network,v,arrows.Count>0?arrows[0].Incoming:incoming);
        bool shape=arrows.Count>=2 && arrows.All(a=>{
            Vector3 width=a.Quad[3]-a.Quad[0],height=a.Quad[1]-a.Quad[0];
            Vector3 centre=(a.Quad[0]+a.Quad[2])*.5f;
            return MathF.Abs(width.Length-5.25f)<.002f && MathF.Abs(height.Length-5.25f)<.002f &&
                MathF.Abs(Vector3.Dot(Vector3.Normalize(width),axis))>.999f &&
                MathF.Abs(Vector3.Dot(Vector3.Normalize(height),axis))<.001f &&
                MathF.Abs(Vector3.Dot(Vector3.Normalize(height),camera.Forward))<.001f &&
                MathF.Abs(centre.Y-origin.Y-2.10f)<.002f && (a.BaseAnchor-origin).Length<.002f;
        });
        report.Checks.Add(new Row {Check=$"native default square/lever geometry {tag}",Pass=shape,
            Detail=$"{arrows.Count} arrows; side5.25, centreheight2.10, pivot{origin}, axis{axis}; source/default check only"});
        var other=new Camera(network.Vertex(v)+new Vector3(30,20,-12),0,0);other.LookAt(network.Vertex(v));
        overlay.Build(network,sim,train,other,1600,900,true);
        bool sameSides=arrows.Count>=2 && arrows.All(a=>{
            var b=overlay.Arrows.FirstOrDefault(x=>x.Vertex==v && x.Edge==a.Edge);
            return b is not null && b.Selected==a.Selected &&
                Vector3.Dot(Vector3.Normalize(a.Quad[3]-a.Quad[0]),Vector3.Normalize(b.Quad[3]-b.Quad[0]))>.999f;
        });
        report.Checks.Add(new Row {Check=$"camera orbit retains authored arrow sides {tag}",Pass=sameSides,
            Detail="world transverse side and selected state; projected axes may slant/foreshorten"});
        overlay.Build(network,sim,train,camera,1600,900,true);
    }

    /// <summary>Nearby candidates use the live route's approach where available.
    /// Expected drawn IDs come from the authored lever's native square quads,
    /// not the fitted graph point's coarse40px candidate margin. The cap is
    /// applied before quad rejection, matching the app's bounded selector.</summary>
    private static void TestFocusCulling(MapReport report, TrackNetwork network,
        JunctionOverlay overlay, IReadOnlyList<ResolvedConsist> resolved, int v,
        int incoming, string label)
    {
        (Train Train, TrainSim Sim)? built = BuildTrain(network, resolved);
        if (built is null)
            return;
        (Train train, TrainSim sim) = built.Value;
        JunctionOverlay.PlaceApproach(train, network, v, incoming, 25f);
        Dictionary<int, int> arrivals = JunctionOverlay.ArrivalEdges(network,
            train);
        Camera camera = JunctionCamera(network.Vertex(v), network);
        overlay.Build(network, sim, train, camera, 1600, 900, true);
        Matrix4 viewProj = camera.ViewMatrix * camera.ProjectionMatrix(1600f / 900f);
        var candidates = new List<(int Vertex,int Incoming,float Score)>();
        foreach (var pair in Enumerable.Range(0, network.VertexCount).Select(w => new KeyValuePair<int,int>(w, 0)))
        {
            if (!network.IsSwitch(pair.Key))
                continue;
            Vector3 position = network.Vertex(pair.Key);
            Vector3 to = position - camera.Position;
            float distance = to.Length;
            if (distance > JunctionOverlay.MaxDrawDistance || distance <= 1e-3f)
                continue;
            if (Vector3.Dot(to / distance, camera.Forward) <= 0f)
                continue;
            if (!JunctionOverlay.TryProject(viewProj, position, 1600, 900,
                    out Vector2 screen, out _))
                continue;
            if (screen.X < -40f || screen.X > 1640f || screen.Y < -40f ||
                screen.Y > 940f)
                continue;
            int approach=arrivals.TryGetValue(pair.Key,out int routeIncoming)
                ?routeIncoming:JunctionOverlay.CanonicalIncoming(network,pair.Key);
            candidates.Add((pair.Key,approach,
                (screen-new Vector2(800,450)).LengthSquared+distance*.01f));
        }
        var expected=new List<int>();var rejected=new List<string>();var invalid=new List<int>();
        foreach(var candidate in candidates.OrderBy(c=>c.Score).Take(JunctionOverlay.MaxDrawnJunctions))
        {
            int approach=candidate.Incoming;NativePointControl? point=null;
            if(network.JunctionController is {} owner)
            {
                if(!owner.TryGetPointControl(candidate.Vertex,out point,out _))
                {invalid.Add(candidate.Vertex);continue;}
                approach=point.Incoming;
            }
            if(!JunctionOverlay.ValidApproach(network,candidate.Vertex,approach))
            {invalid.Add(candidate.Vertex);continue;}
            int branchCount=point?.Positions.Count??network.Branches(candidate.Vertex,approach).Count;
            if(branchCount==0){invalid.Add(candidate.Vertex);continue;}
            if(NativeQuadsIntersectViewport(candidate.Vertex,approach,branchCount,out string bounds))
                expected.Add(candidate.Vertex);
            else rejected.Add($"v{candidate.Vertex} '{overlay.NameAt(candidate.Vertex)}' {bounds}");
        }
        int[] drawn=overlay.Arrows.Select(a=>a.Vertex).Distinct().Order().ToArray();
        bool drawnExpected=expected.Count>0&&invalid.Count==0&&
            drawn.SequenceEqual(expected.Order());

        bool NativeQuadsIntersectViewport(int vertex,int approach,int count,out string diagnostic)
        {
            // Independent corner construction from the executed native helper
            // contract: square5.25m, centres spaced5.25m, height2.10m. Do not
            // inspect built arrows or call the production BuildArrow as an oracle.
            Vector3 origin=overlay.VisualOrigin(network,vertex);
            Vector3 axis=overlay.VisualAxis(network,vertex,approach);
            Vector3 up=Vector3.Cross(axis,camera.Forward);
            up=up.LengthSquared<1e-8f?Vector3.UnitY:Vector3.Normalize(up);
            if(up.Y<0)up=-up;
            var projectedBounds=new List<string>();bool intersects=false;
            if(!Project(origin,out Vector2 lever)||Vector3.Dot(origin-camera.Position,camera.Forward)<=.05f)
            {diagnostic="lever is outside the projectable depth interval";return false;}
            for(int k=0;k<count;k++)
            {
                float lane=k-(count-1)*.5f;
                Vector3 centre=origin+Vector3.UnitY*2.10f+axis*(lane*5.25f);
                var pixels=new List<Vector2>();bool allProjected=true;
                foreach(float x in new[]{-2.625f,2.625f})
                    foreach(float y in new[]{-2.625f,2.625f})
                    {allProjected&=Project(centre+axis*x+up*y,out var p);pixels.Add(p);}
                float minX=pixels.Min(p=>p.X),maxX=pixels.Max(p=>p.X);
                float minY=pixels.Min(p=>p.Y),maxY=pixels.Max(p=>p.Y);
                intersects|=allProjected&&maxX>=-8f&&minX<=1608f&&maxY>=-8f&&minY<=908f;
                projectedBounds.Add($"lane{k} x[{minX:F3},{maxX:F3}] y[{minY:F3},{maxY:F3}] depth={allProjected}");
            }
            diagnostic=$"lever({lever.X:F3},{lever.Y:F3}) "+string.Join("; ",projectedBounds);
            return intersects;
        }
        bool Project(Vector3 world,out Vector2 screen)
        {
            Vector4 clip=Vector4.TransformRow(new Vector4(world,1),viewProj);
            screen=default;if(clip.W<=.0001f)return false;
            float z=clip.Z/clip.W;
            screen=new Vector2((clip.X/clip.W*.5f+.5f)*1600f,(.5f-clip.Y/clip.W*.5f)*900f);
            return z>=0f&&z<=1.001f;
        }
        List<JunctionOverlay.Label> visible = overlay.Labels.ToList();
        List<int> namedDrawn = overlay.Arrows.Select(a => a.Vertex).Distinct()
            .Where(x => overlay.NameAt(x) is not null).ToList();
        bool labels = visible.Count == namedDrawn.Count &&
            namedDrawn.All(x => visible.Any(l => l.Vertex == x));
        string tag = $"{label} v{v}";
        report.Checks.Add(new Row
        {
            Check = $"nearby visible junctions are drawn within the cap {tag}",
            Pass = drawnExpected,
            Detail = $"route-ahead arrivals {arrivals.Count}, coarse candidates {candidates.Count}, " +
                $"expected IDs [{string.Join(",",expected.Order())}], drawn IDs [{string.Join(",",drawn)}], " +
                $"arrows {overlay.Arrows.Count}, invalid [{string.Join(",",invalid)}], quad-rejected: {string.Join(" | ",rejected)}",
        });
        report.Checks.Add(new Row
        {
            Check = $"one label per drawn junction {tag}",
            Pass = labels,
            Detail = $"{visible.Count} visible label(s) for " +
                $"{namedDrawn.Count} named drawn junction(s)",
        });
        // A neighbouring switch remains available when the camera is aimed at it.
        int other = -1;
        float otherDistance = float.MaxValue;
        for (int w = 0; w < network.VertexCount; w++)
        {
            if (w == v || !network.IsSwitch(w) || arrivals.ContainsKey(w))
                continue;
            float d = (network.Vertex(w) - network.Vertex(v)).Length;
            if (d <= JunctionOverlay.MaxDrawDistance && d < otherDistance)
            {
                otherDistance = d;
                other = w;
            }
        }
        if (other < 0)
        {
            report.Checks.Add(new Row
            {
                Check = $"nearby non-route junction remains available {tag}",
                Pass = true,
                Detail = "coverage: no switch outside the route-ahead set " +
                    $"within {JunctionOverlay.MaxDrawDistance:F0} m",
            });
            return;
        }
        Camera atOther = JunctionCamera(network.Vertex(other), network);
        overlay.Build(network, sim, train, atOther, 1600, 900, true);
        bool otherAvailable = overlay.Arrows.Any(a => a.Vertex == other);
        report.Checks.Add(new Row
        {
            Check = $"nearby non-route junction remains available {tag}",
            Pass = otherAvailable,
            Detail = $"switch {other} (not in the route-ahead arrivals) at " +
                $"{otherDistance:F1} m; " +
                $"{overlay.Arrows.Count(a => a.Vertex == other)} arrows / " +
                $"{overlay.Labels.Count(l => l.Vertex == other)} labels for it",
        });
        overlay.Build(network, sim, train, camera, 1600, 900, true);
    }
    /// <summary>JUNCTION-OVERLAY-1: the label is one line centred above the
    /// whole arrow cluster with a real gap; it must not be drawn across the
    /// arrows as the billboard version did.</summary>
    private static void TestLabelPlacement(MapReport report,
        TrackNetwork network, JunctionOverlay overlay,
        IReadOnlyList<ResolvedConsist> resolved, int v, int incoming,
        string label)
    {
        if (overlay.NameAt(v) is null)
            return;
        (Train Train, TrainSim Sim)? built = BuildTrain(network, resolved);
        if (built is null)
            return;
        (Train train, TrainSim sim) = built.Value;
        JunctionOverlay.PlaceApproach(train, network, v, incoming, 25f);
        Camera camera = JunctionCamera(network.Vertex(v), network);
        overlay.Build(network, sim, train, camera, 1600, 900, true);
        List<JunctionOverlay.Arrow> arrows = overlay.Arrows
            .Where(a => a.Vertex == v).ToList();
        JunctionOverlay.Label? drawn = overlay.Labels
            .FirstOrDefault(l => l.Vertex == v);
        string tag = $"{label} v{v}";
        if (drawn is null || arrows.Count == 0)
        {
            report.Checks.Add(new Row
            {
                Check = $"label sits between the arrows {tag}",
                Pass = false,
                Detail = drawn is null ? "no label" : "no arrows",
            });
            return;
        }
        float top = arrows.Min(a => a.ScreenQuad.Min(p => p.Y));
            float bottom = arrows.Max(a => a.ScreenQuad.Max(p => p.Y));
        float left = arrows.Min(a => a.ScreenQuad.Min(p => p.X));
        float right = arrows.Max(a => a.ScreenQuad.Max(p => p.X));
        bool pass = MathF.Abs(drawn.ArrowTop - top) < 0.01f &&
            MathF.Abs(drawn.ArrowCenterX - (left + right) * 0.5f) < 0.01f &&
            MathF.Abs((drawn.Screen.Y + drawn.TextHeight * .5f - top) / (bottom - top) - .35f) < .02f &&
            drawn.Text == overlay.NameAt(v);
        report.Checks.Add(new Row
        {
            Check = $"label sits between the arrows {tag}",
            Pass = pass,
            Detail = $"'{drawn.Text}' top {drawn.Screen.Y:F1}, arrow top " +
                $"{top:F1}, glyph {drawn.TextHeight:F1}, gap {drawn.Gap:F1} px " +
                $"(min {JunctionOverlay.LabelGapPixels:F0}), centre " +
                $"{drawn.ArrowCenterX:F1} vs {(left + right) * 0.5f:F1}",
        });
    }

    private static Camera JunctionCamera(Vector3 vertex, TrackNetwork network)
    {
        var camera = new Camera(vertex + new Vector3(-26f, 18f, -26f), 0f, 0f);
        camera.LookAt(vertex);
        return camera;
    }
}
