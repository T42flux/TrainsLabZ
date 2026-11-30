using System.Text.Json;
using TrainzLab.Assets;
namespace TrainzLab.Engine;

/// <summary>58f588's ordered graph-search and schedule-callback composition.
/// Actual owning services provide the current source registry and physical
/// graph. Compiled DriverCharacter/Schedule bodies remain execution owners.</summary>
public static class NativeDriverNavigationPlan83
{
    public static HashSet<uint> AuxiliaryKnots(SceneAssets assets,AuthoredRouteData source)
    {
        if(!ReferenceEquals(source,assets.AuthoredRoute))throw new InvalidDataException("Navigation attachment source belongs to another route.");
        var members=new HashSet<uint>();string directory=Path.Combine(assets.AssetsDir,"maps",assets.MapId);
        using(var crossing=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"crossing_data.json"))))
        {
            if(crossing.RootElement.GetProperty("schema").GetString()!="trainzlab-crossing-data/1")
                throw new InvalidDataException("Unknown source crossing attachment schema.");
            foreach(var item in crossing.RootElement.GetProperty("instances").EnumerateArray())
                foreach(var pair in item.GetProperty("trigger_pairs").EnumerateArray())
                {
                    if(pair.GetArrayLength()!=2||pair[1].GetInt32()!=1)
                        throw new InvalidDataException("Original crossing attachment has an invalid serialized knot reference.");
                    // Original 4c8aa8 calls 615128 with this saved identity;
                    // 4c8aac/4c8ab0 skips a null result before 5f7804. BM's
                    // original rCbo lists retain seven such unresolved ids.
                    uint identity=pair[0].GetUInt32();
                    if(source.Knots.ContainsKey(identity))members.Add(identity);
                }
        }
        byte[] specialBytes = File.ReadAllBytes(Path.Combine(directory, "special_records.json"));
        HighlandCompoundDriver98.ValidateTableBank(assets, specialBytes);
        using(var special=JsonDocument.Parse(specialBytes))
            foreach(var row in special.RootElement.EnumerateArray())
            {
                if(!row.TryGetProperty("classification",out var kind)||kind.GetString()!="turntable")continue;
                var endpoints = HighlandCompoundDriver98.TurntableOutletKnots(assets, source, row);
                var states=new HashSet<uint>();
                foreach(var pair in row.GetProperty("knotStates").EnumerateArray())
                {
                    if(pair.GetArrayLength()!=2||pair[1].GetInt32()is not(1 or 2)||!source.Knots.ContainsKey(pair[0].GetUInt32())||!states.Add(pair[0].GetUInt32()))
                        throw new InvalidDataException("Original turntable attachment has an invalid source knot.");
                }
                if(!states.SetEquals(endpoints))throw new InvalidDataException("Turntable attachment knots differ from original outlet endpoints.");
                members.UnionWith(states);
            }
        return members;
    }
    public static void ValidateOwner(TrainSim world,DriverAssignment driver,uint identity)
    {
        var manager=world.ResolveNativePriorityManager(identity);
        if(!world.NativeDrivers.Drivers.Any(d=>ReferenceEquals(d,driver))||!driver.SourceVmOwned||driver.NativeScriptIdentity is null||
            driver.VehicleKey is null||!manager.Members.Any(car=>car.SourceKey==driver.VehicleKey))
            throw new InvalidDataException("Navigation driver does not own its current canonical vehicle/manager.");
        if(world.SourceTrackGraph is null||world.SourceTrackNavigation is null)
            throw new InvalidOperationException("This world has no original driver navigation context.");
    }
    public sealed record Step(string Method,uint Receiver=0,int? Direction=null);
    public sealed record Result(bool Found,bool Reverse,IReadOnlyList<Step> Steps,
        IReadOnlyList<uint> Lines,IReadOnlyList<uint> Stretches,float FrontCost,float RearCost,string Stage);
    public sealed class Services
    {
        public required NativeTrackGraphContext Graph {get;init;}
        public required NativeTrackNavigationTopology Navigation {get;init;}
        public required NativeDriverNavigationPath83.Services Physical {get;init;}
        public required Func<TrainVehicle,bool,bool> IteratorReaches {get;init;}
        public required Func<TrainVehicle,byte> Orientation {get;init;}
        public required Func<TrainVehicle,byte> CountByte {get;init;}
        public required Func<uint,bool> HasAuxiliaryMembers {get;init;}
    }
    /// <summary>56b794 dir1 visits the leading nonzero prefix. Dir0 starts
    /// at the LAST member but uses the same forward deque iterator, so only
    /// that last member is counted. The stopping zero member is excluded.</summary>
    public static uint Count(IReadOnlyList<byte> members,bool direction)
    {
        if(members.Count==0)return 0;
        if(!direction)return members[^1]!=0?1u:0u;
        uint count=0;foreach(byte value in members){if(value==0)break;count++;}return count;
    }
    public static Result Plan(uint managerIdentity,NativeProductionWorld.Manager manager,
        NativeAuthoredPlacement? target,bool drive,Services services,NativeDriverVehicleTargetDescriptor83? targetDescriptor=null,NativeTrackGraphContext.Line? targetArea=null)
    {
        var graph=services.Graph;var members=manager.Members;
        var empty=Array.Empty<Step>();
        Result Shortcut(params Step[] steps)=>new(true,false,steps,[],[],0,0,"current source line");
        if(members.Count==0)return new(false,false,empty,[],[],0,0,"empty manager");
        var front=members[0];var rear=members[^1];
        if(front.SourceGeometry is not{} fg||rear.SourceGeometry is not{} rg||fg.Coordinate.Edge<0||rg.Coordinate.Edge<0)
            return new(false,false,empty,[],[],0,0,"unregistered endpoint");
        if(targetArea is not null&&(!graph.TryLine(targetArea.Identity,out var admittedArea)||!ReferenceEquals(admittedArea,targetArea)))
            throw new InvalidDataException("Navigation area is not its canonical source graph line.");
        var destination=targetArea??graph.Lookup(checked((uint)(target??throw new ArgumentNullException(nameof(target))).Coordinate.Edge));
        if(targetDescriptor is{FrontAllowed:>1}or{RearAllowed:>1}or{FrontAllowed:0,RearAllowed:0})
            throw new InvalidDataException("Native target side admission is invalid.");
        // Exact Trackside descriptor has its object pointer set. Original
        //60ff94 then returns0 and58f72c bypasses the generic line-membership
        // shortcut; only the actual directed object iterator may shortcut.
        var frontLine=graph.Lookup(checked((uint)fg.Coordinate.Edge));
        var rearLine=graph.Lookup(checked((uint)rg.Coordinate.Edge));
        byte fd=frontLine.Definition.Items.Single(i=>i.Source.Handle==(uint)fg.Coordinate.Edge).Direction;
        byte rd=rearLine.Definition.Items.Single(i=>i.Source.Handle==(uint)rg.Coordinate.Edge).Direction;
        bool firstFront=(fd!=0)==(fg.Coordinate.Flipped^(services.Orientation(front)!=0));
        bool firstRear=((services.Orientation(rear)!=0)==rg.Coordinate.Flipped)==(rd!=0);
        if(ReferenceEquals(frontLine,destination)&&(targetArea is not null||services.IteratorReaches(front,false))&&(targetDescriptor?.Allows(firstFront)??true))return Shortcut();
        if(ReferenceEquals(rearLine,destination)&&(targetArea is not null||services.IteratorReaches(rear,true))&&(targetDescriptor?.Allows(firstRear)??true))
            return Shortcut(new Step("DriverTurnAround",0,1));
        var bytes=members.Select(services.CountByte).ToArray();
        float fw=Count(bytes,true)*.5f+1f,rw=Count(bytes,false)*.5f+1f;
        uint category=manager.ManagerGraph.State.TrainPriorityNumber;
        var ahead=services.Navigation.Search(frontLine,firstFront,category,fw,rw,drive?(byte)1:(byte)0,
            destination,0,targetDescriptor?.FrontAllowed??1,targetDescriptor?.RearAllowed??1,(_,_)=>false);
        var behind=services.Navigation.Search(rearLine,firstRear,category,rw,fw,drive?(byte)1:(byte)0,
            destination,0,targetDescriptor?.FrontAllowed??1,targetDescriptor?.RearAllowed??1,(_,_)=>false);
        if(!ahead.Found&&!behind.Found)return new(false,false,empty,[],[],ahead.Cost,behind.Cost,"no source path");
        bool reverse=behind.Found&&(!ahead.Found||behind.Cost<ahead.Cost);
        var chosen=reverse?behind:ahead;
        var path=chosen.Path.Select(p=>graph.TryLine(p.Identity,out var line)?line:
            throw new InvalidDataException("Navigation path lost its canonical source line.")).ToArray();
        var physical=services.Physical;
        var lines=path.Select(line=>new NativeDriverNavigationPath83.Line(line.Identity,line.Definition.Start,
            line.Definition.End,line.Definition.Items.Select(i=>new NativeDriverNavigationPath83.Item(
                i.Source.Handle,i.Source.Start,i.Source.End,i.Direction)).ToArray())).ToArray();
        uint seed=checked((uint)(reverse?rg:fg).Coordinate.Edge);
        var stretches=NativeDriverNavigationPath83.Expand(lines,seed,physical);
        var composed=Compose(stretches,physical,knot=>graph.TryJunctionKnot(knot,out var junction)?junction.Identity:null,
            services.HasAuxiliaryMembers);
        return new(composed.Found,reverse,composed.Steps,path.Select(l=>l.Identity).ToArray(),stretches,
            ahead.Cost,behind.Cost,composed.Stage);
    }
    public sealed record Composition(bool Found,IReadOnlyList<Step> Steps,string Stage);
    public static Composition Compose(IReadOnlyList<uint> route,NativeDriverNavigationPath83.Services services,
        Func<uint,uint?> junctionAt,Func<uint,bool> hasAuxiliaryMembers)
    {
        if(route.Count<2)return new(false,[],"source path has no adjacent physical stretches");
        var steps=new List<Step>();uint? previousJunction=null,previousAuxiliary=null;
        for(int i=1;i<route.Count;i++)
        {
            uint oldHandle=route[i-1],nextHandle=route[i];
            if(oldHandle==nextHandle)continue;
            var old=services.Stretch(oldHandle)??throw new InvalidDataException("Missing source navigation stretch.");
            uint? knotId=null;
            foreach(uint id in new[]{old.Start,old.End})
                if(services.Knot(id)is{} at&&at.Handles.Contains(nextHandle)){knotId=id;break;}
            if(knotId is not{} knot)throw new InvalidDataException("Source navigation route has no connecting knot.");
            var ports=services.Knot(knot)??throw new InvalidDataException("Source navigation knot is missing.");
            if(junctionAt(knot)is{} junction)
            {
                if(previousJunction==junction)
                {
                    // The previous stretch's canonical graph line can be a
                    // closed loop; source emits the no-argument overload there.
                    bool closed=services.ClosedLine(services.Line(oldHandle));
                    steps.Add(new("DriverTurnAround",0,closed?null:0));
                }
                int direction=NativeJunctionPortMapping.Direction(ports.Handles,ports.Groups,nextHandle);
                steps.Add(new("DriverTakeJunction",junction,direction));previousJunction=junction;continue;
            }
            if(ports.Handles.Count(h=>h!=uint.MaxValue)>2)return new(false,steps,"unowned source junction");
            uint[] owners=ports.Handles.Where(h=>h!=uint.MaxValue&&services.Stretch(h)is not null)
                .Select(services.Line).Distinct().ToArray();
            if(owners.Length<2||!hasAuxiliaryMembers(knot))continue;
            if(previousAuxiliary==knot)steps.Add(new("DriverTurnAround",0,0));
            uint? onward=services.SelectedPassage(knot,oldHandle);
            if(onward is not{} handle)throw new InvalidDataException("Attached source boundary has no selected passage.");
            steps.Add(new("DriverVisitTrack",services.Line(handle)));previousAuxiliary=knot;
        }
        return new(true,steps,"source schedule composed");
    }
}
