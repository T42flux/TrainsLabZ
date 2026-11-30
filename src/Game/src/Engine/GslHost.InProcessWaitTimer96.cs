using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record DirectWaitTimer96(uint Manager,string Vehicle,uint DriverIdentity,string Properties,
        uint StartedClock,uint RawDelay,uint Due,ulong After,ulong? Delivered=null);
    private Dictionary<string,DirectWaitTimer96> directWaitTimers96=new(StringComparer.Ordinal);

    private static double WaitSeconds96(DriverCommandState command)
        =>command.Properties.TryGetProperty("timeToWait",out var exact)?DriverAssignment.Number(exact):
            command.Properties.TryGetProperty("timetowait",out var legacy)?DriverAssignment.Number(legacy):0;

    private static uint WaitDue96(uint clock,uint delay)
        =>(delay&NativePostedMessages.TimeMask)==0?0:unchecked(clock+(delay&NativePostedMessages.TimeMask))&NativePostedMessages.TimeMask;

    private InProcessDriverEffect83 ApplyInProcessWaitTimer96(DriverAssignment driver,DriverCommandState command,string phase)
    {
        if(phase=="end")
        {directWaitTimers96.Remove(driver.IdentityKey);driver.WaitUntil=null;return new(InProcessDriverEffectState83.Completed);}
        double seconds=WaitSeconds96(command);
        if(!double.IsFinite(seconds)||seconds<0)throw new InvalidDataException("Original wait duration is not finite/nonnegative.");
        if(phase=="begin")
        {
            var router=NativePostedRouter??throw new InvalidOperationException("Original Wait has no actual posted router.");
            uint manager=WaitManager96(driver);
            if(driver.VehicleKey is null||driver.NativeScriptIdentity is not{}actor||directWaitTimers96.ContainsKey(driver.IdentityKey))
                throw new InvalidDataException("Original Wait lost its exact source driver/vehicle execution owner.");
            uint delay=NativeMessageDelay83.Milliseconds((float)seconds),clock=router.Posted.ClockWord;
            var state=new DirectWaitTimer96(manager,driver.VehicleKey,actor,JsonSerializer.Serialize(command.Properties),clock,delay,
                WaitDue96(clock,delay),router.Sequence);
            ApplyWaitControls96(manager);
            if(!router.Post(manager,manager,"WaitForCustomCommand","Finished",delay))
                throw new InvalidOperationException("Original Wait Finished packet could not be posted.");
            directWaitTimers96.Add(driver.IdentityKey,state);
            // Retain the historical/UI deadline field. New execution completion
            // belongs solely to its actual native Finished packet below.
            driver.WaitUntil=LastAuthoritativeSubmittedClock+seconds;
        }
        if(directWaitTimers96.TryGetValue(driver.IdentityKey,out var wait))
        {
            if(driver.VehicleKey!=wait.Vehicle||driver.NativeScriptIdentity!=wait.DriverIdentity||WaitManager96(driver)!=wait.Manager||
               !SameExecutingCommandProperties83(command.Properties,wait.Properties))
                throw new InvalidDataException("Original Wait no longer has its exact current driver/manager/properties.");
            return new(wait.Delivered is null?InProcessDriverEffectState83.Running:InProcessDriverEffectState83.Completed);
        }
        // Old carriers have no native timer entry or packet. Preserve their
        // already-saved deadline instead of posting a duplicate/new full wait.
        if(driver.WaitUntil is not double due)throw new InvalidDataException("Actual source wait lost its deadline.");
        return new(LastAuthoritativeSubmittedClock>=due?InProcessDriverEffectState83.Completed:InProcessDriverEffectState83.Running);
    }

    private void ObserveInProcessWaitTimers96(NativeScriptRouter.Delivery delivery)
    {
        ObserveSplitWaitPackets98(delivery);
        var message=delivery.Message;
        if(message.Major!="WaitForCustomCommand"||message.Minor!="Finished")return;
        foreach(var pair in directWaitTimers96.ToArray())
        {
            var wait=pair.Value;
            if(wait.Delivered is null&&delivery.Sequence>wait.After&&message.Source==wait.Manager&&message.Destination==wait.Manager&&
               message.RawDelay==wait.RawDelay&&message.TimeWord==wait.Due)
                directWaitTimers96[pair.Key]=wait with{Delivered=delivery.Sequence};
        }
    }

    // Native service bindings. Bounded component tests bridge only these two
    // calls to the actual frozen host/world; timer and checkpoint bodies match.
    private uint WaitManager96(DriverAssignment driver)
    {
        var manager=(NativeServiceWorld??throw new InvalidOperationException("Wait has no native world.")).DirectDriverManager83(driver);
        return manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity;
    }
    private void ApplyWaitControls96(uint manager)
        =>NativeServiceWorld!.DirectDriverControl83(manager,NativeTrainControl.Script,0);
}
