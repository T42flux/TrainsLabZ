namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record DirectDetailsSaved83(string SourceSha256,string ProductsSha256,DirectDetailsPage83[] Pages);
    private DirectDetailsSaved83 CaptureInProcessVehicleDetails83()=>new(directDetailsSourceSha83!,directDetailsProductsSha83!,directDetailsPages83.Values.OrderBy(p=>p.Manager).ToArray());
    private Dictionary<uint,DirectDetailsPage83> PrepareInProcessVehicleDetails83(DirectDetailsSaved83 saved)
    {
        if(saved.SourceSha256!=directDetailsSourceSha83||saved.ProductsSha256!=directDetailsProductsSha83||saved.Pages.Length>4096||saved.Pages.Select(p=>p.Manager).Distinct().Count()!=saved.Pages.Length)
            throw new InvalidDataException("Saved original Details source/pages differ.");
        foreach(var page in saved.Pages)
        {
            var actual=RequestRestoreCar83(page.Vehicle);
            if(actual.Manager!=page.Manager)throw new InvalidDataException("Saved original Details selected vehicle belongs to a different candidate manager.");
        }
        return saved.Pages.ToDictionary(p=>p.Manager);
    }
    private void BindInProcessVehicleDetailsCheckpoint83()
    {
        EnsureInProcessVehicleDetails83();
        BindCheckpointOwner83<DirectDetailsSaved83,Dictionary<uint,DirectDetailsPage83>>(
            "vehicle-details","direct-vehicle-details83/1",CaptureInProcessVehicleDetails83,PrepareInProcessVehicleDetails83,
            ()=>directDetailsPages83,pages=>directDetailsPages83=pages);
    }
}
