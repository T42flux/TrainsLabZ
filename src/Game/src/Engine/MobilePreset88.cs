using System;

namespace TrainzLab.Engine;

/// <summary>One native Resolution Scaling owner; never substitutes framebuffer
/// dimensions for UI geometry. Legacy HudScale stays serialized but is not an
/// Android sizing input. Explicit saved native1/2/3 values are never migrated.</summary>
public static class MobilePreset88
{
    public static float InitialResolution(bool android) => android ? 1f : 0f;
    public static float UiScale(int nativeSetting) => Math.Clamp(nativeSetting,1,3) switch
    {
        1 => 1f,
        2 => 1.05f,
        _ => 1.10f,
    };
}
