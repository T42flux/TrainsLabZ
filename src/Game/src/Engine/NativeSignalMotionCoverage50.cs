using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Transient admission evidence only. No signal state, cadence, event
/// contents, native identity, save document or physical result is changed.</summary>
public sealed class NativeSignalMotionCoverage50
{
    public static readonly bool Enabled=Environment.GetEnvironmentVariable("TRAINZLAB_SIGNAL_MOTION_COVERAGE50")=="1";
    public sealed record Coordinate(int edge,uint distanceWord,bool flipped);
    public sealed record Pose(int edge,uint sWord,int dir);
    public sealed record FrameCar(string key,uint identity,uint manager,int memberIndex,
        object carOwner,object coordinateOwner,Coordinate coordinate,uint sourceSpeedWord,
        uint managerSpeedWord,uint appSpeedWord,Pose pose,int frameEdge,double frameT,int frameDir,double frameSpeed);
    public sealed record Readback(string key,uint identity,uint manager,int memberIndex,
        object carOwner,object coordinateOwner,Coordinate coordinate,uint sourceSpeedWord,
        uint managerSpeedWord,uint appSpeedWord,Pose pose,long readbackSerial);
    public sealed record Group(ulong serial,string key,uint identity,Coordinate coordinate,
        uint? oldContext,uint? newContext,ulong firstSeq,ulong lastSeq,NativeSignalQueryPublications83.Event[] rows);
    private sealed record RetainedGroup(Group Wire,object CarOwner,object CoordinateOwner);
    public sealed record CarProof(string key,uint identity,uint manager,int memberIndex,
        Coordinate coordinate,uint sourceSpeedWord,uint managerSpeedWord,uint appSpeedWord,
        Pose pose,int frameEdge,double frameT,int frameDir,double frameSpeed,long readbackSerial,
        ulong publicationSerial,ulong firstSeq,ulong lastSeq);
    public sealed record Wire(string schema,string scope,int request,uint world,int fromRequest,
        ulong fromSequence,ulong through,ulong acknowledged,ulong registrySerial,long readbackSerial,
        bool qualified,string reason,JsonElement catalogue,JsonElement trains,JsonElement junctions,
        JsonElement turntables,JsonElement nativeGraph,NativeSignalQueryPublications83.Envelope journal,
        CarProof[] cars,Group[] groups);
    public sealed record Submission(NativeSignalMotionCoverage50 Owner,string Scope,int Request,
        ulong Through,long ReadbackSerial,FrameCar[] Cars,Wire Proof);
    private const int MaximumGroups=65536,MaximumSubmissions=256;
    private string scope=Guid.NewGuid().ToString("N");
    private object[]? owners;
    private readonly List<RetainedGroup> groups=[];
    private readonly Dictionary<string,RetainedGroup> latestGroups=new(StringComparer.Ordinal);
    private readonly Dictionary<string,Readback> readbacks=new(StringComparer.Ordinal);
    private readonly Dictionary<int,Submission> submissions=[];
    private Submission? baseline;
    private long mutation;
    private ulong recordedRegistrySerial;
    private string? observerFailure;
    public long Mutation=>mutation;

