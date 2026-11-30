namespace TrainzLab.Engine;

/// <summary>Original 0x57fb54 admission and complete main phase order. Recovered
/// scalar/control/event owners share one graph. The required services own live
/// vehicles, loaded queries, synchronous VM callbacks and resource lifetimes;
/// this orchestrator does not manufacture those inputs or enable game authority.</summary>
public sealed class NativeManagerMain<T>(NativeManagerControlGraph graph)
{
    public sealed class Services
    {
        public required Func<byte> WorldPaused { get; init; }
        public required Func<IReadOnlyList<T>> Members { get; init; }
        public required Action<T,float> PublishChannels { get; init; }
        public required Func<T,float> Speed { get; init; }
        public required Func<T,byte> Reversed { get; init; }
        public required Action NearbyLimits { get; init; }
        public required Action<string,string> SpeedMessage { get; init; }
        public required Action UpdateThresholds { get; init; }
        public required Func<string,string,bool> CreateMessage { get; init; }
        public required Action<string> EnqueueMessage { get; init; }
        public required Action<string> ReleaseMessage { get; init; }
        public required Func<T,byte> GuardFlag { get; init; }
        public required Action GuardRequest { get; init; }
        // Historical callback name retained for existing comparison hosts.
        // Native 0x57ff48 actually calls stop-request publisher 0x568b70 with
        // raw r1=0; it does not synchronously reset manager +0xc4 demand.
        public required Action<float> ThrottleReceiver { get; init; }
        public required Func<bool> Braking { get; init; }
        public required Func<float> Clock { get; init; }
        public required Func<T,byte> Derailed { get; init; }
        public required Func<NativeScriptOwnerReference> DriverOwner { get; init; }
        public required Func<byte> DriverMode { get; init; }
        public required Action<uint> ModeReceiver { get; init; }
        public required Action<T,uint> PublishMask { get; init; }
        public required Action<byte> EnableMemberFlag { get; init; }
        public required Func<float,float,float> Power { get; init; }
        public required Action UpdateMass { get; init; }
        public required Action<float> RequestSpeed { get; init; }
        public required Action<T,byte> RearFlag { get; init; }
        public required Action<T,byte> FrontFlag { get; init; }
        public required Action<bool> ScanLimits { get; init; }
        public required Action ProduceContacts { get; init; }
        public required Action PublishContacts { get; init; }
        public required Action<T,float> UpdateVehicleControls { get; init; }
        public required Action<float> DriverSpatial { get; init; }
        public required Action<float> ExternalDisplacement { get; init; }
    }

    public NativeManagerControlGraph Graph { get; } = graph;

    public bool MeasureFrameTimings83 {get;set;}
    public NativeFrameTimings83 LastTimings83 {get;private set;}

