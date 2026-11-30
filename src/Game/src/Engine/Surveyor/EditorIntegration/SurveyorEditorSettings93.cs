using System;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>Original 30501:1022 SurveyorSettings.gs/SliderHandler defaults/ranges.
/// Glyph policy below is an explicit port editor affordance, not claimed native
/// geometry LOD, recovered artwork, or recovered animation speed.</summary>
public static class SurveyorEditorSettings93
{
    public const int MinimumAutosaveMinutes=15,MaximumAutosaveMinutes=120,AutosaveStepMinutes=15,DefaultAutosaveMinutes=30;
    public const int MinimumSplineDetail=0,MaximumSplineDetail=2,DefaultSplineDetail=2;
    public const bool DefaultSplinePointRotation=true,DefaultAutomaticJunctionPlacement=true;
    public const bool DefaultShowCompass=true;
    public const int MinimumCompassSpeed=0,MaximumCompassSpeed=100,CompassSpeedStep=10,DefaultCompassSpeed=50;
    public static string SplineDetailLabel(int value)=>value switch{0=>"Simple",1=>"Track only",2=>"Detailed",_=>throw new ArgumentOutOfRangeException(nameof(value))};
    public static string AutosaveLabel(int value){SurveyorAutosave93.ValidateInterval(value);return value==120?"Disabled":value+" min";}
    public static bool ShowSplineControl(int detail,bool actualRail)
    {_=SplineDetailLabel(detail);return detail!=1||actualRail;}
    public static double ControlAngle(bool enabled,double elapsedSeconds)
    {
        if(!double.IsFinite(elapsedSeconds)||elapsedSeconds<0)throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        // ANG1 0x46ff14 doubles the binary32 frame clock at 0xf26450.
        // The ring renderer at 0x1e7324 selects zero when rotation is off.
        return enabled ? 2f * (float)elapsedSeconds : 0d;
    }
}
public readonly record struct SurveyorSplineControlPoint93(uint Id,double X,double Y,double Z,bool Rail,int IncidentLinks)
{
    internal uint StretchFlags98 { get; init; }
    internal byte KnotFlags98 { get; init; }
    // ANG1 0x6186a8 skips bit 2 for the ordinary Add and Move knot queries.
    internal bool IsCarried98 => (KnotFlags98 & 2) != 0;
    internal float? GroundHeight98 { get; init; }
    internal float HeightDelta98 => (float)Y - (GroundHeight98 ?? (float)Y);
    internal bool HeightIndicator98 => MathF.Abs(HeightDelta98) > .1f;
    internal float RingHeight98 => HeightIndicator98 ? GroundHeight98!.Value : (float)Y;
}
