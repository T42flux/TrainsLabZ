namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    public int TerrainBoardsDrawn97f1 { get; private set; }
    public int TerrainBoardsResident97f1 { get; private set; }
    public int TerrainBoardUploads97f1 => _lastBoards97f1?.Uploads ?? 0;
    private TerrainBoards97f1? _lastBoards97f1;
    private OpenTK.Mathematics.Vector2 _viewForward97f11;

    private bool IsBoardBehind97f11(TerrainBoards97f1.Board board)
    {
        var offset = new OpenTK.Mathematics.Vector2((board.Min.X + board.Max.X) * .5f - _eye927.X,
            (board.Min.Z + board.Max.Z) * .5f - _eye927.Z);
        float projectedRadius = (MathF.Abs(_viewForward97f11.X) * (board.Max.X - board.Min.X) +
            MathF.Abs(_viewForward97f11.Y) * (board.Max.Z - board.Min.Z)) * .5f;
        return OpenTK.Mathematics.Vector2.Dot(offset, _viewForward97f11) < -projectedRadius;
    }

    internal void PrepareInitialTerrainBoards98(TerrainBoards97f1 boards, Camera camera, float aspect,
        CancellationToken cancellation)
    {
        var frustum = Frustum.FromViewProj(camera.ViewMatrix * camera.ProjectionMatrix(aspect));
        var (first, second) = FindTerrainUploadCandidates98(boards, frustum);
        first?.PrepareCpuGeometry98(cancellation);
        second?.PrepareCpuGeometry98(cancellation);
    }

    private (TerrainBoards97f1.Board? First, TerrainBoards97f1.Board? Second)
        FindTerrainUploadCandidates98(TerrainBoards97f1 boards, Frustum frustum)
    {
        float limit = _drawDistance927;
        TerrainBoards97f1.Board? nearest = null, nextNearest = null;
        float nearestDistance = float.PositiveInfinity, nextNearestDistance = float.PositiveInfinity;
        foreach (var candidate in boards.Boards)
        {
            if (candidate.Resident || candidate.Blocks.Length == 0) continue;
            float distance = NearestDistance927(candidate.Min,candidate.Max);
            if (distance >= nextNearestDistance || limit > 0 && distance > limit ||
                !frustum.IntersectsAabb(candidate.Min,candidate.Max)) continue;
            bool hasVisibleBlock = false;
            foreach (var block in candidate.Blocks)
            {
                if ((limit <= 0 || NearestDistance927(block.Min,block.Max) <= limit) &&
                    frustum.IntersectsAabb(block.Min,block.Max))
                {
                    hasVisibleBlock = true;
                    break;
                }
            }
            if (!hasVisibleBlock) continue;
            if (distance < nearestDistance)
            {
                (nextNearest,nextNearestDistance) = (nearest,nearestDistance);
                (nearest,nearestDistance) = (candidate,distance);
            }
            else (nextNearest,nextNearestDistance) = (candidate,distance);
        }
        return (nearest, nextNearest);
    }

    private void DrawTerrainBoards97f1(Scene scene, Frustum frustum, TerrainBoards97f1 boards)
    {
        _lastBoards97f1 = boards;
        int uploadsBefore = boards.Uploads;
        int partialUploadsBefore = boards.PartialUploads;
        float limit = _drawDistance927;
        float keep = limit > 0 ? limit + 720f : float.PositiveInfinity;
        float release = limit > 0 ? limit + 1440f : float.PositiveInfinity;
        int drawn = 0, blocks = 0;
        // On low-end devices, spread uploads after long camera moves across frames.
        bool lowEnd = LowEnd97f10.Enabled;
        int remainingUploads = 2;
        bool uploadPending = false;
        // Northbay's shoreline spans several baseboards in one view. Retain the
        // existing off-screen warm-up budget and upload the visible blocks' owners
        // before drawing them so an exposed baseboard never becomes sky.
        bool requireVisibleCoverage = scene.Assets.MapId == NorthbayFreeDrive98.MapId;
        var (nearest, nextNearest) = requireVisibleCoverage ? default : FindTerrainUploadCandidates98(boards, frustum);
        TerrainBoards97f1.Board? first = null, second = null;
        float firstDistance = float.PositiveInfinity, secondDistance = float.PositiveInfinity;
        foreach (var board in boards.Boards)
        {
            float distance = NearestDistance927(board.Min, board.Max);
            if (distance > release) { boards.Release(board); continue; }
            bool visible = (limit <= 0 || distance <= limit) && frustum.IntersectsAabb(board.Min, board.Max);
            if (!visible)
            {
                if (lowEnd && distance >= 720f && board.Resident && IsBoardBehind97f11(board))
                    boards.Release(board);
                // Visible boards take priority. Warm the two nearest missing boards for turns and motion.
                // A pending edit to an already-resident board is uploaded when it is visible again.
                if (!LowEnd97f10.Enabled && distance <= keep && !board.Resident && board.Blocks.Length != 0)
                {
                    if (distance < firstDistance)
                    {
                        (second, secondDistance) = (first, firstDistance);
                        (first, firstDistance) = (board, distance);
                    }
                    else if (distance < secondDistance) (second, secondDistance) = (board, distance);
                }
                TerrainChunksCulled136 += board.Blocks.Length;
                continue;
            }
            if (board.Blocks.Length == 0) continue;

            // Test the constituent blocks before uploading a board whose enclosing box intersects the view.
            int runStart = -1, runEnd = -1;
            foreach (var block in board.Blocks)
            {
                if ((limit > 0 && NearestDistance927(block.Min, block.Max) > limit) ||
                    !frustum.IntersectsAabb(block.Min, block.Max))
                {
                    TerrainChunksCulled136++;
                    continue;
                }
                if (runStart < 0)
                {
                    if (!board.Resident)
                    {
                        if (!requireVisibleCoverage && !ReferenceEquals(board, nearest) && !ReferenceEquals(board, nextNearest))
                        {
                            uploadPending = true;
                            break;
                        }
                        remainingUploads--;
                    }
                    boards.Upload(board);
                }
                blocks++;
                if (runStart >= 0 && block.First - runEnd <= TerrainMergeGapIndices927)
                {
                    runEnd = block.First + block.Count;
                    continue;
                }
                if (runStart >= 0) FlushTerrain927(board.Gpu!, runStart, runEnd);
                runStart = block.First;
                runEnd = block.First + block.Count;
            }
            if (runStart < 0) continue;
            FlushTerrain927(board.Gpu!, runStart, runEnd);
            drawn++;
        }
        if (!lowEnd && !uploadPending && remainingUploads > 0 && first is not null)
        {
            boards.Upload(first);
            if (remainingUploads > 1 && second is not null) boards.Upload(second);
        }
        _sunShadowVisibleTerrainPending98 = uploadPending || boards.Uploads != uploadsBefore ||
            boards.PartialUploads != partialUploadsBefore;
        TerrainChunksDrawn927 = blocks;
        TerrainBoardsDrawn97f1 = drawn;
        TerrainBoardsResident97f1 = boards.ResidentCount;
    }
}
