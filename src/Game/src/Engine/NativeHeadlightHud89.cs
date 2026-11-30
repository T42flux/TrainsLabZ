namespace TrainzLab.Engine;

/// <summary>Original447264:1111 TrainControlsHUDlib.OnBrowserURL lights branch.
/// Power-off preserves highbeam; this is NOT the cab's numeric0/.5/1 setter.</summary>
public static class NativeHeadlightHud89
{
    public enum Request { PowerOnThenDim, High, PowerOff, PowerOnThenHigh }
    public enum Result { Success, MissingOwner, PermissionDenied }
    public static Request Next(bool power,bool highbeam)
        => !power?Request.PowerOnThenDim:!highbeam?Request.High:Request.PowerOff;
    public static bool AllowsScriptReceiver(bool permissionActive,bool authorised)
        =>!permissionActive||authorised;
    public static Request ToolbarRequest(int mode)=>mode switch
        {0=>Request.PowerOff,1=>Request.PowerOnThenDim,2=>Request.PowerOnThenHigh,_=>throw new ArgumentOutOfRangeException(nameof(mode))};
}
