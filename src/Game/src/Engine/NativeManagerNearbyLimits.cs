namespace TrainzLab.Engine;

/// <summary>Original 0x56f2d8's two 20-metre endpoint scans. Endpoint selection
/// and iterator setup are caller-owned; supplied values are raw object metadata
/// and walked distance, not final manager limits. This owner changes the limit,
/// never the train's maximum-speed specification.</summary>
public static class NativeManagerNearbyLimits
{
    public readonly record struct Object(uint Identity,ulong Flags,float Speed);
    public readonly record struct QueryResult(Object? Object,float Distance);
    public static void Update(NativeManagerState state,Func<QueryResult> rear,
        Func<QueryResult> front,Func<uint,bool> rearFacing,Func<uint,bool> frontFacing)
    {
        Scan(rear,rearFacing,true);
        Scan(front,frontFacing,false);
        void Scan(Func<QueryResult> next,Func<uint,bool> facing,bool minimum)
        {
            while(true)
            {
                var q=next();if(q.Object is not { } o)return;
                if(!(q.Distance<20f)||(o.Flags&0x2000)==0||facing(o.Identity))continue;
                if(minimum?state.Limit>o.Speed:state.Limit<o.Speed)state.Limit=o.Speed;
            }
        }
    }
}
