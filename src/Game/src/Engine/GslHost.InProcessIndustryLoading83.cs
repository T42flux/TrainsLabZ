using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed class DirectIndustryCommand83
    {
        public required string Driver;public required string Kuid;public required uint Manager;public required int Industry;
        public bool Loading;public int Phase=1;public ulong StartedAfter;public bool ReleasePosted;
        public uint Reverser;public float Advisory;public HashSet<uint> Remaining=[];
    }
    private NativeIndustryLoading83? directIndustryLoading83;
    private Dictionary<string,DirectIndustryCommand83> directIndustryCommands83=new(StringComparer.Ordinal);
    private ulong directIndustryPostedObserved83;
    private void EnsureDirectIndustryLoading83()
    {
        EnsureDirectIndustryActors83();if(directIndustryLoading83 is not null)return;
        directIndustryLoading83=CreateDirectIndustryLoading83();
    }
    private TrainVehicle? ResolveDirectIndustryVehicle83(uint identity)
    {
        if(ActiveInProcessRestoreContext83?.Candidate is{}candidate)
            return candidate.Trains.SelectMany(t=>t.Vehicles).SingleOrDefault(c=>c.NativeIdentity==identity);
        var world=NativeServiceWorld??throw new InvalidOperationException("Loading callback has no adopted physical world.");
        return (world.NativeWorld??throw new InvalidOperationException("Loading callback has no adopted physical world."))
            .MovementWorldOrder.SingleOrDefault(c=>c.NativeIdentity==identity&&!world.IsDeferredVehicle(c));
    }
    private NativeIndustryLoading83 CreateDirectIndustryLoading83(NativeIndustrySource83? source=null)
    {
        source??=NativeServiceWorld?.IndustrySource83??throw new InvalidOperationException("Loading callback has no source industry catalogue.");
        var loading=new NativeIndustryLoading83(source,Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..","catalog")),
            ResolveDirectIndustryVehicle83,
            (car,product)=>InProcessVehicleAcceptsProduct83(car.SourceKey,product),ApplyDirectIndustryVehicleEffect83,
            (src,dst,major,minor)=>PostDirectIndustry83(src,dst,major,minor), compiledSignalMapDir83);
        bool rosworth=Path.GetFileName(Path.TrimEndingDirectorySeparator(compiledSignalMapDir83))==NativeRouteContent111.Rosworth;
        foreach(var owner in source.Industries.Where(i=>i.NorthbayWaterProcess98 || i.NorthbayLogDeck98 || i.RuntimeUnavailable98 is null &&
            (loadingRuntimeClass922(i.ClassName)||rosworth&&i.ClassName=="PowerStation"||IndustryRuntime922.IsUsaCoalUnloader98(i))))
        {
            int offset=owner.RecordOffset;
            loading.BindRuntime922(offset,Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..")),
                effect=>ApplyIndustryRuntimeEffect922(offset,effect),()=>ReplayIndustryStopped922(offset),()=>ReplayIndustryStopped922(offset),
                ActiveInProcessRestoreContext83 is null);
            // The exact water tank sound bindings are triggered by the loading animation.
            if(ActiveInProcessRestoreContext83 is null && !owner.NorthbayWaterProcess98 && !owner.NorthbayLogDeck98)
                ApplyIndustryRuntimeEffect922(offset,new("sound-initialize","",0));
        }
        loading.Finished+=report=>
        {
            foreach(var command in directIndustryCommands83.Values.Where(c=>c.Phase==2&&c.Industry==report.Industry&&c.Remaining.Contains(report.Vehicle)).ToArray())
                FinishDirectIndustryVehicle83(command,report.Vehicle);
        };
        return loading;
    }
    private void PostDirectIndustry83(uint src,uint dst,string major,string minor,uint delay=0)
    {
        if(!(NativeServiceWorld?.SourcePostedRouter??throw new InvalidOperationException("Industry has no actual native router.")).Post(src,dst,major,minor,delay))
            throw new InvalidOperationException("Original industry message was not admitted.");
    }
    private void ApplyDirectIndustryVehicleEffect83(NativeIndustryLoading83.Effect effect)
    {
        var world=NativeServiceWorld!;var car=world.NativeWorld!.MovementWorldOrder.Single(c=>c.NativeIdentity==effect.Vehicle);
        if(effect.Operation=="animation")
            ApplyNativeMeshAnimation(ArgumentsInProcess83(new{vehicle=car.SourceKey,operation="SetMeshAnimationState",slot=effect.Name,valueWord=effect.Enabled?1u:0u,durationWord=0u}));
        else if(effect.Operation=="sound")
        {
            var result=JsonSerializer.SerializeToElement(WindowInProcess83("world-sound-play",ArgumentsInProcess83(new{
                assetKuid=car.Spec.Traincar,filename=effect.Name,gainWord=0x447a0000u,referenceWord=0x41a00000u,
                secondDistanceWord=0x447a0000u,sourceKey="vehicle:"+car.SourceKey,attachment="",boolWord=0u})));
            if(!result.TryGetProperty("status",out var status)||status.GetString()!="Played"||result.GetProperty("returnWord").GetUInt32()!=0x41200000)
                throw new InvalidOperationException("Original industry sound callback was not accepted by the actual voice owner.");
        }
        else throw new InvalidDataException("Unknown original industry vehicle callback effect.");
    }
    internal void ObserveDirectIndustryMessages83(IReadOnlyList<NativeScriptRouter.Delivery> deliveries)
    {
        EnsureDirectIndustryLoading83();var world=NativeServiceWorld!;
        foreach(var delivery in deliveries.Where(d=>d.Sequence>directIndustryPostedObserved83))
        {
            var message=delivery.Message;
            foreach(var command in directIndustryCommands83.Values.ToArray())
            {
                uint actor=directIndustryActors83![command.Industry];
                if(delivery.Sequence<=command.StartedAfter)continue;
                if(command.Phase==1)
                {
                    if(message.Source==actor&&message.Major=="SceneryTrigger"&&message.Minor=="Enter"&&
                        world.NativeWorld!.Managers.Single(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==command.Manager).Members.Any(c=>c.NativeIdentity==message.Destination))
                        BeginDirectIndustryHandling83(command);
                    else if(message.Source==command.Manager&&message.Destination==command.Manager&&message.Major=="Trigger"&&message.Minor=="Not-inside")command.Phase=3;
                }
                else if(command.Phase==2)
                {
                    if(message.Source==actor&&message.Destination==command.Manager&&message.Major=="HandleTrain"&&message.Minor=="Release")
                    {
                        // Last RemoveVehicle already restored the source
                        // controller. Delayed notification must not overwrite
                        // intervening player/source control changes.
                        if(command.Remaining.Count!=0)RestoreDirectIndustryControl83(command);
                        command.Phase=3;
                    }
                    else if(message.Destination==actor&&message.Major=="Object"&&message.Minor is "InnerEnter" or "Stopped" or "Leave")
                        HandleDirectIndustryVehicle83(command,message.Source,message.Minor);
                }
                if(message.Source==command.Manager&&message.Major=="Train"&&message.Minor=="StartedMoving")
                    foreach(var car in world.NativeWorld!.Managers.Single(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==command.Manager).Members)directIndustryLoading83!.ResetStop(car.NativeIdentity);
            }
            directIndustryPostedObserved83=delivery.Sequence;
        }
    }
    private void BeginDirectIndustryHandling83(DirectIndustryCommand83 command)
    {
        var world=NativeServiceWorld!;var manager=world.ResolveNativePriorityManager(command.Manager);
        if(!directIndustryTriggers83!.Contains(command.Industry,manager.Members.Select(c=>c.NativeIdentity),false))
        {command.Phase=3;return;}
        command.Reverser=manager.ManagerGraph.State.Reverser;command.Advisory=manager.ManagerGraph.State.Advisory;
        command.Remaining=manager.Members.Select(c=>c.NativeIdentity).ToHashSet();command.Phase=2;
        world.SetIndustryRunning83(command.Manager,3);
        directIndustryTriggers83.Replay(command.Industry,manager.Members.Select(c=>c.NativeIdentity),true);
    }
    private void HandleDirectIndustryVehicle83(DirectIndustryCommand83 command,uint identity,string minor)
    {
        var world=NativeServiceWorld!;var manager=world.ResolveNativePriorityManager(command.Manager);
        if(minor=="Leave")
        {
            if(!directIndustryTriggers83!.Contains(command.Industry,manager.Members.Select(c=>c.NativeIdentity),false))PostDirectIndustryRelease83(command);
            return;
        }
        if(!command.Remaining.Contains(identity)||directIndustryLoading83!.IsBusy(identity))return;
        var car=manager.Members.SingleOrDefault(c=>c.NativeIdentity==identity);if(car is null)return;
        var industry=world.IndustrySource83!.Industries.Single(i=>i.RecordOffset==command.Industry);
        if(industry.ClassName=="PowerStation"&&minor=="InnerEnter"&&!command.Loading)
        {
            // Source TriggerSupportsMovingLoad requires the real unload command;
            // its body admits velocity strictly between-5 and+5 before callbacks.
            float speed=car.SourceGeometry!.Speed;
            if(speed> -5&&speed<5&&directIndustryLoading83.Start(command.Industry,identity,false,(float)world.FrameTime.Seconds,unchecked((int)world.FrameCountOwner!.Value)))return;
            FinishDirectIndustryVehicle83(command,identity);
        }
        else if(industry.ClassName=="MultipleIndustryNew")
        {
            string? trigger=directIndustryTriggers83!.InnerTriggerContaining(command.Industry,identity);
            // The obsolete source GetFacingRelativeToTrain is the logical
            // inverse of registered GetDirectionRelativeToTrain (raw+c^1).
            if(trigger is null||!GeneratedIndustryStopPolicy83.Evaluate(!world.DirectDriverDirectionRelative83(car),
                world.PortalRelationToTrack83(car,industry),trigger,manager.ManagerGraph.State.Stop!=0))return;
            if(minor=="InnerEnter")
            {
                // Original BaseIndustryMain1038..1147: replaying an inner
                // trigger for a stopped train posts Object/Stopped; a moving
                // controlled train instead executes PerformInnerEnterStop.
                if(manager.ManagerGraph.State.Stop!=0)
                    PostDirectIndustry83(identity,directIndustryActors83![command.Industry],"Object","Stopped");
                else world.DirectDriverControl83(command.Manager,NativeTrainControl.Script,0);
                return;
            }
            if(minor!="Stopped")return;
            // PerformStopped sets this vehicle's train to source mode4/DCC0
            // before invoking its actual stopped-load callback.
            world.DirectDriverControl83(command.Manager,NativeTrainControl.Script,0);
            // Its placed source IPIC collection is empty. The original stopped
            // callback executes zero product/track iterations, then releases its
            // unlocked vehicle; no fabricated cargo transfer is substituted.
            if(industry.Properties.TryGetProperty("baseindustry.ipiccollectionsize",out var collectionSize)&&DriverAssignment.Number(collectionSize)!=0)
                throw new InvalidDataException("Original MultipleIndustry product configuration changed.");
            FinishDirectIndustryVehicle83(command,identity);
        }
        else if(industry.NorthbayLogDeck98 || loadingRuntimeClass922(industry.ClassName))
        {
            string? trigger=directIndustryTriggers83!.InnerTriggerContaining(command.Industry,identity);if(trigger is null)return;
            bool moving=!industry.NorthbayLogDeck98 &&
                IndustryPolicies922.SupportsMoving(industry.ClassName,IndustryContext922(command,car,industry,trigger,true));
            if(minor=="InnerEnter"&&moving)
            {
                var context=IndustryContext922(command,car,industry,trigger,true);
                var plans=IndustryPolicies922.Reports(industry.ClassName,context,true,directIndustryLoading83.Runtime(command.Industry)!.Script.Enabled);
                if(directIndustryLoading83.StartReports922(command.Industry,identity,plans,(float)world.FrameTime.Seconds,unchecked((int)world.FrameCountOwner!.Value)))return;
                FinishDirectIndustryVehicle83(command,identity);return;
            }
            var stopped=IndustryContext922(command,car,industry,trigger,false);
            if(!(industry.NorthbayLogDeck98 ? NorthbayLogDeck98.SupportsStopped(stopped) :
                IndustryPolicies922.SupportsStopped(industry.ClassName,stopped)))return;
            if(minor=="InnerEnter")
            {
                if(manager.ManagerGraph.State.Stop!=0)PostDirectIndustry83(identity,directIndustryActors83![command.Industry],"Object","Stopped");
                else world.DirectDriverControl83(command.Manager,NativeTrainControl.Script,0);
                return;
            }
            if(minor!="Stopped")return;
            world.DirectDriverControl83(command.Manager,NativeTrainControl.Script,0);
            var runtime=directIndustryLoading83.Runtime(command.Industry)!;
            if(industry.ClassName=="forestry")runtime.Script.MonitorStopped(identity);
            var reports=industry.NorthbayLogDeck98 ? NorthbayLogDeck98.Reports(stopped) :
                IndustryPolicies922.Reports(industry.ClassName,stopped,false,runtime.Script.Enabled,runtime.Processes.HasAmount);
            if(!directIndustryLoading83.StartReports922(command.Industry,identity,reports,(float)world.FrameTime.Seconds,unchecked((int)world.FrameCountOwner!.Value)))FinishDirectIndustryVehicle83(command,identity);
        }
    }
    private static bool loadingRuntimeClass922(string cls)=>cls is "PulpMill" or "lumber_mill" or "CoalMine" or "forestry" or "steam_filling_station" or "MultipleIndustry" or "watertank";
    private IndustryVehicleContext922 IndustryContext922(DirectIndustryCommand83 command,TrainVehicle car,NativeIndustrySource83.Industry owner,string trigger,bool moving)
    {
        string track=owner.NorthbayLogDeck98 ? "" : IndustryPolicies922.RelationTrack(owner.ClassName,moving);int relation=track.Length==0?0:NativeServiceWorld!.IndustryRelationToTrack922(car,owner,track);
        bool direction=NativeServiceWorld!.DirectDriverDirectionRelative83(car);var manager=NativeServiceWorld.ResolveNativePriorityManager(command.Manager);
        return new(command.Loading?IndustryCommand922.Load:IndustryCommand922.Unload,trigger,relation,!direction,direction,manager.ManagerGraph.State.Stop!=0,car.SourceGeometry!.Speed);
    }
    private void ApplyIndustryRuntimeEffect922(int offset,IndustryRuntime922.Effect effect)
    {
        if(effect.Operation=="post")PostDirectIndustry83(directIndustryActors83![offset],directIndustryActors83[offset],effect.Slot,effect.Payload??"");
        else WindowInProcess83("industry-effect922",ArgumentsInProcess83(new{industry=offset,operation=effect.Operation,slot=effect.Slot,value=effect.Value,payload=effect.Payload}));
    }
    private void ReplayIndustryStopped922(int offset)
    {
        foreach(var command in directIndustryCommands83.Values.Where(c=>c.Industry==offset&&c.Phase==2).ToArray())
            directIndustryTriggers83!.Replay(offset,command.Remaining,true);
    }
    internal IndustryRuntime922? IndustryRuntimeFor922(int offset)=>directIndustryLoading83?.Runtime(offset);
    private void FinishDirectIndustryVehicle83(DirectIndustryCommand83 command,uint identity)
    {
        string major=NativeServiceWorld!.IndustrySource83!.Industries.Single(i=>i.RecordOffset==command.Industry).ClassName=="PowerStation"?"BaseIndustry":"GenericIndustry";
        PostDirectIndustry83(directIndustryActors83![command.Industry],directIndustryActors83[command.Industry],major,"LoadComplete");
        command.Remaining.Remove(identity);
        if(command.Remaining.Count==0)
        {
            // RemoveVehicle relinquishes the last actual controller member
            // before the original delayed HandleTrain/Release notification.
            RestoreDirectIndustryControl83(command);PostDirectIndustryRelease83(command);
        }
        else if(major=="GenericIndustry")
        {
            // Empty-IPIC callbacks retain no asynchronous loading locks.
            // PerformStopped305..345 resumes the remaining controlled train
            // so its later cars can reach their own source trigger windows.
            NativeServiceWorld.SetIndustryRunning83(command.Manager,3);
        }
    }
    private void PostDirectIndustryRelease83(DirectIndustryCommand83 command)
    {
        if(command.ReleasePosted)return;PostDirectIndustry83(directIndustryActors83![command.Industry],command.Manager,"HandleTrain","Release",1000);command.ReleasePosted=true;
    }
    private void RestoreDirectIndustryControl83(DirectIndustryCommand83 command)
        =>NativeServiceWorld!.RestoreIndustryControls83(command.Manager,command.Reverser,command.Advisory);
    internal InProcessDriverEffect83 ApplyInProcessIndustryCommand83(DriverAssignment driver,DriverCommandState command,string phase)
    {
        var world=NativeServiceWorld!;
        if(phase=="begin" && (driver.VehicleKey is not { } vehicle || !world.TryCurrentQuickDriveVehicle(vehicle,out _,out _)))
            return new(InProcessDriverEffectState83.NotStarted);
        EnsureDirectIndustryLoading83();
        if(phase=="end")
        {
            if(directIndustryCommands83.Remove(driver.IdentityKey,out var old)&&old.Phase==2&&old.Remaining.Count!=0)RestoreDirectIndustryControl83(old);
            return new(InProcessDriverEffectState83.Completed);
        }
        if(command.Kuid is not("-3:10076" or "-3:10077"))throw new InvalidDataException("Unknown original industry schedule command.");
        if(phase=="begin")
        {
            if(directIndustryCommands83.ContainsKey(driver.IdentityKey))throw new InvalidOperationException("Driver already owns an industrial command.");
            var manager=world.DirectDriverManager83(driver);uint id=manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity;
            string? key=directLastVisitedIndustries83.GetValueOrDefault(id);
            string name=PropertyStringInProcess83(command.Properties,"industryName");
            var owner=world.IndustrySource83!.Industries.SingleOrDefault(i=>key=="route:"+i.RecordOffset)
                ??world.IndustrySource83.Industries.SingleOrDefault(i=>i.Name==name);
            if(owner is null)
            {
                WindowInProcess83("driver-notify83",ArgumentsInProcess83(new{driver=driver.IdentityKey,text=CommandStringInProcess83(command.Kuid,"msg_error_industry_not_found")}));
                return new(InProcessDriverEffectState83.NotStarted);
            }
            if (owner.RuntimeUnavailable98 is { } reason)
                return new(InProcessDriverEffectState83.Failed, reason);
            if (owner.NorthbayWaterFilling98 && (command.Kuid != "-3:10076" || !manager.Members.Any(NorthbayWaterFilling98.CanFill)))
                return new(InProcessDriverEffectState83.Failed,"This tank loads water into the original Northbay Garratt.");
            var props=command.Properties.ValueKind==JsonValueKind.Object?command.Properties.EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.Clone()):new Dictionary<string,JsonElement>();
            props["industryName"]=JsonSerializer.SerializeToElement(owner.Name);command.Properties=JsonSerializer.SerializeToElement(props);
            var active=new DirectIndustryCommand83{Driver=driver.IdentityKey,Kuid=command.Kuid,Manager=id,Industry=owner.RecordOffset,
                Loading=command.Kuid=="-3:10076",StartedAfter=world.SourcePostedRouter!.Sequence};
            directIndustryCommands83.Add(driver.IdentityKey,active);
            directIndustryTriggers83!.Replay(owner.RecordOffset,manager.Members.Select(c=>c.NativeIdentity),false);
            PostDirectIndustry83(id,id,"Trigger","Not-inside",1000);
        }
        var current=directIndustryCommands83.GetValueOrDefault(driver.IdentityKey)??throw new InvalidOperationException("Original industry command state is missing.");
        return new(current.Phase==3?InProcessDriverEffectState83.Completed:InProcessDriverEffectState83.Running);
    }
}
