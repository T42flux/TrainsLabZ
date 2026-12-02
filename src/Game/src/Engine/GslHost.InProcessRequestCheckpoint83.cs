using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record InProcessRequestState83(Dictionary<int,uint> Consists,uint[] Created,uint[] Deleted,
        long[] Pending,long[] Delivered,uint? Handler,long Token,ulong Observed,
        Dictionary<string,InProcessProductFilter83> Filters,string? ProductSource,
        Dictionary<string,InProcessExecutingCommand83> Executing,long Begun,long Completed,
        Dictionary<string,InProcessCabScript83> CabScripts,
        Dictionary<string,NativeCabAnimationOwner83.Snapshot> CabAnimations,
        Dictionary<string,DirectDriverDomainSaved83> Domains,ulong DomainSequence,
        Dictionary<string,InProcessServiceActor83> ServiceActors,Dictionary<string,DirectRunaround83>? Runarounds=null,
        Dictionary<string,DirectTriggerWait83>? TriggerWaits=null,
        Dictionary<string,DirectScheduleReissue84>? ScheduleReissues84=null,
        Dictionary<string,DirectWaitTimer96>? WaitTimers96=null,
        Dictionary<string,DirectUntilTime99>? UntilTimes99=null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        Dictionary<string,InProcessExecutingCommand83>? Unstarted98=null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        Dictionary<string,DirectNamedDecouple98>? Decouples98=null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        Dictionary<uint,DirectSplitWait98>? SplitWaits98=null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        Dictionary<string,DirectHaltTrainWait98>? HaltTrainWaits98=null);
    private sealed record InProcessExecutingCommand83(string Kuid,string Properties);
    private sealed record PreparedInProcessRequestState83(Dictionary<int,uint> Consists,HashSet<uint> Created,HashSet<uint> Deleted,
        List<long> Pending,HashSet<long> Delivered,uint? Handler,long Token,ulong Observed,
        Dictionary<string,InProcessProductFilter83> Filters,string? ProductSource,
        Dictionary<string,DriverCommandState> Executing,long Begun,long Completed,
        Dictionary<string,InProcessCabScript83> CabScripts,
        Dictionary<string,NativeCabAnimationOwner83> CabAnimations,
        Dictionary<string,DirectDriverDomain83> Domains,ulong DomainSequence,
        Dictionary<string,InProcessServiceActor83> ServiceActors,Dictionary<string,DirectRunaround83> Runarounds,
        Dictionary<string,DirectTriggerWait83> TriggerWaits,
        Dictionary<string,DirectScheduleReissue84> ScheduleReissues84,
        Dictionary<string,DirectWaitTimer96> WaitTimers96,
        Dictionary<string,DirectUntilTime99> UntilTimes99,
        Dictionary<string,DriverCommandState> Unstarted98,
        Dictionary<string,DirectNamedDecouple98> Decouples98,
        Dictionary<uint,DirectSplitWait98> SplitWaits98,
        Dictionary<string,DirectHaltTrainWait98> HaltTrainWaits98);

    private InProcessRequestState83 CaptureInProcessRequests83()
    {
        RetireInProcessVehicleOwners83();
        return new(new(inProcessConsistActors83),inProcessCreatedConsists83.ToArray(),inProcessDeletedConsists83.ToArray(),
            inProcessOperationsPending83.ToArray(),inProcessOperationsDelivered83.ToArray(),inProcessConsistDataActor83,
            inProcessOperationsToken83,inProcessRequestPostedObserved83,new(inProcessProductFilters83,StringComparer.Ordinal),
            inProcessProductSourceSha83,inProcessDriverQueueActive83.ToDictionary(p=>p.Key,p=>
                new InProcessExecutingCommand83(p.Value.Kuid,JsonSerializer.Serialize(p.Value.Properties)),StringComparer.Ordinal),
            InProcessDriverCommandsBegun83,InProcessDriverCommandsCompleted83,new(inProcessCabScripts83,StringComparer.Ordinal),
            inProcessCabAnimations83.ToDictionary(p=>p.Key,p=>p.Value.Capture(),StringComparer.Ordinal),CaptureDirectDriverDomains83(),inProcessDriverRequest83,
            new(inProcessServiceActors83,StringComparer.Ordinal),new(inProcessRunarounds83,StringComparer.Ordinal),CaptureOriginalTriggerWaits15(),
            new(directScheduleReissues83,StringComparer.Ordinal),new(directWaitTimers96,StringComparer.Ordinal),CaptureInProcessUntilTimes16(),
            inProcessDriverQueueUnstarted98.Count == 0 ? null : inProcessDriverQueueUnstarted98.ToDictionary(
                pair => pair.Key, pair => new InProcessExecutingCommand83(pair.Value.Kuid,
                    JsonSerializer.Serialize(pair.Value.Properties)), StringComparer.Ordinal),
            _namedDecouples98.Count == 0 ? null : new(_namedDecouples98, StringComparer.Ordinal),
            directSplitWaits98.Count == 0 ? null : new(directSplitWaits98),
            directHaltTrainWaits98.Count == 0 ? null : new(directHaltTrainWaits98,StringComparer.Ordinal));
    }
    private static bool SameExecutingCommandProperties83(JsonElement candidate,string saved)
    {
        // The snapshot writer indents JsonElement properties but the executing
        // head is stored as a JSON string. Compare the same compact encoding,
        // retaining exact keys, order, number lexemes, types and array order.
        // No floating-point conversion or missing-property default is allowed.
        using var document=JsonDocument.Parse(saved,new JsonDocumentOptions{MaxDepth=256});
        return JsonSerializer.Serialize(candidate)==JsonSerializer.Serialize(document.RootElement);
    }
    private PreparedInProcessRequestState83 PrepareInProcessRequests83(InProcessRequestState83 saved)
    {
        if(saved.Consists is null||saved.Created is null||saved.Deleted is null||saved.Pending is null||saved.Delivered is null||
           saved.Filters is null||saved.Executing is null||saved.CabScripts is null||saved.CabAnimations is null||saved.Token<0||saved.Begun<0||saved.Completed<0||saved.Completed>saved.Begun||
           saved.Consists.Count>4096||saved.Filters.Count>65536||saved.Executing.Count>4096||saved.Handler is 0 or uint.MaxValue||
           saved.Consists.Any(p=>p.Key<0||p.Value is 0 or uint.MaxValue)||saved.Created.Concat(saved.Deleted).Any(v=>v is 0 or uint.MaxValue)||
           saved.Created.Distinct().Count()!=saved.Created.Length||saved.Deleted.Distinct().Count()!=saved.Deleted.Length||
           saved.Pending.Concat(saved.Delivered).Any(v=>v<=0||v>saved.Token)||
           saved.Pending.Concat(saved.Delivered).Distinct().Count()!=saved.Pending.Length+saved.Delivered.Length||
           saved.Pending.Zip(saved.Pending.Skip(1),(a,b)=>a>=b).Any(v=>v)||
           saved.Token>0&&saved.Handler is null)
            throw new InvalidDataException("Invalid direct request lifecycle continuation.");
        ProductPickerRow78[] productRows=[];
        if(saved.ProductSource is not null||saved.Filters.Count>0)
        {
            var source=LoadInProcessProducts83();productRows=source.Rows;
            if(!string.Equals(saved.ProductSource,source.Sha,StringComparison.Ordinal))
                throw new InvalidDataException("Product restriction source content changed across continuation.");
        }
        var world=RequestRestoreWorld83();
        foreach(var pair in saved.Filters)
        {
            _=RequestRestoreCar83(pair.Key);
            if(pair.Value.Products is null||pair.Value.Categories is null||
               pair.Value.Products.Length>4096||pair.Value.Categories.Length>4096||
               pair.Value.Products.Distinct(StringComparer.Ordinal).Count()!=pair.Value.Products.Length||
               pair.Value.Categories.Distinct(StringComparer.Ordinal).Count()!=pair.Value.Categories.Length||
               pair.Value.Products.Any(v=>string.IsNullOrEmpty(v)||!productRows.Any(r=>r.Kuid==v)))
                throw new InvalidDataException("Saved direct product filter has a foreign vehicle or product owner.");
        }
        var drivers=(_restoringPlayerDriverOwner78??DriversInProcess83).Drivers;
        var active=new Dictionary<string,DriverCommandState>(StringComparer.Ordinal);
        foreach(var pair in saved.Executing)
        {
            var driver=drivers.SingleOrDefault(d=>d.IdentityKey==pair.Key&&d.SourceVmOwned)
                ??throw new InvalidDataException("Executing source command has no candidate driver.");
            if(!driver.Running||driver.Commands.Count==0||driver.Commands[0].Kuid!=pair.Value.Kuid||
               !SameExecutingCommandProperties83(driver.Commands[0].Properties,pair.Value.Properties))
                throw new InvalidDataException("Executing source command differs from its candidate canonical queue head.");
            active.Add(pair.Key,driver.Commands[0]);
        }
        var unstarted = new Dictionary<string,DriverCommandState>(StringComparer.Ordinal);
        if (saved.Unstarted98 is { } declined)
        {
            if (declined.Count > 4096) throw new InvalidDataException("Too many unstarted driver commands.");
            foreach (var pair in declined)
            {
                var driver = drivers.SingleOrDefault(d => d.IdentityKey == pair.Key && d.SourceVmOwned);
                if (active.ContainsKey(pair.Key) || driver is not { Running: true } ||
                    driver.Commands.Count == 0 || pair.Value is not { Kuid: string kuid } ||
                    (kuid is not ("-3:10058" or "-3:11058" or "-3:10076" or "-3:10077" or "-3:10081" or "-3:10082" or "-3:10083") &&
                     kuid != "-3:10186" && !IsTrackmarkNavigation98(kuid)) ||
                    driver.Commands[0].Kuid != pair.Value.Kuid ||
                    !SameExecutingCommandProperties83(driver.Commands[0].Properties, pair.Value.Properties))
                    throw new InvalidDataException("Unstarted command differs from its candidate canonical queue head.");
                unstarted.Add(pair.Key, driver.Commands[0]);
            }
        }
        var cabCatalog=ActiveInProcessRestoreContext83 is{} cabCandidate
            ?TrainzLab.Assets.CabControlSources.Load(Path.Combine(cabCandidate.Assets.AssetsDir,"catalog")):null;
        var cabAttachments=ActiveInProcessRestoreContext83 is{} attachmentsCandidate
            ? attachmentsCandidate.Assets.Cabs?.RenderAttachments ?? TrainzLab.Assets.VehicleRenderAttachments.Load(
                Path.Combine(attachmentsCandidate.Assets.AssetsDir, "catalog", "vehicle_render_attachments.json"))
            : null;
        var verifiedCabScripts922=new Dictionary<string,InProcessCabScript83>(saved.CabScripts,StringComparer.Ordinal);
        foreach(var pair in saved.CabScripts)
        {
            var value=pair.Value;
            CabControlRuntime cabin;
            if(cabCatalog is not null && cabAttachments is not null && ActiveInProcessRestoreContext83 is { } context)
            {
                var (car,_)=RequestRestoreCar83(pair.Key);
                var prepared = context.Assets.PreparedVehicles98.SingleOrDefault(
                    vehicle => vehicle.Template.Kuid == car.Spec.Traincar);
                if (prepared?.PreparedCabControls98 is { } local)
                    cabin = new(car, local.Source, local.Digest);
                else
                {
                    string interior=cabAttachments.InteriorFor(car.Spec.Traincar)??throw new InvalidDataException("Candidate vehicle has no original interior.");
                    if(!cabCatalog.Interiors.TryGetValue(interior,out var definition))throw new InvalidDataException("Candidate interior has no original control metadata.");
                    cabin=new(car,definition,cabCatalog.Sha256);
                }
            }
            else cabin=world.NativeCabControls.SingleOrDefault(c=>c.Vehicle.SourceKey==pair.Key)
                ??throw new InvalidDataException("Saved cab script has no current original interior owner.");
            string expected=string.IsNullOrEmpty(cabin.Source.ClassName)?"DefaultLocomotiveCabin":cabin.Source.ClassName;
            if(value.ClassName!=expected||value.Interior!=cabin.Source.Kuid||value.SourceSha!=cabin.SourceSha256&&!cabin.Source.AcceptsCatalogue922(value.SourceSha,cabin.SourceSha256)||
               !float.IsFinite(value.FanSpeed)||value.FanSpeed<0||value.FanSpeed>1.1f||
               !double.IsFinite(value.FanDue)||value.FanDue<0||
               value.ClassName!="DD40Cabin"&&(value.FanEnabled||value.WiperEnabled||value.FanTarget is not null||value.FanSpeed!=0))
                 throw new InvalidDataException("Saved direct cab script differs from its source receiver/state.");
            // Normalize only the adopted in-memory owner after exact old bytes
            // and unchanged selected receiver have been verified. Saved input
            // bytes remain untouched; the next capture names current metadata.
            verifiedCabScripts922[pair.Key]=value with{SourceSha=cabin.SourceSha256};
        }
        if(saved.CabAnimations.Count!=saved.CabScripts.Count(p=>p.Value.ClassName is "DD40Cabin" or "cl47cab"))
            throw new InvalidDataException("Saved source interior modifier inventory is incomplete.");
        var animations=new Dictionary<string,NativeCabAnimationOwner83>(StringComparer.Ordinal);
        foreach(var pair in saved.CabAnimations)
        {
            if(!saved.CabScripts.TryGetValue(pair.Key,out var script)||script.ClassName is not("DD40Cabin" or "cl47cab"))
                throw new InvalidDataException("Saved interior animation has no original script receiver.");
            var owner=NativeCabAnimationOwner83.Load(Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..")),pair.Key,script.Interior);
            owner.RestoreLogical(pair.Value);animations.Add(pair.Key,owner);
        }
        var serviceActors=PrepareInProcessServiceActors83(saved.ServiceActors);
        if(saved.Handler is uint handler)
        {
            if(!serviceActors.TryGetValue("script-library:401543:1180:0",out var consistHandler)||handler!=consistHandler.Identity)
                throw new InvalidDataException("Saved QuickDrive operation sender is not the original admitted ConsistDataHandler actor.");
            var context=ActiveInProcessRestoreContext83;
            var router=context is null?NativePostedRouter?.Capture():context.Document.Native?.World.SourceScriptRouter;
            ValidateQuickDriveCompletionPackets98(router,saved.Observed,handler,saved.Pending.Length);
        }
        return new(new(saved.Consists),new(saved.Created),new(saved.Deleted),new(saved.Pending),new(saved.Delivered),
            saved.Handler,saved.Token,saved.Observed,new(saved.Filters,StringComparer.Ordinal),saved.ProductSource,active,saved.Begun,saved.Completed,
            verifiedCabScripts922,animations,PrepareDirectDriverDomains83(saved.Domains,saved.DomainSequence),saved.DomainSequence,
            serviceActors,PrepareDirectRunarounds83(saved.Runarounds??new(StringComparer.Ordinal)),PrepareOriginalTriggerWaits83(saved.TriggerWaits,active),
            PrepareDirectScheduleReissues84(saved.ScheduleReissues84,active,saved.Domains,saved.DomainSequence,saved.Observed),
            PrepareInProcessWaitTimers96(saved.WaitTimers96,active,saved.Observed),
            PrepareInProcessUntilTimes99(saved.UntilTimes99,active),unstarted,
            PrepareNamedDecouples98(saved.Decouples98,active),
            PrepareSplitWaits98(saved.SplitWaits98,active,saved.WaitTimers96,saved.Observed),
            PrepareHaltTrainWaits98(saved.HaltTrainWaits98,active,saved.Observed));
    }
    private static void ValidateQuickDriveCompletionPackets98(NativeScriptRouter.State? router,ulong observed,uint handler,int pending)
    {
        if(router is null||observed<router.Acknowledged||observed>router.Sequence)
            throw new InvalidDataException("Saved QuickDrive operation cursor has no matching source router.");
        var packets=router.Ready.Concat(router.Delayed)
            .Concat(router.Pending.Where(row=>row.Sequence>observed).Select(row=>row.Message));
        if(router.Compiled is { } typed)
            packets=packets.Concat(typed.Ready.Concat(typed.Delayed).Select(CompiledEventRuntime83.ToMessage));
        if(packets.Count(message=>IsQuickDriveCompletion98(message,handler))!=pending)
            throw new InvalidDataException("Saved QuickDrive operation has no matching OperationsComplete packet.");
    }

    private PreparedInProcessRequestState83 ReadLiveInProcessRequests83()
        =>new(inProcessConsistActors83,inProcessCreatedConsists83,inProcessDeletedConsists83,inProcessOperationsPending83,
            inProcessOperationsDelivered83,inProcessConsistDataActor83,inProcessOperationsToken83,inProcessRequestPostedObserved83,
            inProcessProductFilters83,inProcessProductSourceSha83,inProcessDriverQueueActive83,
            InProcessDriverCommandsBegun83,InProcessDriverCommandsCompleted83,inProcessCabScripts83,inProcessCabAnimations83,inProcessDriverDomains83,inProcessDriverRequest83,
            inProcessServiceActors83,inProcessRunarounds83,directTriggerWaits83,directScheduleReissues83,directWaitTimers96,directUntilTimes99,inProcessDriverQueueUnstarted98,_namedDecouples98,directSplitWaits98,directHaltTrainWaits98);
    private void PublishInProcessRequests83(PreparedInProcessRequestState83 state)
    {
        inProcessConsistActors83=state.Consists;inProcessCreatedConsists83=state.Created;inProcessDeletedConsists83=state.Deleted;
        inProcessOperationsPending83=state.Pending;inProcessOperationsDelivered83=state.Delivered;
        inProcessConsistDataActor83=state.Handler;inProcessOperationsToken83=state.Token;inProcessRequestPostedObserved83=state.Observed;
        inProcessProductFilters83=state.Filters;inProcessProductSourceSha83=state.ProductSource;
        inProcessDriverQueueActive83=state.Executing;InProcessDriverCommandsBegun83=state.Begun;InProcessDriverCommandsCompleted83=state.Completed;
        inProcessDriverQueueUnstarted98=state.Unstarted98;
        _namedDecouples98=state.Decouples98;
        directSplitWaits98=state.SplitWaits98;
        directHaltTrainWaits98=state.HaltTrainWaits98;
        inProcessCabScripts83=state.CabScripts;
        inProcessCabAnimations83=state.CabAnimations;
        inProcessDriverDomains83=state.Domains;inProcessDriverRequest83=state.DomainSequence;
        inProcessServiceActors83=state.ServiceActors;inProcessRunarounds83=state.Runarounds;
        directTriggerWaits83=state.TriggerWaits;directScheduleReissues83=state.ScheduleReissues84;directWaitTimers96=state.WaitTimers96;directUntilTimes99=state.UntilTimes99;
    }
    private void BindInProcessRequestCheckpoint83()
        =>BindCheckpointOwner83<InProcessRequestState83,PreparedInProcessRequestState83>("request-lifecycle","trainzlab-direct-request-lifecycle/1",
            CaptureInProcessRequests83,PrepareInProcessRequests83,ReadLiveInProcessRequests83,PublishInProcessRequests83,_=>
            {
                // Original restore_committed retires only transient native menus;
                // script-owned command objects and the canonical schedule survive.
                CloseInProcessDriverMenu83();inProcessDriverDragDriver83=null;inProcessDriverDraggedCommand83=null;
                inProcessDriverMenuGeneration83++;inProcessDriverDragGeneration83++;
            });
}
