namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private double _lastPausedContextWall78=double.NegativeInfinity;
    /// <summary>Native43c014 still updates GSContext with zero elapsed while
    /// paused; fixed-world logic and elapsed clocks remain frozen. Reuse the
    /// existing asynchronous frame transport and its backpressure, never call
    /// a selected script handler directly.</summary>
    public void ServicePausedContext78(double wallNow)
    {
        if(IsInProcess83)
        {
            if(!double.IsFinite(wallNow))throw new ArgumentOutOfRangeException(nameof(wallNow));
            if(_available&&wallNow-_lastPausedContextWall78>=1.0/Math.Max(1f,FrameRate))
            {
                RequestInProcess83(System.Text.Json.JsonSerializer.Serialize(new{id=NextId(),cmd="paused-context78"}),"paused direct UI");
                _lastPausedContextWall78=wallNow;
            }
            return;
        }
        if(!_available||_frameInFlight||wallNow-_lastPausedContextWall78<1.0/Math.Max(1f,FrameRate))return;
        if(!double.IsFinite(wallNow))throw new ArgumentOutOfRangeException(nameof(wallNow));
        int request=NextId();RememberCurrentNativeControlIdentities(request);
        _frameRequestId=request;_frameInFlight=true;_lastSendSeconds=Now();
        if(Send(WithMiscTools83(WithSignalQueryPublications83($"{{\"id\":{request},\"cmd\":\"paused-context78\",\"junction_ack\":{_junctionCommandAcknowledged},\"driver_command_ack\":{_driverCommandAssetAcknowledged},\"driver_ticker83\":{System.Text.Json.JsonSerializer.Serialize(DriverTicker83Input)},\"driver_window83\":{System.Text.Json.JsonSerializer.Serialize(DriverWindow83Input)},\"posted_events\":{System.Text.Json.JsonSerializer.Serialize(NativePostedPayload())}}}"))))
        {_lastPausedContextWall78=wallNow;Interlocked.Increment(ref _framesSent);}
        else _frameInFlight=false;
    }
}
