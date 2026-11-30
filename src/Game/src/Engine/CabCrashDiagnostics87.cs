using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Failure context only. Never grants GPU admission or repairs source identity.</summary>
internal static class CabCrashDiagnostics87
{
    [ThreadStatic] private static string? vehicle, physicalKey, traincar, interior, phase, part, material, camera;
    [ThreadStatic] private static int consistIndex, vehicleIndex, meshId;
    [ThreadStatic] private static string? lastEntryKey,lastEntryInterior;
    internal static void Target(string name,string key,string source,int ci,int vi)
    {
        vehicle=name;physicalKey=key;traincar=source;consistIndex=ci;vehicleIndex=vi;
        interior=null;camera=null;part=null;material=null;meshId=-1;phase="camera-target";
    }
    internal static void Interior(string kuid,string entry)
    {
        interior=kuid;camera=entry;
        if(lastEntryKey==physicalKey&&lastEntryInterior==kuid)return;
        lastEntryKey=physicalKey;lastEntryInterior=kuid;
        // One source-selection breadcrumb per changed target, also useful when a native driver
        // fault cannot be caught by managed exception handling. Not a successful-draw receipt.
        try
        {
            string message="CAB87 ENTRY ATTEMPT "+JsonSerializer.Serialize(new {vehicle,physicalKey,traincar,
                interior,camera,consistIndex,vehicleIndex,thread=Environment.CurrentManagedThreadId,map=DebugLog.Map});
            Console.Error.WriteLine(message);
            DebugLog.Add(DebugSeverity.Info,"cab87",message);
#if TRAINZLAB_ANDROID
            global::Android.Util.Log.Info("TrainzLab.Cab87",message);
#endif
        }
        catch(Exception loggingError)
        {
            try { Console.Error.WriteLine("CAB87 entry diagnostic sink failure: "+loggingError); }
            catch { /* A failed breadcrumb cannot change actual camera/asset execution. */ }
        }
    }
    internal static void Phase(string value)=>phase=value;
    internal static void Part(string name,int id,string? materialName)
    {part=name;meshId=id;material=materialName;}
    internal static void Clear()
    {vehicle=physicalKey=traincar=interior=phase=part=material=camera=null;meshId=-1;consistIndex=vehicleIndex=-1;}
    internal static void Report(Exception error)
    {
        // Logging failures must never replace the actual producer exception.
        try
        {
            string context=JsonSerializer.Serialize(new {vehicle,physicalKey,traincar,interior,camera,
                consistIndex,vehicleIndex,phase,part,meshId,material,thread=Environment.CurrentManagedThreadId,
                map=DebugLog.Map});
            string message="CAB87 FAILURE "+context+Environment.NewLine+error;
            DebugLog.Add(DebugSeverity.Error,"cab87",message);
            Console.Error.WriteLine(message);
#if TRAINZLAB_ANDROID
            // Android's per-record limit must not truncate inner exceptions or the real stack.
            for(int offset=0;offset<message.Length;offset+=900)
                global::Android.Util.Log.Error("TrainzLab.Cab87",$"{offset}/"+message.Substring(offset,Math.Min(900,message.Length-offset)));
#endif
        }
        catch(Exception loggingError)
        {
            try { Console.Error.WriteLine("CAB87 diagnostic sink failure: "+loggingError+"; original: "+error); }
            catch { /* Preserve the original exception even if both diagnostic sinks failed. */ }
        }
    }
}
