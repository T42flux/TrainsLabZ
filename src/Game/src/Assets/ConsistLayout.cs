using OpenTK.Mathematics;

namespace TrainzLab.Assets;

/// <summary>
/// Resolves the exported consist data into per-vehicle world positions.
///
/// TLCP v2 carries correct per-vehicle transforms: positions along the real
/// track curve, yaw from the track tangent, and the consist-list car-dir
/// reversals already applied (Deltic car1 BFK, HST car5 TRBS + car8 rear Class
/// 43). Placement follows Trainz semantics (report 14): vehicles couple
/// limit-plane-to-limit-plane, so adjacent centres are L1/2 + L2/2 apart with L
/// = the ATCH a.limfront/a.limback span (no coupler gap). <see cref="Resolve"/>
/// uses the exported positions verbatim and reports the remaining gap error and
/// the reversed vehicles so the selftest can catch a regression.
/// </summary>
public sealed class ResolvedConsist
{
    public required ConsistInfo Source { get; init; }
    /// <summary>Exported per-vehicle world positions, used directly.</summary>
    public required List<Vector3> VehiclePositions { get; init; }
    public required List<float> VehicleLengths { get; init; }
    /// <summary>Vehicles whose yaw is ~180 deg from the rake's lead vehicle.</summary>
    public required List<bool> VehicleReversed { get; init; }
    /// <summary>Exported centre distance minus L1/2+L2/2 (limit-to-limit; no gap).</summary>
    public float MinGapError { get; init; }
    public float MaxGapError { get; init; }
    public int FlipCount { get; init; }
    public float MaxForwardYawDeltaDeg { get; init; }
}

public static class ConsistLayout
{
    /// <summary>Trainz coupler gap: zero, vehicles couple limit-to-limit.</summary>
    public const float VehicleGapMetres = 0f;

    /// <summary>
    /// Converts a data yaw to the yaw the renderer applies to a consist mesh.
    /// atan2(x, -z) (yaw 0 = -Z, +90 = +X) is the direction the rake grows
    /// from a vehicle toward the next one, i.e. from the vehicle's nose to its
    /// tail (HST: both Class 43 yaws point into the rake, noses outward; the
    /// in-game top view shows the yellow noses leading at both ends). The
    /// catalog meshes model the nose (a.limfront, trainz -Y) at GL +Z -
    /// Class43 limfront -8.792 matches mesh zmax +8.792, the streamlined end -
    /// so RotY(-dataYaw) aims the +Z nose opposite the data yaw:
    /// RotY(-E)(0,0,1) = (-sin E, 0, cos E). Rotating by +E instead mirrors
    /// every diagonal heading (the crosswise HST / reversed Class 37 / Class 55).
    /// </summary>
    public static float RenderYawDeg(float dataYawDeg) =>
        WrapDeg(-dataYawDeg);

    /// <summary>
    /// The yaw used for rendering a consist vehicle. The consist-list car-dir
    /// reversals (Deltic car1 BFK, HST car5 TRBS + car8 rear power car) are
    /// already applied by the data export (report 19 §4);
    /// <see cref="ResolvedConsist.VehicleReversed"/> is a diagnostic only and
    /// must never be re-applied as a 180 deg flip, or those vehicles double-flip.
    /// </summary>
    public static float RenderYawDeg(ConsistVehicleData vehicle) =>
        RenderYawDeg(vehicle.WorldYawDeg);

    public static List<ResolvedConsist> Resolve(
        IReadOnlyList<ConsistInfo> consists, IReadOnlyList<MeshData> meshes)
    {
        var result = new List<ResolvedConsist>(consists.Count);
        foreach (ConsistInfo consist in consists)
        {
            int n = consist.Vehicles.Count;
            var lengths = new List<float>(n);
            var positions = new List<Vector3>(n);
            var reversed = new List<bool>(n);
            foreach (ConsistVehicleData v in consist.Vehicles)
            {
                lengths.Add(BodyLength(v, meshes));
                positions.Add(v.Position);
            }

            float referenceYaw = n > 0 ? consist.Vehicles[0].WorldYawDeg : 0f;
            int flips = 0;
            foreach (ConsistVehicleData v in consist.Vehicles)
            {
                bool back = MathF.Abs(WrapDeg(v.WorldYawDeg - referenceYaw)) > 90f;
                reversed.Add(back);
                if (back)
                    flips++;
            }

            float minGap = float.MaxValue, maxGap = float.MinValue;
            float maxForwardDelta = 0f;
            for (int i = 1; i < n; i++)
            {
                float distance = (consist.Vehicles[i].Position -
                                  consist.Vehicles[i - 1].Position).Length;
                float gapError = distance - lengths[i - 1] * 0.5f -
                                 lengths[i] * 0.5f - VehicleGapMetres;
                minGap = MathF.Min(minGap, gapError);
                maxGap = MathF.Max(maxGap, gapError);
                if (!reversed[i] && !reversed[i - 1])
                {
                    float delta = MathF.Abs(WrapDeg(
                        consist.Vehicles[i].WorldYawDeg -
                        consist.Vehicles[i - 1].WorldYawDeg));
                    maxForwardDelta = MathF.Max(maxForwardDelta, delta);
                }
            }

            result.Add(new ResolvedConsist
            {
                Source = consist,
                VehiclePositions = positions,
                VehicleLengths = lengths,
                VehicleReversed = reversed,
                MinGapError = n > 1 ? minGap : 0f,
                MaxGapError = n > 1 ? maxGap : 0f,
                FlipCount = flips,
                MaxForwardYawDeltaDeg = maxForwardDelta,
            });
        }
        return result;
    }

    /// <summary>Body extent along z (vehicle-local length) from the non-bogey parts.</summary>
    public static float BodyLength(ConsistVehicleData vehicle, IReadOnlyList<MeshData> meshes)
    {
        float min = float.MaxValue, max = float.MinValue;
        foreach (ConsistPartData part in vehicle.Parts)
        {
            if (part.IsBogey)
                continue;
            MeshData mesh = meshes[part.MeshId];
            min = MathF.Min(min, part.Offset.Z + mesh.AabbMin.Z);
            max = MathF.Max(max, part.Offset.Z + mesh.AabbMax.Z);
        }
        return max > min ? max - min : 20f;
    }

    private static float WrapDeg(float deg)
    {
        deg %= 360f;
        if (deg > 180f) deg -= 360f;
        if (deg < -180f) deg += 360f;
        return deg;
    }
}
