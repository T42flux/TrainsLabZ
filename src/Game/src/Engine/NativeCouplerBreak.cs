namespace TrainzLab.Engine;

/// <summary>The decoded coupler break endpoint (native 0x5437ec), admitted path.
///
/// Args (member, end 1/2, token). The permission gate reads controls+8 -> manager -&gt; 0xa0
/// then manager+0x98 = world+0xbc0; it admits when any of controls/manager/permission is
/// absent, permission+4 == 0, or permission+0xc != 0, and restricts only for
/// +4 != 0 &amp;&amp; +0xc == 0. The admitted path is exactly: clear the member's end byte (+0x49c/
/// +0x4cc pipe gate) to 0, clear the peer's reciprocal end byte to 0, call the split
/// (direction from controls+0xc: 0 -&gt; split(peer,member,token), 1 -&gt; split(member,peer,
/// token)), post "Vehicle"/"Decoupled" (destination 0, delay 0) unless both sides have the
/// +0x22c bit 30, then call the empty 0x563950(manager). It never nulls the peer pointers and
/// changes nothing else. The restricted path queries 0x1a8e40(manager+0x94): when it returns 0
/// the call is a silent no-op; a 1 exposes the "Vehicle"/"Uncouple" script event (named).
/// </summary>
public sealed class NativeCouplerBreak
{
    public sealed class Services
    {
        /// <summary>Resolve the permission admission for (member,end) (controls/manager/
        /// permission accessor chain).</summary>
        public required Func<TrainVehicle,int,bool> Admitted { get; init; }
        /// <summary>The split owner; resolved before any store (fail-before-mutate).</summary>
        public required Func<TrainVehicle,TrainVehicle,bool,bool> Split { get; init; }
        /// <summary>The member's +0x49c/+0x4cc pipe-gate store.</summary>
        public required Action<TrainVehicle,int,byte> SetPipeGate { get; init; }
        /// <summary>The peer's reciprocal end number (peer.Front==member motion -> 1 else 2).</summary>
        public required Func<TrainVehicle,TrainVehicle,int,int> ReciprocalEnd { get; init; }
        /// <summary>Fail-before-mutate preflight: the missing producer text, or null.</summary>
        public Func<string?>? MissingOwner { get; init; }
        /// <summary>The member's +0x22c flags word.</summary>
        public required Func<TrainVehicle,uint> Flags { get; init; }
        /// <summary>Post "Vehicle"/"Decoupled" through the member endpoint (destination 0).</summary>
        public required Action<TrainVehicle> PostDecoupled { get; init; }
        /// <summary>The empty 0x563950 manager helper.</summary>
        public required Action<Train> ManagerHelper { get; init; }
        /// <summary>controls+0xc direction byte: 0 splits (peer,member), 1 splits (member,peer).</summary>
        public required Func<TrainVehicle,int> Direction { get; init; }
        /// <summary>0x1a8e40(manager+0x94) restricted-path query (0 = silent no-op).</summary>
        public Func<bool>? RestrictedQuery { get; init; }
        /// <summary>The call token (adds the consist-decoupled event when non-null).</summary>
        public Func<object?>? Token { get; init; }
        public Func<bool>? HasToken { get; init; }
    }

    public enum Result { RestrictedNoOp, Cleared }

    private readonly Services services;
    public NativeCouplerBreak(Services services)=>this.services=services;

    public Result Apply(Train train, TrainVehicle member, TrainVehicle? peer,int end)
    {
        ArgumentNullException.ThrowIfNull(train);
        ArgumentNullException.ThrowIfNull(member);
        if(end is not (1 or 2)) throw new ArgumentOutOfRangeException(nameof(end));
        if(services.MissingOwner?.Invoke() is { } missing)
            throw new NotSupportedException(missing);
        if(!services.Admitted(member,end))
        {
            if(services.RestrictedQuery?.Invoke()==true)
                throw new NotSupportedException(
                    "The restricted break-endpoint path exposes the \"Vehicle\"/\"Uncouple\" "+
                    "script event (0x1a8e40 query returned nonzero); its producer is not bound.");
            return Result.RestrictedNoOp;
        }
        if(peer is null)
            throw new InvalidDataException(
                "Break endpoint on car '"+member.SourceKey+"' end "+end+" has no reciprocal peer.");
        // Fail-before-mutate: resolve every store owner before the first byte store.
        bool hasToken=services.HasToken?.Invoke()??services.Token?.Invoke() is not null;
        int direction=services.Direction(member);
        services.SetPipeGate(member,end,0);
        services.SetPipeGate(peer,services.ReciprocalEnd(member,peer,end),0);
        services.Split(direction==0?peer:member,direction==0?member:peer,hasToken);
        if(((services.Flags(member)&0x40000000u)==0)||((services.Flags(peer)&0x40000000u)==0))
            services.PostDecoupled(member);
        services.ManagerHelper(train);
        return Result.Cleared;
    }
}
