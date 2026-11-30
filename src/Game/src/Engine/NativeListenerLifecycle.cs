namespace TrainzLab.Engine;

/// <summary>Logical membership/order in 0x4b8ef8 subscription, 0x4b8c84
/// explicit removal, 0x4b8cd0 observer retirement and 0x4e1038 event retirement.
/// Native tree allocation/rebalancing is not a managed content identity schema.
/// Order keys are explicit owner inputs, matching original unsigned tree keys.</summary>
public sealed class NativeListenerLifecycle(
    IReadOnlyDictionary<string,NativeListenerLifecycle.Observer> observers,
    IReadOnlyDictionary<string,NativeListenerLifecycle.Event> events)
{
    public sealed class Observer
    {
        public uint OrderKey { get; init; }
        public uint Flags { get; set; }
        public HashSet<string> Events { get; } = [];
    }
    public sealed class Event
    {
        public uint OrderKey { get; init; }
        public HashSet<string> Observers { get; } = [];
    }
    public void Subscribe(string observer,string eventId)
    {
        events[eventId].Observers.Add(observer);
        observers[observer].Events.Add(eventId);
    }
    public void Unsubscribe(string observer,string eventId)
    {
        events[eventId].Observers.Remove(observer);
        observers[observer].Events.Remove(eventId);
    }
    public IReadOnlyList<string> Notify(string eventId)
    {
        var order=events[eventId].Observers.OrderBy(id=>observers[id].OrderKey).ToArray();
        foreach(string id in order)observers[id].Flags|=1;
        return order;
    }
    public IReadOnlyList<string> RetireEvent(string eventId)
    {
        var order=events[eventId].Observers.OrderBy(id=>observers[id].OrderKey).ToArray();
        foreach(string id in order)
        {
            observers[id].Events.Remove(eventId);
            observers[id].Flags|=2; // 0x4b8c44 retirement callback, not change bit 1.
        }
        events[eventId].Observers.Clear();return order;
    }
    public IReadOnlyList<string> RetireObserver(string observer)
    {
        var order=observers[observer].Events.OrderBy(id=>events[id].OrderKey).ToArray();
        foreach(string id in order)events[id].Observers.Remove(observer);
        observers[observer].Events.Clear();return order;
    }
    public void Clear(string observer)=>observers[observer].Flags=0;
}
