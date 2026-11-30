namespace TrainzLab.Engine;

/// <summary>One retained provider per native manager. It aliases the installed
/// graph and per-car owners; it never copies momentum from aggregate train speed.</summary>
public sealed class NativeManagerProductionServices<T> : IDisposable where T : notnull
{
    public sealed class Vehicle
    {
        public required NativeManagerSourceServices<T>.Vehicle Source { get; init; }
        public required NativeVehicleChannelPublication Channels { get; init; }
        public required NativeVehicleControlOwner Controls { get; init; }
        public required NativeEngineControlTick.Services TickServices { get; init; }
        public required Func<byte> GuardFlag { get; init; }
        public required Func<byte> AudioSelectionFlag { get; init; }
        public required Action<byte> StopRequestReceiver { get; init; }
        public required Func<double> EffortAdmission { get; init; }
        public required Func<double> Force { get; init; }
        public required Func<float> SpecificationScale { get; init; }
        public required Func<float> PriorEffort { get; init; }
        public required Func<float> Throttle { get; init; }
        public required Func<Action<uint,uint>?> FirstMaskReceiver { get; init; }
        public required Func<Action<uint,uint>?> SecondMaskReceiver { get; init; }
        public required Action<byte> MemberFlagReceiver { get; init; }
        public required Func<NativeVehicleSecondaryControl.Body?> SecondaryBody { get; init; }
        public required Func<double> SecondaryDivisor { get; init; }
        public required Action<uint,float> SecondaryPublication { get; init; }
    }

    /// <summary>Unrecovered/loaded service boundaries are mandatory. Receivers
    /// run synchronously on the simulation thread and must apply stores before
    /// returning. Frame commands and successful empty receivers are invalid.</summary>
    public sealed class Services
    {
        /// <summary>member+0xb5f: the nearest-member audio-selection INPUT gate (the +0x8d0
        /// byte is the selection OUTPUT written by 0x521074).</summary>
        public required Func<T,byte> SoundGate { get; init; }
        public required NativeTrainManagerSchedule<T>.WorldState World { get; init; }
        public required Func<IReadOnlyList<T>> Members { get; init; }
        public required Func<T,Vehicle> VehicleOwner { get; init; }
        public Func<T,float>? RetainedVehicleSpeed { get; init; }
        public required Func<uint> DeclaredMemberCount { get; init; }
        public required Func<bool> HasRoot { get; init; }
        public required Func<float> Clock { get; init; }
        public required Func<byte> DriverMode { get; init; }
        public required Func<NativeScriptOwnerReference> DriverOwner { get; init; }
        public required Action GuardRequest { get; init; }
        public required Action<uint> ModeReceiver { get; init; }
        public required Action<string,string> SpeedMessage { get; init; }
        public required Action<NativeManagerThresholds.Entry,string> ThresholdMessage { get; init; }
        public required Action<NativeManagerThresholds.Reference> DeleteThresholdReference { get; init; }
        public required Action<object> ReleaseParameter { get; init; }
        public required Action<object> RetainParameter { get; init; }
        public required Func<float,NativeManagerSourceServices<T>.Cursor> SpeedQuery { get; init; }
        public required Func<float> TargetSpatialDistance { get; init; }
        public required Action ClearTargetReference { get; init; }
        public required Func<float,float> LibrarySqrt { get; init; }
        public required Func<float,float,float> Power { get; init; }
        public required Func<Camera?> DriverCamera { get; init; }
        public required Action<uint,uint,float> PublishAudioSelection { get; init; }
        // Production can publish through one fresh live-membership index after
        // all point queries. Arbitrary callback hosts retain per-member dispatch.
        public Action<IReadOnlyList<NativeManagerDriverSpatial.Member>,uint>? PublishAudioSelectionBatch {get;init;}
        public bool ParallelSpatial930 {get;init;}
        public required Action<uint,float> RequestTrackAudio { get; init; }
        public required Action CancelAudioResources { get; init; }
        public required Action<bool> PublishExternalOwner { get; init; }
        public required NativeConsistFollowup FollowupOwner { get; init; }
        public required Action<T,float> FirstPost { get; init; }
        public required Action<T,float> SecondPost { get; init; }
        public required Func<bool> DeferredReady { get; init; }
        public required Action Deferred { get; init; }
    }
    /// <summary>The decoded world+0x20 camera owner shape: the live camera position in
    /// native spatial coordinates and its 720 m driver sector. The optional yaw/pitch/zoom
    /// carry the decoded camera-target fields (+0x1ac/+0x1b0/+0x1b4, radians and float) so
    /// the one camera service that publishes this snapshot also owns the orientation state.</summary>
    public readonly record struct Camera(NativeSpatialPosition Position,short DriverSectorX,short DriverSectorY)
    {
        public float Yaw { get; init; }
        public float Pitch { get; init; }
        public float Zoom { get; init; }
    }

