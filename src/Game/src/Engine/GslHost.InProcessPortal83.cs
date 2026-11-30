using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private TrainSim? directPortalWorld83,directPortalRestoredWorld83;
    private IReadOnlyDictionary<int,uint>? directPortalActors83;
    private NativeIndustryTriggers83? directPortalTriggers83;
    private Dictionary<int,NativePortalRuntime83> directPortals83=[];
    private ulong directPortalPostedObserved83;
    private IReadOnlyDictionary<int,uint> EnsureDirectPortalActors83()
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("Original Portal has no native world.");
        if(!ReferenceEquals(world,directPortalWorld83))
        {
            var actors=world.AdmitPortalMapActors83();var source=world.PortalSource83!;
            if(ReferenceEquals(world,directPortalRestoredWorld83))
            {
                if(directPortalActors83 is null||actors.Count!=directPortalActors83.Count||
                    actors.Any(x=>!directPortalActors83.TryGetValue(x.Key,out uint prior)||x.Value!=prior)||directPortalTriggers83 is null)
                    throw new InvalidDataException("Adopted Portal actor differs from the prepared source continuation.");
            }
            else
            {
                directPortalTriggers83=CreateDirectPortalTriggers83(source,actors);directPortals83=[];directPortalPostedObserved83=0;
                foreach(var portal in source.Industries)directPortals83.Add(portal.RecordOffset,CreateDirectPortalRuntime83(portal,actors[portal.RecordOffset]));
            }
            directPortalWorld83=world;directPortalRestoredWorld83=null;directPortalActors83=actors;
            foreach(var portal in source.Industries)
            {
                int offset=portal.RecordOffset;uint actor=actors[offset];
                world.BindIndustryEventPublisher83(actor,dt=>
                {
                    if(!ReferenceEquals(NativeServiceWorld,world))return;
                    directPortalTriggers83!.Tick(offset,dt,unchecked((int)world.FrameCountOwner!.Value),(float)world.FrameTime.Seconds);
                });
            }
        }
        return directPortalActors83!;
    }
    private NativeIndustryTriggers83 CreateDirectPortalTriggers83(NativeIndustrySource83 source,IReadOnlyDictionary<int,uint> actors)
        =>new(source,actors,()=>NativeServiceWorld!.IndustryVehicleObservations83(),(src,dst,major,minor)=>PostDirectIndustry83(src,dst,major,minor));
    private NativePortalRuntime83 CreateDirectPortalRuntime83(NativeIndustrySource83.Industry portal,uint actor)
    {
        var p=CompiledSessionProperties83.Find(portal.Properties,"portalinfo/")??PortalConstructorDefaults922(portal);
        // These are the real installed source defaults. There is no produce or
        // return descriptor to emit, and the authored empty list is initialized.
        var list=CompiledSessionProperties83.Find(p,"portalinfo/consist-list/")??throw new InvalidDataException("Portal source has no initialized consist-list.");
        if(CompiledSessionProperties83.Flag(p,"portaltunnelinfo.produce")||CompiledSessionProperties83.Flag(p,"portaltunnelinfo.regurgitate")||
            CompiledSessionProperties83.Number(list,"consistlisthelper.consistcount")!=0)
            throw new InvalidDataException("Installed Portal source properties changed; emission needs its original nonempty recipe owner.");
        bool consume=CompiledSessionProperties83.Flag(p,"portaltunnelinfo.consume");
        var filterOwner=CompiledSessionProperties83.Find(p,"portalinfo/consumption-filter/")??throw new InvalidDataException("Portal has no source consumption filter.");
        var filter=SourceAuthoredTrainFilter83.Parse(filterOwner,"portalinfo/consumption-filter/");
        TrainSim World()=>NativeServiceWorld??throw new InvalidOperationException("Portal source has no adopted physical world.");
        TrainVehicle Car(uint id)=>World().NativeWorld!.MovementWorldOrder.Single(c=>c.NativeIdentity==id);
        NativeProductionWorld.Manager Manager(uint id)=>World().ResolveNativePriorityManager(id);
        uint ManagerOf(uint id)=>World().NativeManagerIdentityOf(Car(id));
        return new(actor,new(){
            Manager=ManagerOf,Members=id=>Manager(id).Members.Select(c=>c.NativeIdentity).ToArray(),Speed=id=>Manager(id).ManagerGraph.State.SignedSpeed,
            IsCurrentCar = id => World().NativeWorld!.MovementWorldOrder.FirstOrDefault(vehicle => vehicle.NativeIdentity == id) is { } car &&
                car.SourceGeometry?.Motion.MotionBlockerWord == 0 &&
                (World().CurrentManagerOwner93(car) switch
                {
                    Train train => !train.Consumed,
                    NativeManagerClone clone => World().IsSplitCloneActive(clone),
                    _ => false,
                }),
            ShouldConsume=id=>consume&&filter.MatchesTrain(ConditionMembers83(Manager(ManagerOf(id)))),
            EntryContains=id=>directPortalTriggers83!.InnerTriggerContaining(portal.RecordOffset,id)=="trig_entry",
            ReadControls=id=>{var s=Manager(id).ManagerGraph.State;return(s.Reverser,s.Advisory);},
            RestoreControls=(id,reverser,advisory)=>{World().DirectDriverControl83(id,1);World().RestoreIndustryControls83(id,reverser,advisory);},
            BeginConsumption=id=>
            {
                var manager=Manager(id);
                var driver=SourceActiveDriverSelection90.Select(World(), manager.Key);
                JsonElement? recipe=driver is null?null:JsonSerializer.SerializeToElement(driver);
                if(driver is not null)
                {
                    EndInProcessDriverQueue83(driver);DriversInProcess83.Apply("remove",ArgumentsInProcess83(new{driver=driver.IdentityKey}));
                }
                World().DirectDriverControl83(id,4);return recipe;
            },
            UpdateVelocity=(id,value)=>
            {
                var car=Car(id);uint manager=ManagerOf(id);bool relative=World().DirectDriverDirectionRelative83(car);
                bool same=(World().PortalRelationToTrack83(car,portal)==1)==relative;
                float velocity=MathF.Max(MathF.Abs(value),5),dcc=.5f;if(same){velocity=-velocity;dcc=-dcc;}
                World().DirectDriverHandBrake83(manager,false);World().DirectDriverControl83(manager,4,dcc);
                World().SetOriginalPortalVelocity83(manager,velocity);
            },
            DeleteVehicle=id=>World().DeleteOriginalPortalVehicle83(Car(id)),DeleteTrain=id=>World().DeleteOriginalPortalTrain83(id),
            Post=(src,dst,major,minor,delay)=>PostDirectIndustry83(src,dst,major,minor,delay),
            ClearTick=()=>World().SourcePostedRouter!.ClearMessages89(actor,"Timer","Tick"),
            Log=message=>System.Diagnostics.Trace.WriteLine(message)
        });
    }
    private static JsonElement PortalConstructorDefaults922(NativeIndustrySource83.Industry portal)
    {
        if(portal.ClassName!="PortalTunnel"||portal.Properties.ValueKind!=JsonValueKind.Object||portal.Properties.EnumerateObject().Any(p=>!p.Name.StartsWith("__",StringComparison.Ordinal)))
            throw new InvalidDataException("Portal source properties are absent.");
        // Original PortalTunnelInfo member initializers22..29, then Init48..57
        // creates an empty ConsistListHelper and initialized TrainHelperInfo.
        // This is a runtime constructor default for a truly empty placed Soup,
        // not fabricated authored properties or a replacement profile.
        using var defaults = JsonDocument.Parse("""
            {
              "portaltunnelinfo.produce":0,"portaltunnelinfo.consume":1,"portaltunnelinfo.regurgitate":0,
              "portaltunnelinfo.producetime":15,"portaltunnelinfo.regurgitatetime":5,
              "portalinfo/consist-list/":{"consistlisthelper.consistcount":0},
              "portalinfo/consumption-filter/":{"portalinfo/consumption-filter/filtertrains":0}
            }
            """);
        return defaults.RootElement.Clone();
    }
    internal object ApplyInProcessPortalEnter83(JsonElement request)
    {
        // Compatibility mouth notification may request a real occupancy replay;
        // it cannot invent InnerEnter from render depth or consume a whole train.
        EnsureDirectPortalActors83();int index=request.GetProperty("train").GetInt32();
        var world=NativeServiceWorld!;
        if(index<0||index>=world.Trains.Count)throw new InvalidDataException("Portal receiver has no current train index.");
        int vehicle=request.TryGetProperty("vehicle",out var v)?v.GetInt32():0;
        var train=world.Trains[index];if(vehicle<0||vehicle>=train.Vehicles.Count)throw new InvalidDataException("Portal receiver has no actual vehicle.");
        var car=train.Vehicles[vehicle];int replayed=0;
        foreach(var portal in world.PortalSource83!.Industries)
            if(directPortalTriggers83!.Contains(portal.RecordOffset,new[]{car.NativeIdentity},true))
            {directPortalTriggers83.Replay(portal.RecordOffset,new[]{car.NativeIdentity},true);replayed++;}
        return new{handled=true,replayed};
    }
    internal void ObserveInProcessPortalMessages83(IReadOnlyList<NativeScriptRouter.Delivery> deliveries)
    {
        EnsureDirectPortalActors83();
        foreach(var d in deliveries.Where(d=>d.Sequence>directPortalPostedObserved83))
        {
            var m=d.Message;
            foreach(var owner in directPortals83.Values)owner.Deliver(m.Source,m.Destination,m.Major,m.Minor);
            directPortalPostedObserved83=d.Sequence;
        }
    }
    internal void TickInProcessPortals83(float elapsed)
    {
        EnsureDirectPortalActors83();double clock=NativeServiceWorld!.FrameTime.Seconds;
        foreach(var owner in directPortals83.Values)owner.Tick(clock);
    }
}
