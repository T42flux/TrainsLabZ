namespace TrainzLab.Engine;

/// <summary>Original SceneryWithTrack trigger windows. Constructor4c4174
/// passes outer50 and the source attached-trigger radius to3624e8. The
/// supplied positions and actual vehicle identities are the owning inputs.</summary>
internal sealed class NativeIndustryTriggers83
{
    internal sealed record Vehicle(uint Identity,uint Manager,NativeSpatialPosition Position,bool Stopped);
    internal sealed record SavedWindow(int Industry,string Trigger,NativeTrackTriggerWindow.Snapshot State);
    internal sealed record Saved(string SourceSha256,SavedWindow[] Windows);
    private sealed record Binding(NativeIndustrySource83.Industry Industry,NativeIndustrySource83.Trigger Trigger,uint Actor,
        NativeSpatialPosition Position,NativeTrackTriggerWindow Window);
    private readonly NativeIndustrySource83 source;
    private readonly List<Binding> windows=[];
    private readonly Func<IReadOnlyList<Vehicle>> vehicles;
    private readonly Action<uint,uint,string,string> post;
    internal event Action<int,string,uint,string>? OriginalEvent;
    internal NativeIndustryTriggers83(NativeIndustrySource83 source,IReadOnlyDictionary<int,uint> actors,
        Func<IReadOnlyList<Vehicle>> vehicles,Action<uint,uint,string,string> post)
    {
        this.source=source;this.vehicles=vehicles;this.post=post;
        foreach(var industry in source.Industries)
            foreach(var trigger in industry.Triggers)
            {
                var local=industry.Attachments[trigger.Attachment].Position;double c=Math.Cos(industry.Rotation),s=Math.Sin(industry.Rotation);
                var p=industry.Position;var world=new NativeSpatialPosition(p.SectorX,p.SectorY,
                    p.X+(float)(local[0]*c-local[1]*s),p.Y+(float)(local[0]*s+local[1]*c),p.Z+local[2]);
                uint identity=actors[industry.RecordOffset];
                windows.Add(new(industry,trigger,identity,world,NativeTrackTriggerWindow.FromTrackside(identity,50,trigger.Radius,false)));
            }
    }
    internal void Tick(int industryOffset,float dt,int frame,float clock)
    {
        var actual=vehicles();
        // build93-fix1: reuse the identity set unless re-entered from a callback.
        var identities=tickDepth93==0?tickIdentities93:new HashSet<uint>();identities.Clear();
        for(int i=0;i<actual.Count;i++)identities.Add(actual[i].Identity);
        tickDepth93++;var previousResolve93=resolveSet93;resolveSet93=identities;
        try
        {
        for(int w93=0;w93<windows.Count;w93++)
        {
            var binding=windows[w93];if(binding.Industry.RecordOffset!=industryOffset)continue;
            foreach(var car in actual)
            {
                var d=NativeManagerTargetDistance.Delta(binding.Position,car.Position);
                float square=d.Y*d.Y;square+=d.X*d.X;square+=d.Z*d.Z;
                binding.Window.ObserveSquared(car.Identity,square,(byte)(car.Stopped?1:0),clock);
            }
            foreach(var e in binding.Window.Tick(dt,frame,resolve93??=id=>new(resolveSet93!.Contains(id))))
            {
                bool toCar=e.Source==binding.Actor;
                post(e.Source,e.Destination,toCar?"SceneryTrigger":"Object",e.Minor);
                if(toCar)OriginalEvent?.Invoke(industryOffset,binding.Trigger.Name,e.Destination,e.Minor);
            }
        }
        }
        finally{tickDepth93--;resolveSet93=previousResolve93;}
    }
    private HashSet<uint>? resolveSet93;
    private Func<uint,NativeTrackTriggerWindow.Actor>? resolve93;
    private readonly HashSet<uint> tickIdentities93=new();
    private int tickDepth93;
    internal bool Contains(int industryOffset,IEnumerable<uint> members,bool inner)
    {
        var ids=members.ToHashSet();
        return windows.Any(w=>w.Industry.RecordOffset==industryOffset&&w.Window.ContainsAny98(ids,inner));
    }
    internal string? InnerTriggerContaining(int industryOffset,uint actor)
        =>windows.FirstOrDefault(w=>w.Industry.RecordOffset==industryOffset&&w.Window.ContainsInner98(actor))?.Trigger.Name;
    internal void Replay(int industryOffset,IEnumerable<uint> members,bool includeInner)
    {
        var current=vehicles().Select(v=>v.Identity).ToHashSet();var ids=members.ToHashSet();
        foreach(var binding in windows.Where(w=>w.Industry.RecordOffset==industryOffset))
        {
            var state=binding.Window.Capture();
            foreach(var (rows,minor) in new[]{(state.Outer,"Enter"),(includeInner?state.Inner:[],"InnerEnter")})
                foreach(var row in rows.Where(r=>ids.Contains(r.Actor)&&current.Contains(r.Actor)))
                {
                    post(binding.Actor,row.Actor,"SceneryTrigger",minor);post(row.Actor,binding.Actor,"Object",minor);
                    OriginalEvent?.Invoke(industryOffset,binding.Trigger.Name,row.Actor,minor);
                }
        }
    }
    internal Saved Capture()=>new(source.SourceSha256,windows.Select(w=>new SavedWindow(w.Industry.RecordOffset,w.Trigger.Name,w.Window.Capture())).ToArray());
    internal void Restore(Saved saved)
    {
        if(saved is null||saved.SourceSha256!=source.SourceSha256||saved.Windows is null||saved.Windows.Length!=windows.Count||
            saved.Windows.Any(w=>w?.State is null)||
            saved.Windows.Select(w=>(w.Industry,w.Trigger)).Distinct().Count()!=windows.Count)
            throw new InvalidDataException("Original industry trigger checkpoint has different source identities.");
        var prepared=new List<(Binding Binding,NativeTrackTriggerWindow.Snapshot State)>();
        foreach(var window in saved.Windows)
        {
            var own=windows.SingleOrDefault(w=>w.Industry.RecordOffset==window.Industry&&w.Trigger.Name==window.Trigger)
                ??throw new InvalidDataException("Checkpoint contains a foreign original industry trigger.");
            var expected=own.Window.Capture();var state=window.State;
            if(state.OuterSquared!=expected.OuterSquared||state.InnerSquared!=expected.InnerSquared||state.InnerEnabled!=expected.InnerEnabled)
                throw new InvalidDataException("Original industry trigger source ranges changed.");
            new NativeTrackTriggerWindow(own.Actor).Restore(state);prepared.Add((own,state));
        }
        foreach(var pair in prepared)pair.Binding.Window.Restore(pair.State);
    }
}
