#if TRAINZLAB_PLAYER
namespace TrainzLab.Engine;
internal static class GeneratedIndustryStopPolicy83
{
    internal static bool Evaluate(bool facing,int relation,string trigger,bool stopped)
        =>Runtime.Systems.IndustryStopPolicy.SupportsStoppedLoad(facing,relation,trigger,stopped);
}
#else
using TrainzLab.Engine.GeneratedScript83;
using IndustryBody=TrainzLab.Engine.GeneratedIndustry83.Lifted;

namespace TrainzLab.Engine;

/// <summary>Original MultipleIndustryNew.TriggerSupportsStoppedLoad with
/// explicit actual native relation/facing/stopped inputs. The source method
/// decides which end trigger stops a moving train and accepts all four source
/// triggers for an already-stopped train.</summary>
internal sealed class GeneratedIndustryStopPolicy83:Host
{
    private readonly bool facing,stopped;
    private readonly int relation;
    private readonly Obj self=new("industry","MultipleIndustryNew"),car=new("vehicle","Vehicle"),train=new("train","Train");
    private int steps;
    private GeneratedIndustryStopPolicy83(bool facing,int relation,bool stopped)
    {
        if(relation is <-1 or >1)throw new InvalidDataException("Original native track relation is outside -1/0/1.");
        this.facing=facing;this.relation=relation;this.stopped=stopped;
    }
    internal static bool Evaluate(bool facing,int relation,string trigger,bool stopped)
    {
        var host=new GeneratedIndustryStopPolicy83(facing,relation,stopped);
        var frame=new Frame("$bool@MultipleIndustryNew::TriggerSupportsStoppedLoad(Vehicle,string)",host.self,[host.car,trigger]);
        IndustryBody.Run(frame,host);
        if(!frame.Done||frame.Waiting.Count!=0)throw new InvalidDataException("Original industry predicate unexpectedly suspended.");
        return Values.Truth(frame.Result);
    }
    public override void Hit(int method,int offset)
    {if(++steps>1000)throw new InvalidDataException("Original industry predicate budget exceeded.");}
    public override bool CanCast(string cls,string target)
    {
        var seen=new HashSet<string>();
        while(seen.Add(cls))
        {if(cls==target)return true;if(!IndustryBody.Parents.TryGetValue(cls,out var next)||next is null)return false;cls=next;}
        return false;
    }
    public override object? Invoke(object? receiver,int slot,object?[] args)
    {
        if(receiver is not Obj obj||!IndustryBody.Tables.TryGetValue(obj.Class,out var table)||!table.TryGetValue(slot,out string? signature))
            throw new InvalidDataException("Missing original industry callback receiver/slot.");
        return signature[(signature.IndexOf('@')+1)..] switch
        {
            "Vehicle::GetFacingRelativeToTrain()" when ReferenceEquals(obj,car)=>facing?1:0,
            "Vehicle::GetRelationToTrack(Buildable,string)" when ReferenceEquals(obj,car)&&ReferenceEquals(args[0],self)&&Values.Text(args[1])=="out_track0"=>relation,
            "Vehicle::GetMyTrain()" when ReferenceEquals(obj,car)=>train,
            "Train::IsStopped()" when ReferenceEquals(obj,train)=>stopped?1:0,
            _=>throw new InvalidDataException("Undeclared original industry callback: "+signature),
        };
    }
}

#endif
