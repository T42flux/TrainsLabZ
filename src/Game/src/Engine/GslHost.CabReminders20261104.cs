namespace TrainzLab.Engine;

/// <summary>fix8: the C# player runs no script VM, so the Legacy DriverModule's MessageTicker page was never produced
/// (DriverTicker83 stayed null) and the Cab-mode reminders ("Locomotive sanders are active.") never showed. The window
/// supplies those reminders through this setter. A page written by any other producer (a script VM) is left alone.</summary>
public sealed partial class GslHost
{
    internal const string CabReminderConsumer20261104="DriverModule:cab-reminders-fix8";

    internal void SetCabReminderTicker20261104(SourceDriverTicker83? page)
    {
        if(DriverTicker83 is {} current&&current.Consumer!=CabReminderConsumer20261104)return;
        if(page is not null&&page.Consumer!=CabReminderConsumer20261104)
            throw new ArgumentException("Cab reminder pages carry the fix8 consumer.",nameof(page));
        DriverTicker83=page;
    }
}
