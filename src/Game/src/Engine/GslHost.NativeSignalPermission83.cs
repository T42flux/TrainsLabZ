using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private object? nativeSignalPermissionOwner83;
    private Func<bool>? nativeSignalPermissionRead83;

    //The native permission block is registered with one admitted world. The
    //release closure only clears that exact owner, so an old world cannot
    //unbind its replacement. Before admission1a8ed0's null controller istrue.
    internal Action BindNativeSignalPermission83(object owner,Func<bool> read)
    {
        ArgumentNullException.ThrowIfNull(owner);ArgumentNullException.ThrowIfNull(read);
        if(nativeSignalPermissionOwner83 is not null)
            throw new InvalidOperationException("Native signal permission already has a world owner.");
        nativeSignalPermissionOwner83=owner;nativeSignalPermissionRead83=read;
        return ()=>{if(ReferenceEquals(nativeSignalPermissionOwner83,owner))
            {nativeSignalPermissionRead83=null;nativeSignalPermissionOwner83=null;}};
    }

    private bool NativeSignalPermissionReady83=>nativeSignalPermissionRead83?.Invoke()??true;

    private void AppendNativeSignalPermission83(StringBuilder output)
        =>output.Append(",\"native_signal_permission83\":")
                 .Append(NativeSignalPermissionReady83?"true":"false");

    private string WithNativeSignalPermission83(string request)
    {
        if(request.Length==0||request[^1]!='}')throw new InvalidDataException("Signal permission request is not an object.");
        //Retain an explicitly sampled input without creating duplicate keys.
        //Ordinary transport samples immediately before its queued submission.
        if(request.Contains("\"native_signal_permission83\":",StringComparison.Ordinal))return request;
        var output=new StringBuilder(request[..^1]);AppendNativeSignalPermission83(output);
        return output.Append('}').ToString();
    }

    private string WithNativeSignalPermissionForSend83(string request)
    {
        //These are replies to an in-flight native callback, consumed by its
        //exact DriverCallChannel envelope rather than Server command dispatch.
        //Do not add a command input to that reply ABI.
        if(request.Contains("\"cmd\":\"native-driver-result\"",StringComparison.Ordinal))return request;
        return WithNativeSignalPermission83(request);
    }

    private NativeDefaultSignalBindings83? _defaultSignalBindings83;

    private bool? ReadNativeLampEnabled83(JsonElement row,GslSignalInfo? info)
    {
        if(!row.TryGetProperty("nativeLampEnabled83",out var value))return null;
        if(value.ValueKind is not(JsonValueKind.True or JsonValueKind.False)||
           info is null||_defaultSignalBindings83?.Owns(info)!=true)
            throw new InvalidDataException("Native legacy lamp enabled wire lacks a typed source owner.");
        return value.GetBoolean();
    }
}
