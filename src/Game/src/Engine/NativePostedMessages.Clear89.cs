namespace TrainzLab.Engine;

public sealed partial class NativePostedMessages
{
    internal void ClearDelayedMessages89(uint destination,ushort major,ushort minor)
    {
        // Native8f9708 scans real heap slots count..1, passing count-1..0
        // to8f2fc8. Empty-minor code1 is wildcard; major is ALWAYS exact.
        // Ready messages and consumers' already-delivered inboxes are untouched.
        for(int zeroIndex=DelayedCount-1;zeroIndex>=0;zeroIndex--)
        {
            var value=delayed[zeroIndex+1]!.Message;
            if(value.Destination!=destination||value.MajorCode!=major||minor!=1&&value.MinorCode!=minor)continue;
            Storage removed=RemoveDelayedForClear89(zeroIndex);
            removed.Release(); // transfer out of heap, then release exactly once
        }
    }

    private Storage RemoveDelayedForClear89(int zeroIndex)
    {
        int count=DelayedCount,index=zeroIndex+1;
        var removed=delayed[index]!;var replacement=delayed[count]!;
        delayed.RemoveAt(count);count--;
        if(index>count)return removed;
        // Original8f2fc8 uses downward repair ONLY, even at non-root indices.
        // Do not silently add upward repair or stable-sort a native heap.
        while(index<=(count>>1))
        {
            int child=index<<1;
            if(child<count&&delayed[child]!.Message.TimeWord>delayed[child+1]!.Message.TimeWord)child++;
            if(replacement.Message.TimeWord<delayed[child]!.Message.TimeWord)break;
            delayed[index]=delayed[child];index=child;
        }
        delayed[index]=replacement;return removed;
    }
}
