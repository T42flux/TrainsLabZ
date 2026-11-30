namespace TrainzLab.Engine;

/// <summary>Original30EC6C binary32 product queue target, after its actual
/// owner/slot/count admission guards. Source transition duration is1second.</summary>
public static class NativeProductMeshAnimation
{
    public const float TransitionSeconds=1;
    public static float Target(uint quantity,uint capacity,uint frames)
    {
        float ratio=(float)quantity/(float)capacity;
        float target=ratio*((float)frames-1);
        // Original VFP default positive quiet NaN, including declared0/0.
        // Do not silently turn an invalid source ratio into an empty load.
        return float.IsNaN(target)?BitConverter.UInt32BitsToSingle(0x7fc00000):target;
    }
}