    private readonly Services services;
    private readonly NativePostedMessageCallbacks messages;
    private readonly NativeManagerMain<T> main;
    private readonly NativeTrainManagerSchedule<T> post;
    // Scratch storage, not cached member facts. Every call still snapshots the
    // live owner provider and rebuilds all query keys before invoking receivers.
    private sealed class MemberPreparation
    {
        internal int InUse;
        internal readonly Dictionary<uint,Vehicle> ByIdentity=[];
        internal readonly Dictionary<NativeMotionVehicle,Vehicle> ByMotion=[];
        internal uint[] Identities=[];
        internal NativeManagerDriverSpatial.Member[] Spatial=[];
        internal Vehicle[] Owners=[];
    }
    private readonly MemberPreparation flagPreparation=new();
    private readonly MemberPreparation spatialPreparation=new();
    private readonly MemberPreparation displacementPreparation=new();
    private sealed class MassPreparation
    {
        internal int InUse;
        internal NativeManagerBrakeDynamics.Vehicle[] Rows=[];
    }
    private readonly MassPreparation massPreparation=new();
    private readonly Func<T,NativeManagerBrakeDynamics.Vehicle> massSelector;
    private readonly Func<T,Vehicle> ownerSelector;

    private static MemberPreparation AcquirePreparation(MemberPreparation retained)
    {
        // Synchronous callbacks can reenter the same manager. An overlapping
        // invocation gets private storage instead of overwriting the outer pass.
        if(System.Threading.Interlocked.CompareExchange(ref retained.InUse,1,0)==0)return retained;
        return new(){InUse=1};
    }
    private static void ReleasePreparation(MemberPreparation preparation)
    {
        // Do not retain physical cars after a split, deletion or failed callback.
        preparation.ByIdentity.Clear();preparation.ByMotion.Clear();
        preparation.Owners.AsSpan().Clear(); // Release car references after split/error/reentry.
        System.Threading.Volatile.Write(ref preparation.InUse,0);
    }
    private bool disposed;
    public NativeManagerControlGraph Graph { get; }
    public NativeManagerSourceServices<T> Source { get; }
    public NativeManagerMain<T>.Services MainServices { get; }
    /// <summary>The retained recurring consist-position follow-up (0x571274).</summary>
    public NativeConsistFollowup FollowupOwner => services.FollowupOwner;

