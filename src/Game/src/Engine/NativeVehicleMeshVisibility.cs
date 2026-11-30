namespace TrainzLab.Engine;

/// <summary>Scene occurrence resource adapter around the executed original
/// alpha/parent receivers. Shared mesh uploads are never disposed by a slot.
/// Acquire/release owns only this occurrence and its animation modifier;
/// native render-kernel tasks, shadows and night meshes are not fabricated.</summary>
public sealed class NativeVehicleMeshVisibility
{
    public NativeVehicleVisibilityCatalogue.Vehicle Definition {get;}
    public NativeMeshVisibility State {get;}
    private readonly Action<string> _acquired;
    private readonly Action<string,bool> _released;
    private readonly bool[] _resident;
    private readonly float[] _published;
    public bool InitialRequestsApplied {get;private set;}
    public bool UpdateRequested {get;private set;}
    public long Acquisitions {get;private set;}
    public long Releases {get;private set;}
    public bool HasPendingResources
    {
        get
        {
            for(int i=0;i<State.Slots.Count;i++)
            {
                var slot=State.Slots[i];
                if(!slot.HasModel&&Definition.Slots[i].Parts.Count>0&&
                    (slot.Alpha>NativeMeshVisibility.LowerThreshold||slot.Slope>0))return true;
            }
            return false;
        }
    }
    public NativeVehicleMeshVisibility(NativeVehicleVisibilityCatalogue.Vehicle definition,
        Func<string,bool> animated,Action<string> acquired,Action<string,bool> released)
    {
        Definition=definition;_acquired=acquired;_released=released;
        _resident=new bool[definition.Slots.Count];_published=Enumerable.Repeat(1f,definition.Slots.Count).ToArray();
        var slots=definition.Slots.Select(s=>new NativeMeshVisibility.Slot{Name=s.Name,Maximum=1,LastApplied=1,
            Flags=(byte)(0x40|(s.AutoCreate?2:0)|(animated(s.Name)?4:0)),Parent=s.Parent}).ToArray();
        State=new(slots,new(){Acquire=Acquire,Prepare=_=>{},Release=i=>Release(i,false),
            ResourceAvailable=CanAcquire,PublishAlpha=(i,a)=>_published[i]=a,RequestUpdate=()=>UpdateRequested=true})
            {GlobalAlpha=1,HasSpecification=true};
    }
    private bool CanAcquire(int i)=>_resident[i]&&(Definition.Slots[i].Parent<0||State.Slots[Definition.Slots[i].Parent].HasModel);
    private void Acquire(int i)
    {
        var slot=State.Slots[i];if(slot.HasModel||!CanAcquire(i))return;
        slot.HasModel=true;slot.ModelFlags=3;slot.Flags|=0x18;
        _published[i]=1;Acquisitions++;_acquired(slot.Name);
        //50B010/50B278 reenters50C2F4 only after the actual model exists.
        State.ApplySourceAlpha(i,slot.Alpha);
    }
    private void Release(int i,bool preserveClock)
    {
        var slot=State.Slots[i];slot.Flags=(byte)(slot.Flags&~8);
        if(!slot.HasModel)return;
        slot.HasModel=false;slot.ModelFlags=0;_published[i]=0;Releases++;_released(slot.Name,preserveClock);
    }
    private void InitializeRequests()
    {
        if(InitialRequestsApplied)return;InitialRequestsApplied=true;
        for(int i=0;i<Definition.Slots.Count;i++)
            if(Definition.Slots[i].AutoCreate)State.SetVisible(i,true,0);
    }
    /// <summary>The Scene supplies actual occurrence-part residency. An empty
    /// export and an unready parent remain unavailable, even if other slots
    /// or the whole vehicle's ordinary meshes have finished uploading.</summary>
    public void PollResources(Func<int,bool> partResident)
    {
        for(int i=0;i<_resident.Length;i++)
        {
            var parts=Definition.Slots[i].Parts;
            _resident[i]=parts.Count>0&&parts.All(partResident);
            if(State.Slots[i].HasModel&&!CanAcquire(i))Release(i,true);
        }
        InitializeRequests();
        for(int i=0;i<_resident.Length;i++)
            if(!State.Slots[i].HasModel&&State.Slots[i].Alpha>NativeMeshVisibility.LowerThreshold)
                State.ApplySourceAlpha(i,State.Slots[i].Alpha);
    }
    public bool SetVisible(string slot,bool visible,float duration)
    {InitializeRequests();return State.SetVisible(slot,visible,duration);}
    public void SetGlobalVisible(bool visible,float duration)
    {InitializeRequests();State.SetGlobalVisible(visible,duration);}
    public uint Advance(float dt,Func<string,bool> afterSlot)
    {
        UpdateRequested=false;
        uint status=State.Advance(dt,i=>afterSlot(Definition.Slots[i].Name));
        UpdateRequested=status==0;return status;
    }
    public float Opacity(int i)=>State.Slots[i].HasModel&&(State.Slots[i].ModelFlags&2)!=0?_published[i]:0;
    public void Unload()
    {
        Array.Clear(_resident);
        for(int i=0;i<_resident.Length;i++)Release(i,true);
    }
    public sealed class SlotSnapshot
    {
        public string Name {get;set;}="";
        public float Alpha {get;set;}
        public float Slope {get;set;}
        public float LastApplied {get;set;}
        public bool Requested {get;set;}
    }
    public sealed class Snapshot
    {
        public string MetadataSha256 {get;set;}="";
        public bool InitialRequestsApplied {get;set;}
        public float GlobalAlpha {get;set;}
        public float GlobalSlope {get;set;}
        public List<SlotSnapshot> Slots {get;set;}=[];
    }
    public Snapshot Capture(string metadataSha256)=>new(){MetadataSha256=metadataSha256,
        InitialRequestsApplied=InitialRequestsApplied,GlobalAlpha=State.GlobalAlpha,GlobalSlope=State.GlobalSlope,
        Slots=State.Slots.Select(s=>new SlotSnapshot{Name=s.Name,Alpha=s.Alpha,Slope=s.Slope,LastApplied=s.LastApplied,Requested=(s.Flags&1)!=0}).ToList()};
    public void Validate(Snapshot value,string metadataSha256)
    {
        if(value.MetadataSha256!=metadataSha256||!float.IsFinite(value.GlobalAlpha)||!float.IsFinite(value.GlobalSlope)||
            value.Slots is null||value.Slots.Count!=State.Slots.Count)
            throw new InvalidDataException("Saved visibility table differs from original source.");
        for(int i=0;i<value.Slots.Count;i++)
        {
            var s=value.Slots[i];
            if(s is null||s.Name!=State.Slots[i].Name||new[]{s.Alpha,s.Slope,s.LastApplied}.Any(x=>!float.IsFinite(x)))
                throw new InvalidDataException("Saved visibility slot differs from original source.");
        }
    }
    public void Restore(Snapshot value,string metadataSha256)
    {
        Validate(value,metadataSha256);Unload();InitialRequestsApplied=value.InitialRequestsApplied;
        State.GlobalAlpha=value.GlobalAlpha;State.GlobalSlope=value.GlobalSlope;
        for(int i=0;i<value.Slots.Count;i++)
        {
            var v=value.Slots[i];var s=State.Slots[i];s.Alpha=v.Alpha;s.Slope=v.Slope;s.LastApplied=v.LastApplied;
            s.Flags=(byte)((s.Flags&~1)|(v.Requested?1:0));
        }
        UpdateRequested=State.GlobalSlope!=0||State.Slots.Any(s=>s.Slope!=0);
    }
}
