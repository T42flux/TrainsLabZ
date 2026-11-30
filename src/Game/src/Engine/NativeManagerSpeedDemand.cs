namespace TrainzLab.Engine;

/// <summary>Recovered 0x57f010 ordered obstacle consumer and 0x57f9e0
/// request publication. Query traversal, loaded specification lifetime, driver
/// pending-command services and authored coordinate ownership remain explicit.
/// Inputs are object metadata and query distances, never speed-demand results.</summary>
public sealed class NativeManagerSpeedDemand
{
    private readonly NativeManagerState state;
    public NativeManagerSpeedDemand(NativeManagerState? state=null)
    { this.state=state??new();Profile=new(this.state); }
    public float Limit { get=>state.Limit; set=>state.Limit=value; } // +180
    public float Advisory { get=>state.Advisory; set=>state.Advisory=value; } // +1a0
    public uint Policy { get=>state.Policy; set=>state.Policy=value; } // +1e0
    public uint LimitingObject { get=>state.LimitingObject; set=>state.LimitingObject=value; } // +17c
    public uint Parameter { get=>state.Parameter; set=>state.Parameter=value; } // +18c
    public float Scale { get=>state.Scale; set=>state.Scale=value; } // +e4
    public float Demand { get=>state.Demand; set=>state.Demand=value; } // +c4
    public uint Reverser { get=>state.Reverser; set=>state.Reverser=value; } // +a8
    public NativeManagerDemandProfile Profile { get; }
    public readonly record struct Obstacle(uint Identity,ulong Flags,bool Facing,
        float Speed,bool HasSignalSpec,uint SignalAspect,uint SignalPolicy,
        bool SameManager,bool HasVehicleSpec,float FrontSpan,float RearSpan);
    public readonly record struct QueryResult(Obstacle? Object,float Distance);

    public float Scan(float signedSpeed,byte queryDirection,Func<QueryResult> next,
        Func<float,float> pendingCommand,Func<float,float>? librarySqrt=null)
    {
        float speed=Advisory<Limit && (double)Advisory>.01 ? Advisory:Limit;
        if(speed<1)speed=0;
        uint policy=Policy;bool adjusted=policy!=2;
        if(adjusted)speed=Profile.AdjustSpeed(speed);
        if(policy==0)policy=1;
        float target=speed;bool signalSeen=false;
        while(true)
        {
            var q=next();float distance=q.Distance;
            if(distance>=1000)break;
            uint identity=0;
            if(q.Object is { } o)
            {
                identity=o.Identity;
                bool pending=false;
                if((o.Flags&0x2000)!=0)
                {
                    pending=o.Facing;
                    if(pending)
                    {
                        target=o.Speed;
                        if(policy==2)adjusted=false;
                        else{target=Profile.AdjustSpeed(target);adjusted=true;}
                    }
                }
                if((o.Flags&0x1000)!=0 && o.Facing && o.HasSignalSpec && o.SignalAspect==0)
                {
                    if(!signalSeen){Policy=o.SignalPolicy;signalSeen=true;}
                    policy=o.SignalPolicy;
                    if(policy==0){pending=true;target=0;}
                    else if(!adjusted && policy!=2){target=Profile.AdjustSpeed(target);adjusted=true;pending=true;}
                }
                if((o.Flags&0x40000)!=0 && !o.SameManager)
                {
                    if(o.HasVehicleSpec)distance-=o.Facing?o.RearSpan:o.FrontSpan;
                    distance-=20;policy=0;target=0;pending=true;
                }
                else if(!pending)continue;
            }
            else{distance-=20;policy=0;target=0;}
            distance-=Profile.GetClearance();
            float candidate=Profile.ApproachSpeed(distance,target,librarySqrt);
            if(speed>candidate){LimitingObject=identity;speed=candidate;}
            if(target!=0)continue;
            if(speed>signedSpeed && signedSpeed+1>speed)speed=signedSpeed;
            break;
        }
        speed=pendingCommand(speed);
        return speed<0?0:speed;
    }

    public void Request(bool hasRoot,uint declaredMembers,Func<(bool HasPhysics,double Momentum,double Mass)> firstPhysics,
        Func<byte> firstReversed,Func<float,float> query,Func<float,float>? librarySqrt=null)
    {
        LimitingObject=0;
        if(!hasRoot || declaredMembers==0)return;
        if(Parameter==0)Parameter=1;
        var p=firstPhysics();float speed=p.HasPhysics?(float)(p.Momentum/p.Mass):0;
        if(firstReversed()!=0)speed=-speed;
        float queried=query(speed);
        float radicand=queried/Scale;
        float demand=MathF.Sqrt(radicand);
        if(float.IsNaN(demand) && librarySqrt is not null)demand=librarySqrt(radicand);
        Demand=demand>0?(demand>1?1:demand):0;
        Reverser=2;
    }
}
