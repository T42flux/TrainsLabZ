using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private Dictionary<string,DirectScheduleReissue84> PrepareDirectScheduleReissues84(
        Dictionary<string,DirectScheduleReissue84>? saved,Dictionary<string,DriverCommandState> executing,
        Dictionary<string,DirectDriverDomainSaved83> domains,ulong sequence,ulong observed)
    {
        saved??=new(StringComparer.Ordinal);
        if(saved.Count>4096)throw new InvalidDataException("Too many failed source schedule continuations.");
        if(saved.Count==0)return new(StringComparer.Ordinal); // Historical absent carrier needs no AI owner.
        var candidate=ActiveInProcessRestoreContext83;
        var checkpoint=candidate is null?null:InProcessCheckpoint83.ReadVerifiedDocument(candidate.Document.VmStatics!);
        var ai=checkpoint is null?compiledAi83?.Capture():
            JsonSerializer.Deserialize<CompiledAiRuntime83.CaptureState>(checkpoint.Sections["ai"].State.GetRawText(),new JsonSerializerOptions{PropertyNameCaseInsensitive=true});
        var router=candidate?.Document.Native?.World.SourceScriptRouter??(candidate is null?NativePostedRouter?.Capture():null);
        var drivers=(_restoringPlayerDriverOwner78??DriversInProcess83).Drivers;
        foreach(var pair in saved)
        {
            var retry=pair.Value;
            var driver=drivers.SingleOrDefault(d=>d.IdentityKey==pair.Key&&d.SourceVmOwned&&d.Running);
            if(retry is null||driver is null||retry.Manager is 0 or uint.MaxValue||retry.DriverIdentity is 0 or uint.MaxValue||
               retry.Request==0||retry.Request>sequence||retry.Vehicle is null||retry.Properties is null||
               driver.VehicleKey!=retry.Vehicle||driver.NativeScriptIdentity!=retry.DriverIdentity||
               !DirectScheduleReissueOwnerMatches104(retry)||!HasSourceFalseFailExecute84(retry.Kuid)||
               !executing.TryGetValue(pair.Key,out var command)||command.Kuid!=retry.Kuid||
               !SameExecutingCommandProperties83(command.Properties,retry.Properties)||domains.ContainsKey(pair.Key)||
               router is null||observed>router.Sequence||retry.After>router.Sequence||retry.Due>NativePostedMessages.TimeMask||
               retry.Ready!=(retry.Delivered is not null)||retry.Delivered is{}delivered&&
                   (delivered<=retry.After||delivered>observed||retry.Due>router.ClockWord))
                throw new InvalidDataException("Saved failed schedule differs from its exact source driver/head/current manager.");
            var request=ai?.Instances.SingleOrDefault(i=>i.Request.Id==retry.Request);
            if(request is null||request.State!=CompiledAiState83.Released||request.Request.DriverKey!=pair.Key||
               request.Request.DriverScriptIdentity!=retry.DriverIdentity||request.Request.ManagerIdentity!=retry.Manager)
                throw new InvalidDataException("Saved failed schedule lost its exact retired AI request.");
            if(!retry.Ready)
            {
                bool Match(NativePostedMessages.Message message)=>message.Source==retry.Manager&&message.Destination==0&&
                    message.Major=="Schedule"&&message.Minor=="Complete"&&message.RawDelay==100&&message.TimeWord==retry.Due;
                bool queued=router.Ready.Concat(router.Delayed).Any(Match)||router.Pending.Any(d=>d.Sequence>retry.After&&Match(d.Message));
                if(router.Compiled is{}typed)
                    queued|=typed.Ready.Concat(typed.Delayed).Select(CompiledEventRuntime83.ToMessage).Any(Match);
                if(!queued)throw new InvalidDataException("Saved failed schedule has no actual queued completion packet.");
            }
        }
        return new(saved,StringComparer.Ordinal);
    }
}
