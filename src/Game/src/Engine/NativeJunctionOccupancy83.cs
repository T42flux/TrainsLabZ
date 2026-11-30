namespace TrainzLab.Engine;

/// <summary>The embedded JunctionBase TrackTrigger has source radius20 and
/// no inner window. Actual4e8c88 admission acquires4e8518/4e33c4's directional
/// GamePermit;4e3488 removal releases that reference. Original initialized
/// windows have major tokens0, so numeric8effd0 refuses their generic messages.</summary>
public sealed class NativeJunctionOccupancy83
{
    public sealed record Held(uint Manager,uint? Permit);
    public sealed record Window(string Key,uint Junction,NativeTrackTriggerWindow.Snapshot Occupancy,Held[] References);
    public sealed record Snapshot(Window[] Windows);
    private sealed class Binding(NativeTrackGraphContext.Junction junction)
    {
        public readonly NativeTrackGraphContext.Junction Junction=junction;
        public readonly NativeTrackTriggerWindow Window=new(junction.Identity);
        public readonly Dictionary<uint,NativeTrackPermitOwner.Permit?> References=[];
    }
    private readonly NativeTrackGraphContext graph;
    private readonly Func<uint,bool> exists;
    private readonly Dictionary<string,Binding> bindings=new(StringComparer.Ordinal);
    private readonly Dictionary<uint,Binding> byIdentity=[];
    public long Observations {get;private set;}
    public NativeJunctionOccupancy83(NativeTrackGraphContext graph,Func<uint,uint,int> direction,Func<uint,bool> exists)
    {
        this.graph=graph;this.exists=exists;
        Direction=direction;
        foreach(var junction in graph.Junctions)
        {
            if(junction.Source.TopologyOnly922)continue; // No primary MapObject to observe a trackside window.
            if(!junction.Source.CanonicalKey.StartsWith("route:",StringComparison.Ordinal))throw new InvalidDataException("Junction occupancy lacks its primary source object.");
            var binding=new Binding(junction);bindings.Add(junction.Source.CanonicalKey[6..],binding);byIdentity.Add(junction.Identity,binding);
        }
    }
    private readonly Func<uint,uint,int> Direction;
    public void Observe(uint manager,string key,float clock)
    {
        if(!bindings.TryGetValue(key,out var binding))throw new InvalidDataException("Junction scan names a foreign original primary.");
        binding.Window.ObserveSquared(manager,0,0,clock);Observations++;
        if(binding.References.ContainsKey(manager))return;
        // A raw3/-1 direction requests permissions0; source4e33c4 does not
        // refuse that descriptor or replace it with the current switch branch.
        int value=Direction(binding.Junction.Identity,manager);
        var permit=graph.RequestJunction(binding.Junction,manager,value is>=0 and<3?value:null);
        binding.References.Add(manager,permit);
    }
    public void Tick(uint junction,float dt,int frame)
    {
        var binding=byIdentity[junction];int prior=binding.Window.LastFrame;
        _=binding.Window.Tick(dt,frame,id=>new(exists(id)));
        if(binding.Window.LastFrame==prior)return;
        foreach(uint manager in binding.References.Keys.Where(id=>!binding.Window.ContainsOuter(id)).ToArray())
        {
            if(binding.References.Remove(manager,out var permit)&&permit is not null)graph.Permits.Release(permit);
        }
    }
    public IReadOnlyCollection<uint> Junctions=>byIdentity.Keys;
    public Snapshot Capture()=>new(bindings.Select(p=>new Window(p.Key,p.Value.Junction.Identity,p.Value.Window.Capture(),
        p.Value.References.Select(r=>new Held(r.Key,r.Value?.Identity)).ToArray())).ToArray());
    public static void Validate(Snapshot saved)
    {
        if(saved?.Windows is null||saved.Windows.Length>10000||saved.Windows.Select(w=>w.Key).Distinct(StringComparer.Ordinal).Count()!=saved.Windows.Length||
            saved.Windows.Select(w=>w.Junction).Distinct().Count()!=saved.Windows.Length)throw new InvalidDataException("Invalid source Junction occupancy registry.");
        foreach(var row in saved.Windows)
        {
            if(row is null||row.Occupancy is null||string.IsNullOrWhiteSpace(row.Key)||row.Junction is 0 or uint.MaxValue||row.References is null||
                row.Occupancy.OuterSquared!=400||row.Occupancy.InnerSquared!=0||row.Occupancy.InnerEnabled||row.Occupancy.Inner.Length!=0||
                row.References.Any(h=>h.Manager is 0 or uint.MaxValue||h.Permit is 0 or uint.MaxValue)||
                row.References.Select(h=>h.Manager).Distinct().Count()!=row.References.Length||
                !row.References.Select(h=>h.Manager).ToHashSet().SetEquals(row.Occupancy.Outer.Select(e=>e.Actor)))
                throw new InvalidDataException("Junction occupancy differs from its original window/reference layout.");
            new NativeTrackTriggerWindow(row.Junction).Restore(row.Occupancy);
        }
    }
    public void Restore(Snapshot saved)
    {
        Validate(saved);
        if(saved.Windows.Length!=bindings.Count)throw new InvalidDataException("Saved Junction occupancy source count differs.");
        foreach(var row in saved.Windows)
        {
            if(!bindings.TryGetValue(row.Key,out var binding)||row.Junction!=binding.Junction.Identity)
                throw new InvalidDataException("Saved Junction occupancy names another original actor.");
            foreach(var held in row.References)
            {
                NativeTrackPermitOwner.Permit? permit=null;
                if(held.Permit is uint id&&(!graph.TryPermit(id,out permit)||permit.Owner!=held.Manager||permit.State==2||!ReferenceEquals(permit.ObjectRecord,binding.Junction.Record)))
                    throw new InvalidDataException("Saved Junction occupancy reference is not its actual directional permit.");
                binding.References.Add(held.Manager,permit);
            }
            binding.Window.Restore(row.Occupancy);
        }
    }
}
