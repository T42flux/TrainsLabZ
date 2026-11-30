namespace TrainzLab.Engine;

/// <summary>Supported GPU paths are enabled by default. Explicit feature switches
/// override the shared switch; capability/resource/shader fallbacks remain owned
/// by each path. No simulation, quality or display setting is changed.</summary>
internal static class GpuAccelerationPolicy
{
    internal static bool Enabled(string feature)
    {
        string? value=System.Environment.GetEnvironmentVariable(feature);
        if(value=="0")return false;
        if(value=="1")return true;
        return System.Environment.GetEnvironmentVariable("TRAINZLAB_GPU_VISIBILITY")!="0";
    }
}
