using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>build97-fix13 (user 24 Nov 2026: "1 giant stutter after loading in when closing the quickdrive, and when going to
/// train on rosworth vale when first booting it (on mobile takes 8-12 sec ... making scenery less doesnt fix the issue)").
/// The free-camera / compass / route-target terrain picker (<see cref="TerrainNavigation"/>) built a whole-route triangle tree
/// synchronously on the FIRST world pick - the first tap after QuickDrive closes or the tap that selects/enters a train:
/// 2.85 s and 446 MB allocated in one frame on Rosworth, 0.39 s on USA (desktop; sampling profile
/// fix13-delivery-20261124/traces/cab-base-profile.json). The same tree is now built on a worker thread as soon as a Driver
/// scene is shown: presized arrays, no per-triangle copies (vertices are read from the terrain arrays as the section scan
/// does), sections built in parallel with primitive key sorts. Until it is ready every pick uses the retained exact section
/// scan (<see cref="TerrainNavigation.PickBruteForce83"/>'s algorithm). The returned point depends only on the nearest hit
/// distance (the triangle tie-break never moves it), so tree, scan and the old TerrainNavigation give identical points;
/// Fix13PickCheck compares all three bit for bit on random rays. TRAINZLAB_TERRAIN_PICKER97F13=0 restores the old picker.</summary>
internal sealed class TerrainPicker97f13
{
    internal static readonly bool Enabled = Environment.GetEnvironmentVariable("TRAINZLAB_TERRAIN_PICKER97F13") != "0";
    private readonly TerrainData _terrain;
    private readonly float[] _vertices;
    private readonly uint[] _indices;
    private (int Start, int Count, Vector3 Min, Vector3 Max)[]? _bounds;
    private Tree? _tree;
    private readonly Task _build;
    internal static long TreePicks, ScanPicks;
    internal double BuildMilliseconds { get; private set; }
    internal string? BuildError { get; private set; }

    private sealed class Tree
    {
        public required int[] Order;                 // first index of each triangle, sections contiguous
        public required Vector3[] Min, Max;          // node bounds
        public required int[] Start, Count, Left, Right;
        public required int[] SectionRoots;          // -1 when the section has no triangle
    }

    private TerrainPicker97f13(TerrainData terrain, bool background)
    {
        _terrain = terrain;
        _vertices = terrain.Vertices;
        _indices = terrain.Indices;
        if (background) _build = Task.Run(BuildAll);
        else { BuildAll(); _build = Task.CompletedTask; }
    }

    /// <summary>Starts the build on a worker (or runs it here when <paramref name="background"/> is false).</summary>
    internal static TerrainPicker97f13 Start(TerrainData terrain, bool background = true) => new(terrain, background);

    internal bool Ready => Volatile.Read(ref _tree) is not null;
    internal Task Completion => _build;

    private void BuildAll()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var bounds = Bounds();
            Volatile.Write(ref _bounds, bounds);
            var tree = BuildTree(bounds);
            Volatile.Write(ref _tree, tree);
        }
        catch (Exception error) when (error is IndexOutOfRangeException or ArgumentException or InvalidOperationException or OutOfMemoryException)
        {
            BuildError = error.GetType().Name + ": " + error.Message; // picks keep using the exact scan
        }
        BuildMilliseconds = watch.Elapsed.TotalMilliseconds;
    }

    /// <summary>Exactly TerrainNavigation's section bounds: each section's own vertex range and its index range.</summary>
    private (int Start, int Count, Vector3 Min, Vector3 Max)[] Bounds()
    {
        var sections = _terrain.Sections;
        var result = new (int, int, Vector3, Vector3)[sections.Count];
        for (int i = 0; i < sections.Count; i++)
        {
            var s = sections[i];
            Vector3 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
            for (int v = s.VertexStart; v < s.VertexStart + s.VertexCount; v++)
            { Vector3 p = Vertex(v); min = Vector3.ComponentMin(min, p); max = Vector3.ComponentMax(max, p); }
            int end = i + 1 < sections.Count ? sections[i + 1].IndexStart : _indices.Length;
            result[i] = (s.IndexStart, end - s.IndexStart, min, max);
        }
        return result;
    }

    private Vector3 Vertex(int v)
    { int p = v * TerrainData.VertexStrideFloats; return new(_vertices[p], _vertices[p + 1], _vertices[p + 2]); }

    private static int TriangleCount(int count) => count >= 3 ? (count - 3) / 3 + 1 : 0;

    private sealed class SectionNodes
    {
        public readonly List<Vector3> Min = new(), Max = new();
        public readonly List<int> Start = new(), Count = new(), Left = new(), Right = new();
        public int Root = -1;
    }

    private Tree BuildTree((int Start, int Count, Vector3 Min, Vector3 Max)[] bounds)
    {
        int sections = bounds.Length;
        var offsets = new int[sections + 1];
        for (int s = 0; s < sections; s++) offsets[s + 1] = offsets[s] + TriangleCount(bounds[s].Count);
        var order = new int[offsets[sections]];
        var built = new SectionNodes[sections];
        var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) };
        Parallel.For(0, sections, options, () => (Keys: Array.Empty<float>(), Local: Array.Empty<int>(), TriMin: Array.Empty<Vector3>(), TriMax: Array.Empty<Vector3>()),
            (s, _, scratch) =>
            {
                int m = offsets[s + 1] - offsets[s], baseIndex = offsets[s], first = bounds[s].Start;
                if (scratch.Keys.Length < m)
                    scratch = (new float[m], new int[m], new Vector3[m], new Vector3[m]);
                var nodes = new SectionNodes();
                for (int k = 0; k < m; k++)
                {
                    int i = first + 3 * k;
                    Vector3 a = Vertex((int)_indices[i]), b = Vertex((int)_indices[i + 1]), c = Vertex((int)_indices[i + 2]);
                    scratch.TriMin[k] = Vector3.ComponentMin(a, Vector3.ComponentMin(b, c));
                    scratch.TriMax[k] = Vector3.ComponentMax(a, Vector3.ComponentMax(b, c));
                    scratch.Local[k] = k;
                }
                nodes.Root = BuildRange(nodes, scratch.Keys, scratch.Local, scratch.TriMin, scratch.TriMax, 0, m);
                for (int k = 0; k < m; k++) order[baseIndex + k] = first + 3 * scratch.Local[k];
                // Node ranges are local to the section; shift them into the global order array.
                for (int n = 0; n < nodes.Start.Count; n++) nodes.Start[n] += baseIndex;
                built[s] = nodes;
                return scratch;
            }, _ => { });
        int total = 0;
        foreach (var nodes in built) total += nodes.Start.Count;
        var tree = new Tree
        {
            Order = order, Min = new Vector3[total], Max = new Vector3[total], Start = new int[total], Count = new int[total],
            Left = new int[total], Right = new int[total], SectionRoots = new int[sections],
        };
        int at = 0;
        for (int s = 0; s < sections; s++)
        {
            var nodes = built[s];
            tree.SectionRoots[s] = nodes.Root < 0 ? -1 : nodes.Root + at;
            for (int n = 0; n < nodes.Start.Count; n++)
            {
                tree.Min[at + n] = nodes.Min[n]; tree.Max[at + n] = nodes.Max[n];
                tree.Start[at + n] = nodes.Start[n]; tree.Count[at + n] = nodes.Count[n];
                tree.Left[at + n] = nodes.Left[n] < 0 ? -1 : nodes.Left[n] + at;
                tree.Right[at + n] = nodes.Right[n] < 0 ? -1 : nodes.Right[n] + at;
            }
            at += nodes.Start.Count;
        }
        return tree;
    }

    /// <summary>Same shape rule as TerrainNavigation: leaves of at most 12 triangles, split at the median of the longest
    /// axis by bounding-box centre (sum of min and max). Ties among equal keys may order differently; the tree only
    /// prunes, it never changes which triangles can produce the nearest distance.</summary>
    private static int BuildRange(SectionNodes nodes, float[] keys, int[] local, Vector3[] triMin, Vector3[] triMax, int start, int count)
    {
        if (count == 0) return -1;
        Vector3 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
        for (int i = start; i < start + count; i++)
        { int k = local[i]; min = Vector3.ComponentMin(min, triMin[k]); max = Vector3.ComponentMax(max, triMax[k]); }
        int index = nodes.Start.Count;
        nodes.Min.Add(min); nodes.Max.Add(max); nodes.Start.Add(start); nodes.Count.Add(count); nodes.Left.Add(-1); nodes.Right.Add(-1);
        if (count <= 12) return index;
        Vector3 span = max - min;
        int axis = span.X >= span.Y && span.X >= span.Z ? 0 : span.Y >= span.Z ? 1 : 2;
        for (int i = start; i < start + count; i++) { int k = local[i]; keys[i] = triMin[k][axis] + triMax[k][axis]; }
        Array.Sort(keys, local, start, count);
        int half = count / 2;
        int left = BuildRange(nodes, keys, local, triMin, triMax, start, half);
        int right = BuildRange(nodes, keys, local, triMin, triMax, start + half, count - half);
        nodes.Left[index] = left; nodes.Right[index] = right;
        return index;
    }

    /// <summary>Nearest terrain hit along the ray, identical to TerrainNavigation.Pick.</summary>
    public bool Pick(Vector3 origin, Vector3 direction, float far, out Vector3 hit)
    {
        var bounds = Volatile.Read(ref _bounds) ?? Bounds();
        var tree = Volatile.Read(ref _tree);
        if (tree is null || !float.IsFinite(origin.X) || !float.IsFinite(origin.Y) || !float.IsFinite(origin.Z) ||
            !float.IsFinite(direction.X) || !float.IsFinite(direction.Y) || !float.IsFinite(direction.Z) || !float.IsFinite(far))
        { ScanPicks++; return PickScan(bounds, origin, direction, far, out hit); }
        TreePicks++;
        hit = default; if (direction.LengthSquared < 1e-8f) return false;
        direction = Vector3.Normalize(direction); float nearest = far; int chosen = int.MaxValue; bool found = false;
        bool Intersects(Vector3 min, Vector3 max, bool conservative)
        {
            if (conservative) { min -= new Vector3(.001f); max += new Vector3(.001f); }
            float low = 0, high = nearest;
            for (int axis = 0; axis < 3 && high >= low; axis++)
            {
                if (MathF.Abs(direction[axis]) < 1e-7f) { if (origin[axis] < min[axis] || origin[axis] > max[axis]) high = -1; }
                else { float a = (min[axis] - origin[axis]) / direction[axis], b = (max[axis] - origin[axis]) / direction[axis]; low = Math.Max(low, Math.Min(a, b)); high = Math.Min(high, Math.Max(a, b)); }
            }
            return !(high < low);
        }
        void Visit(int index)
        {
            if (index < 0) return;
            if (!Intersects(tree.Min[index], tree.Max[index], true)) return;
            if (tree.Left[index] >= 0) { Visit(tree.Left[index]); Visit(tree.Right[index]); return; }
            for (int i = tree.Start[index], end = tree.Start[index] + tree.Count[index]; i < end; i++)
            {
                int f = tree.Order[i];
                Vector3 a = Vertex((int)_indices[f]), b = Vertex((int)_indices[f + 1]), c = Vertex((int)_indices[f + 2]);
                Vector3 ab = b - a, ac = c - a;
                Vector3 p = Vector3.Cross(direction, ac); float determinant = Vector3.Dot(ab, p);
                if (MathF.Abs(determinant) < 1e-7f) continue;
                float inverse = 1 / determinant; Vector3 offset = origin - a;
                float u = Vector3.Dot(offset, p) * inverse; if (u < 0 || u > 1) continue;
                Vector3 q = Vector3.Cross(offset, ab); float v = Vector3.Dot(direction, q) * inverse; if (v < 0 || u + v > 1) continue;
                float distance = Vector3.Dot(ac, q) * inverse;
                if (distance < 0 || distance > nearest || distance == nearest && (!found || f >= chosen)) continue;
                nearest = distance; chosen = f; found = true;
            }
        }
        for (int s = 0; s < bounds.Length; s++)
            if (Intersects(bounds[s].Min, bounds[s].Max, false)) Visit(tree.SectionRoots[s]);
        if (found) hit = origin + direction * nearest; return found;
    }

    /// <summary>TerrainNavigation.PickBruteForce83's exact section scan.</summary>
    private bool PickScan((int Start, int Count, Vector3 Min, Vector3 Max)[] bounds, Vector3 origin, Vector3 direction, float far, out Vector3 hit)
    {
        hit = default; if (direction.LengthSquared < 1e-8f) return false;
        direction = Vector3.Normalize(direction); float nearest = far; bool found = false;
        foreach (var bound in bounds)
        {
            float low = 0, high = nearest;
            for (int axis = 0; axis < 3 && high >= low; axis++)
            {
                if (MathF.Abs(direction[axis]) < 1e-7f)
                { if (origin[axis] < bound.Min[axis] || origin[axis] > bound.Max[axis]) high = -1; }
                else
                {
                    float a = (bound.Min[axis] - origin[axis]) / direction[axis], b = (bound.Max[axis] - origin[axis]) / direction[axis];
                    low = Math.Max(low, Math.Min(a, b)); high = Math.Min(high, Math.Max(a, b));
                }
            }
            if (high < low) continue;
            for (int i = bound.Start; i + 2 < bound.Start + bound.Count; i += 3)
            {
                Vector3 a = Vertex((int)_indices[i]), b = Vertex((int)_indices[i + 1]), c = Vertex((int)_indices[i + 2]);
                Vector3 ab = b - a, ac = c - a, p = Vector3.Cross(direction, ac); float determinant = Vector3.Dot(ab, p);
                if (MathF.Abs(determinant) < 1e-7f) continue;
                float inverse = 1 / determinant; Vector3 offset = origin - a;
                float u = Vector3.Dot(offset, p) * inverse; if (u < 0 || u > 1) continue;
                Vector3 q = Vector3.Cross(offset, ab); float v = Vector3.Dot(direction, q) * inverse; if (v < 0 || u + v > 1) continue;
                float distance = Vector3.Dot(ac, q) * inverse;
                if (distance < 0 || distance >= nearest) continue;
                nearest = distance; found = true;
            }
        }
        if (found) hit = origin + direction * nearest;
        return found;
    }
}
