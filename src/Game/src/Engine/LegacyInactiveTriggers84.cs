namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Reflection.Metadata;
    using System.Reflection.PortableExecutable;
    using System.Security.Cryptography;
    using System.Text.Json;

    public static class LegacyInactiveTriggers84
    {
        public static void VerifyProducer(byte[] bytes)
        {
            if(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()!="b8ae2f3c612755fe970ee394c13ee664cacc07521592415eb84bac18453dde2c")throw new InvalidDataException("Unknown original trigger producer.");
            using var stream=new MemoryStream(bytes,false);using var pe=new PEReader(stream);var m=pe.GetMetadataReader();
            foreach(var h in m.TypeDefinitions)
            {
                var t=m.GetTypeDefinition(h);
                if(m.GetString(t.Name)=="CompiledTriggerRuntime83"&&m.GetString(t.Namespace)=="TrainzLab.Engine")
                    throw new InvalidDataException("Original compiled trigger storage requires its own migration.");
            }
        }
        public static CompiledTriggerRuntime83.Checkpoint83 Prepare(string exactOriginalSnapshotJson)
        {
            var source=LegacyLifecycleSource83.Read(exactOriginalSnapshotJson);
            using var outer=JsonDocument.Parse(exactOriginalSnapshotJson);using var vm=JsonDocument.Parse(outer.RootElement.GetProperty("vmStatics").GetString()!);
            var nodes=vm.RootElement.GetProperty("nodes");
            JsonElement Node(JsonElement r)=>nodes[r.GetProperty("ref").GetInt32()];
            JsonElement Field(JsonElement r,string key)
            {
                var pairs=Node(r).GetProperty("items").EnumerateArray().Where(p=>p[0].ValueKind==JsonValueKind.String&&p[0].GetString()==key).ToArray();
                if(pairs.Length!=1)throw new InvalidDataException("Original trigger boundary field missing/duplicated: "+key);
                return pairs[0][1];
            }
            var root=vm.RootElement.GetProperty("root");var host=Field(root,"host");
            foreach(string key in new[]{"sounds","sound_stubs","turntable_commands"})
                if(Node(Field(host,key)).GetProperty("items").GetArrayLength()!=0)throw new InvalidDataException("Original active trigger work must be migrated: "+key);
            foreach(string key in new[]{"threads","queue"})
                if(Node(Field(root,key)).GetProperty("items").GetArrayLength()!=0)throw new InvalidDataException("Original trigger work cannot lose its queued continuation: "+key);
            // These are the target implementation's NEW diagnostic counters,
            // never assertions of zero historical audio/physical activity.
            string[] names="enqueued delivered rejected soundEvents soundScriptEvents hornEvents bellEvents sceneryEvents vehicleAssetEvents junctionPassEvents couplingSlackEvents portalEvents turntableCommandsIn turntableCommandsOut duplicateImpactsSuppressed loopRetirements oneShotRetirements cooldownSuppressions genericHornRefusals portalIdentityRefusals deviceRefusals turntableBindingRebuilds turntableBindingInstalls ticks offRejections hostRefusals hornLatencySamples".Split(' ');
            var counters=new SortedDictionary<string,long>(StringComparer.Ordinal);foreach(string name in names)counters.Add(name,0);
            return new(source.SimClock,0,false,false,Array.Empty<CompiledTriggerRuntime83.EntryCheckpoint83>(),Array.Empty<string>(),
                new(StringComparer.Ordinal),new(StringComparer.Ordinal),new(StringComparer.Ordinal),Array.Empty<string>(),Array.Empty<string>(),
                Array.Empty<CompiledTriggerEvent83>(),new(StringComparer.Ordinal),counters,null);
        }
    }
}
