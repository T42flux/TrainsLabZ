#if TRAINZLAB_PLAYER
using System.Text.Json;
namespace TrainzLab.Engine;
internal static class GeneratedTrainPredicates83
{
    public static bool MatchTrain(SourceAuthoredTrainFilter83 source,IReadOnlyList<SourceAuthoredVehicleFilterInput83>? members)
        =>Runtime.Sessions.TrainPredicates.MatchesTrain(source,members);
    public static bool Consist(JsonElement properties,IReadOnlyList<IReadOnlyList<SourceAuthoredVehicleFilterInput83>> managers)
    {
        var definition=CompiledSessionProperties83.Find(properties,"traindef/")??properties;
        var source=SourceAuthoredTrainFilter83.Parse(definition,"traindef/");
        var owner=CompiledSessionProperties83.Find(properties,"strictcheck/");
        bool strict=owner is{}p&&CompiledSessionProperties83.Flag(p,"genericboolhandler.boolvalue");
        return managers.Any(members=>Runtime.Sessions.TrainPredicates.MatchesConsist(source,members,strict));
    }
}
#else
using System.Text.Json;
using TrainzLab.Engine.GeneratedScript83;
using ConsistBody=TrainzLab.Engine.GeneratedConsist83.Lifted;
using TrainBody=TrainzLab.Engine.GeneratedTrainHelper83.Lifted;

namespace TrainzLab.Engine;

