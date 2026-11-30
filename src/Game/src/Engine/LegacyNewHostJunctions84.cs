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

    public static class LegacyNewHostJunctions84
    {
        public static void VerifyProducer(byte[] bytes)
        {
            if(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()!="b8ae2f3c612755fe970ee394c13ee664cacc07521592415eb84bac18453dde2c")throw new InvalidDataException("Unknown original junction-host producer.");
            using var stream=new MemoryStream(bytes,false);using var pe=new PEReader(stream);var m=pe.GetMetadataReader();
            foreach(var h in m.TypeDefinitions)
            {
                var t=m.GetTypeDefinition(h);
                if(m.GetString(t.Name)!="GslHost"||m.GetString(t.Namespace)!="TrainzLab.Engine")continue;
                foreach(var f in t.GetFields())if(m.GetString(m.GetFieldDefinition(f).Name) is "compiledTriggerJunctionTrains83" or "compiledTriggerJunctionPending83")
                    throw new InvalidDataException("Original compiled junction queue must be migrated, not replaced.");
            }
        }
        public static JsonElement Prepare(string exactOriginalSnapshotJson)
        {
            _=LegacyLifecycleSource83.Read(exactOriginalSnapshotJson);
            using var doc=JsonDocument.Parse(exactOriginalSnapshotJson);using var vm=JsonDocument.Parse(doc.RootElement.GetProperty("vmStatics").GetString()!);
            var nodes=vm.RootElement.GetProperty("nodes");var root=nodes[vm.RootElement.GetProperty("root").GetProperty("ref").GetInt32()];
            foreach(string key in new[]{"threads","queue"})
            {
                var pair=root.GetProperty("items").EnumerateArray().Single(p=>p[0].ValueKind==JsonValueKind.String&&p[0].GetString()==key);
                if(nodes[pair[1].GetProperty("ref").GetInt32()].GetProperty("items").GetArrayLength()!=0)
                    throw new InvalidDataException("Original VM junction work cannot be replaced by a NEW queue.");
            }
            if(doc.RootElement.GetProperty("pendingEvents").GetArrayLength()!=0)
                throw new InvalidDataException("Original engine event continuation must be preserved.");
            // This is NEW compiled host queue storage, not a reset of original
            // native posted messages, permit owners, occupancy or point state.
            return JsonSerializer.SerializeToElement(new{trains=new Dictionary<string,string[]>(StringComparer.Ordinal),pending=0L});
        }
    }
}
