namespace TrainzLab.Engine;

/// <summary>vehicle+0x374 DriverScript object: the rebind notify 0x585e44 tells it the member
/// changed manager. The port owns the object and counts notifications; its script-side body is
/// a separate service.</summary>
public sealed class NativeDriverScript
{
    public int RebindNotifications { get; private set; }
    public object? LastPrevious { get; private set; }
    public object? LastDestination { get; private set; }
    internal Action CaptureTransaction()
    {
        var count=RebindNotifications;var previous=LastPrevious;var destination=LastDestination;
        return ()=>{RebindNotifications=count;LastPrevious=previous;LastDestination=destination;};
    }
    public void NotifyRebind(object? previous,object? destination)
    {
        RebindNotifications++;
        LastPrevious=previous;
        LastDestination=destination;
    }
}

/// <summary>vehicle+0x210 loaded-subscription flag and the 0x90f008 notify: when the vehicle
/// carries loaded subscriptions the rebind notifies both the old and new manager owners.
/// </summary>
public sealed class NativeLoadedSubscriptions
{
    /// <summary>vehicle+0x210: the vehicle has loaded registrations.</summary>
    public bool Registered { get; set; }
    public int Notifications { get; private set; }
    public object? LastPrevious { get; private set; }
    public object? LastDestination { get; private set; }
    internal Action CaptureTransaction()
    {
        var count=Notifications;var previous=LastPrevious;var destination=LastDestination;
        return ()=>{Notifications=count;LastPrevious=previous;LastDestination=destination;};
    }
    public bool NotifyRebind(object? previous,object? destination)
    {
        if(!Registered)return false;
        Notifications++;
        LastPrevious=previous;
        LastDestination=destination;
        return true;
    }
}
