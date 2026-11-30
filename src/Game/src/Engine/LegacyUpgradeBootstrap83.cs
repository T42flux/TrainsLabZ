namespace TrainzLab.Engine
{
    using System;
    using System.IO;
    using System.Threading;
    using System.Text.Json;

    /// <summary>Suppress retrospective condition evaluation during construction
    /// of the actual candidate host, before its full checkpoint can be bound.
    /// It is a scoped source-version contract, never an environment fallback.</summary>
    public static class LegacyUpgradeBootstrap83
    {
        public sealed record Context83(string OriginalSnapshotSha256,string AuthorityPath,string? AuthorityCurrentSha256,double TargetClock)
        {
            public LegacyVmV2SeedRecipe83.State83? SignalScopeArchive88 {get;init;}
        }
        private static readonly AsyncLocal<Context83?> current=new();
        public static bool Active=>current.Value is not null;
        public static Context83? Current=>current.Value;
        private sealed class Scope83(Context83? before):IDisposable {private bool disposed;public void Dispose(){if(!disposed){disposed=true;current.Value=before;}}}
        public static IDisposable Begin(LegacyVmV2SeedRecipe83.State83 archive,string authorityPath,string? authorityCurrentSha256,double targetClock)
        {
            LegacyVmV2SeedRecipe83.Validate(archive);
            using var original=JsonDocument.Parse(archive.OriginalSnapshotJson);
            if(!double.IsFinite(targetClock)||targetClock<original.RootElement.GetProperty("simClock").GetDouble())throw new InvalidDataException("Candidate bootstrap clock predates the known original boundary.");
            string path=Path.GetFullPath(authorityPath);
            if(authorityCurrentSha256 is null)LegacyAchievementUpgrade83.ValidateAuthoritativeAbsence(path);
            else LegacyAchievementUpgrade83.ValidateExternalStore(path,authorityCurrentSha256);
            var before=current.Value;current.Value=new(LegacyVmV2HostProjection83.SupportedSnapshotSha256,path,authorityCurrentSha256,targetClock){SignalScopeArchive88=archive};return new Scope83(before);
        }
    }
}
