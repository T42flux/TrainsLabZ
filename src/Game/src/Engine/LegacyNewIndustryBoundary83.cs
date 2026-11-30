namespace TrainzLab.Engine
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Reflection.Metadata;
    using System.Reflection.PortableExecutable;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Json;

    public static class LegacyNewIndustryBoundary83
    {
        public static void VerifyProducer(byte[] bytes)
        {
            if(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()!="b8ae2f3c612755fe970ee394c13ee664cacc07521592415eb84bac18453dde2c")
                throw new InvalidDataException("Unknown original industry producer.");
            using var stream=new MemoryStream(bytes,false);using var pe=new PEReader(stream);var m=pe.GetMetadataReader();
            foreach(var h in m.TypeDefinitions)
            {
                var t=m.GetTypeDefinition(h);string name=m.GetString(t.Name);
                if(name.Contains("Industr",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Original industry owner must be migrated, not recreated.");
                if(name=="GslHost"&&m.GetString(t.Namespace)=="TrainzLab.Engine")
                    foreach(var f in t.GetFields())if(m.GetString(m.GetFieldDefinition(f).Name).Contains("industr",StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Original industry host state cannot become a NEW owner.");
            }
        }
        public static ulong Prepare(string exactOriginalSnapshotJson,SessionSnapshotDoc actualCandidate)
        {
            if(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(exactOriginalSnapshotJson))).ToLowerInvariant()!=LegacySavedProducts83.OriginalSha256)
                throw new InvalidDataException("Unknown source industry history.");
            // Saved vehicle inventories are authoritative even though industry
            // trigger/loading implementation storage is newly introduced.
            _=LegacySavedProducts83.Prepare(exactOriginalSnapshotJson,actualCandidate);
            var native=actualCandidate.Native??throw new InvalidDataException("Actual industry native candidate required.");
            if(native.PhysicalContacts?.Registry?.Version!=1)throw new InvalidDataException("Industry legacy admission retains actual population1.");
            var router=native.World.SourceScriptRouter??throw new InvalidDataException("Industry requires the preserved actual packet owner.");
            using var validated=NativeScriptRouter.Restore(router);
            using var outer=JsonDocument.Parse(exactOriginalSnapshotJson);
            using var vm=JsonDocument.Parse(outer.RootElement.GetProperty("vmStatics").GetString()!);
            foreach(var n in vm.RootElement.GetProperty("nodes").EnumerateArray())
                if(n.GetProperty("type").GetString()=="GSObject"&&n.GetProperty("fields").GetProperty("class_name").GetString() is{}c&&
                    (c.Contains("Industry",StringComparison.OrdinalIgnoreCase)&&c!="IndustryProductInfoCollection"||c is "PowerStation" or "BaseIndustry"))
                    throw new InvalidDataException("Original industrial script state must be migrated separately.");
            return router.Acknowledged;
        }
    }
}
