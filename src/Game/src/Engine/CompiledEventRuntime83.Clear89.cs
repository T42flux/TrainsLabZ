namespace TrainzLab.Engine;

public sealed partial class CompiledEventRuntime83
{
    internal void ClearDelayedMessages89(uint destination,ushort major,ushort minor)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        for(int zeroIndex=DelayedCount-1;zeroIndex>=0;zeroIndex--)
        {
            var value=delayed[zeroIndex+1]!.Value;
            if(value.Destination!=destination||value.MajorCode!=major||minor!=1&&value.MinorCode!=minor)continue;
            int count=DelayedCount,index=zeroIndex+1;var replacement=delayed[count]!;
            delayed.RemoveAt(count);count--;
            if(index>count)continue;
            while(index<=(count>>1))
            {
                int child=index<<1;
                if(child<count&&delayed[child]!.Value.TimeWord>delayed[child+1]!.Value.TimeWord)child++;
                if(replacement.Value.TimeWord<delayed[child]!.Value.TimeWord)break;
                delayed[index]=delayed[child];index=child;
            }
            delayed[index]=replacement;
        }
    }
}
