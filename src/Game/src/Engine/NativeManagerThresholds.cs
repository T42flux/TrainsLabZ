namespace TrainzLab.Engine;

/// <summary>0x56c738 threshold admission, transition, expired weak-reference
/// retirement and scalar reset. Message construction/delivery and actual
/// reference allocation remain explicit owners, not guessed VM substitutes.</summary>
public sealed class NativeManagerThresholds
{
    public sealed class Reference
    {
        public uint Count;
        public object? Target;
    }
    public sealed class Entry
    {
        public required Reference Receiver;
        public float[] Thresholds { get; } = new float[4];
        public object? Parameter;
        public uint StateWord;
        public byte Active
        {
            get=>(byte)StateWord;
            set=>StateWord=(StateWord&0xffffff00)|value;
        }
    }
    public float[] Values { get; } = new float[4];
    public List<Entry> Entries { get; } = [];

    /// <summary>The message service receives the already-updated entry and
    /// native name; it owns create, enqueue and conditional temporary release.</summary>
    public void Update(Action<Entry,string> message,Action<Reference> deleteReference,
        Action<object> releaseParameter,Action<object> retainParameter)
    {
        int i=0;
        while(i<Entries.Count)
        {
            var e=Entries[i];
            if(e.Receiver.Target is null)
            {
                var reference=e.Receiver;
                reference.Count=unchecked(reference.Count-1);
                if(reference.Count==0)deleteReference(reference);
                Erase(i,releaseParameter,retainParameter);
                continue;
            }
            bool exceeded=false;
            for(int j=0;j<4;j++)
                if(e.Thresholds[j]>0f&&e.Thresholds[j]<Values[j]){exceeded=true;break;}
            byte value=exceeded?(byte)1:(byte)0;
            if(e.Active!=value)
            {
                e.Active=value;
                message(e,exceeded?"over-limit":"under-limit");
            }
            i++;
        }
        Array.Clear(Values);
    }

    // 0x56c5d0 copies scalar/reference fields down one slot, releasing the
    // overwritten parameter before retaining its replacement. A byte store
    // preserves each destination slot's padding, then the old tail is released.
    private void Erase(int index,Action<object> release,Action<object> retain)
    {
        for(int i=index;i<Entries.Count-1;i++)
        {
            var current=Entries[i];var next=Entries[i+1];
            current.Receiver=next.Receiver;
            Array.Copy(next.Thresholds,current.Thresholds,4);
            if(current.Parameter is { } old)release(old);
            if(next.Parameter is { } replacement)retain(replacement);
            current.Parameter=next.Parameter;current.Active=next.Active;
        }
        if(Entries[^1].Parameter is { } tail)release(tail);
        Entries.RemoveAt(Entries.Count-1);
    }
}
