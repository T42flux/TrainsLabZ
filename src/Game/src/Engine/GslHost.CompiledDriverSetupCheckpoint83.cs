namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record DriverSetupSaved83(string CatalogSha256,Dictionary<string,DirectRuleActor83> Actors,Dictionary<string,DirectDriverSetup83> Setups);
    private DriverSetupSaved83 CaptureDirectDriverSetup83()=>new(compiledSessions83?.Catalog.ContentSha256??"",
        new(directRuleActors83,StringComparer.Ordinal),new(directDriverSetups83,StringComparer.Ordinal));
    private DriverSetupSaved83 PrepareDirectDriverSetup83(DriverSetupSaved83 saved)
    {
        if(saved.CatalogSha256!=compiledSessions83?.Catalog.ContentSha256||saved.Actors.Count>4096||saved.Setups.Count>4096||saved.Actors.Values.Select(a=>a.Identity).Distinct().Count()!=saved.Actors.Count)
            throw new InvalidDataException("Saved authored DriverSetup source/identity inventory differs.");
        var world=RequestRestoreWorld83();uint ceiling=world.IdentityPool?.Ceiling??throw new InvalidOperationException("No candidate rule identity allocator.");
        var occupied=RequestRestoreOccupied83();
        foreach(var pair in saved.Actors)
        {
            var actor=pair.Value;
            if(!compiledSessions83!.Catalog.SessionMap.TryGetValue(actor.SessionId,out var session)||session.Rule(actor.RuleIndex)is not{}rule||
                pair.Key!=rule.InstanceId(actor.SessionId)||rule.ScriptClass!=actor.ClassName||rule.LibrarySha256!=actor.LibrarySha256||
                actor.Identity is 0 or uint.MaxValue||actor.Identity>=ceiling||occupied.Contains(actor.Identity))
                throw new InvalidDataException("Saved authored rule actor has no exact source/candidate owner.");
        }
        foreach(var pair in saved.Setups)
        {
            var setup=pair.Value;
            if(pair.Key!=setup.Key||setup.Drivers.Length>4096||setup.Result is not(null or "completed" or "failed")||
                !saved.Actors.Values.Any(a=>a.Identity==setup.Actor&&a.ClassName=="DriverSetupRule"&&setup.Key=="driver-setup83:"+a.SessionId+":"+a.RuleIndex))
                throw new InvalidDataException("Invalid saved DriverSetup coroutine.");
            foreach(var driver in setup.Drivers)
            {
                if(driver.Name is null||driver.Kuid is null||driver.Commands.ValueKind!=System.Text.Json.JsonValueKind.Object)
                    throw new InvalidDataException("Invalid saved DriverSetup driver properties.");
                if(setup.Result is null&&driver.Vehicle is{}key)ValidatePendingDriverSetupVehicle98(key);
            }
        }
        return saved with{Actors=new(saved.Actors,StringComparer.Ordinal),Setups=new(saved.Setups,StringComparer.Ordinal)};
    }
    private void PublishDirectDriverSetup83(DriverSetupSaved83 saved)
    {directRuleActors83=saved.Actors;directDriverSetups83=saved.Setups;}
    private void BindDirectDriverSetupCheckpoint83()=>BindCheckpointOwner83<DriverSetupSaved83,DriverSetupSaved83>(
        "driver-setup","direct-driver-setup83/1",CaptureDirectDriverSetup83,PrepareDirectDriverSetup83,
        CaptureDirectDriverSetup83,PublishDirectDriverSetup83);
}
