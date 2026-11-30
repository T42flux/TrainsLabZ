namespace TrainzLab.Engine;

/// <summary>Original parent/slot alpha receivers50C4BC/50C2F4 and the alpha
/// portions of50CE34. Resource operations are required external owners.
/// Night-base dispatch and deferred destruction are not
/// silently treated as successful resource acquisition.</summary>
public sealed class NativeMeshVisibility
{
    public const float LowerThreshold=.01f,UpperThreshold=.99f;
    public sealed class Slot
    {
        public required string Name {get;init;}
        public float Alpha {get;set;}
        public float Slope {get;set;}
        public float Maximum {get;set;}
        public float LastApplied {get;set;}
        public byte Flags {get;set;}
        public byte SpecificationFlags {get;init;}
        public int Parent {get;init;}=-1;
        public int NightBase {get;init;}=-1;
        public bool HasModel {get;set;}
        public byte ModelFlags {get;set;}
    }
    public sealed class Services
    {
        public required Action<int> Acquire {get;init;}
        public required Action<int> Prepare {get;init;}
        public required Action<int> Release {get;init;}
        public required Func<int,bool> ResourceAvailable {get;init;}
        public required Action<int,float> PublishAlpha {get;init;}
        public required Action RequestUpdate {get;init;}
    }
    public IReadOnlyList<Slot> Slots {get;}
    public float GlobalAlpha {get;set;}
    public float GlobalSlope {get;set;}
    public bool HasSpecification {get;set;}
    public int SourceRecursionDepth {get;set;}
    private readonly Services _services;
    public NativeMeshVisibility(IReadOnlyList<Slot> slots,Services services)
    {Slots=slots;_services=services;}
    public bool SetVisible(string name,bool visible,float duration)
    {
        int index=-1;for(int i=0;i<Slots.Count;i++)if(Slots[i].Name==name){index=i;break;}
        if(index<0)return false;
        SetVisible(index,visible,duration);return true;
    }
    public void SetVisible(int index,bool visible,float duration)
    {
        if((uint)index>=(uint)Slots.Count||SourceRecursionDepth>10)return;
        if(Slots.Any(s=>s.NightBase!=-1))
            throw new InvalidOperationException("Original night-base visibility owner is unbound.");
        SourceRecursionDepth++;
        try
        {
            //50C4BC hide uses509CD8 for each direct child, then clears
            //its request/alpha/slope. It does not recursively call SetVisible.
            if(!visible)
                for(int child=0;child<Slots.Count;child++)
                    if(Slots[child].Parent==index)
                    {
                        _services.Release(child);
                        var c=Slots[child];c.Flags=(byte)(c.Flags&~1);
                        c.Alpha=0;c.Slope=0;
                    }
            var slot=Slots[index];float target=visible?slot.Maximum:0;
            slot.Flags=(byte)((slot.Flags&~1)|(visible?1:0));
            if(duration>0)
            {
                slot.Slope=(target-slot.Alpha)/duration;
                if(slot.Slope!=0)_services.RequestUpdate();
            }
            else{slot.Slope=0;Apply(index,target);}
            if(visible)
                for(int child=0;child<Slots.Count;child++)
                {
                    var c=Slots[child];
                    if(c.Parent==index&&!c.HasModel&&(c.Flags&2)!=0)
                        SetVisible(child,true,duration);
                }
            //50C888 has no effects when every source night-base is-1.
            //General night relations remain explicitly unbound above.
        }
        finally{SourceRecursionDepth--;}
    }
    public void SetGlobalVisible(bool visible,float duration)
    {
        float target=visible?1:0;
        if(duration>0)
        {
            GlobalSlope=(target-GlobalAlpha)/duration;
            if(GlobalSlope!=0)_services.RequestUpdate();
        }
        else
        {
            GlobalSlope=0;GlobalAlpha=target;
            for(int i=0;i<Slots.Count;i++)Apply(i,Slots[i].Alpha);
        }
    }
    /// <summary>50C2F4 is also called by50B010 after a genuine resource/model
    /// creation. The resource owner must preserve that ordered reentry.</summary>
    public void ApplySourceAlpha(int index,float alpha)
    {
        if((uint)index>=(uint)Slots.Count)return;
        Apply(index,alpha);
    }
    private void Apply(int index,float alpha)
    {
        var slot=Slots[index];slot.Alpha=alpha;
        if(alpha>LowerThreshold||slot.Maximum==0)_services.Acquire(index);
        _services.Prepare(index);
        if(!slot.HasModel)
        {
            if(alpha<LowerThreshold)_services.Release(index);
            return;
        }
        float effective=alpha*GlobalAlpha;
        if(effective<=LowerThreshold)slot.ModelFlags=(byte)(slot.ModelFlags&~2);
        else if(effective<UpperThreshold||float.IsNaN(effective))
        {
            // Original BLT also takes unordered after VCMPE.
            slot.ModelFlags|=2;_services.PublishAlpha(index,effective);slot.LastApplied=effective;
        }
        else
        {
            if((slot.SpecificationFlags&1)==0)slot.ModelFlags|=2;
            if(slot.LastApplied!=1)_services.PublishAlpha(index,1);
        }
    }
    /// <summary>The real owning frame supplies dt and per-slot timed-holder
    /// phase. This class does not invent a source scheduling task.</summary>
    public uint Advance(float dt,Func<int,bool>? afterSlot=null)
    {
        bool active=false;
        for(int i=0;i<Slots.Count;i++)
        {
            var slot=Slots[i];float slope=slot.Slope;
            if(slope!=0)
            {
                bool available=!(slot.Alpha<LowerThreshold&&slope>0&&HasSpecification)||_services.ResourceAvailable(i);
                if(available)
                {
                    float delta=slope*dt;float next=slot.Alpha+delta;
                    if(next<=LowerThreshold&&slope<=0)
                    {slot.Slope=0;_services.Release(i);next=0;}
                    else if(next>=UpperThreshold&&slope>=0){next=1;slot.Slope=0;}
                    Apply(i,next);
                }
                active=true;
            }
            if(afterSlot?.Invoke(i)==true)active=true;
        }
        float globalSlope=GlobalSlope;
        if(globalSlope==0)return active?0u:2u;
        float change=dt*globalSlope;float global=GlobalAlpha+change;
        // Original50CE34 clears the slope at its low cutoff but then stores
        // the un-clamped computed alpha, including a small negative overshoot.
        if(global<LowerThreshold&&globalSlope<=0)GlobalSlope=0;
        else if(global>=UpperThreshold&&globalSlope>=0){global=1;GlobalSlope=0;}
        GlobalAlpha=global;
        for(int i=0;i<Slots.Count;i++)Apply(i,Slots[i].Alpha);
        return 0;
    }
}
