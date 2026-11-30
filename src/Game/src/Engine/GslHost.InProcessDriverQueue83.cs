using System.Text.Json;

namespace TrainzLab.Engine;

public enum InProcessDriverEffectState83 { Running,Completed,Failed,NotStarted }
public sealed record InProcessDriverEffect83(InProcessDriverEffectState83 State,string Detail="");

public sealed partial class GslHost
{
    /// <summary>Actual world command service for command-specific Begin/Tick/End
    /// effects. Its result must describe committed physical work or an actual wait.
    /// Merely opening a window or scheduling a request is never Completed.</summary>
    public Func<DriverAssignment,DriverCommandState,string,InProcessDriverEffect83>? InProcessDriverCommandEffect83 {get;set;}
    private Dictionary<string,DriverCommandState> inProcessDriverQueueActive83=new(StringComparer.Ordinal);
    private Dictionary<string,DriverCommandState> inProcessDriverQueueUnstarted98=new(StringComparer.Ordinal);
    public long InProcessDriverCommandsBegun83 {get;private set;}
    public long InProcessDriverCommandsCompleted83 {get;private set;}

    /// <summary>The same canonical DriverAssignment instances displayed/saved by
    /// the UI own their source schedule. This consumes/rotates the actual head,
    /// not an unrelated fixture queue or a second set of physics controls.</summary>
    internal void TickInProcessDriverQueues83(double clock)
    {
        if(!IsInProcess83)return;
        // A refused physical session uninstalls its native manager table.
        // Keep the queue for inspection instead of attempting a new native
        // callback or a handback through that retired world.
        if (NativeServiceWorld is { AuthoredGeometry: not null, NativeWorld: null }) return;
        if(!double.IsFinite(clock)||clock<0)throw new InvalidDataException("Invalid direct driver command clock.");
        var owner=DriversInProcess83;var drivers=owner.Drivers.ToArray();
        foreach(string key in inProcessDriverQueueActive83.Keys.Where(k=>!drivers.Any(d=>d.IdentityKey==k)).ToArray())
            throw new InvalidDataException("A removed source driver still has an executing direct command: "+key);
        foreach(var driver in drivers)
        {
            if(!driver.SourceVmOwned)continue; // Historical application queues retain their existing owner.
            if (!driver.Running)
            {
                if (inProcessDriverQueueActive83.ContainsKey(driver.IdentityKey) ||
                    inProcessDriverQueueUnstarted98.ContainsKey(driver.IdentityKey))
                    EndInProcessDriverQueue83(driver);
                continue;
            }
            if(driver.Commands.Count==0)
            {EndInProcessDriverQueue83(driver);driver.Running=false;driver.Repeat=false;driver.Index=0;continue;}
            var command=driver.Commands[0];driver.Index=0;
            if (inProcessDriverQueueUnstarted98.TryGetValue(driver.IdentityKey, out var unstarted))
            {
                if (ReferenceEquals(unstarted, command)) continue;
                inProcessDriverQueueUnstarted98.Remove(driver.IdentityKey);
            }
            if(inProcessDriverQueueActive83.TryGetValue(driver.IdentityKey,out var current)&&!ReferenceEquals(current,command))
                throw new InvalidDataException("The executing source command was replaced without its EndExecute lifecycle.");
            bool begin=current is null;
            try
            {
                // A replacement may update the queue, but the same native
                // Driver's ScheduleThread still awaits the old Train's Complete.
                if (RetireSplitWait98(driver, command) || SplitWaitDriverMonitorBlocked98(driver) ||
                    OldSplitWaitBlocksSchedule98(driver)) continue;
                if(TickDirectScheduleReissue83(driver))continue;
                // A false FailExecute ended the custom execution, retaining
                // the exact canonical queue head for a fresh BeginExecute.
                begin=!inProcessDriverQueueActive83.ContainsKey(driver.IdentityKey);
                if(begin)
                {
                    //Retain execution ownership before Begin can perform a
                    //real split, timer or report operation and then fail.
                    inProcessDriverQueueActive83.Add(driver.IdentityKey,command);InProcessDriverCommandsBegun83++;
                }
                InProcessDriverEffect83 result=ApplyInProcessNestedDriverCommand83(driver,command,begin?"begin":"tick");
                if (result.State == InProcessDriverEffectState83.NotStarted)
                {
                    if (!begin) throw new InvalidOperationException("Only BeginExecute may decline a driver command.");
                    // Native 0x59229c releases its pending command reference on false. It leaves the queue running.
                    inProcessDriverQueueActive83.Remove(driver.IdentityKey);
                    inProcessDriverQueueUnstarted98.Add(driver.IdentityKey, command);
                    continue;
                }
                if(result.State==InProcessDriverEffectState83.Failed&&TryBeginDirectScheduleFailure83(driver))continue;
                if(result.State==InProcessDriverEffectState83.Failed)
                    throw new InvalidOperationException(result.Detail.Length==0?"The direct command's physical owner failed.":result.Detail);
                if(result.State==InProcessDriverEffectState83.Running)continue;
                EndInProcessDriverQueue83(driver);
                if(driver.Commands.Count==0||!ReferenceEquals(driver.Commands[0],command))
                    throw new InvalidDataException("Command completion lost its canonical queue head.");
                driver.Commands.RemoveAt(0);if(driver.Repeat)driver.Commands.Add(command);
                driver.Index=0;driver.Refusal=null;InProcessDriverCommandsCompleted83++;
                if(driver.Commands.Count==0){driver.Running=false;driver.Repeat=false;}
            }
            catch(Exception failure) when(failure is InvalidOperationException or InvalidDataException or IOException or ArgumentException or JsonException or NotSupportedException or KeyNotFoundException or OverflowException)
            {
                string detail=failure.Message;
                try{EndInProcessDriverQueue83(driver);}
                catch(Exception cleanup)when(cleanup is InvalidOperationException or InvalidDataException or IOException or ArgumentException or JsonException or NotSupportedException or KeyNotFoundException or OverflowException)
                {detail+="; EndExecute: "+cleanup.Message;}
                driver.Refusal=detail;driver.AlertIcon=true;driver.Running=false;
                PostScriptException98(command.Kuid == "-3:10082" ? "decoupleschedulecommand.gs" : null,
                    detail, $"Driver schedule {command.Kuid} ({driver.IdentityKey})");
                Log(_logPath,"direct driver command "+driver.IdentityKey+"/"+command.Kuid+": "+detail);
            }
        }
    }

