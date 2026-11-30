namespace TrainzLab.Engine;

/// <summary>Train's registered mode setter (0x5639ec), user-control reader
/// (0x56b1e0), and DCC wrapper gate (0x51eb00 -> 0x5658c8).</summary>
public static class NativeTrainControl
{
    public const int Manual=1,Autopilot=2,AutoManual=3,Script=4;
    public static int NormalizeMode(int mode)=>mode is >=1 and <=4?mode:Script;
    /// <summary>Registered Train.SetAutopilotMode5639ec: immediate mode
    /// normalization and Hold0, even for an unchanged mode. Movement
    /// notification Stop/Started/StationaryFrames are separate owners.</summary>
    public static void ApplyMode(NativeManagerState state,int mode)
    {
        state.ControlType=(uint)NormalizeMode(mode);
        state.Hold=0;
    }
    public static bool IsBounded(int mode,bool associated,bool automaticActive=false)
        =>associated && (mode==Manual || mode==AutoManual && !automaticActive);
    public static bool AllowsUserControl(int mode,bool associated,bool automaticActive=false)
        =>IsBounded(mode,associated,automaticActive);
}
