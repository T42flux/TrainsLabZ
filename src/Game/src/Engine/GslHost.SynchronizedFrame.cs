using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    /// <summary>Save preflight on the engine thread. Drain an outstanding feed,
    /// then submit the current world once if its simulated clock has advanced.
    /// The caller consumes Controls/command requests before capturing physics.
    /// An already current graph is not ticked again, including tick(0).</summary>
    public bool SynchronizeFrame(double now,IGslStateSource source,out string? error,double timeoutSeconds=30)
    {
        error=null;
        try
        {
            if(!double.IsFinite(now)||!double.IsFinite(timeoutSeconds)||timeoutSeconds<=0)
                throw new ArgumentOutOfRangeException(nameof(now));
            if(!_available)throw new InvalidOperationException("The script runtime is unavailable.");
            double deadline=Now()+timeoutSeconds;
            while(_frameInFlight&&_available&&Now()<deadline)
            {Poll();if(_frameInFlight)Thread.Sleep(2);}
            if(!_available)throw new InvalidOperationException(Status);
            if(_frameInFlight)throw new TimeoutException("Existing authoritative script frame did not finish before save.");
            if(now<_lastAuthoritativeFrameSeconds)throw new InvalidDataException("Save clock precedes the last submitted source frame.");
            if(IsInProcess83)
            {
                // This backend owns the actual typed world and pending queues.
                // Publish an advanced world through its real direct frame owner;
                // never serialize it into the interpreter's frame/UI protocol.
                // At an already-current boundary, capture retains the pending
                // typed/native queues without another context or zero-time tick.
                if(now>_lastAuthoritativeFrameSeconds)FrameInProcess83(now,source);
                return true;
            }
            if(now==_lastAuthoritativeFrameSeconds)
            {
                if(!SynchronizeNativeTriggerEvents(out error,Math.Max(.01,deadline-Now())))return false;
                if(!SynchronizeNativePostedEvents(out error,Math.Max(.01,deadline-Now())))return false;
                return SynchronizeSignalQueryPublications83(out error,Math.Max(.01,deadline-Now()));
            }
            double elapsed=now-_lastAuthoritativeFrameSeconds;
            double expected=LastAcknowledgedVmClock+elapsed;
            string request=BuildFrame(now,source,elapsed);
            string reply=RequestSync(request,"current world save frame",Math.Max(.01,deadline-Now()));
            using var doc=JsonDocument.Parse(reply);
            if(!doc.RootElement.GetProperty("ok").GetBoolean())
                throw new InvalidDataException(doc.RootElement.GetProperty("error").GetString());
            double clock=doc.RootElement.GetProperty("clock").GetDouble();
            if(!double.IsFinite(clock)||Math.Abs(clock-expected)>1e-8)
                throw new InvalidDataException("Save frame did not retain the source clock continuation offset.");
            _lastAuthoritativeFrameSeconds=now;_lastFrameSeconds=now;_lastSendSeconds=Now();
            Interlocked.Increment(ref _framesSent);
            ParseFrame(reply);
            return true;
        }
        catch(Exception failure) when(failure is InvalidDataException or IOException or InvalidOperationException or TimeoutException or JsonException or ArgumentException or KeyNotFoundException)
        {error=failure.Message;return false;}
    }
}