    public NativeManagerProductionServices(NativeManagerControlGraph graph,
        NativeManagerSourceServices<T> source,NativePostedMessages.Sender sender,Services services)
    {
        if(services.FollowupOwner.ManagerId!=sender.Identity)
            throw new InvalidDataException("Consist follow-up has a different manager identity.");
        Graph=graph;Source=source;this.services=services;massSelector=PrepareMass;ownerSelector=Owner;
        messages=new(()=>sender,()=>sender.Identity,()=>0);
        main=new(graph);post=new(graph.State){World=services.World};
        MainServices=new()
        {
            WorldPaused=()=>services.World.PausedPhase,Members=services.Members,
            PublishChannels=(member,_)=>PublishChannels(member),
            Speed=member=>Owner(member).Source.Geometry.Speed,
            Reversed=member=>Owner(member).Source.Reversed(),
            NearbyLimits=()=>Source.NearbyLimits(Graph.State),SpeedMessage=services.SpeedMessage,
            UpdateThresholds=()=>Graph.Thresholds.Update(services.ThresholdMessage,
                services.DeleteThresholdReference,services.ReleaseParameter,services.RetainParameter),
            CreateMessage=messages.Create,EnqueueMessage=messages.Enqueue,ReleaseMessage=messages.Release,
            GuardFlag=member=>Owner(member).GuardFlag(),GuardRequest=services.GuardRequest,
            // Main's historical delegate name is misleading: 0x57ff48 calls
            // 0x568b70, not a demand setter. r1 is a raw request word (zero).
            ThrottleReceiver=request=>NativeMovementStopReceiver.Apply(Graph.State.Demand,
                Graph.State.SignedSpeed,unchecked((byte)BitConverter.SingleToUInt32Bits(request)),
                services.Members().Select(member=>Owner(member).StopRequestReceiver)),
            Braking=Graph.Brakes.ReportsBraking,
            Clock=services.Clock,Derailed=member=>Owner(member).Source.Failure.Derailed,
            DriverOwner=services.DriverOwner,DriverMode=services.DriverMode,ModeReceiver=services.ModeReceiver,
            PublishMask=(member,mask)=>
            {
                var v=Owner(member);NativeManagerMemberControl.PublishMask(mask,v.FirstMaskReceiver,v.SecondMaskReceiver);
            },
            EnableMemberFlag=SetMemberFlag,
            Power=services.Power,UpdateMass=UpdateMass,RequestSpeed=_=>RequestSpeed(),
            RearFlag=(member,value)=>Owner(member).Source.Limits.RearEnabled=value!=0,
            FrontFlag=(member,value)=>Owner(member).Source.Limits.FrontEnabled=value!=0,
            ScanLimits=tip=>Source.ScanLimits(Graph.State,tip),ProduceContacts=Source.ProduceContacts,
            PublishContacts=Source.PublishContacts,UpdateVehicleControls=UpdateControls,
            DriverSpatial=dt=>DriverSpatial(dt),ExternalDisplacement=ExternalDisplacement
        };
    }

