using OpenTK.Mathematics;

namespace TrainzLab.Engine;

internal static class PositionalGain93
{
    // Original 0x18bb58/0x18bd2c: disabling 3D changes panning, not range.
    // The relative-source branch applies reference/distance in software.
    internal static float RelativeMix(bool spatial,bool authoredRelative,Vector3 position,Vector3 listener,float reference)
    {
        if(spatial||authoredRelative)return 1f;
        float distance=(position-listener).Length;
        if(!float.IsFinite(distance)||!float.IsFinite(reference)||reference<=0)return 0f;
        return distance<=reference?1f:reference/distance;
    }
}
