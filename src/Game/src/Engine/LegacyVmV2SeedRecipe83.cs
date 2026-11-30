namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Json;

    /// <summary>A content-pinned recipe for this actual historical file, not a
    /// generic fallback for unknown old saves. Original file and slot/order
    /// metadata are carried in the NEW checkpoint, eliminating a runtime
    /// dependency on developer artifacts or a Python VM installation.</summary>
    public static class LegacyVmV2SeedRecipe83
    {
        public const string LayoutSha256="5d940db97ad680d30653d9bfe2e6258d45b66e509cfb3e9a6031d79d7f1b5142";
        public const string RegistrationSha256="486c9223224055550f351426443976586ff626fe7fdcea56de16c2e1e9ba46ef";
        public const string ProducerVmSha256="4fd5d1bd3bcddf8849bd69d65786dfa81bb8a897076e22c5e1949a6c532cf39f";
        public sealed record State83(string OriginalSnapshotJson,string LayoutJson,string RegistrationJson);
        private static string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
        public static void Validate(State83 state)
        {
            if(Hash(state.OriginalSnapshotJson)!=LegacyVmV2HostProjection83.SupportedSnapshotSha256||Hash(state.LayoutJson)!=LayoutSha256||Hash(state.RegistrationJson)!=RegistrationSha256)
                throw new InvalidDataException("Legacy initialized-source archive/slot/registration recipe differs.");
        }
        public static State83 Capture(LegacyVmV2HostProjection83.InitializedStore83 store)
        {
            var state=new State83(store.Source.OriginalSnapshotJson,store.ClassLayoutJson??throw new InvalidOperationException("Original slot metadata is absent."),
                store.SourceRegistrationJson??throw new InvalidOperationException("Original registration metadata is absent."));Validate(state);return state;
        }
        public static LegacyVmV2HostProjection83.InitializedStore83 Rehydrate(State83 state,CompiledSessionCatalog83 currentCatalog)
        {
            Validate(state);Dictionary<string,string> libraries;
            // Trust is the compiled whole-file SHA above, not self-reported
            // library hashes from an arbitrary incoming checkpoint.
            using(var outer=JsonDocument.Parse(state.OriginalSnapshotJson))
            using(var vm=JsonDocument.Parse(outer.RootElement.GetProperty("vmStatics").GetString()!))
                libraries=vm.RootElement.GetProperty("libraries").EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.GetString()!,StringComparer.Ordinal);
            var source=LegacyVmV2Migration83.PrepareRegistration(state.OriginalSnapshotJson,ProducerVmSha256,LegacyVmV2HostProjection83.SupportedSnapshotSha256,libraries,currentCatalog);
            try
            {
                using var identities=JsonDocument.Parse(state.RegistrationJson);
                var options=new JsonSerializerOptions(CompiledCheckpointValues83.Json){PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
                var signals=identities.RootElement.GetProperty("signals").Deserialize<LegacyVmV2HostProjection83.SignalIdentity83[]>(options)!;
                var objects=identities.RootElement.GetProperty("objects").Deserialize<LegacyVmV2HostProjection83.ObjectIdentity83[]>(options)!;
                var projection=LegacyVmV2HostProjection83.Recover(source,state.LayoutJson,LayoutSha256,signals,objects);
                return new(source,projection,state.LayoutJson,state.RegistrationJson);
            }
            catch{source.Dispose();throw;}
        }
    }
}
