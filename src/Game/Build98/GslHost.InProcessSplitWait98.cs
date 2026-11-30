using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record DirectSplitWait98(string Driver, DirectWaitTimer96 Wait, uint Destination,
        int SourceConsist, ulong After, bool ObserveHead = true, uint? CompleteDue = null);

    // Train.RunSchedule owns the terminal packets even if its DriverCharacter
    // stops, changes command, or is removed before Schedule/Complete arrives.
    private Dictionary<uint, DirectSplitWait98> directSplitWaits98 = new();

    private bool RetireSplitWait98(DriverAssignment driver, DriverCommandState command)
    {
        if (command.Kuid != "-3:10090" || !directWaitTimers96.TryGetValue(driver.IdentityKey, out var wait) ||
            driver.VehicleKey != wait.Vehicle || driver.NativeScriptIdentity != wait.DriverIdentity ||
            !SameExecutingCommandProperties83(command.Properties, wait.Properties) ||
            NativeServiceWorld?.NativeWorld is not { } native)
            return false;
        var current = native.Managers.SingleOrDefault(row => row.Members.Any(car => car.SourceKey == wait.Vehicle));
        if (current?.Clone is not { } clone || clone.ManagerIdentity == wait.Manager ||
            clone.Source.NativeIdentity != wait.Manager || clone.Source.Consumed ||
            !native.Managers.Any(row => ReferenceEquals(row.Key, clone.Source)))
            return false;
        if (directSplitWaits98.ContainsKey(wait.Manager))
            throw new InvalidDataException("The old Train already owns a retiring Wait schedule.");
        var router = NativePostedRouter ?? throw new InvalidOperationException("A split Wait has no posted router.");
        var pending = new DirectSplitWait98(driver.IdentityKey, wait, clone.ManagerIdentity,
            clone.Source.ConsistIndex, router.Sequence);
        if (wait.Delivered is not null)
            pending = CompleteOldSplitWait98(pending);
        else if (!router.Post(wait.Manager, wait.Manager, "Schedule", "Abort"))
            throw new InvalidOperationException("The original old Train Schedule/Abort could not be posted.");
        directSplitWaits98.Add(wait.Manager, pending);
        directWaitTimers96.Remove(driver.IdentityKey);
        return true;
    }

    private bool IsSplitWaitHeadPending98(DriverAssignment driver) => directSplitWaits98.Values.Any(row =>
        row.ObserveHead && row.Driver == driver.IdentityKey && row.Wait.DriverIdentity == driver.NativeScriptIdentity);

    private bool SplitWaitDriverMonitorBlocked98(DriverAssignment driver) => directSplitWaits98.Values.Any(row =>
        row.Driver == driver.IdentityKey && row.Wait.DriverIdentity == driver.NativeScriptIdentity);

    private void DetachSplitWaitHead98(DriverAssignment driver)
    {
        foreach (var (manager, row) in directSplitWaits98.ToArray())
            if (row.ObserveHead && row.Driver == driver.IdentityKey && row.Wait.DriverIdentity == driver.NativeScriptIdentity)
                directSplitWaits98[manager] = row with { ObserveHead = false };
    }

    private bool OldSplitWaitBlocksSchedule98(DriverAssignment driver)
    {
        if (directSplitWaits98.Count == 0 || driver.VehicleKey is not { } vehicle ||
            NativeServiceWorld?.NativeWorld is not { } native) return false;
        return native.Managers.Any(row => directSplitWaits98.TryGetValue(row.Train.NativeIdentity, out var wait) &&
            row.Clone is null && wait.CompleteDue is null && row.Members.Any(car => car.SourceKey == vehicle));
    }

    private DirectSplitWait98 CompleteOldSplitWait98(DirectSplitWait98 pending)
    {
        var router = NativePostedRouter ?? throw new InvalidOperationException("Old Wait completion has no posted router.");
        uint due = WaitDue96(router.Posted.ClockWord, 100);
        if (!router.Post(pending.Wait.Manager, 0, "Schedule", "Complete", 100))
            throw new InvalidOperationException("The original old Train Schedule/Complete could not be posted.");
        // Train.RunSchedule finishes while it still controls the old Train.
        // StopTrainGently 0x563b84 stores Hold=1 before the later Driver handback.
        // Keep an explicit player control change made since the Wait began.
        if (LiveSplitWaitOrigin98(pending)?.ManagerGraph.State is { ControlType: NativeTrainControl.Script } state)
            state.Hold = 1;
        return pending with { After = router.Sequence, CompleteDue = due };
    }

    private NativeProductionWorld.Manager? LiveSplitWaitOrigin98(DirectSplitWait98 pending) =>
        NativeServiceWorld?.NativeWorld?.Managers.SingleOrDefault(row => row.Clone is null &&
            row.Train.NativeIdentity == pending.Wait.Manager && row.Train.ConsistIndex == pending.SourceConsist && !row.Train.Consumed);

    private void ObserveSplitWaitPackets98(NativeScriptRouter.Delivery delivery)
    {
        var message = delivery.Message;
        if (!directSplitWaits98.TryGetValue(message.Source, out var pending) || delivery.Sequence <= pending.After)
            return;
        var wait = pending.Wait;
        if (pending.CompleteDue is not uint due)
        {
            if (IsSplitWaitAbort98(wait.Manager, message) || IsSplitWaitFinished98(wait, message))
                directSplitWaits98[wait.Manager] = CompleteOldSplitWait98(pending);
            return;
        }
        if (!IsSplitWaitComplete98(wait.Manager, due, message)) return;
        FinishSplitWait98(pending, mayHandBack: true);
    }

    private void FinishSplitWait98(DirectSplitWait98 pending, bool mayHandBack)
    {
        var wait = pending.Wait;
        directSplitWaits98.Remove(wait.Manager);
        var driver = DriversInProcess83.Drivers.SingleOrDefault(row => row.IdentityKey == pending.Driver &&
            row.SourceVmOwned && row.NativeScriptIdentity == wait.DriverIdentity);
        if (driver is null) return; // DriverCharacter.NotifyRemoveDriver makes ScheduleThread return before handback.

        if (mayHandBack && LiveSplitWaitOrigin98(pending) is { } old &&
            old.ManagerGraph.State.ControlType is 2 or 4)
            ApplyDirectDriverHandback115(new(wait.Manager, old.Key, old.ManagerGraph.State));

        if (pending.ObserveHead && inProcessDriverQueueActive83.TryGetValue(pending.Driver, out var active) &&
            ReferenceEquals(driver.Commands.FirstOrDefault(), active) && active.Kuid == "-3:10090" &&
            driver.VehicleKey == wait.Vehicle && SameExecutingCommandProperties83(active.Properties, wait.Properties))
        {
            // Source ScheduleThread cannot advance a queue on another Train.
            // Once it unblocks, the native monitor can reissue the same head.
            EndInProcessDriverQueue83(driver, handBack: false);
            if (!mayHandBack) driver.Running = false;
        }
    }

    private void CleanupSplitWaits98(uint manager)
    {
        foreach (var driver in DriversInProcess83.Drivers)
        {
            if (inProcessDriverQueueActive83.TryGetValue(driver.IdentityKey, out var active) &&
                directWaitTimers96.TryGetValue(driver.IdentityKey, out var wait) &&
                (wait.Manager == manager || NativeServiceWorld?.NativeWorld?.Managers.Any(row =>
                    row.Clone?.ManagerIdentity == manager && row.Members.Any(car => car.SourceKey == wait.Vehicle)) == true))
                RetireSplitWait98(driver, active);
        }
        // TrainCleanup168 releases the deleted Train's schedule. Its queued
        // packets keep their original addresses. A dead Train cannot supply a
        // new completion or accept a physical handback.
        if (directSplitWaits98.TryGetValue(manager, out var origin))
            FinishSplitWait98(origin, mayHandBack: false);
        foreach (var pending in directSplitWaits98.Values.Where(row => row.Destination == manager && row.ObserveHead).ToArray())
        {
            var driver = DriversInProcess83.Drivers.SingleOrDefault(row => row.IdentityKey == pending.Driver &&
                row.NativeScriptIdentity == pending.Wait.DriverIdentity);
            if (driver is null) continue;
            EndInProcessDriverQueue83(driver, handBack: false);
            driver.Running = false;
        }
    }

    private static bool IsSplitWaitAbort98(uint manager, NativePostedMessages.Message message) =>
        message.Source == manager && message.Destination == manager && message.Major == "Schedule" &&
        message.Minor == "Abort" && message.RawDelay == 0 && message.TimeWord == 0;

    private static bool IsSplitWaitComplete98(uint manager, uint due, NativePostedMessages.Message message) =>
        message.Source == manager && message.Destination == 0 && message.Major == "Schedule" &&
        message.Minor == "Complete" && message.RawDelay == 100 && message.TimeWord == due;

    private static bool IsSplitWaitFinished98(DirectWaitTimer96 wait, NativePostedMessages.Message message) =>
        message.Source == wait.Manager && message.Destination == wait.Manager && message.Major == "WaitForCustomCommand" &&
        message.Minor == "Finished" && message.RawDelay == wait.RawDelay && message.TimeWord == wait.Due;

    private Dictionary<uint, DirectSplitWait98> PrepareSplitWaits98(Dictionary<uint, DirectSplitWait98>? saved,
        Dictionary<string, DriverCommandState> executing, Dictionary<string, DirectWaitTimer96>? waits, ulong observed)
    {
        if (saved is null || saved.Count == 0) return new();
        var candidate = ActiveInProcessRestoreContext83;
        var native = candidate?.Document.Native;
        var router = native?.World.SourceScriptRouter ?? (candidate is null ? NativePostedRouter?.Capture() : null)
            ?? throw new InvalidDataException("Saved split Wait has no actual candidate router.");
        if (saved.Count > 4096 || observed > router.Sequence)
            throw new InvalidDataException("Invalid retiring Train Wait inventory.");
        var drivers = (_restoringPlayerDriverOwner78 ?? DriversInProcess83).Drivers;
        var observers = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (manager, pending) in saved)
        {
            if (pending?.Wait is not { } wait || wait.Manager != manager || manager is 0 or uint.MaxValue ||
                pending.Destination is 0 or uint.MaxValue || pending.Destination == manager || pending.SourceConsist < 0 ||
                wait.DriverIdentity is 0 or uint.MaxValue || string.IsNullOrEmpty(pending.Driver) ||
                string.IsNullOrEmpty(wait.Vehicle) || wait.Properties is null ||
                pending.After < wait.After || pending.After > router.Sequence || wait.Due != WaitDue96(wait.StartedClock, wait.RawDelay) ||
                wait.Delivered is ulong delivered && (delivered <= wait.After || delivered > observed || pending.CompleteDue is null) ||
                !SavedSplitWaitOriginExists98(native, manager, pending.SourceConsist))
                throw new InvalidDataException("Saved retiring Wait differs from its original Train owner.");
            using var properties = JsonDocument.Parse(wait.Properties);
            var command = new DriverCommandState { Kuid = "-3:10090", Properties = properties.RootElement };
            double seconds = WaitSeconds96(command);
            if (!double.IsFinite(seconds) || seconds < 0 || NativeMessageDelay83.Milliseconds((float)seconds) != wait.RawDelay)
                throw new InvalidDataException("Saved retiring Wait differs from its posted duration.");
            bool Packet(NativePostedMessages.Message message) => pending.CompleteDue is uint due
                ? IsSplitWaitComplete98(manager, due, message) : IsSplitWaitAbort98(manager, message);
            if (PendingSplitWaitPackets98(router, pending.After).Count(Packet) != 1)
                throw new InvalidDataException("Saved retiring Wait lost its exact old Train Schedule packet.");
            if (!pending.ObserveHead) continue;
            var driver = drivers.SingleOrDefault(row => row.IdentityKey == pending.Driver && row.SourceVmOwned && row.Running);
            if (!observers.Add(pending.Driver) || waits?.ContainsKey(pending.Driver) == true ||
                driver?.NativeScriptIdentity != wait.DriverIdentity || driver.VehicleKey != wait.Vehicle ||
                !executing.TryGetValue(pending.Driver, out var head) || head.Kuid != "-3:10090" ||
                !SameExecutingCommandProperties83(head.Properties, wait.Properties) || driver.WaitUntil is not double deadline ||
                !double.IsFinite(deadline) || deadline < 0 || RequestRestoreCar83(wait.Vehicle).Manager != pending.Destination ||
                native is not null && !native.Clones.Any(row => row.Activated && !row.Retired &&
                    row.ManagerIdentity == pending.Destination && row.SourceConsistIndex == pending.SourceConsist &&
                    row.Members.Contains(wait.Vehicle)))
                throw new InvalidDataException("Saved retiring Wait has no exact migrated driver's current head.");
        }
        return new(saved);
    }

    private bool SavedSplitWaitOriginExists98(SnapshotNativeContinuation? native, uint manager, int sourceConsist) => native is not null
        ? native.Trains.Any(row => !row.Consumed && row.NativeIdentity == manager && row.ConsistIndex == sourceConsist)
        : NativeServiceWorld?.NativeWorld?.Managers.Any(row => row.Clone is null && !row.Train.Consumed &&
            row.Train.NativeIdentity == manager && row.Train.ConsistIndex == sourceConsist) == true;

    private static IEnumerable<NativePostedMessages.Message> PendingSplitWaitPackets98(NativeScriptRouter.State router, ulong after)
    {
        var packets = router.Ready.Concat(router.Delayed).Concat(router.Pending.Where(row => row.Sequence > after).Select(row => row.Message));
        return router.Compiled is { } typed ? packets.Concat(typed.Ready.Concat(typed.Delayed).Select(CompiledEventRuntime83.ToMessage)) : packets;
    }
}
