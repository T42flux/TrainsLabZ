namespace TrainzLab.Engine
{
    using System;
    using System.IO;
    using System.Security.Cryptography;
    using System.Text.Json;

    public sealed partial class TrainzLabWindow
    {
        private IDisposable? PrepareLegacyHostBootstrapScope83(string? savedFile)
        {
            if(string.IsNullOrEmpty(savedFile))return null;
            string original=File.ReadAllText(savedFile);
            using var outer=JsonDocument.Parse(original);var doc=outer.RootElement;
            string? text=doc.GetProperty("vmStatics").GetString();if(text is null)return null;
            using var vm=JsonDocument.Parse(text);string? schema=vm.RootElement.GetProperty("schema").GetString();
            LegacyVmV2SeedRecipe83.State83? archive=null;
            if(schema=="gsl-vm-statics/v2")
            {
                string sha=Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(original))).ToLowerInvariant();
                if(sha!=LegacyVmV2HostProjection83.SupportedSnapshotSha256)throw new InvalidDataException("No semantic migration recipe for this original VM-v2 checkpoint; do not start a fresh replacement.");
                archive=LegacyMigrationResources86.ReadArchive(original);
            }
            else if(schema==InProcessCheckpoint83.Schema)
            {
                var verified=InProcessCheckpoint83.ReadVerifiedDocument(text);
                if(verified.Sections.TryGetValue("legacy-initialized-source",out var saved))
                    archive=saved.State.Deserialize<LegacyVmV2SeedRecipe83.State83>(CompiledCheckpointValues83.Json)??throw new InvalidDataException("Missing source-version recipe in current checkpoint.");
            }
            if(archive is null)return null;
            string authority=GameplayAchievementStorePath83;string? authoritySha;
            try
            {_=File.GetAttributes(authority);authoritySha=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(authority))).ToLowerInvariant();}
            catch(FileNotFoundException){authoritySha=null;}
            catch(DirectoryNotFoundException){authoritySha=null;}
            return LegacyUpgradeBootstrap83.Begin(archive,authority,authoritySha,doc.GetProperty("simClock").GetDouble());
        }
    }
}
