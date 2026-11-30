namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private TrainSim RequestRestoreWorld83()=>ActiveInProcessRestoreContext83 is{}candidate
        ?candidate.Candidate??throw new InvalidOperationException("A detached request restore needs its actual candidate vehicles.")
        :NativeServiceWorld??throw new InvalidOperationException("No direct request world is bound.");

    private (TrainVehicle Car,uint Manager) RequestRestoreCar83(string key)
    {
        var world=RequestRestoreWorld83();
        if(ActiveInProcessRestoreContext83 is not{}candidate)
        {
            if(!world.TryCurrentQuickDriveVehicle(key,out var live,out _))
                throw new InvalidDataException("Saved direct request has no current source vehicle: "+key);
            return(live,world.NativeManagerIdentityOf(live));
        }
        var native=candidate.Document.Native??throw new InvalidDataException("Direct request restore has no native candidate roster.");
        var source=native.Vehicles.SingleOrDefault(c=>c.Id==key&&c.MotionBlockerWord==0)
            ??throw new InvalidDataException("Saved direct request names a retired or foreign candidate vehicle: "+key);
        var car=world.Trains.SelectMany(t=>t.Vehicles).Distinct().SingleOrDefault(c=>c.SourceKey==key&&c.NativeIdentity==source.NativeIdentity)
            ??throw new InvalidDataException("Saved direct request vehicle differs from its constructed candidate.");
        var managers=native.Trains.Where(t=>!t.Consumed&&t.Members.Contains(key)).Select(t=>t.NativeIdentity)
            .Concat(native.Clones.Where(c=>c.Activated&&!c.Retired&&c.Members.Contains(key)).Select(c=>c.ManagerIdentity)).ToArray();
        if(managers.Length!=1||managers[0] is 0 or uint.MaxValue)
            throw new InvalidDataException("Saved direct request vehicle has no unique native candidate manager.");
        return(car,managers[0]);
    }

    private HashSet<uint> RequestRestoreOccupied83()
    {
        var occupied=new HashSet<uint>();
        if(ActiveInProcessRestoreContext83 is{}candidate)
        {
            var native=candidate.Document.Native??throw new InvalidDataException("Direct actor restore has no candidate native identities.");
            occupied.UnionWith(native.World.ObjectIdentities.Values);
            occupied.UnionWith(native.Vehicles.Select(c=>c.NativeIdentity));
            occupied.UnionWith(native.Managers.Select(m=>m.ManagerId));
            occupied.UnionWith(native.Clones.Select(c=>c.ManagerIdentity));
            if(native.World.TrackGraph is{}graph)
            {
                occupied.Add(graph.WorldIdentity);
                foreach(var line in graph.Lines)
                {occupied.Add(line.Identity);occupied.Add(line.RecordIdentity);occupied.UnionWith(line.Permits.Select(p=>p.Identity));}
                foreach(var junction in graph.Junctions??[])
                {occupied.Add(junction.Identity);occupied.Add(junction.RecordIdentity);occupied.UnionWith(junction.Permits.Select(p=>p.Identity));}
                occupied.UnionWith(graph.ReleasedPermits.Select(p=>p.Identity));
            }
        }
        else
        {
            var world=RequestRestoreWorld83();
            if(world.MapObjectIdentities is{}map)occupied.UnionWith(map.Live.Values.Select(e=>e.NativeId));
            if(world.NativeWorld is{}native)
            {occupied.UnionWith(native.Managers.Select(m=>m.Clone?.ManagerIdentity??m.Train.NativeIdentity));occupied.UnionWith(native.MovementWorldOrder.Select(c=>c.NativeIdentity));}
            if(world.SourceTrackGraph is{}graph)
            {occupied.Add(graph.WorldIdentity);occupied.UnionWith(graph.Lines.Select(l=>l.Identity));occupied.UnionWith(graph.Junctions.Select(j=>j.Identity));occupied.UnionWith(graph.PermitHandles.Select(p=>p.Identity));}
        }
        occupied.UnionWith((_restoringPlayerDriverOwner78??DriversInProcess83).Drivers.Where(d=>d.NativeScriptIdentity is not null).Select(d=>d.NativeScriptIdentity!.Value));
        return occupied;
    }
}
