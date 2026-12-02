using System.Collections.Concurrent;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private readonly ConcurrentQueue<string> _nativeDriverCalls = new();
    // Only wakes the owning game thread. Reader threads never execute a world mutation.
    private readonly AutoResetEvent _nativeDriverTraffic = new(false);
    private int _nativeDriverCallCount;
    private NativeDriverAssignmentOwner? _nativeDriverOwner;
    private long _lastNativeDriverCallback;
    private string? _driverLifecycleCatalog;
    private bool _servicingNativeDriverCall;
    public long NativeDriverCallsAccepted { get; private set; }
    public long NativeDriverCallsRefused { get; private set; }
    private bool RequestDriverMutation(object request,out string? error)
    {
        error=null;
        try
        {
            string reply=RequestSync(JsonSerializer.Serialize(request),"source driver mutation",10);
            using var document=JsonDocument.Parse(reply);
            if(!document.RootElement.GetProperty("ok").GetBoolean())
            {error=document.RootElement.GetProperty("error").GetString();return false;}
            return true;
        }
        catch(Exception failure) when(failure is IOException or InvalidOperationException or TimeoutException or JsonException)
        {error=failure.Message;return false;}
    }
    public bool SetDriverRunning(DriverAssignment driver,bool running,out string? error)
        =>RequestDriverMutation(new{id=NextId(),cmd="driver-lifecycle",action="running",driver=driver.IdentityKey,running},out error);
    public bool SetDriverLocation(DriverAssignment driver,string? vehicle,out string? error)
        =>RequestDriverMutation(new{id=NextId(),cmd="driver-lifecycle",action="location",driver=driver.IdentityKey,vehicle},out error);
    public bool RemoveDriver(DriverAssignment driver,out string? error)
        =>RequestDriverMutation(new{id=NextId(),cmd="driver-lifecycle",action="remove",driver=driver.IdentityKey},out error);
    /// <summary>A catalogue asset is not a live DriverCharacter. Create through
    /// the same original World constructor used by DriverSetup, then return the
    /// authoritative actor admitted synchronously by the engine callback.</summary>
    public bool CreateDriver(string kuid,out DriverAssignment? driver,out string? error)
    {
        driver=null;error=null;
        try
        {
            string reply=RequestSync(JsonSerializer.Serialize(new{id=NextId(),cmd="driver-lifecycle",action="create",kuid}),"source driver creation",10);
            using var document=JsonDocument.Parse(reply);
            var result=document.RootElement;
            if(!result.GetProperty("ok").GetBoolean())
            {error=result.GetProperty("error").GetString();return false;}
            string key=result.GetProperty("driver").GetString()??"";
            driver=_nativeDriverOwner?.Drivers.SingleOrDefault(d=>d.IdentityKey==key&&d.SourceVmOwned&&d.Kuid==kuid)
                ??throw new InvalidOperationException("The source driver constructor returned no admitted actor.");
            return true;
        }
        catch(Exception failure) when(failure is IOException or InvalidOperationException or TimeoutException or JsonException)
        {error=failure.Message;return false;}
    }
    public bool ClearDriverQueue(DriverAssignment driver,out string? error)
        =>RequestDriverMutation(new{id=NextId(),cmd="driver-lifecycle",action="clear",driver=driver.IdentityKey},out error);
    public bool SetDriverRepeat(DriverAssignment driver,bool repeat,out string? error)
        =>RequestDriverMutation(new{id=NextId(),cmd="driver-lifecycle",action="repeat",driver=driver.IdentityKey,repeat},out error);
    public bool AppendDriverCommand(DriverAssignment driver,DriverCommandState command,out string? error)
    {
        var properties=new Dictionary<string,object>{["0"]=new{command=new{kuid=command.Kuid,version=127},properties=command.Properties}};
        return RequestDriverMutation(new{id=NextId(),cmd="driver-lifecycle",action="append",driver=driver.IdentityKey,properties},out error);
    }
    public bool SetDriverQueue(DriverAssignment driver,IReadOnlyList<DriverCommandState> commands,bool repeat,out string? error)
    {
        var properties=new Dictionary<string,object>{["drivercommands.repeat"]=new[]{repeat?1:0}};
        for(int i=0;i<commands.Count;i++)properties[i.ToString(System.Globalization.CultureInfo.InvariantCulture)]=
            new{command=new{kuid=commands[i].Kuid,version=127},properties=commands[i].Properties};
        return RequestDriverMutation(new{id=NextId(),cmd="driver-lifecycle",action="queue",driver=driver.IdentityKey,properties},out error);
    }

    private void EnqueueNativeDriverCall(string line)
    {
        if(line.Length>16*1024*1024||Interlocked.Increment(ref _nativeDriverCallCount)>64)
            throw new InvalidDataException("Native callback queue exceeds its bounded framing capacity.");
        var ipc83Enqueue=ipcCost83?.Input(line);
        ipc83Enqueue?.Mark("input_enqueue_begin");
        _nativeDriverCalls.Enqueue(line);
        ipc83Enqueue?.Mark("input_enqueue_done");
        _nativeDriverTraffic.Set();
    }

    private static bool IsNativeDriverCall(string line)
    {
        using var document=JsonDocument.Parse(line);
        return document.RootElement.TryGetProperty("type",out var type)&&type.GetString()=="native-driver-call";
    }

    private void BindNativeDriverOwner(IGslStateSource source)
    {
        if(source is SimGslState{Sim:{} world})BindNativeWorld(world);
    }

    public void BindNativeWorld(TrainSim world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (_driverLifecycleCatalog is { } path)
        {
            world.NativeDrivers.LoadCatalog(path);
            if (!ReferenceEquals(_nativeDriverOwner, world.NativeDrivers))
                world.NativeDrivers.LoadLocalCatalogue98(ClassicHtmlStateDirectory98);
        }
        if (_nativeDriverOwner is { } prior)
        {
            prior.DriverTrainChanged98=null;
            prior.BeforeDriverLocationChange13=null;
        }
        _nativeDriverOwner=world.NativeDrivers;
        _nativeDriverOwner.DriverTrainChanged98=IsInProcess83?PublishDriverTrainChanged98:null;
        _nativeDriverOwner.BeforeDriverLocationChange13=IsInProcess83?EndInProcessDriverQueue83:null;
        if(!ReferenceEquals(NativeServiceWorld,world))
        {
            ResetNorthbayFirstSaveRules98();
            ResetOlderHighlandFirstSaveRules98();
            NativeServiceWorld?.UnbindInProcessTrainCleanup98(CleanupInProcessTrain83);
            if(directDeferredJunctions20261104.Count!=0)
                foreach(var pair in directDeferredJunctions20261104.ToArray())
                    if(!ReferenceEquals(pair.Value.World,world))directDeferredJunctions20261104.Remove(pair.Key);
        }
        NativeServiceWorld=world;
        world.DirectScriptTargetsOwned83=IsInProcess83;
        world.BindInProcessTrainCleanup83(IsInProcess83?CleanupInProcessTrain83:null);
    }

    // Always executed by Poll or RequestSync on the engine thread, never the
    // stdout reader. This owner cannot call back into a blocking VM request.
    private void ServiceNativeDriverCalls()
    {
        if(_servicingNativeDriverCall)return;
        _servicingNativeDriverCall=true;
        try
        {
            while(_nativeDriverCalls.TryDequeue(out string? line))
            {
                var ipc83Call=ipcCost83?.Dequeue(line);
                Interlocked.Decrement(ref _nativeDriverCallCount);
                using var callbackCost83=NativeCallbackCost83.Begin();
                long callback=0;int request=0;
                try
                {
                    using var document=JsonDocument.Parse(line);
                    var call=document.RootElement;
                    callback=call.GetProperty("callbackId").GetInt64();
                    request=call.GetProperty("requestId").GetInt32();
                    if(callback!=_lastNativeDriverCallback+1||request<=0||
                       !_pending.ContainsKey(request)&&!(_frameInFlight&&request==_frameRequestId))
                        throw new InvalidDataException("Native driver callback identity is not the next exact request: "+
                            $"callback={callback}, expected={_lastNativeDriverCallback+1}, request={request}, "+
                            $"frame={_frameRequestId}, inFlight={_frameInFlight}, pending={_pending.ContainsKey(request)}.");
                    _lastNativeDriverCallback=callback;
                    string method=call.GetProperty("method").GetString()??"";
                    var arguments=call.GetProperty("arguments");
                    ipc83Call?.Identify(callback,request,method,arguments);
                    callbackCost83?.Identify(method,arguments);
                    callbackCost83?.Mark("decode");
                    object result;
                    if(method.StartsWith("world-",StringComparison.Ordinal))
                        result=(NativeWorldService??throw new InvalidOperationException("No authoritative world service owner is bound."))(method,arguments);
                    else if(method=="coupler-service119")result=ApplyNativeCouplerService119(arguments);
                    else if(method=="vehicle-traction")result=ApplyNativeVehicleTraction(arguments);
                    else if(method=="vehicle-product-queues78")result=ObserveNativeProductQueues78(arguments);
                    else if(method=="vehicle-details78")result=ObserveVehicleDetails78(arguments);
                    else if(method=="driver-player78")result=ApplyNativeDriverPlayer78(arguments);
                    else if(method=="driver-navigation83")result=ApplyNativeDriverNavigation83(arguments);
                    else if(method=="signal-query83")result=ApplyNativeSignalQueries83(arguments);
                    else if(method=="train-priority")result=ApplyNativeTrainPriority(arguments);
                    else if(method=="track-service")result=ApplyNativeTrackService(arguments);
                    else if(method=="mesh-animation")result=ApplyNativeMeshAnimation(arguments);
                    else if(method=="driver-ticker83")result=ObserveDriverTicker83(arguments);
                    else if(method=="cab-engine")result=ApplyNativeCabEngine(arguments);
                    else if(method=="cab-control")result=ApplyNativeCabControl(arguments);
                    else
                        result=(_nativeDriverOwner??throw new InvalidOperationException("No authoritative simulation driver owner is bound.")).Apply(method,arguments);
                    ipc83Call?.Mark("engine_done");
                    callbackCost83?.Mark("engine");
                    NativeDriverCallsAccepted++;
                    string reply=JsonSerializer.Serialize(new{cmd="native-driver-result",callbackId=callback,
                        requestId=request,ok=true,result});
                    ipc83Call?.Mark("serialize_done");
                    ipc83Call?.Reply(reply);
                    callbackCost83?.Mark("serialize");
                    Send(reply, nativeResult83:true);
                    ipc83Call?.Mark("send_returned");
                    callbackCost83?.Mark("submit");
                }
                catch(Exception error) when(error is InvalidDataException or InvalidOperationException or JsonException or ArgumentException or KeyNotFoundException or OverflowException)
                {
                    NativeDriverCallsRefused++;
                    ipc83Call?.Mark("refused");
                    Send(JsonSerializer.Serialize(new{cmd="native-driver-result",callbackId=callback,
                        requestId=request,ok=false,error=error.Message}), nativeResult83:true);
                }
            }
        }
        finally{_servicingNativeDriverCall=false;}
    }
}
