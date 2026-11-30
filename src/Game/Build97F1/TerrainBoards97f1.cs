using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>build97-fix1 (plan 4.1, user: "we don't want to render the entire route, it should be in the 10 m chunks"):
/// terrain is built, drawn, culled and streamed per 720 m baseboard. Each board owns its 72 x 72 tiles of 10 m (after
/// the rail-bed fit and tunnel cuts), grouped in 8 x 8-tile blocks (80 m) that are culled separately; a board's GPU mesh
/// exists only while the board is within the draw distance (plus one board) and is released beyond that. Open board
/// edges get the original-style ground walls. Surveyor edits replace only the boards whose data changed and upload only
/// the changed vertex rows (the touched tiles) when a board keeps its triangles. There is no whole-route terrain mesh:
/// Scene.TerrainMesh is a one-triangle identity token for the existing ownership checks.</summary>
public sealed class TerrainBoards97f1 : IDisposable
{
    public const int Stride = 12, BlockTiles = 8, Blocks = 9;
    public const float WallDepth = 30f;
    // ANG1 Classic 0x1cdffc: separate rubber top and wall strips.
    public const float LipDepth97f10 = 4f, WallBottom97f10 = -4200f, WallSectionMark97f10 = 100000f;
    private const float LipSectionMark98 = 200000f;
    public sealed class Board
    {
        public int H, V;
        public Vector3 Min, Max;
        private float[] _vertices = Array.Empty<float>();
        private uint[] _indices = Array.Empty<uint>();
        private (int Floats, int Indices, PreparedGeometry97f11.Slice Compressed, byte[] Digest)? _prepared97f11;
        private Task<(float[] Vertices, uint[] Indices)>? _preparedDecode98;
        public float[] Vertices { get { DecodePreparedGeometry97f11(); return _vertices; } set => _vertices = value; }
        public uint[] Indices { get { DecodePreparedGeometry97f11(); return _indices; } set => _indices = value; }

        internal void SetPreparedGeometry97f11(int floats, int indices, PreparedGeometry97f11.Slice compressed, byte[] digest)
            => _prepared97f11 = (floats, indices, compressed, digest);

