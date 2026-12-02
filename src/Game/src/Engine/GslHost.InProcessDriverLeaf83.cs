namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    /// <summary>Real leaf lifecycle shared by the canonical driver queue and
    /// source DriveSchedule nested commands. Physical work retains the same
    /// native domain owner; a report of Running is not execution completion.</summary>
    internal InProcessDriverEffect83 ApplyInProcessNestedDriverCommand83(DriverAssignment driver,DriverCommandState command,string phase)
    {
        if(phase is not("begin" or "tick" or "end"))throw new ArgumentOutOfRangeException(nameof(phase));
        if(command.Kuid=="-3:10090")return ApplyInProcessWaitTimer96(driver,command,phase);
        if(command.Kuid==HaltTrain98.Asset)return ApplyHaltTrain98(driver,command,phase);
        if(command.Kuid=="131986:1091")return ApplyInProcessUntilTime99(driver,command,phase);
        if(command.Kuid=="66277:80001")
        {
            if(phase=="begin")
            {
                var manager=NativeServiceWorld!.DirectDriverManager83(driver);
                SoundHornInProcess83(manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity);
            }
            return new(InProcessDriverEffectState83.Completed);
        }
        return (InProcessDriverCommandEffect83??throw new InvalidOperationException("No actual direct physical command owner is bound."))(driver,command,phase);
    }
}
