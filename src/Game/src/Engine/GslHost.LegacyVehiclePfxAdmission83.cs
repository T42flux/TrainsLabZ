namespace TrainzLab.Engine
{
    using System.IO;
    using System.Text.Json;

    public sealed partial class GslHost
    {
        internal JsonElement PrepareLegacyVehiclePfxObserver83(string exactOriginalSnapshotJson,SessionSnapshotDoc actualDetachedCandidate)
        {
            var native=actualDetachedCandidate.Native??throw new InvalidDataException("PFX admission requires its actual ordinary detached candidate.");
            if(native.PhysicalContacts?.Registry?.Version!=1)throw new InvalidDataException("The actual inactive legacy PFX recipe retains population1.");
            var router=native.World.SourceScriptRouter??throw new InvalidDataException("Actual preserved native source router is required for the NEW observer boundary.");
            var owner=LegacyVehiclePfxAdmission83.PrepareNewObserver(exactOriginalSnapshotJson,router);
            return JsonSerializer.SerializeToElement(new{observed=owner.Observed,overrides=owner.Overrides});
        }
    }
}
