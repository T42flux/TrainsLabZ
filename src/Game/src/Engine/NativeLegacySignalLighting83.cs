namespace TrainzLab.Engine;

/// <summary>Readback of the actual shared schedule/permission owners. This
/// creates no native identity and derives no policy from a renderer state.</summary>
public sealed class NativeLegacySignalLighting83
{
    public readonly record struct State(uint Policy,bool Enabled,bool PermissionReady);
    private readonly Dictionary<string,NativeSignalScheduleOwner> schedules=new(StringComparer.Ordinal);
    private readonly NativeWorldPermission permission;

    public NativeLegacySignalLighting83(IReadOnlyList<NativeSignalScheduleOwner> owners,
        NativeWorldPermission permission)
    {
        this.permission=permission??throw new ArgumentNullException(nameof(permission));
        foreach(var owner in owners)
            if(!schedules.TryAdd(owner.RouteObjectId,owner))
                throw new InvalidDataException("Duplicate legacy lamp schedule record: "+owner.RouteObjectId);
    }

    /// <summary>Original1a8ed0: null/inactive permission returns1; an active
    /// permission reads its actual unrestricted byte. This is not texture or
    /// compiled-script availability. This bound normal world has an owner.</summary>
    public bool PermissionReady=>permission.Active==0||permission.Unrestricted!=0;

    public bool TryRead(IReadOnlyList<string> records,bool? enabled454,out State state)
    {
        state=default;
        if(enabled454 is not {} enabled||records.Count==0)return false;
        NativeSignalScheduleOwner? first=null;
        foreach(string record in records)
        {
            //367de4 consumes retained policy even before the first GS aspect.
            //The actual admitted schedule owner, not Decided/Lit, owns policy0.
            if(!schedules.TryGetValue(record,out var owner))return false;
            if(first is not null&&first.State.OwnerState!=owner.State.OwnerState)
                throw new InvalidDataException("One physical legacy signal has divergent schedule policy aliases.");
            first??=owner;
        }
        if(first is null)return false;
        state=new(first.State.OwnerState,enabled,PermissionReady);
        return true;
    }
}
