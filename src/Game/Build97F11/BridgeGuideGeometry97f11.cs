#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

internal static partial class BridgeGuideGeometry97f11
{
    private static readonly float[] PortRailOffsets = [-1f, 1f];
    private static readonly float[] CentreOffset = [0f];

    // The parent is centred, then its child stretches are sampled separately.
    // 0.01 m road offsets nearly overlap the parent in the original.
    internal static ReadOnlySpan<float> ChildOffsets(string kuid, bool legacyTwoBands)
    {
        if (!AuthoredChildOffsets.TryGetValue(kuid, out var children))
            return legacyTwoBands ? PortRailOffsets : CentreOffset;
        return children;
    }

    internal static bool UsesAuthoredChildren(string kuid) => AuthoredChildOffsets.ContainsKey(kuid);

    internal static int SegmentCount(float length) => (int)(length * .5f);

    // ANG1 0x458594. The original sampler at 0x34964c removes the vertical
    // derivative first. The two edges sit half a metre above the chosen height.
    internal static (Vector3 Left, Vector3 Right) Section(Vector3 centre, Vector3 tangent, float floor)
    {
        float squared = tangent.Z * tangent.Z + tangent.X * tangent.X + tangent.Y * tangent.Y;
        if (squared != 0f)
        {
            float length = squared * (1f / MathF.Sqrt(squared));
            if (length > 0f)
            {
                tangent.X /= length;
                tangent.Z /= length;
            }
        }
        float east = tangent.Z * 1.5f;
        float north = -tangent.X * 1.5f;
        float y = floor + .5f;
        return (new(centre.X + east, y, centre.Z + north), new(centre.X - east, y, centre.Z - north));
    }
}
#endif
