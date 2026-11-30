namespace TrainzLab.Engine;

public sealed partial class NativeTrackGraphContext
{
    public sealed class SavedRequesterKeys
    {
        public NativeWorldRequesterKeyOwner.State Owner {get;set;}=null!;
        public Dictionary<uint,NativeWorldRequesterKeyOwner.Key> Permits {get;set;}=[];
    }
    public sealed partial class State
    {public SavedRequesterKeys? RequesterKeys {get;set;}}
    private readonly Dictionary<uint,NativeWorldRequesterKeyOwner.Key> requesterKeys=[];
    public NativeWorldRequesterKeyOwner? RequesterKeyOwner=>services.RequesterKeys;

    private bool AcquireRequesterKey(uint owner,out NativeWorldRequesterKeyOwner.Key? key)
    {
        key=null;
        if(services.RequesterKeys is null)return true; // explicitly absent legacy owner
        var request=services.RequestKey??throw new InvalidOperationException("Requester-key owner has no actual client admission service.");
        var value=request(owner);
        if(value.IsEmpty)return false;
        if(value.Kind!=13||value.Flag!=1||value.Sequence==0)
            throw new InvalidDataException("Local permit request produced a foreign original client key.");
        key=value;return true;
    }
    private SavedRequesterKeys? CaptureRequesterKeys()
    {
        if(services.RequesterKeys is null)
        {
            if(requesterKeys.Count!=0)throw new InvalidDataException("Permit request keys have no original client owner.");
            return null;
        }
        return new(){Owner=services.RequesterKeys.Capture(),Permits=requesterKeys.OrderBy(p=>p.Key).ToDictionary(p=>p.Key,p=>p.Value)};
    }
    private void RestoreRequesterKeys(State state)
    {
        if(state.RequesterKeys is null)
        {
            if(services.RequesterKeys is not null)throw new InvalidDataException("Legacy graph unexpectedly acquired a new requester-key owner.");
            return;
        }
        var saved=state.RequesterKeys;
        var owner=services.RequesterKeys??throw new InvalidDataException("Saved requester keys have no actual original client owner.");
        if(saved.Owner is null||saved.Permits is null||saved.Permits.Count>100000||
            saved.Owner.Version!=1||saved.Owner.Enabled>1||
            owner.NextSequence!=saved.Owner.NextSequence||owner.Enabled!=saved.Owner.Enabled||
            !saved.Permits.Keys.ToHashSet().SetEquals(permitHandles.Keys))
            throw new InvalidDataException("Saved requester-key continuation differs from its actual permit registry.");
        var unique=new HashSet<NativeWorldRequesterKeyOwner.Key>();
        foreach(var entry in saved.Permits)
        {
            var key=entry.Value;
            if(key.Kind!=13||key.Flag!=1||key.Sequence==0||!unique.Add(key)||
                saved.Owner.NextSequence!=0&&key.Sequence>=saved.Owner.NextSequence)
                throw new InvalidDataException("Saved permit has a foreign or reused original request key.");
            requesterKeys.Add(entry.Key,key);
        }
    }
}
