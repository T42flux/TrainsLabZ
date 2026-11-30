#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.TerrainIntegration;

public sealed partial class SurveyorTerrainController
{
    /// <summary>build96: the original Height up/down dab (strict-circle weight, binary32 kernel, clamp, numeric-equal
    /// no-write, first padded occurrence per logical vertex in board order) written with ONE file pass instead of one
    /// full re-parse per changed vertex. Same result as AdjustHeight.</summary>
    internal SurveyorTerrainBrushResult AdjustHeightFast96(int sx, int sy, float east, float north, float radius, float scale)
    {
        Editable();
        if (!float.IsFinite(east) || !float.IsFinite(north) || east < 0 || east > 720 || north < 0 || north > 720 || !float.IsFinite(radius) || radius <= 0 || radius > 80 || !float.IsFinite(scale))
            throw new ArgumentException("Use a finite original loaded-board request and source UIradius at most80.");
        byte[] before = _ground.Encode();
        var boards = SurveyorGndFast96.Read(before);
        if (!boards.Exists(b => b.X == sx && b.Y == sy)) throw new System.IO.InvalidDataException("Original brush owner board is not loaded.");
        var constructionBefore22 = _boards20?.Capture22();
        var seen = new HashSet<(long, long)>();
        var changes = new Dictionary<(long X, long Y), float>();
        int collected = 0, admitted = 0;
        long cx = (long)sx * 72 + (long)MathF.Floor(east / 10f), cy = (long)sy * 72 + (long)MathF.Floor(north / 10f);
        int span = (int)MathF.Ceiling((radius + 10) / 10f) + 1;
        foreach (var board in boards)
        {
            for (int py = 0; py < 76; py++)
            {
                long wy = (long)board.Y * 72 + py - 2; if (wy < cy - span || wy > cy + span) continue;
                for (int px = 0; px < 76; px++)
                {
                    long wx = (long)board.X * 72 + px - 2; if (wx < cx - span || wx > cx + span) continue;
                    if (!seen.Add((wx, wy))) continue;
                    float dx = SurveyorTerrainKernel.Difference((px - 2) * 10, board.X, east, sx), dy = SurveyorTerrainKernel.Difference((py - 2) * 10, board.Y, north, sy);
                    if (MathF.Abs(dx) > radius + 10 || MathF.Abs(dy) > radius + 10) continue; collected++;
                    var weight = SurveyorTerrainKernel.Weight(dx, dy, radius); if (weight is null) continue; admitted++;
                    int ownerX = checked((int)Math.Floor(wx / 72d)), ownerY = checked((int)Math.Floor(wy / 72d));
                    if (!boards.Exists(b => b.X == ownerX && b.Y == ownerY)) throw new NotSupportedException("Brush crosses an unadmitted original loaded-board owner; no invented cold/edge accessor resolution.");
                    float oldValue = board.Heights[py * 76 + px];
                    uint oldBits = board.HeightAt[py * 76 + px] < 0 ? 0u : BitConverter.SingleToUInt32Bits(oldValue);
                    uint result = SurveyorTerrainKernel.Adjust(oldBits, weight.Value, scale);
                    if (result == oldBits) continue;
                    changes[(wx, wy)] = BitConverter.UInt32BitsToSingle(result);
                }
            }
        }
        if (changes.Count > 0)
        {
            byte[] after = SurveyorGndFast96.SetHeights(before, changes);
            if (!ReferenceEquals(after, before)) Publish(new SurveyorNativeGround(after));
        }
        if (!InStroke) Remember(before, constructionBefore22);
        return new(collected, admitted, changes.Count, changes.Count, sx, sy, east, north, radius);
    }
}
#endif
