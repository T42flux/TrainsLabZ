namespace TrainzLab.Engine;

public sealed class NativeActorResourceEntry
{
    public uint PendingTicket { get; set; }
    public byte Flags { get; set; }
    public byte Selector { get; set; } = 255;
    public float Size { get; set; }
    public float Distance { get; set; }
}

/// <summary>0x50a0c8 pending render-resource ticket consumption and refresh
/// admission. Tickets are manager-owned identifiers, not reference pointers.
/// Resource release/acquisition and attached actor updates remain services.</summary>
public static class NativeActorResourceRefresh
{
    public static void Refresh(IReadOnlyList<NativeActorResourceEntry> entries,
        float scale, byte selector, float threshold, Func<int,bool> eligible,
        Action<uint> release, Action<int> create, IEnumerable<Action> attachments)
    {
        ConsumeEntries87(entries,scale,selector,threshold,eligible,release,create);
        foreach(var update in attachments)update();
    }
    // One synchronous attachment with value state: no one-element array,
    // captured Action or IEnumerable enumerator is needed by this adapter.
    public static void Refresh<TState>(IReadOnlyList<NativeActorResourceEntry> entries,
        float scale, byte selector, float threshold, Func<int,bool> eligible,
        Action<uint> release, Action<int> create, TState state, Action<TState> attachment)
    {
        ConsumeEntries87(entries,scale,selector,threshold,eligible,release,create);
        attachment(state);
    }

    private static void ConsumeEntries87(IReadOnlyList<NativeActorResourceEntry> entries,
        float scale, byte selector, float threshold, Func<int,bool> eligible,
        Action<uint> release, Action<int> create)
    {
        for(int i=0;i<entries.Count;i++)
        {
            var entry=entries[i];uint ticket=entry.PendingTicket;
            if(ticket==0)continue;
            release(ticket);
            entry.PendingTicket=0;
            if((entry.Flags&8)==0)continue;
            if(selector!=255 && entry.Selector!=255 && selector!=entry.Selector)continue;
            if(!eligible(i))continue;
            if(scale*entry.Size<threshold && entry.Distance>threshold)continue;
            create(i);
        }
    }

}
