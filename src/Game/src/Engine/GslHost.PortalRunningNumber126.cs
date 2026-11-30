namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private bool TryRunningNumberControl129(System.Text.Json.JsonElement request,out object result)
    {
        string method=request.GetProperty("method").GetString()??"";result=null!;
        if(method is not("GetRunningNumber" or "SetRunningNumber"))return false;
        var world=NativeServiceWorld??throw new InvalidOperationException("No actual native vehicle world.");
        string key=request.GetProperty("key").GetString()??"";
        var car=world.NativeWorld?.MovementWorldOrder.Single(c=>c.SourceKey==key)
            ??throw new InvalidDataException("RunningNumber source receiver is absent.");
        if(method=="GetRunningNumber")
        {bool available=world.TryGetNativeRunningNumber126(car,out var value);result=new{available,value};return true;}
        var status=world.SetRunningNumberRequest129(car,request.TryGetProperty("value",out var argument)?argument:null);
        result=new{applied=status==NativeRunningNumber126.SetResult.Applied,status=status.ToString()};return true;
    }
    private TrainVehicle OriginalPortalRunningNumberCar126(uint identity)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("Portal RunningNumber has no adopted native world.");
        return world.NativeWorld?.MovementWorldOrder.Single(c=>c.NativeIdentity==identity)
            ??throw new InvalidDataException("Portal RunningNumber has no current canonical source vehicle.");
    }
    /// <summary>Recoverable known-value leaf for ConsistHelperInfo.AppendVehicle.
    /// Unconverted original archive/constructor values are never replaced by Name
    /// or fabricated empty strings while collecting a regurgitation recipe.</summary>
    internal string GetOriginalPortalRunningNumber126(uint identity)
    {
        var car=OriginalPortalRunningNumberCar126(identity);
        if(!NativeServiceWorld!.TryGetNativeRunningNumber126(car,out var value))
            throw new NotSupportedException("Original RunningNumber source constructor/archive field is not admitted for "+car.SourceKey+".");
        return value!;
    }
    /// <summary>Source argument extraction is an explicit caller boundary, not a
    /// fabricated native success. PermissionDenied retains the actual old value,
    /// matching the original void setter's no-store branch; no retry/force occurs.</summary>
    internal NativeRunningNumber126.SetResult SetExtractedOriginalPortalRunningNumber126(uint identity,ReadOnlyMemory<byte>? extracted)
    {
        var car=OriginalPortalRunningNumberCar126(identity);
        return NativeServiceWorld!.SetExtractedNativeRunningNumber126(car,extracted);
    }
}
