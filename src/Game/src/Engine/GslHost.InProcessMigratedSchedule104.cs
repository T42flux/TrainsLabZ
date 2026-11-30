namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    // Source SetTrain changes the driver's Train while the failed old Train's
    // ScheduleThread remains blocked. Old Complete ends that source wait; the
    // native593884 ->5936e8 status/reissue policy then sees no running custom.
    // The managed canonical running-driver tick supplies that updater trigger.
    // This is not a claim about the original engine's per-frame caller timing.
    private bool DirectScheduleReissueOwnerMatches104(DirectScheduleReissue84 retry)
    {
        var current=RequestRestoreCar83(retry.Vehicle);
        if(retry.MigratedManager104 is not{}manager)
            return retry.SourceVehicles104 is null&&current.Manager==retry.Manager;
        var original=retry.SourceVehicles104;
        if(manager is 0 or uint.MaxValue||manager==retry.Manager||current.Manager!=manager||
           original is null||original.Length is 0 or >4096||original.Any(id=>id is 0 or uint.MaxValue)||
           original.Distinct().Count()!=original.Length||!original.Contains(current.Car.NativeIdentity))return false;
        HashSet<uint> members;
        if(ActiveInProcessRestoreContext83 is{}candidate)
        {
            var native=candidate.Document.Native;
            if(native is null)return false;
            int old=native.Trains.Count(t=>t.NativeIdentity==retry.Manager&&t.Members.Count==0)+
                native.Clones.Count(c=>c.ManagerIdentity==retry.Manager&&c.Activated&&!c.Retired&&c.Members.Count==0);
            var rows=native.Trains.Where(t=>!t.Consumed&&t.NativeIdentity==manager).Select(t=>t.Members)
                .Concat(native.Clones.Where(c=>c.Activated&&!c.Retired&&c.ManagerIdentity==manager).Select(c=>c.Members)).ToArray();
            if(old!=1||rows.Length!=1)return false;
            var keys=rows[0].ToHashSet(StringComparer.Ordinal);
            members=native.Vehicles.Where(c=>c.MotionBlockerWord==0&&keys.Contains(c.Id)).Select(c=>c.NativeIdentity).ToHashSet();
            if(members.Count!=keys.Count)return false;
        }
        else
        {
            var world=RequestRestoreWorld83().NativeWorld;
            if(world is null||world.Managers.Count(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==retry.Manager&&m.Members.Count==0)!=1)return false;
            var rows=world.Managers.Where(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==manager).ToArray();
            if(rows.Length!=1)return false;
            members=rows[0].Members.Select(c=>c.NativeIdentity).ToHashSet();
        }
        // A merge may add real foreign members, while every old event-acceptance
        // identity must remain an exact member of the driver's current manager.
        return original.All(members.Contains);
    }
}
