namespace TrainzLab.Engine;

/// <summary>The decoded mode-2 coupler-breakage helper (native 0x545b30).
///
/// Called by FirstPost only when manager mode (+0xd8) == 2 and vehicle+0xb5d is set; the
/// helper itself reads neither field. Order: front guard -> front compression -> front
/// expansion -> rear guard -> rear compression -> rear expansion -> tail.
///
/// Arithmetic (Verified): compression breaks iff LimitCompression &gt; 0 and
/// stress &lt; -(double)LimitCompression (no timer); expansion breaks iff
/// LimitExpansion &gt; 0 and (double)LimitExpansion &lt; stress and manager+0x15c &lt;= 0.
/// Stress is the binary64 readback at +0x4a8 (front) / +0x4d8 (rear); comparisons are strict
/// (equality does not break) and NaN values disable the test. Compression wins when both
/// apply to one end.
///
/// Effects of a broken end, in decoded order: the two messages "Vehicle"/"Coupler breakage"
/// (destination = the sender endpoint's identity) and "Vehicle"/"Coupler breakage notify"
/// (destination 0); manager+0xc4 DCC demand = 0; the break endpoint 0x5437ec(member,end,0);
/// Manager fields reload from the member's CURRENT controls link for each access, including
/// after an endpoint split. The Train argument is provenance for the endpoint only.
/// member+0xb14 clears the end's capability bit; controls+0x160 pipe integrity = 0. The tail
/// runs once per call (including both ends) and formats the consist breakage event
/// ("Consist <id> has broken couplers") through the world event sink.
///
/// The helper does not change the peer pointers, end bytes, limits, readbacks, accumulators,
/// speed or derail state itself; the break endpoint clears both reciprocal end bytes and calls
/// the split (it does not null the peer pointers - that is the pair-clear operation).</summary>
public sealed class NativeCouplerBreakage
{
    public sealed class Services
    {
        public required Func<TrainVehicle,bool> FrontGuard { get; init; }
        public required Func<TrainVehicle,bool> RearGuard { get; init; }
        /// <summary>vehicle+0x4a8 binary64 readback.</summary>
        public required Func<TrainVehicle,double> FrontStress { get; init; }
        /// <summary>vehicle+0x4d8 binary64 readback.</summary>
        public required Func<TrainVehicle,double> RearStress { get; init; }
        /// <summary>vehicle+0xb4c compression limit.</summary>
        public required Func<TrainVehicle,float> CompressionLimit { get; init; }
        /// <summary>vehicle+0xb50 expansion limit.</summary>
        public required Func<TrainVehicle,float> ExpansionLimit { get; init; }
        /// <summary>manager+0x15c timer.</summary>
        public required Func<TrainVehicle,double> ManagerTimer { get; init; }
        public required Action<TrainVehicle,int> SendBreakMessages { get; init; }
        public required Action<TrainVehicle> ClearDccDemand { get; init; }
        public required Action<Train,TrainVehicle,int> BreakEndpoint { get; init; }
        public required Action<TrainVehicle,int> ClearCapability { get; init; }
        public required Action<TrainVehicle> ClearIntegrity { get; init; }
        public required Action<TrainVehicle,int> ConsistEvent { get; init; }
        /// <summary>Named fail-before-mutate preflight: returns the missing producer text.</summary>
        public Func<string?>? MissingOwner { get; init; }
    }

    private readonly Services services;
    public NativeCouplerBreakage(Services services)=>this.services=services;

    /// <summary>Run the decoded helper for one member. Returns the broken-end bitmask
    /// (1 front, 2 rear) and whether the tail ran.</summary>
    public int Run(Train train,TrainVehicle member)
    {
        // The delegates own admission; a verification fixture may pass context-free values.
        if(services.MissingOwner?.Invoke() is { } missing)
            throw new NotSupportedException(missing);
        int ends=0;
        if(services.FrontGuard(member))ends|=Consider(train,member,1,
            services.FrontStress,services.CompressionLimit,services.ExpansionLimit);
        if(services.RearGuard(member))ends|=Consider(train,member,2,
            services.RearStress,services.CompressionLimit,services.ExpansionLimit);
        if(ends!=0)services.ConsistEvent(member,ends);
        return ends;
    }

    private int Consider(Train train,TrainVehicle member,int end,
        Func<TrainVehicle,double> stress,Func<TrainVehicle,float> compressionLimit,
        Func<TrainVehicle,float> expansionLimit)
    {
        double s=stress(member);
        float compression=compressionLimit(member);
        float expansion=expansionLimit(member);
        bool compressed=compression>0f&&s<-(double)compression;
        bool expanded=!compressed&&expansion>0f&&(double)expansion<s&&
            services.ManagerTimer(member)<=0d;
        if(!compressed&&!expanded)return 0;
        services.SendBreakMessages(member,end);
        services.ClearDccDemand(member);
        services.BreakEndpoint(train,member,end);
        services.ClearCapability(member,end);
        services.ClearIntegrity(member);
        return 1<<(end-1);
    }
}