    public bool Update(float dt, Services services)
    {
        bool measure=MeasureFrameTimings83;var timing=default(NativeFrameTimings83);
        long stamp=measure?System.Diagnostics.Stopwatch.GetTimestamp():0;
        double TakeTime(){if(!measure)return 0;long now=System.Diagnostics.Stopwatch.GetTimestamp();double ms=(now-stamp)*1000d/System.Diagnostics.Stopwatch.Frequency;stamp=now;return ms;}
        LastTimings83=default;
        var state=Graph.State;
        if(services.WorldPaused()!=0 || state.Frozen!=0)return false;
        state.Timer-=dt;
        state.PostPending=1;
        {
            var members=services.Members();
            for(int i=0;i<members.Count;i++)services.PublishChannels(members[i],dt);
        }
        var first=services.Members();
        if(first.Count==0)state.SignedSpeed=0;
        else
        {
            T lead=first[0];state.SignedSpeed=services.Speed(lead);
            if(services.Reversed(lead)!=0)state.SignedSpeed=-state.SignedSpeed;
        }
        timing.Channels=TakeTime();
        services.NearbyLimits();
        timing.Nearby=TakeTime();
        // Native s17 retains this magnitude across the intervening callbacks.
        float magnitude=MathF.Abs(state.SignedSpeed);
        Graph.SpeedEvents.Update(state.SignedSpeed,services.SpeedMessage);
        services.UpdateThresholds();
        Graph.Movement.Update(magnitude,services.CreateMessage,services.EnqueueMessage,services.ReleaseMessage);
        if(state.Demand>.1875f)
        {
            bool guard=false;
            var members=services.Members();
            for(int i=0;i<members.Count;i++)if(services.GuardFlag(members[i])!=0){guard=true;break;}
            if(guard){services.GuardRequest();services.ThrottleReceiver(0);}
        }
        Graph.Timed.Update(services.Braking,services.Clock,services.CreateMessage,services.EnqueueMessage,services.ReleaseMessage);
        state.Damping*=.9f;
        bool allDerailed=true;
        var candidates=services.Members();
        for(int i=0;i<candidates.Count;i++)if(services.Derailed(candidates[i])==0){allDerailed=false;break;}
        if(allDerailed){state.GraceEnabled=0;state.GraceTimer=0;state.Demand=0;}
        var owner=services.DriverOwner();
        if(owner.IsLive() || owner.ExpiredAdmission()!=0)
        {
            uint? desired=NativeManagerDriverPolicy.DesiredMode(owner,services.DriverMode(),state.ControlType,state.Hold,state.ForceEnabled);
            if(desired is { } mode)Graph.Control.UpdateMode(mode,services.ModeReceiver);
        }
        timing.Events=TakeTime();
        {
            var members=services.Members();
            for(int i=0;i<members.Count;i++)services.PublishMask(members[i],state.Parameter);
        }
        Graph.Control.UpdateControl(dt,services.EnableMemberFlag,services.Power);
        services.UpdateMass();
        if(state.ForceEnabled!=0){services.RequestSpeed(dt);state.Hold=0;}
        else
        {
            // The original calls powf even though it discards the return here.
            _=services.Power(.4f,dt);
            state.UnforcedWord1d8=0;state.UnforcedSpeed1dc=state.SignedSpeed;
        }
        timing.Power=TakeTime();
        // The Limits timer covers the whole limit cycle: member flag resets, both directed
        // scans and contact production/publication. The 1000 m object walk is not separable
        // from contact work in that total, so with timings on each stage is charged separately
        // before any traversal strategy is changed. With timings off the exact service
        // delegates are passed through and nothing is allocated.
        Action<bool> scanLimits=services.ScanLimits;
        Action produceContacts=services.ProduceContacts,publishContacts=services.PublishContacts;
        double limitScan=0,limitContacts=0;
        if(measure)
            (limitScan,limitContacts)=UpdateMeasuredLimits(state,services);
        else NativeManagerLimitCycle.Update(state,services.Members(),services.RearFlag,services.FrontFlag,
            scanLimits,produceContacts,publishContacts);
        timing.Limits=TakeTime();
        timing.LimitScan=limitScan;
        timing.LimitContacts=limitContacts;
        timing.LimitFlags=Math.Max(0,timing.Limits-limitScan-limitContacts);
        if(state.Mode==1)Graph.Manual.Update(services.DriverOwner(),state.ControlType,state.ForceEnabled,state.Demand);
        Graph.Members.TickPulse(dt);
        {
            var members=services.Members();
            for(int i=0;i<members.Count;i++)services.UpdateVehicleControls(members[i],dt);
        }
        timing.Controls=TakeTime();
        services.DriverSpatial(dt);
        services.ExternalDisplacement(dt);
        timing.Spatial=TakeTime();LastTimings83=timing;
        return true;

    }

    // Keep the existing opt-in timing adapters out of the ordinary tick's
    // closure scope. No delegates are constructed for these timers when off.
    private static (double Scan,double Contacts) UpdateMeasuredLimits(NativeManagerState state,Services services)
    {
        double limitScan=0,limitContacts=0;
        Action<bool> scan=tip=>
        {
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            services.ScanLimits(tip);
            limitScan+=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        };
        Action produce=()=>
        {
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            services.ProduceContacts();
            limitContacts+=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        };
        Action publish=()=>
        {
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            services.PublishContacts();
            limitContacts+=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        };
        NativeManagerLimitCycle.Update(state,services.Members(),services.RearFlag,services.FrontFlag,scan,produce,publish);
        return(limitScan,limitContacts);
    }
}
