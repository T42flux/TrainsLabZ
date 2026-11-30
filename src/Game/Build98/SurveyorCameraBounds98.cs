#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private const double SurveyorBoardSpan98 = 720;

    private static (int East, int North) SurveyorBoardIndex98(Vector3 position) =>
        ((int)Math.Floor(position.X / SurveyorBoardSpan98),
         (int)Math.Floor(-position.Z / SurveyorBoardSpan98));

    private static uint SurveyorBoardKey98(int east, int north) =>
        (uint)(ushort)east | ((uint)(ushort)north << 16);

    private static Vector3 SurveyorPointInsideBoard98(Vector3 point, int east, int north)
    {
        float west = (float)(east * SurveyorBoardSpan98);
        float south = (float)(north * SurveyorBoardSpan98);
        return new(Math.Clamp(point.X, west, MathF.BitDecrement(west + (float)SurveyorBoardSpan98)), point.Y,
            -Math.Clamp(-point.Z, south, MathF.BitDecrement(south + (float)SurveyorBoardSpan98)));
    }

    private bool TrySurveyorNearestBoard98(Vector3 point, out Vector3 result)
    {
        result = point;
        if (_surveyorEditor90 is not { } editor) return false;
        var boards = editor.TerrainForDesktop.Current.NativeBoards;
        double bestDistance = double.PositiveInfinity;
        uint bestKey = uint.MaxValue;
        foreach (uint key in boards.Keys)
        {
            var candidate = SurveyorPointInsideBoard98(point, (short)key, (short)(key >> 16));
            double dx = (double)candidate.X - point.X;
            double dz = (double)candidate.Z - point.Z;
            double distance = dx * dx + dz * dz;
            if (distance > bestDistance || distance == bestDistance && key >= bestKey) continue;
            bestDistance = distance;
            bestKey = key;
            result = candidate;
        }
        if (!double.IsFinite(bestDistance)) return false;
        int east = (short)bestKey, north = (short)(bestKey >> 16);
        var board = boards[bestKey];
        result.Y = board.Height(result.X - (float)(east * SurveyorBoardSpan98),
            -result.Z - (float)(north * SurveyorBoardSpan98));
        return true;
    }

    private bool TryBoundSurveyorTravel98(Vector3 origin, Vector3 target, out Vector3 result)
    {
        result = target;
        if (_surveyorEditor90 is not { } editor) return false;
        var boards = editor.TerrainForDesktop.Current.NativeBoards;
        var (east, north) = SurveyorBoardIndex98(origin);
        if (!boards.ContainsKey(SurveyorBoardKey98(east, north)))
            return TrySurveyorNearestBoard98(origin, out result);

        // The original pointer navigation requires a real ground hit. Keep the
        // port's directional controls on the same connected terrain, even when a
        // farther tile exists beyond an empty board.
        double dx = (double)target.X - origin.X, dy = origin.Z - (double)target.Z;
        int stepX = Math.Sign(dx), stepY = Math.Sign(dy);
        double CrossX() => stepX == 0 ? double.PositiveInfinity :
            ((east + (stepX > 0 ? 1 : 0)) * SurveyorBoardSpan98 - origin.X) / dx;
        double CrossY() => stepY == 0 ? double.PositiveInfinity :
            ((north + (stepY > 0 ? 1 : 0)) * SurveyorBoardSpan98 + origin.Z) / dy;
        while (true)
        {
            double tx = CrossX(), ty = CrossY();
            double crossing = Math.Min(tx, ty);
            if (crossing > 1) break;
            int nextEast = east + (tx <= ty ? stepX : 0);
            int nextNorth = north + (ty <= tx ? stepY : 0);
            if (!boards.ContainsKey(SurveyorBoardKey98(nextEast, nextNorth)))
            {
                var boundary = new Vector3((float)(origin.X + dx * crossing), target.Y,
                    (float)(origin.Z - dy * crossing));
                result = SurveyorPointInsideBoard98(boundary, east, north);
                break;
            }
            (east, north) = (nextEast, nextNorth);
        }
        var ground = boards[SurveyorBoardKey98(east, north)];
        result.Y = ground.Height(result.X - (float)(east * SurveyorBoardSpan98),
            -result.Z - (float)(north * SurveyorBoardSpan98));
        return true;
    }

    private void RecoverSurveyorCompass98()
    {
        if (_surveyorEditor90 is not { } editor) return;
        var goal = _svRoam96.DesiredGroundPivot;
        var (east, north) = SurveyorBoardIndex98(goal);
        if (editor.TerrainForDesktop.Current.NativeBoards.ContainsKey(SurveyorBoardKey98(east, north))) return;
        if (TrySurveyorNearestBoard98(goal, out var recovered) && _svRoam96.SetTarget(recovered))
            PlaceFreeRoamCompassAt(recovered);
    }
}
#endif
