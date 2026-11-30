namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>Explicit release composition switch, never an environment/runtime
/// fallback. Root leaves it OFF in desktop/APK90 and defines it only for the
/// completed, coherently integrated desktop/APK90s1 feature supplier.</summary>
public static class SurveyorFeature90
{
#if TRAINZLAB_SURVEYOR_90S1
    public const bool Enabled=true;
#else
    public const bool Enabled=false;
#endif
}
