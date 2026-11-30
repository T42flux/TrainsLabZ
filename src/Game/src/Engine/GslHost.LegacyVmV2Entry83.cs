namespace TrainzLab.Engine
{
    using System;
    using System.IO;
    using System.Text.Json;

    public sealed partial class GslHost
    {
        internal delegate bool LegacyCheckpointMigration83(string originalVm,double clock,out string error);
        private LegacyCheckpointMigration83? legacyCheckpointMigration83;
        private string? legacyCheckpointOriginalVm83;
        private double legacyCheckpointOriginalClock83;
        internal void BindLegacyCheckpointMigration83(LegacyVmV2SeedRecipe83.State83 exactArchive,LegacyCheckpointMigration83 actualCandidateFactory)
        {
            LegacyVmV2SeedRecipe83.Validate(exactArchive);ArgumentNullException.ThrowIfNull(actualCandidateFactory);
            if(legacyCheckpointMigration83 is not null)throw new InvalidOperationException("The actual legacy candidate dispatcher is already bound.");
            using var original=JsonDocument.Parse(exactArchive.OriginalSnapshotJson);
            legacyCheckpointOriginalVm83=original.RootElement.GetProperty("vmStatics").GetString();legacyCheckpointOriginalClock83=original.RootElement.GetProperty("simClock").GetDouble();legacyCheckpointMigration83=actualCandidateFactory;
        }
        private bool TryDispatchOriginalLegacyVm83(string checkpoint,double clock,out bool handled,out string error)
        {
            using var document=JsonDocument.Parse(checkpoint);
            handled=document.RootElement.TryGetProperty("schema",out var schema)&&schema.GetString()=="gsl-vm-statics/v2";error="";
            if(!handled)return false;
            if(legacyCheckpointMigration83 is null)
            {error="Legacy VM-v2 needs its actual full native/application/host participant dispatcher; partial registration is not a whole restore.";return false;}
            if(checkpoint!=legacyCheckpointOriginalVm83||clock!=legacyCheckpointOriginalClock83)
            {error="The original VM-v2 payload differs from the content-pinned full candidate recipe.";return false;}
            return legacyCheckpointMigration83(checkpoint,clock,out error);
        }
    }
}
