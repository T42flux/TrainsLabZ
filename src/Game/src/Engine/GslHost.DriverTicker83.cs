using System.Text.Json;

namespace TrainzLab.Engine;

public sealed record SourceDriverTicker83(bool Visible,int[] Rect,string Html,string Text,
    int Style,double Clock,int Polls,string? Selected,string? Consumer="DriverModulePhone");
public sealed record SourceDriverWindowContext83(bool Visible,float Height);
public sealed record SourceDriverUiContext83(int Width,int Height,bool Metric,bool InterfaceVisible,
    SourceDriverWindowContext83? Window=null,SourceMiscToolsUiContext83? MiscTools=null);

public sealed partial class GslHost
{
    public SourceDriverTicker83? DriverTicker83 {get;private set;}
    private string? _driverTickerVehicle83;
    private int[] _driverTickerDisplay83=[1258,600];
    private bool _driverTickerMetric83=true,_driverTickerInterfaceVisible83=true;
    private bool _driverTickerConfigured83;
    private SourceDriverWindowContext83? _driverWindow83;
    internal object? DriverWindow83Input=>_driverWindow83 is{}window?new{visible=window.Visible,height=window.Height}:null;

    // Explicit desktop menu-window service, separate from whole-HUD visibility.
    public void SetDriverWindowContext83(bool visible,float height)
    {
        if(!float.IsFinite(height)||height is <0 or >16384)throw new ArgumentOutOfRangeException(nameof(height));
        _driverWindow83=new(visible,height);
    }
    // task-50: the original DriverModule bootstrap requires the selected session's engine
    // context (session_profile_context). Legacy/local-sandbox exports have none, so feeding
    // driver_ticker83 makes the VM refuse the whole frame ("Selected session has no engine
    // context: installationRights") and the native world suspends (later surfacing as a
    // silent driver-assignment failure). The window owner declares before the host starts
    // whether this session owns a source-profile context (authored profile or restored
    // checkpoint); legacy fixture lineages declare false and keep their pre-ticker behaviour.
    internal bool SourceDriverContextExpected83 {get;set;}
    internal object? DriverTicker83Input=>_driverTickerConfigured83&&SourceDriverContextExpected83?
        new{vehicle=_driverTickerVehicle83,display=_driverTickerDisplay83,metric=_driverTickerMetric83,interfaceVisible=_driverTickerInterfaceVisible83}:null;

    // Desktop selection/canvas inputs are sampled by the ordinary frame owner.
    // This is not an RPC, physics update, wall-clock timer or a render query.
    public void SetDriverTickerSelection83(string? vehicle,int width,int height,bool metric=true,bool interfaceVisible=true)
    {
        if(width is <320 or >16384||height is <320 or >16384)
            throw new ArgumentOutOfRangeException(nameof(width));
        _driverTickerVehicle83=vehicle;_driverTickerDisplay83=[width,height];_driverTickerMetric83=metric;_driverTickerInterfaceVisible83=interfaceVisible;
        _driverTickerConfigured83=true;
    }
    private void ParseDriverTicker83(JsonElement root)
    {
        if(!root.TryGetProperty("driverTicker83",out var row))return;
        if(row.ValueKind==JsonValueKind.Null){DriverTicker83=null;return;}
        int[] rect=row.GetProperty("rect").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
        double clock=row.GetProperty("clock").GetDouble();int style=row.GetProperty("style").GetInt32();
        if(rect.Length!=4||rect[2]<=rect[0]||rect[3]<=rect[1]||style!=3||!double.IsFinite(clock))
            throw new InvalidDataException("Original MessageTicker has invalid source window fields.");
        DriverTicker83=new(row.GetProperty("visible").GetBoolean(),rect,row.GetProperty("html").GetString()!,
            row.GetProperty("text").GetString()!,style,clock,row.GetProperty("polls").GetInt32(),row.GetProperty("selected").GetString(),
            row.TryGetProperty("consumer",out var consumer)?consumer.GetString():"DriverModulePhone");
    }
    private object ObserveDriverTicker83(JsonElement arguments)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No native ticker world.");
        string operation=arguments.GetProperty("operation").GetString()??"";
        if(operation=="GetGameTime")
            return new{status="Observed",word=BitConverter.SingleToUInt32Bits(world.WorldSettings.TimeFraction)};
        // Generic original Vehicle51e234 -> virtual+164 reads the live
        // derail owner. Neither an absent rail coordinate nor a stale HUD
        // snapshot is a replacement for this source byte.
        if(operation=="IsDerailed")
        {
            var native=world.NativeWorld??throw new InvalidOperationException("No installed native vehicle world.");
            string key=arguments.GetProperty("vehicle").GetString()??"";
            var cars=native.Managers.SelectMany(manager=>manager.Members).Distinct().Where(car=>car.SourceKey==key).ToArray();
            if(cars.Length!=1)throw new InvalidDataException("Vehicle derail receiver is not one current canonical native car.");
            return new{status="Observed",value=(int)world.DerailState(cars[0]).Derailed};
        }
        // Same canonical manager registry used by the existing priority owner.
        // Original563a30 reads+d8;563a64 copies the+1e8 binary32 word.
        var state=world.ResolveNativePriorityManager(arguments.GetProperty("train").GetUInt32()).ManagerGraph.State;
        // Original563c0c copies +1ed unchanged. Movement notifications set
        // this latch; stopping later does not clear it, and saves retain it.
        if(operation=="HasMoved")return new{status="Observed",value=(int)state.Started};
        if(operation=="GetPhysicsModel")return new{status="Observed",value=unchecked((int)state.Mode)};
        if(operation=="GetSmoothedVelocity")return new{status="Observed",word=BitConverter.SingleToUInt32Bits(state.SignedSpeed)};
        throw new InvalidDataException("Unknown original ticker prerequisite getter.");
    }
}
