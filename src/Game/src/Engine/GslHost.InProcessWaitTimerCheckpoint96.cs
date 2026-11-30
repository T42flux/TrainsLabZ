using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private Dictionary<string,DirectWaitTimer96> PrepareInProcessWaitTimers96(
        Dictionary<string,DirectWaitTimer96>? saved,Dictionary<string,DriverCommandState> executing,ulong observed)
    {
        saved??=new(StringComparer.Ordinal);
        if(saved.Count>4096)throw new InvalidDataException("Too many original Wait timer owners.");
        if(saved.Count==0)return new(StringComparer.Ordinal); // Historical deadline-only save.
        var candidate=ActiveInProcessRestoreContext83;
        var router=candidate?.Document.Native?.World.SourceScriptRouter??(candidate is null?NativePostedRouter?.Capture():null)
            ??throw new InvalidDataException("Saved original Wait has no actual candidate router.");
        var drivers=(_restoringPlayerDriverOwner78??DriversInProcess83).Drivers;
        Dictionary<string,DirectDriveSchedule83>? nested=null;
        if(candidate is not null)
        {
            var checkpoint=InProcessCheckpoint83.ReadVerifiedDocument(candidate.Document.VmStatics!);
            if(checkpoint.Sections.TryGetValue("train-schedules",out var section))
                nested=(JsonSerializer.Deserialize<DirectDriveSchedule83[]>(section.State.GetProperty("commands").GetRawText(),
                    new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??[]).ToDictionary(c=>c.Driver,StringComparer.Ordinal);
        }
        else nested=directDriveSchedules83;
        foreach(var pair in saved)
        {
            var wait=pair.Value;
            var driver=drivers.SingleOrDefault(d=>d.IdentityKey==pair.Key&&d.SourceVmOwned&&d.Running);
            if(wait is null||driver is null||wait.Manager is 0 or uint.MaxValue||wait.DriverIdentity is 0 or uint.MaxValue||
               driver.VehicleKey!=wait.Vehicle||driver.NativeScriptIdentity!=wait.DriverIdentity||
               wait.Properties is null||!executing.TryGetValue(pair.Key,out var head)||driver.WaitUntil is not{}deadline||!double.IsFinite(deadline)||deadline<0||
               observed>router.Sequence||wait.After>router.Sequence||wait.Due!=WaitDue96(wait.StartedClock,wait.RawDelay)||
               wait.Delivered is{}sequence&&(sequence<=wait.After||sequence>observed||wait.Due>router.ClockWord))
                throw new InvalidDataException("Saved Wait timer differs from its exact driver/manager/router owner.");
            uint currentManager = RequestRestoreCar83(wait.Vehicle).Manager;
            bool split = currentManager != wait.Manager;
            if (split && (head.Kuid != "-3:10090" || wait.Delivered is not null ||
                !HasWaitSplitOrigin98(candidate?.Document.Native,wait,currentManager)))
                throw new InvalidDataException("Saved Wait timer differs from its exact driver/manager/router owner.");
            DriverCommandState leaf=head;
            if(head.Kuid=="-3:10186")
            {
                if(nested is null||!nested.TryGetValue(pair.Key,out var parent)||parent.Manager!=wait.Manager||parent.Child is not{}child||child.Kuid!="-3:10090")
                    throw new InvalidDataException("Saved timetable Wait has no exact parent's current child.");
                leaf=child;
            }
            if(leaf.Kuid!="-3:10090"||!SameExecutingCommandProperties83(leaf.Properties,wait.Properties)||
               !double.IsFinite(WaitSeconds96(leaf))||WaitSeconds96(leaf)<0||
               NativeMessageDelay83.Milliseconds((float)WaitSeconds96(leaf))!=wait.RawDelay)
                throw new InvalidDataException("Saved Wait timer differs from its actual executing command duration/properties.");
            if(wait.Delivered is null)
            {
                bool Match(NativePostedMessages.Message message)=>message.Source==wait.Manager&&message.Destination==wait.Manager&&
                    message.Major=="WaitForCustomCommand"&&message.Minor=="Finished"&&message.RawDelay==wait.RawDelay&&message.TimeWord==wait.Due;
                var packets = router.Ready.Concat(router.Delayed)
                    .Concat(router.Pending.Where(delivery => delivery.Sequence > wait.After).Select(delivery => delivery.Message));
                if(router.Compiled is{}typed)
                    packets = packets.Concat(typed.Ready.Concat(typed.Delayed).Select(CompiledEventRuntime83.ToMessage));
                if (split ? packets.Count(Match) != 1 : !packets.Any(Match))
                    throw new InvalidDataException("Saved Wait timer lost its actual pending Finished packet.");
            }
        }
        return new(saved,StringComparer.Ordinal);
    }

    private static bool HasWaitSplitOrigin98(SnapshotNativeContinuation? native,
        DirectWaitTimer96 wait, uint currentManager)
    {
        if (native is null) return false;
        var origin = native.Trains.SingleOrDefault(train => !train.Consumed &&
            train.NativeIdentity == wait.Manager && train.Members.Count != 0);
        if (origin is null) return false;

        // The pending packet still belongs to the original Train. Admit the
        // detached snapshot only when it proves the original roster partition.
        var split = native.Clones.Where(clone => clone.Activated && !clone.Retired &&
            clone.SourceConsistIndex == origin.ConsistIndex).ToArray();
        return split.Length == 1 && split[0].ManagerIdentity == currentManager &&
            split[0].Members.Contains(wait.Vehicle) &&
            split[0].PreSplitOrder.Count == origin.Members.Count + split[0].Members.Count &&
            split[0].PreSplitOrder.Any(entry => entry.Car == wait.Vehicle) &&
            origin.Members.Concat(split[0].Members).ToHashSet(StringComparer.Ordinal)
                .SetEquals(split[0].PreSplitOrder.Select(entry => entry.Car));
    }
}