        internal void PrepareCpuGeometry98(CancellationToken cancellation)
        {
            if (_prepared97f11 is not { } source || _vertices.Length != 0 || _preparedDecode98 is not null)
                return;
            // Only the draw owner publishes arrays or creates GPU resources.
            _preparedDecode98 = Task.Run(() => ReadPreparedGeometry98(source), cancellation);
            _ = _preparedDecode98.ContinueWith(static failed => { _ = failed.Exception; },
                CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        internal long ReadySunShadowBytes98 => _vertices.Length != 0
            ? ((long)_vertices.Length + _indices.Length) * sizeof(float)
            : _preparedDecode98 is { IsCompletedSuccessfully: true } && _prepared97f11 is { } prepared
                ? ((long)prepared.Floats + prepared.Indices) * sizeof(float) : 0L;

        private void DecodePreparedGeometry97f11()
        {
            if (_prepared97f11 is not { } source || _vertices.Length != 0) return;
            var decoded = _preparedDecode98 is { } work
                ? work.GetAwaiter().GetResult()
                : ReadPreparedGeometry98(source);
            _vertices = decoded.Vertices;
            _indices = decoded.Indices;
            _preparedDecode98 = null;
            _prepared97f11 = null;
        }

        internal NativeTerrainBoard? PreparedClassicEdgeHeights98 { get; set; }

        private (float[] Vertices, uint[] Indices) ReadPreparedGeometry98(
            (int Floats, int Indices, PreparedGeometry97f11.Slice Compressed, byte[] Digest) source)
        {
            var vertices = new float[source.Floats];
            var indices = new uint[source.Indices];
            using var data = new MemoryStream(source.Compressed.Read(), writable: false);
            using var zip = new System.IO.Compression.DeflateStream(data, System.IO.Compression.CompressionMode.Decompress);
            var vertexBytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(vertices.AsSpan());
            var indexBytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(indices.AsSpan());
            zip.ReadExactly(vertexBytes);
            zip.ReadExactly(indexBytes);
            using var digest = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
            digest.AppendData(vertexBytes);
            digest.AppendData(indexBytes);
            if (zip.ReadByte() != -1 || !digest.GetHashAndReset().AsSpan().SequenceEqual(source.Digest) || indices.Any(i => i >= vertices.Length / Stride))
                throw new InvalidDataException("Prepared baseboard geometry differs.");
            ApplyOpenEdgeMaterial98(vertices, H, V, PreparedClassicEdgeHeights98);
            return (vertices, indices);
        }
        public (int First, int Count, Vector3 Min, Vector3 Max)[] Blocks = Array.Empty<(int, int, Vector3, Vector3)>();
        internal bool CrossSectionTriangles98;
        internal Mesh? Gpu;
        internal (int First, int Count)? Pending;
        public bool Resident => Gpu is not null;
    }
    private readonly List<Board> _boards;
    public IReadOnlyList<Board> Boards => _boards;
    public int Uploads { get; internal set; }
    public int Releases { get; internal set; }
    public int PartialUploads { get; internal set; }
    internal TerrainBoards97f1(List<Board> boards) { _boards = boards; }

    /// <summary>Split the final (fit + cut) terrain stream into baseboards and 80 m tile blocks.</summary>
    public static TerrainBoards97f1 Build(float[] vertices, uint[] indices, IReadOnlyList<SectionInfo> sections,
        Func<uint, NativeTerrainBoard?>? nativeBoard = null)
        => BuildCore98(vertices, indices, sections, nativeBoard, -1)!;

    internal static Board? BuildSplinePreviewBoard98(float[] vertices, uint[] indices,
        IReadOnlyList<SectionInfo> sections, Func<uint,NativeTerrainBoard?> nativeBoard, int board)
        => BuildCore98(vertices, indices, sections, nativeBoard, board)?.Boards[0];

    private static TerrainBoards97f1? BuildCore98(float[] vertices, uint[] indices, IReadOnlyList<SectionInfo> sections,
        Func<uint,NativeTerrainBoard?>? nativeBoard, int selectedBoard)
    {
        if (vertices.Length % Stride != 0 || indices.Length % 3 != 0) throw new InvalidDataException("Invalid terrain stream for baseboards.");
        var keys = sections.Select(s => (s.H, s.V)).ToList();
        var boardOf = new Dictionary<(int, int), int>(); for (int i = 0; i < keys.Count; i++) boardOf[keys[i]] = i;
        var tris = new List<int>[(selectedBoard < 0 ? keys.Count : 1) * Blocks * Blocks];
        HashSet<int>? crossSection = null;
        Vector3 P(uint i) { int o = checked((int)i * Stride); return new(vertices[o], vertices[o + 1], vertices[o + 2]); }
        for (int t = 0; t < indices.Length; t += 3)
        {
            var c = (P(indices[t]) + P(indices[t + 1]) + P(indices[t + 2])) / 3f;
            int h = (int)MathF.Floor(c.X / 720f), v = (int)MathF.Floor(-c.Z / 720f);
            if (!boardOf.TryGetValue((h, v), out int b))
            {
                int section = (int)MathF.Round(vertices[checked((int)indices[t] * Stride) + 11]);
                b = section >= 0 && section < keys.Count ? section : 0; h = keys[b].H; v = keys[b].V;
            }
            int tx = Math.Clamp((int)MathF.Floor((c.X - h * 720f) / 10f), 0, 71), ty = Math.Clamp((int)MathF.Floor((-c.Z - v * 720f) / 10f), 0, 71);
            if (selectedBoard >= 0 && b != selectedBoard) return null;
            float sourceSection = vertices[checked((int)indices[t] * Stride) + 11];
            if (sourceSection != b)
            {
                // An out-of-section triangle ties both the source and its
                // destination to the complete build for exact replacement.
                crossSection ??= new();
                crossSection.Add(b);
                int source = (int)MathF.Round(sourceSection);
                if (source >= 0 && source < keys.Count) crossSection.Add(source);
            }
            int slot = ((selectedBoard < 0 ? b : 0) * Blocks + ty / BlockTiles) * Blocks + tx / BlockTiles;
            (tris[slot] ??= new()).Add(t);
        }
        var boards = new Board[keys.Count];
        void BuildBoard(int b)
        {
            GpuUploadQueue.CheckColdCancellation922();
            var local = new Dictionary<uint, uint>(); var verts = new List<float>(73 * 73 * Stride); var idx = new List<uint>(72 * 72 * 6);
            uint Map(uint g)
            {
                ref uint index = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(local, g, out bool found);
                if (found) return index;
                uint l = (uint)(verts.Count / Stride);
                index = l;
                int o = checked((int)g * Stride);
                for (int k = 0; k < Stride; k++) verts.Add(vertices[o + k]); return l;
            }
            var blocks = new List<(int, int, Vector3, Vector3)>();
            for (int k = 0; k < Blocks * Blocks; k++)
            {
                var list = tris[(selectedBoard < 0 ? b : 0) * Blocks * Blocks + k]; if (list is null) continue;
                int first = idx.Count; var min = new Vector3(float.PositiveInfinity); var max = new Vector3(float.NegativeInfinity);
                foreach (int t in list) for (int j = 0; j < 3; j++) { uint g = indices[t + j]; idx.Add(Map(g)); var p = P(g); min = Vector3.ComponentMin(min, p); max = Vector3.ComponentMax(max, p); }
                blocks.Add((first, idx.Count - first, min, max));
            }
            var board = new Board { H = keys[b].H, V = keys[b].V, CrossSectionTriangles98 = crossSection?.Contains(b) == true };
            var wallSection = selectedBoard < 0 ? sections[b] : new SectionInfo { VertexCount = sections[b].VertexCount };
            AddWalls(board, wallSection, vertices, boardOf, verts, idx, blocks);
            board.Vertices = verts.ToArray(); board.Indices = idx.ToArray(); board.Blocks = blocks.ToArray();
            ApplyOpenEdgeMaterial98(board.Vertices, board.H, board.V, nativeBoard?.Invoke(SectorKey98(board.H, board.V)));
            board.Min = blocks.Count == 0 ? new Vector3(board.H * 720f, 0, -(board.V + 1) * 720f) : blocks.Select(x => x.Item3).Aggregate(Vector3.ComponentMin);
            board.Max = blocks.Count == 0 ? new Vector3((board.H + 1) * 720f, 0, -board.V * 720f) : blocks.Select(x => x.Item4).Aggregate(Vector3.ComponentMax);
            boards[b] = board;
        }
        if (selectedBoard >= 0)
        {
            BuildBoard(selectedBoard);
            return new([boards[selectedBoard]]);
        }
        int workers = Math.Min(3, RoutePreparation926.Workers);
        if (keys.Count >= 20 && workers > 1)
            Parallel.For(0, keys.Count, new ParallelOptions { MaxDegreeOfParallelism = workers }, BuildBoard);
        else
            for (int i = 0; i < boards.Length; i++) BuildBoard(i);
        return new(boards.ToList());
    }

    internal static uint SectorKey98(int h, int v) => (ushort)h | ((uint)(ushort)v << 16);

    // Both cached and newly built boards end in groups of eight vertices:
    // four for the lip followed by four for the wall. Convert the verified
    // cached suffix in memory without changing the packaged cache format.
    private static void ApplyOpenEdgeMaterial98(float[] vertices, int h, int v, NativeTerrainBoard? source)
    {
        const int verticesPerEdgeCell = 8;
        var southwest = source?.ClassicWallNormal98(2, 2) ?? Vector3.Zero;
        var east = source?.ClassicWallNormal98(74, 2) ?? Vector3.Zero;
        var north = source?.ClassicWallNormal98(2, 74) ?? Vector3.Zero;
        for (int end = vertices.Length; end >= verticesPerEdgeCell * Stride &&
             vertices[end - 1] >= WallSectionMark97f10; end -= verticesPerEdgeCell * Stride)
        {
            int cell = end - verticesPerEdgeCell * Stride;
            bool converted = vertices[cell + 11] >= LipSectionMark98;
            bool alongNorth = vertices[cell] == vertices[cell + Stride];
            var normal = alongNorth && vertices[cell] > h * 720f ? east :
                !alongNorth && vertices[cell + 2] < -v * 720f ? north : southwest;
            float lipStart = vertices[cell + 1] - LipDepth97f10;
            float lipEnd = vertices[cell + Stride + 1] - LipDepth97f10;
            for (int corner = 0; corner < verticesPerEdgeCell; corner++)
            {
                int p = cell + corner * Stride;
                bool lip = corner < 4;
                bool bottom = corner % 4 >= 2;
                // Retain the tile-weight lookup used by the Surveyor grid.
                if (!converted)
                {
                    vertices[p + 6] = vertices[p + 9];
                    vertices[p + 7] = vertices[p + 10];
                    if (lip) vertices[p + 11] += LipSectionMark98 - WallSectionMark97f10;
                }
                if (corner is >= 2 and <= 5)
                    vertices[p + 1] = corner is 2 or 5 ? lipEnd : lipStart;
                // Classic walks padded indices 2..74 at 10 m intervals.
                float nativeU = MathF.Round(vertices[p + (alongNorth ? 7 : 6)] * 73f - .5f);
                vertices[p + 9] = nativeU + (!lip && bottom ? 1f : 0f);
                vertices[p + 10] = lip ? (bottom ? 1f : 0f) : vertices[p + 1] / -10f;
                if (source is null) continue;
                vertices[p + 3] = normal.X;
                vertices[p + 4] = normal.Y;
                vertices[p + 5] = normal.Z;
            }
        }
    }

    /// <summary>Open Classic board edges have a 4 m lip and a wall to native Z −4200.</summary>
    private static void AddWalls(Board board, SectionInfo section, float[] vertices, Dictionary<(int, int), int> boardOf, List<float> verts, List<uint> idx, List<(int, int, Vector3, Vector3)> blocks)
    {
        if (section.VertexCount != 73 * 73) return;
        var edges = new List<(int Dx, int Dy, Func<int, int> Local)>
        {
            (0, -1, i => i), (0, 1, i => 72 * 73 + i), (-1, 0, i => i * 73), (1, 0, i => i * 73 + 72),
        };
        int first = idx.Count; var min = new Vector3(float.PositiveInfinity); var max = new Vector3(float.NegativeInfinity);
        foreach (var (dx, dy, local) in edges)
        {
            if (boardOf.ContainsKey((board.H + dx, board.V + dy))) continue;
            var outward = Vector3.Normalize(new Vector3(dx, 0, -dy));
            uint Add(int vertex, float drop)
            {
                int o = (section.VertexStart + vertex) * Stride; uint at = (uint)(verts.Count / Stride);
                for (int k = 0; k < Stride; k++) verts.Add(vertices[o + k]);
                int w = (int)at * Stride; verts[w + 1] = float.IsNaN(drop) ? WallBottom97f10 : verts[w + 1] - drop; verts[w + 3] = outward.X; verts[w + 4] = outward.Y; verts[w + 5] = outward.Z;
                verts[w + 11] += WallSectionMark97f10;
                var p = new Vector3(verts[w], verts[w + 1], verts[w + 2]); min = Vector3.ComponentMin(min, p); max = Vector3.ComponentMax(max, p);
                return at;
            }
            for (int i = 0; i < 72; i++)
            {
                // The Classic lip meets the wall continuing to native height -4200.
                uint a = Add(local(i), 0), b = Add(local(i + 1), 0), c = Add(local(i + 1), LipDepth97f10), d = Add(local(i), LipDepth97f10);
                uint e = Add(local(i), LipDepth97f10), f = Add(local(i + 1), LipDepth97f10), g = Add(local(i + 1), float.NaN), h = Add(local(i), float.NaN);
                // Both windings: the wall is seen from outside the board.
                idx.Add(a); idx.Add(b); idx.Add(c); idx.Add(a); idx.Add(c); idx.Add(d);
                idx.Add(a); idx.Add(c); idx.Add(b); idx.Add(a); idx.Add(d); idx.Add(c);
                idx.Add(e); idx.Add(f); idx.Add(g); idx.Add(e); idx.Add(g); idx.Add(h);
                idx.Add(e); idx.Add(g); idx.Add(f); idx.Add(e); idx.Add(h); idx.Add(g);
            }
        }
        if (idx.Count > first) blocks.Add((first, idx.Count - first, min, max));
    }

    /// <summary>Surveyor edit: the next board set keeps the GPU mesh of every board whose triangles are unchanged and
    /// uploads only the changed vertex range (the touched tiles); boards that changed shape re-upload; removed boards
    /// release their mesh. The previous set keeps its CPU data (it re-uploads lazily if restored).</summary>
    public static TerrainBoards97f1 Adopt(TerrainBoards97f1? previous, TerrainBoards97f1 next)
    {
        if (previous is null) return next;
        var old = previous._boards.Where(b => b.Gpu is not null).ToDictionary(b => (b.H, b.V));
        foreach (var board in next._boards)
        {
            if (!old.Remove((board.H, board.V), out var prior) || ReferenceEquals(prior, board)) continue;
            if (!prior.Indices.AsSpan().SequenceEqual(board.Indices) || prior.Vertices.Length != board.Vertices.Length) { prior.Gpu!.Dispose(); prior.Gpu = null; continue; }
            int first = -1, last = -1;
            for (int i = 0; i < board.Vertices.Length; i++) if (board.Vertices[i] != prior.Vertices[i]) { if (first < 0) first = i; last = i; }
            board.Gpu = prior.Gpu; prior.Gpu = null;
            if (prior.Pending is { } carried) { first = first < 0 ? carried.First * Stride : Math.Min(first, carried.First * Stride); last = Math.Max(last, (carried.First + carried.Count) * Stride - 1); }
            if (first >= 0) board.Pending = (first / Stride, last / Stride - first / Stride + 1);
        }
        foreach (var gone in old.Values) { gone.Gpu?.Dispose(); gone.Gpu = null; }
        return next;
    }

    internal TerrainBoards97f1 WithSurveyorHeights98(TerrainBoards97f1 committed,
        IReadOnlyDictionary<uint, NativeTerrainBoard> original, IReadOnlyDictionary<uint, NativeTerrainBoard> previous,
        IReadOnlyDictionary<uint, NativeTerrainBoard> current)
    {
        var replacement = new List<Board>(_boards.Count);
        bool changed = false;
        for (int i = 0; i < _boards.Count; i++)
        {
            var board = _boards[i];
            uint sector = (ushort)board.H | ((uint)(ushort)board.V << 16);
            if (!current.TryGetValue(sector, out var next) || !previous.TryGetValue(sector, out var last) ||
                next.HasSameHeights98(last))
            {
                replacement.Add(board);
                continue;
            }

            changed = true;
            var basis = committed._boards[i];
            var initial = original[sector];
            if (next.HasSameHeights98(initial))
            {
                replacement.Add(basis);
                continue;
            }

            var vertices = (float[])basis.Vertices.Clone();
            float low = 0f, high = 0f;
            for (int p = 0; p < vertices.Length; p += Stride)
            {
                float east = vertices[p] - board.H * 720f;
                float north = -vertices[p + 2] - board.V * 720f;
                float delta = next.Height(east, north) - initial.Height(east, north);
                bool wall = vertices[p + 11] >= WallSectionMark97f10 && vertices[p + 11] < LipSectionMark98;
                if (delta == 0f || (wall && vertices[p + 1] == WallBottom97f10))
                    continue;
                vertices[p + 1] += delta;
                low = MathF.Min(low, delta);
                high = MathF.Max(high, delta);
            }
            ApplyOpenEdgeMaterial98(vertices, board.H, board.V, next);
            var lower = new Vector3(0, low, 0);
            var upper = new Vector3(0, high, 0);
            replacement.Add(new Board
            {
                H = board.H, V = board.V, Min = basis.Min + lower, Max = basis.Max + upper,
                Blocks = basis.Blocks.Select(b => (b.First, b.Count, b.Min + lower, b.Max + upper)).ToArray(),
                Indices = basis.Indices, Vertices = vertices, CrossSectionTriangles98 = basis.CrossSectionTriangles98
            });
        }
        return changed ? new(replacement) : this;
    }

    internal void Upload(Board board)
    {
        if (board.Gpu is not null)
        {
            if (board.Pending is { } range) { board.Gpu.UpdateVertexRange97f1(board.Vertices, range.First, range.Count, Stride); board.Pending = null; PartialUploads++; }
            return;
        }
        board.Pending = null; Uploads++;
        board.Gpu = Mesh.CreateAttributed(board.Vertices, board.Indices, Stride, PrimitiveType.Triangles,
            new VertexAttribute(0, 3, 0), new VertexAttribute(1, 3, 3), new VertexAttribute(2, 3, 6), new VertexAttribute(3, 2, 9), new VertexAttribute(8, 1, 11));
    }
    internal void Release(Board board) { if (board.Gpu is null) return; board.Gpu.Dispose(); board.Gpu = null; board.Pending = null; Releases++; }
    public int ResidentCount => _boards.Count(b => b.Gpu is not null);

    /// <summary>One degenerate triangle: the Scene's TerrainMesh identity for ownership/residency checks.</summary>
    internal static Mesh CreateToken()
        => Mesh.CreateTerrain(new float[3 * Stride], new uint[] { 0, 1, 2 }, Stride, PrimitiveType.Triangles,
            new VertexAttribute(0, 3, 0), new VertexAttribute(1, 3, 3), new VertexAttribute(2, 3, 6), new VertexAttribute(3, 2, 9), new VertexAttribute(8, 1, 11));
    internal static IReadOnlyList<TerrainChunk136> TokenChunks => new[] { new TerrainChunk136(0, 3, Vector3.Zero, Vector3.Zero) };

    public void Dispose() { foreach (var b in _boards) { b.Gpu?.Dispose(); b.Gpu = null; } }
}
