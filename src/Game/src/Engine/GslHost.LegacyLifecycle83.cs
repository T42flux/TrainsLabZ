using System.Text.Json;
using System.Security.Cryptography;
using System.Text;

namespace TrainzLab.Engine;

public sealed record LegacyMigrationProvenance83(string Schema,string MapId,string OriginalVmSha256,
    string LibraryCatalogSha256,JsonElement OriginalIdentity,double SourceClock,double SimClock,double NativeClock,
    bool NativeSourceServicesAdmitted);

public sealed partial class GslHost
{
    public LegacyMigrationProvenance83? LegacyMigration83 {get;private set;}
    private sealed record LegacyLifecycleCheckpoint83(LegacyMigrationProvenance83? Imported);
    private void BindInProcessLegacyLifecycleCheckpoint83()
    {
        BindCheckpointOwner83("legacy-lifecycle","direct-legacy-lifecycle83/1",()=>new LegacyLifecycleCheckpoint83(LegacyMigration83),
            saved=>
            {
                if(saved is null)throw new InvalidDataException("Legacy lifecycle checkpoint is null.");
                if(saved.Imported is{}p&&(p.Schema!="legacy-v2-to-source-csharp83/1"||p.MapId!=InProcessRegistry83!.MapId||
                    p.LibraryCatalogSha256!=LegacyVmData83.LibraryCatalogSha83||p.OriginalVmSha256.Length!=64||
                    p.OriginalVmSha256.Any(c=>!Uri.IsHexDigit(c))||!double.IsFinite(p.SourceClock)||p.SourceClock<0||
                    !double.IsFinite(p.SimClock)||p.SimClock<0||!double.IsFinite(p.NativeClock)||p.NativeClock<0||
                    !p.NativeSourceServicesAdmitted||p.OriginalIdentity.ValueKind!=JsonValueKind.Object||
                    !p.OriginalIdentity.TryGetProperty("mapId",out var map)||map.GetString()!=p.MapId))
                    throw new InvalidDataException("Legacy lifecycle provenance differs from the actual source admission.");
                return saved with{Imported=saved.Imported is{}value?value with{OriginalIdentity=value.OriginalIdentity.Clone()}:null};
            },()=>new LegacyLifecycleCheckpoint83(LegacyMigration83),saved=>LegacyMigration83=saved.Imported);
    }
    internal void RecordLegacyLifecycle83(LegacyVmData83 data,string original,double nativeClock)
    {
        if(LegacyMigration83 is not null)throw new InvalidOperationException("Legacy lifecycle was already admitted.");
        LegacyMigration83=new("legacy-v2-to-source-csharp83/1",data.MapId,
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(original))).ToLowerInvariant(),
            LegacyVmData83.LibraryCatalogSha83,data.Identity.Clone(),data.SourceClock,data.PhysicalClock,nativeClock,true);
        _lastAuthoritativeFrameSeconds=data.PhysicalClock;_lastFrameSeconds=data.PhysicalClock;
        LastAcknowledgedVmClock=data.PhysicalClock;_frameInFlight=false;_stalls=0;
    }
    internal Action PrepareLegacyPortalState83(LegacyVmData83 data)
    {
        var plans=LegacyPortalImport83.Prepare(data);EnsureDirectPortalActors83();
        var source=NativeServiceWorld!.PortalSource83!;
        if(source.Industries.Count!=plans.Count)throw new InvalidDataException("Legacy Portal source actor population differs.");
        var prepared=new Dictionary<int,NativePortalRuntime83>();
        foreach(var portal in source.Industries)
        {
            var old=plans.SingleOrDefault(p=>p.HostKey=="portal:portal:"+portal.Kuid)
                ??throw new InvalidDataException("Legacy Portal has no exact original placed actor alias.");
            var runtime=CreateDirectPortalRuntime83(portal,directPortalActors83![portal.RecordOffset]);
            runtime.RestoreLegacyFilterMissing83(old.MissingConsumeFilter);
            runtime.RestoreLegacyProductionSleep(NativeServiceWorld.FrameTime.Seconds,old.Interval,old.Remaining);
            prepared.Add(portal.RecordOffset,runtime);
        }
        var router=NativePostedRouter??throw new InvalidOperationException("Legacy Portal needs the newly admitted actual source router.");
        if(router.Sequence!=0||router.Acknowledged!=0||router.Pending.Count!=0)
            throw new InvalidDataException("Legacy Portal cannot replace an already running source packet stream.");
        return ()=>{directPortals83=prepared;directPortalPostedObserved83=0;};
    }
}
