using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>fix6 (user request 6 Nov 2026: renderer, chunk loading, tree LOD, splines; less lag on all routes).
/// The draw distance used to be a per-pixel board mask: everything was still submitted and far pixels were
/// discarded one by one. It is now real culling of terrain chunk ranges, instanced scenery/tree/spline
/// placements and bent track/road chunks. Static instance lists are uploaded only when the visible cell set of
/// their batch changes (not every frame), bent spline chunks stay GPU-resident by distance around the camera
/// (not by view direction) and are prepared on a worker thread before they are needed. Trees keep full density
/// out to at least half the draw distance (never under 800 m) and thin out only beyond it; other objects are
/// dropped only when they would be smaller than about one pixel. Nothing near the camera is culled.</summary>
public sealed partial class Renderer
{
    private const float CellSize927 = 256f;
    private const float VehicleCullMargin927 = 40f;
    private const float TreeFullDensityMinimum927 = 800f;
    private const float UnlimitedLodReference927 = 6000f;
    private const float MinimumProjectedPixels927 = 1f;
    private const int TerrainMergeGapIndices927 = 2 * 3072;
    private static readonly int MaximumPreparesInFlight927 = Math.Clamp(System.Environment.ProcessorCount / 2, 2, 6);
    // fix8: a deferred (compressed) track/road chunk that is visible but not yet decoded is decoded synchronously only
    // when it is near the camera; farther chunks appear when their worker decode finishes (a few frames later, inside
    // the fog band) instead of stalling the frame. Fast free-roam travel on Rosworth produced 50-170 ms frames from
    // these synchronous decodes.
    private const float SyncDecodeMinimum929 = 500f, SyncDecodeMaximum929 = 1000f;
    public int StructuresWaiting929 { get; private set; }
    private const double UploadBudgetMs927 = 2.5;
    private static readonly System.Text.RegularExpressions.Regex TreeName927 = new(
        "tree|forest|pine|bush|shrub|hedge|conifer|birch|poplar|willow|foliage|leaves|leaf|_oak|oak_|fir_",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private sealed class CellWorld927
    {
        public required Scene Scene;
        public readonly Dictionary<long, int> Index = new();
        public readonly List<Vector3> Min = new(), Max = new();
        public float[] Distance = [];
        public bool[] Visible = [];
        public required HashSet<SceneryBatch> Mutable;
        public int BatchSetVersion = -1;
    }

    private sealed class BatchCells927
    {
        public int[] Order = [];
        public int[] EntryCell = [], EntryStart = [], EntryCount = [];
        public float[] Radius = [];
        public float MinRadius, MaxRadius;
        public bool Tree;
        public ulong Signature = ulong.MaxValue;
        public int Visible, Thinned, SmallCulled;
    }

    private CellWorld927? _cells927;
    // build94 (user 10 Nov 2026): Video "Scenery detail" / "Track detail" (0 Low, 1 Medium, 2 High = previous behaviour).
    // Lower levels shorten the scenery/track drawing distance (and release far track chunks sooner), cull small objects
    // earlier and thin trees closer in. High changes nothing.
    internal static int SceneryDetail94 = 2, TrackDetail94 = 2;
    public static bool SurveyorGrid94;
    public static void SetDetail94(int scenery, int track) { SceneryDetail94 = Math.Clamp(scenery, 0, 2); TrackDetail94 = Math.Clamp(track, 0, 2); }
    private float _sceneryLimit94, _trackLimit94, _batchLimit94, _minPixels94 = MinimumProjectedPixels927, _treeFullFrac94 = .5f, _treeFullMin94 = TreeFullDensityMinimum927;
    private static float DetailLimit94(int level, float distance, float medium, float low, float mediumAbs, float lowAbs, float floor)
        => level >= 2 ? 0f : distance > 0 ? MathF.Max(floor, distance * (level == 1 ? medium : low)) : (level == 1 ? mediumAbs : lowAbs);
    private bool BeyondBatchLimit94(Vector3 min, Vector3 max) => _batchLimit94 > 0 && NearestDistance927(min, max) > _batchLimit94;
    private readonly Dictionary<SceneryBatch, BatchCells927> _batchCells927 = new(ReferenceEqualityComparer.Instance);
    private float _drawDistance927;
    private float _lodReference927 = UnlimitedLodReference927;
    private float _focalPixels927 = 600f;
    private Vector3 _eye927;
    private ulong _lodEpoch927;
    private readonly int[] _viewport927 = new int[4];
    private float[] _structureDistance927 = [];
    private int[] _structureDrawnFrame927 = [];
    private int _frame927;
    private const int EvictGraceFrames927 = 180;
    private readonly List<(int Index, float Distance, bool Visible)> _structureOrder927 = new();

    public int TerrainRangesDrawn927 { get; private set; }
    public int TerrainChunksDrawn927 { get; private set; }
    public int StructuresDrawn927 { get; private set; }
    public int StructuresResident927 { get; private set; }
    public int StructureUploads927 { get; private set; }
    public int StructureSyncUploads927 { get; private set; }
    public int StaticBatchRebuilds927 { get; private set; }
    public int StaticBatchesDrawn927 { get; private set; }
    public int TreesThinned927 { get; private set; }
    public int SmallObjectsCulled927 { get; private set; }
    public float DrawDistance927 => _drawDistance927;
    public int WaterBatchesDrawn927 { get; private set; }
    public int WaterBatchesCulled927 { get; private set; }
    public int VehiclePartsCulled927 { get; private set; }
    public int LampsCulled927 { get; private set; }
    public int SmokeParticlesCulled927 { get; private set; }

    /// <summary>Per-frame view state shared by every culling consumer of this draw.</summary>
    private void BeginCells927(Scene scene, Camera camera, Frustum frustum)
    {
        TerrainRangesDrawn927 = TerrainChunksDrawn927 = StructuresDrawn927 = StructureUploads927 = 0;
        StructureSyncUploads927 = StaticBatchRebuilds927 = StaticBatchesDrawn927 = 0;
        TreesThinned927 = SmallObjectsCulled927 = 0;
        WaterBatchesDrawn927 = WaterBatchesCulled927 = VehiclePartsCulled927 = LampsCulled927 = SmokeParticlesCulled927 = 0;
        _frame927++;
        _eye927 = camera.Position;
        _viewForward97f11 = new(camera.Forward.X, camera.Forward.Z);
        _drawDistance927 = Visibility136.ChunkDistanceMetres;
        _lodReference927 = _drawDistance927 > 0 ? _drawDistance927 : UnlimitedLodReference927;
        _sceneryLimit94 = DetailLimit94(SceneryDetail94, _drawDistance927, .6f, .35f, 2400f, 1200f, 300f);
        _trackLimit94 = DetailLimit94(TrackDetail94, _drawDistance927, .7f, .45f, 2800f, 1500f, 350f);
        _minPixels94 = SceneryDetail94 >= 2 ? MinimumProjectedPixels927 : SceneryDetail94 == 1 ? 2.5f : 5f;
        (_treeFullFrac94, _treeFullMin94) = SceneryDetail94 >= 2 ? (.5f, TreeFullDensityMinimum927) : SceneryDetail94 == 1 ? (.3f, 450f) : (.2f, 250f);
        _batchLimit94 = 0;
        GL.GetInteger(GetPName.Viewport, _viewport927);
        int height = Math.Max(1, _viewport927[3]);
        float halfFov = MathHelper.DegreesToRadians(Math.Clamp(camera.EffectiveFovDegrees, 1f, 179f)) * .5f;
        _focalPixels927 = height * .5f / MathF.Tan(halfFov);
        // Any change of the LOD inputs invalidates every retained static instance list.
        ulong epoch = ((ulong)(uint)MathF.Round(_focalPixels927) << 32) ^ (ulong)(uint)MathF.Round(_lodReference927) ^
            ((ulong)(uint)MathF.Round(_drawDistance927) << 16) ^ ((ulong)(uint)(SceneryDetail94 * 3 + TrackDetail94 + 1) << 56);
        if (epoch != _lodEpoch927) { _lodEpoch927 = epoch; foreach (var b in _batchCells927.Values) b.Signature = ulong.MaxValue; }

        if (_cells927 is null || !ReferenceEquals(_cells927.Scene, scene))
        {
            _batchCells927.Clear();
            _cells927 = new CellWorld927 { Scene = scene, Mutable = scene.RuntimeMutableBatches927() };
        }
        var world = _cells927;
        int version = scene.SplineBatches.Count * 7919 + scene.SceneryBatches.Count * 131 + scene.NightSceneryBatches.Count;
        if (version != world.BatchSetVersion)
        {
            world.BatchSetVersion = version;
            foreach (var b in scene.SplineBatches) EnsureBatchCells927(world, b);
            foreach (var b in scene.SceneryBatches) EnsureBatchCells927(world, b);
            foreach (var b in scene.NightSceneryBatches) EnsureBatchCells927(world, b);
        }
#if TRAINZLAB_SURVEYOR_90S1
        foreach (var batch in scene.PendingSurveyorPoseCells98)
        {
            if (!_batchCells927.Remove(batch)) continue;
            if (scene.SceneryBatches.Contains(batch) || scene.NightSceneryBatches.Contains(batch))
                EnsureBatchCells927(world,batch);
        }
        scene.PendingSurveyorPoseCells98.Clear();
#endif
        int count = world.Min.Count;
        if (world.Distance.Length != count) { world.Distance = new float[count]; world.Visible = new bool[count]; }
        float limit = _drawDistance927;
        for (int i = 0; i < count; i++)
        {
            float d = NearestDistance927(world.Min[i], world.Max[i]);
            world.Distance[i] = d;
            world.Visible[i] = (limit <= 0 || d <= limit) && frustum.IntersectsAabb(world.Min[i], world.Max[i]);
        }
    }

    private float NearestDistance927(Vector3 min, Vector3 max)
    {
        Vector3 e = _eye927;
        float dx = MathF.Max(MathF.Max(min.X - e.X, e.X - max.X), 0f);
        float dy = MathF.Max(MathF.Max(min.Y - e.Y, e.Y - max.Y), 0f);
        float dz = MathF.Max(MathF.Max(min.Z - e.Z, e.Z - max.Z), 0f);
        return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    private bool BeyondDrawDistance927(Vector3 min, Vector3 max)
        => _drawDistance927 > 0 && NearestDistance927(min, max) > _drawDistance927;

    private bool IsStaticBatch927(SceneryBatch batch)
        => _cells927 is { } world && batch.HiddenSlots89 is null && !world.Mutable.Contains(batch) &&
           _batchCells927.ContainsKey(batch);

    private void EnsureBatchCells927(CellWorld927 world, SceneryBatch batch)
    {
        if (_batchCells927.ContainsKey(batch) || world.Mutable.Contains(batch) || batch.Count == 0) return;
        int n = batch.Count;
        var cellOf = new int[n];
        var radius = new float[n];
        float minR = float.PositiveInfinity, maxR = 0;
        for (int i = 0; i < n; i++)
        {
            Vector3 lo = batch.WorldMin[i], hi = batch.WorldMax[i];
            Vector3 c = (lo + hi) * .5f;
            long kx = (long)MathF.Floor(c.X / CellSize927), kz = (long)MathF.Floor(c.Z / CellSize927);
            long key = (kx << 32) ^ (kz & 0xffffffffL);
            if (!world.Index.TryGetValue(key, out int cell))
            {
                cell = world.Min.Count;
                world.Index.Add(key, cell);
                world.Min.Add(lo);
                world.Max.Add(hi);
            }
            else
            {
                world.Min[cell] = Vector3.ComponentMin(world.Min[cell], lo);
                world.Max[cell] = Vector3.ComponentMax(world.Max[cell], hi);
            }
            cellOf[i] = cell;
            float r = (hi - lo).Length * .5f;
            if (!float.IsFinite(r)) r = 0;
            radius[i] = r;
            minR = MathF.Min(minR, r);
            maxR = MathF.Max(maxR, r);
        }
        var order = new int[n];
        for (int i = 0; i < n; i++) order[i] = i;
        Array.Sort(cellOf.ToArray(), order);
        var cells = new List<int>(); var starts = new List<int>(); var counts = new List<int>();
        for (int k = 0; k < n;)
        {
            int cell = cellOf[order[k]], start = k;
            while (k < n && cellOf[order[k]] == cell) k++;
            cells.Add(cell); starts.Add(start); counts.Add(k - start);
        }
        _batchCells927[batch] = new BatchCells927
        {
            Order = order, EntryCell = cells.ToArray(), EntryStart = starts.ToArray(), EntryCount = counts.ToArray(),
            Radius = radius, MinRadius = float.IsFinite(minR) ? minR : 0, MaxRadius = maxR,
            Tree = TreeName927.IsMatch(batch.MeshName) || TreeName927.IsMatch(batch.Material.Name),
        };
    }

    /// <summary>Distance beyond which an object of this bounding radius is under one pixel.</summary>
    private float SizeCullDistance927(float radius) => 2f * radius * _focalPixels927 / _minPixels94;

    /// <summary>Tree density level of a cell: 0 full, 1 = 70 %, 2 = 45 %. Full density reaches at least half the
    /// draw distance and never less than 800 m, so close and middle-distance trees never change.</summary>
    private int TreeLevel927(float distance)
    {
        float full = MathF.Max(_treeFullMin94, _lodReference927 * _treeFullFrac94);
        if (distance <= full) return 0;
        float mid = full + (_lodReference927 - full) * .5f;
        return distance <= mid ? 1 : 2;
    }

    private static bool KeepTree927(int slot, int level)
    {
        if (level == 0) return true;
        uint h = (uint)slot * 2654435761u;
        uint bucket = (h >> 22) & 1023u;
        return bucket < (level == 1 ? 717u : 461u);
    }

    /// <summary>Static batch draw: one draw call, instance list rebuilt only when the batch's visible cell state
    /// (or a LOD band of one of its cells) changes. Returns false when the batch is not on the static path.</summary>
    private bool DrawStaticBatch927(SceneryBatch batch, bool debugFlat, ref MaterialSubmission89 materialSubmission,
        bool admissionOnly = false, bool earlyAdmission98 = false)
    {
        if (!IsStaticBatch927(batch)) return false;
        var world = _cells927!;
        var bc = _batchCells927[batch];
        float sizeAll = SizeCullDistance927(bc.MinRadius), sizeAny = SizeCullDistance927(bc.MaxRadius);
        ulong h = 14695981039346656037UL ^ _lodEpoch927;
        bool any = false;
        for (int e = 0; e < bc.EntryCell.Length; e++)
        {
            int cell = bc.EntryCell[e];
            if (!world.Visible[cell]) continue;
            float d = world.Distance[cell];
            if (_batchLimit94 > 0 && d > _batchLimit94) continue;
            if (d > sizeAny) continue; // every instance of this batch is under a pixel here
            int band = 0;
            if (d > sizeAll) band = 1 + (int)MathF.Log2(MathF.Max(1f, d / MathF.Max(1f, sizeAll)));
            int lod = bc.Tree ? TreeLevel927(d) : 0;
            h = (h ^ (ulong)(e * 64 + band * 4 + lod)) * 1099511628211UL;
            any = true;
        }
        if (!any)
        {
            if (!earlyAdmission98) PlacementsCulled += batch.Count;
            return true;
        }
        if (h != bc.Signature)
        {
            int visible = 0, thinned = 0, smallCulled = 0;
            var scratch = batch.Mesh.Scratch;
            for (int e = 0; e < bc.EntryCell.Length; e++)
            {
                int cell = bc.EntryCell[e];
                if (!world.Visible[cell]) continue;
                float d = world.Distance[cell];
                if (_batchLimit94 > 0 && d > _batchLimit94) continue;
                if (d > sizeAny) continue;
                int lod = bc.Tree ? TreeLevel927(d) : 0;
                bool sizeTest = d > sizeAll;
                int end = bc.EntryStart[e] + bc.EntryCount[e];
                for (int k = bc.EntryStart[e]; k < end; k++)
                {
                    int slot = bc.Order[k];
                    if (sizeTest && d > SizeCullDistance927(bc.Radius[slot])) { smallCulled++; continue; }
                    if (lod != 0 && !KeepTree927(slot, lod)) { thinned++; continue; }
                    scratch[visible++] = batch.Models[slot];
                }
            }
            if (visible > 0)
            {
                if (!AdmitVisibleScenery97f11(batch)) return true;
                batch.Mesh.Upload(visible);
            }
            bc.Visible = visible;
            bc.Thinned = thinned;
            bc.SmallCulled = smallCulled;
            bc.Signature = h;
            StaticBatchRebuilds927++;
        }
        // Early admission prepares the same static instance list, but only
        // the actual opaque or blended draw reports its visibility counts.
        if (earlyAdmission98) return true;
        PlacementsCulled += batch.Count - bc.Visible;
        TreesThinned927 += bc.Thinned;
        SmallObjectsCulled927 += bc.SmallCulled;
        if (bc.Visible == 0 || admissionOnly) return true;
        ApplyMaterialScoped89(batch.Material, debugFlat, forceOpaque: false, ref materialSubmission);
        batch.Mesh.Draw(bc.Visible);
        Count(batch.Mesh.IndexCount, bc.Visible);
        StaticBatchesDrawn927++;
        return true;
    }

    /// <summary>Terrain: consecutive original index ranges (1024 triangles each) culled by draw distance and
    /// view, adjacent survivors merged into one draw. No triangle is reordered or changed.</summary>
    private void DrawTerrain927(Scene scene, Frustum frustum)
    {
        if (scene.Boards97f1 is { } boards97f1) { DrawTerrainBoards97f1(scene, frustum, boards97f1); return; } // build97-fix1
        var mesh = scene.TerrainMesh;
        var chunks = scene.TerrainChunks136;
        if (chunks is null || chunks.Count == 0)
        {
            mesh.Draw(); Count(mesh.IndexCount, 1); TerrainRangesDrawn927++;
            return;
        }
        float limit = _drawDistance927;
        int runStart = -1, runEnd = -1, chunkCount = 0;
        for (int i = 0; i < chunks.Count; i++)
        {
            var c = chunks[i];
            if (limit > 0 && NearestDistance927(c.Min, c.Max) > limit) { TerrainChunksCulled136++; continue; }
            if (!frustum.IntersectsAabb(c.Min, c.Max)) { TerrainChunksCulled136++; continue; }
            chunkCount++;
            if (runStart >= 0 && c.FirstIndex - runEnd <= TerrainMergeGapIndices927)
            {
                runEnd = c.FirstIndex + c.IndexCount;
                continue;
            }
            if (runStart >= 0) FlushTerrain927(mesh, runStart, runEnd);
            runStart = c.FirstIndex; runEnd = c.FirstIndex + c.IndexCount;
        }
        if (runStart >= 0) FlushTerrain927(mesh, runStart, runEnd);
        TerrainChunksDrawn927 = chunkCount;
    }

    private void FlushTerrain927(Mesh mesh, int start, int end)
    {
        mesh.DrawRange136(start, end - start);
        Count(end - start, 1);
        TerrainRangesDrawn927++;
    }

    /// <summary>Bent track/road/bridge chunks: drawn within the draw distance and view; deferred (compressed)
    /// chunks stay GPU-resident while within the residency radius around the camera whatever the view
    /// direction, are prepared on worker threads before they are needed and evicted only well beyond it.</summary>
    private void DrawStructures927(Scene scene, Frustum frustum, bool debugFlat)
    {
        IReadOnlyList<(Mesh Mesh,SceneMaterial Material)> list = scene.SplineStructureMeshes;
#if TRAINZLAB_SURVEYOR_90S1
        list = SurveyorPlacementWorld98 ?? list;
#endif
        int n = list.Count;
        if (_structureDistance927.Length != n) { _structureDistance927 = new float[n]; _structureDrawnFrame927 = new int[n]; }
        float limit = _trackLimit94 > 0 ? (_drawDistance927 > 0 ? MathF.Min(_drawDistance927, _trackLimit94) : _trackLimit94) : _drawDistance927;
        // build95 (user: track detail must save CPU and RAM): below High, decoded chunks are kept only a short way past
        // the track distance and released soon after (High keeps the previous generous radius).
        bool tightTrack95 = TrackDetail94 < 2;
        float keep = (limit > 0 ? limit : UnlimitedLodReference927) + (tightTrack95 ? 250f : 600f);
        float evict = keep + (tightTrack95 ? 450f : 1200f);
        float syncDecode929 = Math.Clamp((limit > 0 ? limit : UnlimitedLodReference927) * .25f, SyncDecodeMinimum929, SyncDecodeMaximum929);
        StructuresWaiting929 = 0;
        int resident = 0;
        // build94-fix1: at most one synchronous decode per frame (the nearest missing chunk in view); the rest arrive
        // from the worker decodes over the next frames instead of stalling one frame for every missing chunk.
        int syncChunk94 = -1; float syncChunkDistance94 = float.MaxValue;
        long uploadStart = System.Diagnostics.Stopwatch.GetTimestamp();
        _structureOrder927.Clear();
        for (int i = 0; i < n; i++)
        {
            var mesh = list[i].Mesh;
            float d = mesh.DeferredWorld922 ? NearestDistance927(mesh.WorldMin922, mesh.WorldMax922) : 0f;
            _structureDistance927[i] = d;
            if (!mesh.DeferredWorld922) continue;
            bool visible = (limit <= 0 || d <= limit) && frustum.IntersectsAabb(mesh.WorldMin922, mesh.WorldMax922);
            bool wanted = d <= keep || visible;
            if (mesh.Preparing927)
            {
                // A camera jump can leave completed jobs outside the new view. Return their staging arrays.
                if (!wanted) mesh.CompletePrepared927(upload: false);
                else if (System.Diagnostics.Stopwatch.GetElapsedTime(uploadStart).TotalMilliseconds < UploadBudgetMs927 &&
                         mesh.CompletePrepared927())
                {
                    StructureUploads927++;
                    _sunShadowVisibleStructureUploaded98 |= visible;
                }
            }
            if (mesh.Resident927)
            {
                if (!visible && d > evict && _frame927 - _structureDrawnFrame927[i] > EvictGraceFrames927)
                    mesh.EvictDeferredWorld922();
                else resident++;
            }
            else if (!ProgressiveCameraSwitch97f11 && visible && d <= syncDecode929 && d < syncChunkDistance94)
            {
                syncChunk94 = i;
                syncChunkDistance94 = d;
            }
            if (!mesh.Resident927 && wanted && !mesh.Preparing927)
                _structureOrder927.Add((i, d, visible));
        }
        // Visible chunks have priority, including those beyond the prefetch radius in unlimited view.
        if (_structureOrder927.Count > 0)
        {
            int inFlight = 0;
            for (int i = 0; i < n; i++) if (list[i].Mesh.Preparing927) inFlight++;
            if (inFlight < MaximumPreparesInFlight927)
            {
                _structureOrder927.Sort(static (a, b) =>
                    a.Visible != b.Visible ? (a.Visible ? -1 : 1) : a.Distance.CompareTo(b.Distance));
                foreach (var request in _structureOrder927)
                {
                    if (inFlight >= MaximumPreparesInFlight927) break;
                    // The draw below handles this chunk immediately, without scheduling a worker and waiting on it.
                    if (request.Index == syncChunk94) continue;
                    list[request.Index].Mesh.BeginPrepare927();
                    inFlight++;
                }
            }
        }
        StructuresResident927 = resident;

        _shader.SetInt("uInstanced", 0);
        _shader.SetInt("uUseVertexColor", 0);
        _shader.SetInt("uShaded", 1);
        _shader.SetMatrix("uModel", _identity);
        MaterialSubmission89 submission = default;
        SceneMaterial? last = null;
        for (int i = 0; i < n; i++)
        {
            var (mesh, material) = list[i];
            if (mesh.DeferredWorld922)
            {
                if (limit > 0 && _structureDistance927[i] > limit) continue;
                if (!frustum.IntersectsAabb(mesh.WorldMin922, mesh.WorldMax922)) continue;
                // Needed now but not resident: Draw finishes its worker preparation (or decodes) on this thread.
                // The residency radius makes this rare after the first frames; a visible chunk is never skipped.
                if (!mesh.Resident927)
                {
                    if (_structureDistance927[i] > syncDecode929 || i != syncChunk94) { StructuresWaiting929++; continue; }
                    StructureSyncUploads927++;
                }
            }
            else if (scene.TryStructureBounds94(mesh, out var min94, out var max94)) // build97-fix10: the Surveyor culls too
            {
                // build94: GPU-resident chunks (Surveyor builds, small routes) are skipped out of view or beyond the track distance.
                if (limit > 0 && NearestDistance927(min94, max94) > limit) continue;
                if (!frustum.IntersectsAabb(min94, max94)) continue;
            }
            if (!ReferenceEquals(material, last))
            {
                ApplyMaterialScoped89(material, debugFlat, forceOpaque: false, ref submission);
                last = material;
            }
            mesh.Draw();
            Count(mesh.IndexCount, 1);
            StructuresDrawn927++;
            _structureDrawnFrame927[i] = _frame927;
        }
    }
}