    private void EndInProcessDriverQueue83(DriverAssignment driver)
        => EndInProcessDriverQueue83(driver, handBack: true);

    private void EndInProcessDriverQueue83(DriverAssignment driver, bool handBack)
    {
        inProcessDriverQueueUnstarted98.Remove(driver.IdentityKey);
        if(!inProcessDriverQueueActive83.TryGetValue(driver.IdentityKey,out var command))
        {directScheduleReissues83.Remove(driver.IdentityKey);driver.WaitUntil=null;return;}
        try
        {
            bool oldWaitPending = RetireSplitWait98(driver, command) || IsSplitWaitHeadPending98(driver);
            DetachSplitWaitHead98(driver);
            DirectDriverHandback115? handback;
            try { handback=handBack && !oldWaitPending ? CaptureDirectDriverHandback115(driver,command) : null; }
            finally
            {
                var result=ApplyInProcessNestedDriverCommand83(driver,command,"end");
                if(result.State==InProcessDriverEffectState83.Failed)throw new InvalidOperationException(result.Detail);
            }
            ApplyDirectDriverHandback115(handback);
            driver.AlertIcon=false;
        }
        catch
        {
            driver.Running=false;
            throw;
        }
        finally
        {
            inProcessDriverQueueActive83.Remove(driver.IdentityKey);
            directScheduleReissues83.Remove(driver.IdentityKey);
            driver.WaitUntil=null;
        }
    }
}
