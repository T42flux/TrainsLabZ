namespace TrainzLab.Engine;

/// <summary>Restored control stores already describe the saved clock boundary.
/// Rebinding their view is not a new source Cabin.Update (which uses fixed .2 smoothing).</summary>
public sealed class NativeCabRestoreBoundary89
{
    private object? world;
    private double restoredClock;
    private readonly HashSet<string> vehicles=new(StringComparer.Ordinal);
    public void Restore(object? restoredWorld,double clock,IEnumerable<string>? restoredVehicles)
    {
        world=null;vehicles.Clear();
        if(!double.IsFinite(clock))throw new InvalidDataException("Restored cab boundary has a nonfinite clock.");
        if(restoredWorld is null||restoredVehicles is null)return;
        foreach(string key in restoredVehicles)
            if(string.IsNullOrEmpty(key)||!vehicles.Add(key))throw new InvalidDataException("Restored cab boundary has a missing/duplicate physical vehicle key.");
        restoredClock=clock;world=restoredWorld;
    }
    public bool Hold(object currentWorld,string vehicle,double clock)
    {
        if(!ReferenceEquals(world,currentWorld)){world=null;vehicles.Clear();return false;}
        if(!double.IsFinite(clock))throw new InvalidDataException("Cab update has a nonfinite clock.");
        if(clock>restoredClock){world=null;vehicles.Clear();return false;}
        return vehicles.Contains(vehicle);
    }
}
