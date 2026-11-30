namespace TrainzLab.Engine;

/// <summary>Retained physical input belongs to one selected world/manager/car.
/// Losing authority or changing that selection requires release before reuse.</summary>
internal sealed class PlayerInputLease93
{
    private object? _world,_owner;
    private string? _vehicle;
    private bool _healthy;
    internal bool WaitingForRelease {get;private set;}
    internal bool Ready=>_healthy&&!WaitingForRelease;

    internal void Reset()
    {
        _world=_owner=null;_vehicle=null;_healthy=false;WaitingForRelease=false;
    }

    internal bool Observe(object? world,object? owner,string? vehicle,bool healthy,bool held)
    {
        bool changed=!ReferenceEquals(world,_world)||!ReferenceEquals(owner,_owner)||
            !string.Equals(vehicle,_vehicle,StringComparison.Ordinal);
        bool cancel=changed||(_healthy&&!healthy);
        // An input begun while this selection was unavailable must also be
        // released before it can reach a newly healthy owner.
        if(cancel || !_healthy)WaitingForRelease=held;
        else if(!held)WaitingForRelease=false;
        _world=world;_owner=owner;_vehicle=vehicle;_healthy=healthy;
        return cancel;
    }
}