/// <summary>Generated original consist/train predicates with explicit live-list
/// services. Lists are supplied by the existing native manager/membership owner;
/// there is no separate membership cache or frame-level Python dependency.</summary>
internal sealed class GeneratedTrainPredicates83:Host
{
    private readonly Obj specific=new("specific","SpecificVehiclesInfo"),filter=new("filter","TrainHelperInfo"),strictFilter=new("strict-filter","TrainFilterInfoStrict"),rule=new("rule","ConsistCheckRule"),strictValue=new("strict","GenericBoolHandler");
    private readonly List<object?> trains=new();
    private int steps;
    private GeneratedTrainPredicates83(SourceAuthoredTrainFilter83 source,IReadOnlyList<IReadOnlyList<SourceAuthoredVehicleFilterInput83>> managers,bool strict)
    {
        specific.Fields[8]=source.Vehicles.Cast<object?>().ToList();
        var types=new Obj("types","VehicleTypesInfo");types.Fields[8]=source.VehicleTypes.Cast<object?>().ToList();
        var drivers=new Obj("drivers","DriversInfo");drivers.Fields[8]=source.Drivers.Cast<object?>().ToList();drivers.Fields[9]="driver";
        var handlers=new List<object?>{specific,types,drivers};
        filter.Fields[11]=handlers;filter.Fields[14]=source.Filter?1:0;
        strictFilter.Fields[11]=handlers;
        strictValue.Data["value"]=strict?1:0;rule.Fields[21]=strictValue;rule.Fields[22]=strictFilter;
        for(int index=0;index<managers.Count;index++)
        {
            var members=managers[index];
            if(members is null){trains.Add(null);continue;}
            var train=new Obj("train:"+index,"Train");var cars=new List<object?>();
            for(int carIndex=0;carIndex<members.Count;carIndex++)
            {
                var member=members[carIndex]??throw new InvalidDataException("Null vehicle in original native train list.");
                var car=new Obj("vehicle:"+index+":"+carIndex,"Vehicle");car.Data["name"]=member.Name;
                var asset=new Obj("asset:"+car.Id,"Asset");asset.Data["name"]=member.TypeName;car.Data["asset"]=asset;cars.Add(car);
            }
            var assigned=members.FirstOrDefault(c=>c.DriverAssetName is not null&&members.Any(v=>v.Key==c.DriverVehicleKey));
            Obj? driver=null;if(assigned is not null){driver=new Obj("driver:"+index,"DriverCharacter");var asset=new Obj("driver-asset:"+index,"Asset");asset.Data["name"]=assigned.DriverAssetName;driver.Data["asset"]=asset;}
            train.Data["driver"]=driver;
            train.Data["vehicles"]=cars;trains.Add(train);
        }
    }
    public static bool Consist(JsonElement properties,IReadOnlyList<IReadOnlyList<SourceAuthoredVehicleFilterInput83>> managers)
    {
        var definition=CompiledSessionProperties83.Find(properties,"traindef/")??properties;
        var source=SourceAuthoredTrainFilter83.Parse(definition,"traindef/");
        var strictOwner=CompiledSessionProperties83.Find(properties,"strictcheck/");
        bool strict=strictOwner is{}p&&CompiledSessionProperties83.Flag(p,"genericboolhandler.boolvalue");
        var owner=new GeneratedTrainPredicates83(source,managers,strict);
        var frame=new Frame("$bool@ConsistCheckRule::GetConditionResult()",owner.rule,[]);
        ConsistBody.Run(frame,owner);return Result(frame);
    }
    public static bool MatchTrain(SourceAuthoredTrainFilter83 source,IReadOnlyList<SourceAuthoredVehicleFilterInput83>? members)
    {
        var owner=new GeneratedTrainPredicates83(source,members is null?[]:[members],false);
        object? train=members is null?null:owner.trains[0];
        var frame=new Frame("$bool@TrainHelperInfo::DoesMatch(Train)",owner.filter,[train]);
        TrainBody.Run(frame,owner);return Result(frame);
    }
    private static bool Result(Frame frame)
    {if(!frame.Done)throw new InvalidDataException("Generated train predicate unexpectedly suspended.");return Values.Truth(frame.Result);}
    public override void Hit(int method,int offset)
    {if(++steps>2000000)throw new InvalidDataException("Generated train predicate execution budget exceeded.");}
    public override bool CanCast(string cls,string target)
    {
        var seen=new HashSet<string>();
        while(seen.Add(cls))
        {
            if(cls==target)return true;
            if(!TrainBody.Parents.TryGetValue(cls,out var parent)&&!ConsistBody.Parents.TryGetValue(cls,out parent))return false;
            if(parent is null)return false;cls=parent;
        }
        return false;
    }
    public override object? Invoke(object? receiver,int slot,object?[] arguments)
    {
        string cls=receiver switch{Obj o=>o.Class,ClassValue c=>c.Name,_=>throw new InvalidDataException("Generated train receiver is null.")};
        string? signature=null;
        if(TrainBody.Tables.TryGetValue(cls,out var core))core.TryGetValue(slot,out signature);
        if(signature is null&&ConsistBody.Tables.TryGetValue(cls,out var local))local.TryGetValue(slot,out signature);
        if(signature is null)throw new InvalidDataException("Unbound original train slot: "+cls+":"+slot);
        if(TrainBody.Signatures.Contains(signature)||ConsistBody.Signatures.Contains(signature))
        {
            var child=new Frame(signature,(Obj)receiver!,arguments);
            if(TrainBody.Signatures.Contains(signature))TrainBody.Run(child,this);else ConsistBody.Run(child,this);
            if(!child.Done)throw new InvalidDataException("Unexpected generated train suspension.");return child.Result;
        }
        switch(signature[(signature.IndexOf('@')+1)..])
        {
            case "World::GetTrainList()":return trains;
            case "Train::GetVehicles()":return ((Obj)receiver!).Data["vehicles"];
            case "GameObject::GetName()":return ((Obj)receiver!).Data["name"];
            case "Train::GetActiveDriver()":return ((Obj)receiver!).Data["driver"];
            case "TrainzGameObject::GetAsset()":return ((Obj)receiver!).Data["asset"];
            case "Asset::GetName()":return ((Obj)receiver!).Data["name"];
            case "GenericBoolHandler::GetBoolValue()":return ((Obj)receiver!).Data["value"];
            case "TrainUtil::AlreadyThereStr(string[],string)":return Values.Array(arguments[0]).Any(v=>Values.Text(v)==Values.Text(arguments[1]))?1:0;
            case "Interface::Log(string)":return null;
            default:throw new InvalidDataException("No native generated train binding: "+signature);
        }
    }
}

#endif
