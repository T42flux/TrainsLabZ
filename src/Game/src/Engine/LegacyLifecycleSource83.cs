namespace TrainzLab.Engine
{
    using System;
    using System.IO;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Json;

    /// <summary>Original provenance inputs only. No native admission Boolean or
    /// completed lifecycle record is issued by this metadata reader.</summary>
    public static class LegacyLifecycleSource83
    {
        public sealed record Inputs83(string MapId,string OriginalVmSha256,JsonElement Identity,double SourceClock,double SimClock);
        public static Inputs83 Read(string exactOriginalSnapshotJson)
        {
            string Hash(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
            if(Hash(exactOriginalSnapshotJson)!=LegacySavedProducts83.OriginalSha256)throw new InvalidDataException("Unknown lifecycle original bytes.");
            using var outer=JsonDocument.Parse(exactOriginalSnapshotJson);
            string originalVm=outer.RootElement.GetProperty("vmStatics").GetString()!;
            using var vm=JsonDocument.Parse(originalVm);
            var identity=vm.RootElement.GetProperty("identity");string map=identity.GetProperty("mapId").GetString()!;
            double source=vm.RootElement.GetProperty("clock").GetDouble(),sim=outer.RootElement.GetProperty("simClock").GetDouble();
            if(vm.RootElement.GetProperty("schema").GetString()!="gsl-vm-statics/v2"||map!=outer.RootElement.GetProperty("identity").GetProperty("mapId").GetString()||
                !double.IsFinite(source)||source<0||!double.IsFinite(sim)||sim<0)
                throw new InvalidDataException("Original lifecycle identity/clock differs.");
            return new(map,Hash(originalVm),identity.Clone(),source,sim);
        }
    }
}