    private Vehicle Owner(T member)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        var v=services.VehicleOwner(member);
        if(!EqualityComparer<T>.Default.Equals(v.Source.Member,member))
            throw new InvalidDataException("Foreign native manager vehicle owner.");
        if(!ReferenceEquals(v.Source,Source.Owner(member)))
        {
            var query=Source.Owner(member);
            throw new InvalidOperationException(
                "Main and query services have different per-car owners: vehicle record owns "
                +v.Source.Identity+" (record hash "+v.Source.GetHashCode()+", geometry hash "
                +v.Source.Geometry.GetHashCode()+"), query owns "+query.Identity
                +" (record hash "+query.GetHashCode()+", geometry hash "
                +query.Geometry.GetHashCode()+") for member '"+member+"'.");
        }
        return v;
    }

    private void PublishChannels(T member)
    {
        var v=Owner(member);v.Channels.ResetByte=0;v.Channels.Disabled=v.Source.Failure.Derailed;
        if(v.Channels.Disabled!=0)return;
        float speed=services.RetainedVehicleSpeed?.Invoke(member) ?? v.Source.Geometry.Speed;
        double admission=v.EffortAdmission();
        if(!(admission>0)){v.Channels.Publish(speed,admission,0,0,0,0);return;}
        v.Channels.Publish(speed,admission,v.Force(),v.SpecificationScale(),v.PriorEffort(),v.Throttle());
    }

    private NativeManagerBrakeDynamics.Vehicle PrepareMass(T member)
    {
        var v=Owner(member).Source;
        return new NativeManagerBrakeDynamics.Vehicle(v.Identity,v.Grade(),v.Reversed(),v.Mass());
    }

    private void UpdateMass()
    {
        var members=services.Members();
        if(members is not T[]&&members is not List<T>)
        {
            // Retain the exact LINQ/provider path for arbitrary lists, including
            // their Count/index/enumeration effects and refusal boundaries.
            Graph.Brakes.UpdateWeightedMass(members.Select(massSelector).ToArray(),services.DeclaredMemberCount());return;
        }
        var preparation=System.Threading.Interlocked.CompareExchange(ref massPreparation.InUse,1,0)==0?
            massPreparation:new MassPreparation{InUse=1};
        try
        {
            // Match .NET8 SelectArray/SelectList.ToArray's captured live source
            // span, even when a getter mutates/reallocates the original List.
            ReadOnlySpan<T> source=members is T[] array?array:System.Runtime.InteropServices.CollectionsMarshal.AsSpan((List<T>)members);
            int count=source.Length;
            if(preparation.Rows.Length<count)preparation.Rows=new NativeManagerBrakeDynamics.Vehicle[Math.Max(count,Math.Max(8,preparation.Rows.Length*2))];
            for(int i=0;i<count;i++)preparation.Rows[i]=PrepareMass(source[i]);
            uint declared=services.DeclaredMemberCount(); // AFTER every original live getter.
            Graph.Brakes.UpdateWeightedMassSpan(preparation.Rows.AsSpan(0,count),declared);
        }
        finally
        {
            preparation.Rows.AsSpan().Clear();System.Threading.Volatile.Write(ref preparation.InUse,0);
        }
    }

    private void SetMemberFlag(byte requested)
    {
        var preparation=AcquirePreparation(flagPreparation);
        try
        {
            var ordered=SnapshotOwners(preparation);
            foreach(var v in ordered)preparation.ByIdentity.Add(v.Source.Identity,v);
            if(preparation.Identities.Length!=ordered.Count)preparation.Identities=new uint[ordered.Count];
            for(int i=0;i<ordered.Count;i++)preparation.Identities[i]=ordered[i].Source.Identity;
            Graph.Members.SetFlag(requested,preparation.Identities,
                (identity,value)=>preparation.ByIdentity[identity].MemberFlagReceiver(value));
        }
        finally{ReleasePreparation(preparation);}
    }

    private ArraySegment<Vehicle> SnapshotOwners(MemberPreparation preparation)
    {
        var members=services.Members();
        if(members is not T[]&&members is not List<T>)
        {
            preparation.Owners=members.Select(ownerSelector).ToArray();
            return new(preparation.Owners);
        }
        ReadOnlySpan<T> source=members is T[] array?array:System.Runtime.InteropServices.CollectionsMarshal.AsSpan((List<T>)members);
        int count=source.Length;
        if(preparation.Owners.Length<count)preparation.Owners=new Vehicle[Math.Max(count,Math.Max(8,preparation.Owners.Length*2))];
        for(int i=0;i<count;i++)preparation.Owners[i]=Owner(source[i]);
        return new(preparation.Owners,0,count);
    }

    private void RequestSpeed()
    {
        Graph.Speed.Request(services.HasRoot(),services.DeclaredMemberCount(),()=>
        {
            var ordered=services.Members();
            if(ordered.Count==0)throw new InvalidDataException("Declared native members have no first owner.");
            var v=Owner(ordered[0]).Source;var physics=v.Physics();
            return (physics is not null,physics?.Momentum??0,v.Mass());
        },()=>Owner(services.Members()[0]).Source.Reversed(),signedSpeed=>
        {
            var cursor=services.SpeedQuery(signedSpeed);
            return Graph.Speed.Scan(signedSpeed,0,()=>Source.NextSpeed(cursor),speed=>
                Graph.Target.Apply(speed,signedSpeed,Graph.Profile,services.TargetSpatialDistance,
                    services.ClearTargetReference,messages.Create,messages.Enqueue,messages.Release,
                    services.LibrarySqrt),services.LibrarySqrt);
        },services.LibrarySqrt);
    }

    /// <summary>Acceptance surface: run the decoded speed-demand request/scan once over the
    /// real producers and return the resulting manager demand (always in [0,1]). This is the
    /// same <see cref="RequestSpeed"/> the main phase runs when manager+0x1c8 is set; it is
    /// exposed so the demand policy can be measured without advancing a frame that reaches an
    /// unrelated unrecovered SecondPost branch.</summary>
    public float RunSpeedDemandScan()
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        RequestSpeed();
        return Graph.State.Demand;
    }

    private void UpdateControls(T member,float dt)
    {
        var v=Owner(member);
        if(!ReferenceEquals(v.Controls.SharedControls,Graph.EngineControls)||
            !ReferenceEquals(v.TickServices.SharedControls(),Graph.EngineControls))
            throw new InvalidOperationException("Vehicle controls must alias the current manager graph"+
                " (member '"+member+"', control owner "+
                (ReferenceEquals(v.Controls.SharedControls,Graph.EngineControls)?"alias":"FOREIGN")+
                ", tick services "+
                (ReferenceEquals(v.TickServices.SharedControls(),Graph.EngineControls)?"alias":"FOREIGN")+
                ", graph "+Graph.GetHashCode()+").");
        if(v.Source.Physics() is { } physics&&!ReferenceEquals(v.Controls.Tick.Impulses,physics))
            throw new InvalidOperationException("Vehicle tick and movement have different momentum owners.");
        v.Controls.Update(dt,v.TickServices,v.SecondaryBody,v.SecondaryDivisor,v.SecondaryPublication);
    }

    private void DriverSpatial(float dt)
    {
        var camera=services.DriverCamera();if(camera is null)return;
        var preparation=AcquirePreparation(spatialPreparation);
        try
        {
            var ordered=SnapshotOwners(preparation);
            foreach(var v in ordered)preparation.ByIdentity.Add(v.Source.Identity,v);
            if(preparation.Spatial.Length!=ordered.Count)
                preparation.Spatial=new NativeManagerDriverSpatial.Member[ordered.Count];
            // Preserve the original two-pass order: validate all identity keys,
            // then read every live derail/sound gate before point callbacks.
            for(int i=0;i<ordered.Count;i++)
            {
                var v=ordered[i];
                preparation.Spatial[i]=new(v.Source.Identity,v.Source.Failure.Derailed,
                    services.SoundGate(v.Source.Member));
            }
            NativeManagerDriverSpatial.UpdateWithBatch(true,camera.Value.Position,camera.Value.DriverSectorX,camera.Value.DriverSectorY,
                preparation.Spatial,
                member=>Source.Position(preparation.ByIdentity[member.Identity].Source.Member),services.PublishAudioSelection,
                identity=>services.RequestTrackAudio(identity,dt),services.CancelAudioResources,
                services.LibrarySqrt,services.PublishAudioSelectionBatch,services.ParallelSpatial930);
        }
        finally{ReleasePreparation(preparation);}
    }

    private void ExternalDisplacement(float dt)
    {
        var preparation=AcquirePreparation(displacementPreparation);
        try
        {
            var ordered=SnapshotOwners(preparation);
            foreach(var v in ordered)preparation.ByMotion.Add(v.Source.Geometry.Motion,v);
            bool active=false;
            try
            {
                Graph.External.Step(dt,ordered.Select(v=>v.Source.Geometry.Motion),
                    motion=>NativeManagerExternalDisplacement.QueryOrientation(preparation.ByMotion[motion].Source.Reversed()),
                    value=>{active=value;services.PublishExternalOwner(value);});
            }
            finally {if(active)services.PublishExternalOwner(false);}
        }
        finally{ReleasePreparation(preparation);}
    }

    /// <summary>Use this pair when composing a standalone fixed-world owner.
    /// NativeProductionWorld instead consumes MainServices and the post methods
    /// separately; never run both entry paths on the same step.</summary>
    public bool UpdateMainImmediatelyPost(float dt)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        bool admitted=main.Update(dt,MainServices);
        Post(dt);return admitted;
    }
    public bool Post(float dt)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        post.Members.Clear();post.Members.AddRange(services.Members());
        return post.PostUpdate(dt,Followup,services.FirstPost,services.SecondPost,
            services.DeferredReady,services.Deferred);
    }
    public void Followup(float dt)=>services.FollowupOwner.Update(dt,services.Power);
    public void Dispose(){if(disposed)return;disposed=true;messages.Dispose();}
}