    public void Refuse(string reason)
    {
        scope="";owners=null;baseline=null;
        groups.Clear();latestGroups.Clear();readbacks.Clear();submissions.Clear();recordedRegistrySerial=0;observerFailure=reason;
        mutation++;
        // An optional observer may never turn an already successful original
        // publication into a game failure, even if nonce allocation fails.
        try{scope=Guid.NewGuid().ToString("N");}catch(Exception){}
    }
    /// <summary>Original triplet builder/publisher, shared by the actual producer
    /// and the bounded component. Capture errors cannot undo or fail publication.</summary>
    public static NativeSignalQueryPublications83.Event[]? PublishCoordinateGroup(
        NativeSignalQueryPublications83 owner,uint identity,uint? oldContext,uint? newContext,bool capture)
    {
        var rows=new List<(string,uint)>(3);
        if(oldContext is{}old)rows.Add(("context",old));
        if(newContext is{}next)rows.Add(("context",next));
        rows.Add(("object",identity));
        ulong before=owner.Sequence;
        owner.Publish(rows); // Original validation and ordered publication, no catches.
        if(!capture)return null;
        try
        {
            var actual=owner.CaptureEnvelope().Events.Where(e=>e.Seq>before).ToArray();
            return actual.Length==rows.Count&&actual[^1].Seq==owner.Sequence?actual:null;
        }
        catch(Exception){return null;}
    }
    public void RecordGroup(object carOwner,object coordinateOwner,string key,uint identity,
        Coordinate coordinate,uint? oldContext,uint? newContext,ulong serial,
        NativeSignalQueryPublications83.Event[] actual)
    {
        if(groups.Count>=MaximumGroups){Refuse("motion history bound exceeded");return;}
        if(serial==0||serial<=recordedRegistrySerial||identity is 0 or uint.MaxValue||string.IsNullOrEmpty(key)||actual.Length==0||
            actual[^1].Kind!="object"||actual[^1].Identity!=identity||actual.Any(e=>e.Retiring))
        {Refuse("unassociated source coordinate publication");return;}
        ulong first=actual[0].Seq;
        for(int i=0;i<actual.Length;i++)if(actual[i].Seq!=first+(ulong)i)
        {Refuse("coordinate publication group has a gap");return;}
        var expected=new List<(string,uint)>();
        if(oldContext is{}old)expected.Add(("context",old));
        if(newContext is{}next)expected.Add(("context",next));
        expected.Add(("object",identity));
        if(!actual.Select(e=>(e.Kind,e.Identity)).SequenceEqual(expected))
        {Refuse("coordinate publication group differs from actual producer");return;}
        var retained=new RetainedGroup(new(serial,key,identity,coordinate,oldContext,newContext,first,actual[^1].Seq,actual.ToArray()),carOwner,coordinateOwner);
        groups.Add(retained);latestGroups[key]=retained;recordedRegistrySerial=serial;mutation++;
    }
    public void RecordReadback(Readback value)
    {
        if(value.identity is 0 or uint.MaxValue||value.readbackSerial<1)
        {Refuse("unproven readback owner");return;}
        readbacks[value.key]=value;mutation++;
    }
    private bool Bind(object[] current)
    {
        if(scope.Length==32&&owners is not null&&owners.Length==current.Length&&owners.Zip(current).All(p=>ReferenceEquals(p.First,p.Second)))return true;
        Refuse("bootstrap or world/membership/topology/interface owner change");
        owners=current.ToArray();return false;
    }
    public Submission Capture(int request,uint world,object[] currentOwners,long fence,
        ulong registrySerial,long readbackSerial,FrameCar[] cars,JsonElement catalogue,
        JsonElement trains,JsonElement junctions,JsonElement turntables,JsonElement graph,
        NativeSignalQueryPublications83.Envelope journal)
    {
        if(submissions.Count>=MaximumSubmissions)Refuse("frame admission submission bound exceeded");
        bool sameOwners=Bind(currentOwners);
        bool qualified=request>0&&world is not(0 or uint.MaxValue)&&sameOwners&&fence==mutation&&baseline is not null&&baseline.Scope==scope;
        string reason=qualified?"associated source motion prefix":observerFailure??"bootstrap/unaccepted frame baseline";
        ulong from=baseline?.Through??journal.Sequence;
        var prefix=groups.Where(g=>g.Wire.lastSeq>from&&g.Wire.lastSeq<=journal.Sequence).ToArray();
        ulong sequence=from;
        foreach(var g in prefix)
        {
            if(g.Wire.firstSeq!=sequence+1)qualified=false;
            sequence=g.Wire.lastSeq;
        }
        if(sequence!=journal.Sequence)qualified=false;
        var before=baseline?.Cars.ToDictionary(c=>c.key,StringComparer.Ordinal);
        var proofs=new List<CarProof>();var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var car in cars)
        {
            if(car.identity is 0 or uint.MaxValue||car.manager is 0 or uint.MaxValue||car.coordinate.edge<0||
                !float.IsFinite(BitConverter.UInt32BitsToSingle(car.coordinate.distanceWord))||
                !float.IsFinite(BitConverter.UInt32BitsToSingle(car.sourceSpeedWord))||
                !float.IsFinite(BitConverter.UInt32BitsToSingle(car.managerSpeedWord))||
                !float.IsFinite(BitConverter.UInt32BitsToSingle(car.appSpeedWord))||
                !double.IsFinite(car.frameT)||car.frameT<0||car.frameT>1||!double.IsFinite(car.frameSpeed))
            {qualified=false;continue;}
            if(!seen.Add(car.key)||!readbacks.TryGetValue(car.key,out var r)||
                !ReferenceEquals(r.carOwner,car.carOwner)||!ReferenceEquals(r.coordinateOwner,car.coordinateOwner)||
                r.identity!=car.identity||r.manager!=car.manager||r.memberIndex!=car.memberIndex||
                r.coordinate!=car.coordinate||r.pose!=car.pose||r.sourceSpeedWord!=car.sourceSpeedWord||
                r.managerSpeedWord!=car.managerSpeedWord||r.appSpeedWord!=car.appSpeedWord||r.readbackSerial!=readbackSerial)
            {qualified=false;continue;}
            latestGroups.TryGetValue(car.key,out var last);
            if(last is not null&&(last.Wire.identity!=car.identity||!ReferenceEquals(last.CarOwner,car.carOwner)||
                !ReferenceEquals(last.CoordinateOwner,car.coordinateOwner)||last.Wire.coordinate!=car.coordinate))last=null;
            bool moved=before is null||!before.TryGetValue(car.key,out var old)||old.frameEdge!=car.frameEdge||old.frameT!=car.frameT||
                old.frameDir!=car.frameDir||old.frameSpeed!=car.frameSpeed||old.sourceSpeedWord!=car.sourceSpeedWord||
                old.managerSpeedWord!=car.managerSpeedWord;
            if(before is not null&&before.TryGetValue(car.key,out var previous)&&previous.frameDir!=car.frameDir)qualified=false;
            if(moved&&(last is null||last.Wire.lastSeq<=from))qualified=false;
            var w=last?.Wire;
            proofs.Add(new(car.key,car.identity,car.manager,car.memberIndex,car.coordinate,car.sourceSpeedWord,
                car.managerSpeedWord,car.appSpeedWord,car.pose,car.frameEdge,car.frameT,car.frameDir,car.frameSpeed,
                r.readbackSerial,w?.serial??0,w?.firstSeq??0,w?.lastSeq??0));
        }
        if(proofs.Count!=cars.Length||fence!=mutation)qualified=false;
        if(!qualified&&sameOwners)reason="missing/stale publication/readback association or non-motion prefix";
        var wire=new Wire("source-motion-coverage50/1",scope,request,world,baseline?.Request??0,from,
            journal.Sequence,journal.Acknowledged,registrySerial,readbackSerial,qualified,reason,
            catalogue.Clone(),trains.Clone(),junctions.Clone(),turntables.Clone(),graph.Clone(),journal,
            proofs.ToArray(),prefix.Select(g=>g.Wire).ToArray());
        var submitted=new Submission(this,scope,request,journal.Sequence,readbackSerial,cars.ToArray(),wire);
        submissions[request]=submitted;
        return submitted;
    }
    /// <summary>Only an actual accepted fitted frame advances this baseline.
    /// Synchronous journal-only ACKs do not erase the retained association.</summary>
    public void Acknowledge(Submission submitted)
    {
        if(!ReferenceEquals(submitted.Owner,this)||submitted.Scope!=scope||
            !submissions.TryGetValue(submitted.Request,out var expected)||!ReferenceEquals(expected,submitted))return;
        if(baseline is not null&&submitted.Request<=baseline.Request)return;
        baseline=submitted;observerFailure=null;
        foreach(int key in submissions.Keys.Where(k=>k<=submitted.Request).ToArray())submissions.Remove(key);
        groups.RemoveAll(g=>g.Wire.lastSeq<=submitted.Through);
    }
}
