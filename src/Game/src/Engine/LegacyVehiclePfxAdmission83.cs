namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Reflection.Metadata;
    using System.Reflection.PortableExecutable;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Json;

    /// <summary>Explicit NEW source-packet observer, not recovery of an
    /// unrecorded historical mask. Native/emitter controls in the ordinary
    /// candidate remain authoritative and are never modified here.</summary>
    public static class LegacyVehiclePfxAdmission83
    {
        public const string OriginalSnapshotSha256="841ba01c129a76fe9162ef2182849e8eacbdf811a6258c345bb04fb2f58f6f08";
        public const string OriginalProducerSha256="b8ae2f3c612755fe970ee394c13ee664cacc07521592415eb84bac18453dde2c";
        public sealed record Prepared83(ulong Observed,Dictionary<string,Dictionary<int,bool>> Overrides,string Provenance);
        public static void VerifyOriginalProducer(byte[] actualOriginalAssembly)
        {
            if(Convert.ToHexString(SHA256.HashData(actualOriginalAssembly)).ToLowerInvariant()!=OriginalProducerSha256)
                throw new InvalidDataException("PFX new-owner policy has no matching original producer.");
            using var stream=new MemoryStream(actualOriginalAssembly,false);using var pe=new PEReader(stream);
            var metadata=pe.GetMetadataReader();bool found=false;
            foreach(var handle in metadata.TypeDefinitions)
            {
                var type=metadata.GetTypeDefinition(handle);
                if(metadata.GetString(type.Name)!="GslHost"||metadata.GetString(type.Namespace)!="TrainzLab.Engine")continue;
                found=true;
                foreach(var field in type.GetFields())
                {
                    string name=metadata.GetString(metadata.GetFieldDefinition(field).Name);
                    if(name is "inProcessVehiclePfx83" or "inProcessVehiclePfxObserved83")
                        throw new InvalidDataException("Original producer already has a PFX observer; its historical state must be migrated.");
                }
            }
            if(!found)throw new InvalidDataException("Original producer GslHost metadata is absent.");
        }
        public static Prepared83 PrepareNewObserver(string exactOriginalSnapshotJson,NativeScriptRouter.State actualAdmittedRouter)
        {
            if(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(exactOriginalSnapshotJson))).ToLowerInvariant()!=OriginalSnapshotSha256)
                throw new InvalidDataException("Unknown original PFX state cannot be replaced by a new empty observer.");
            // The actual old native router IS present. Its existence is not
            // evidence of a CSharp PFX observer: the original producer metadata
            // above proves that separate owner did not exist. Do not reset or
            // replace that native router; the caller supplies its actual admitted
            // continuation and the new observer starts at its real ACK prefix.
            using var validated=NativeScriptRouter.Restore(actualAdmittedRouter);
            return new(actualAdmittedRouter.Acknowledged,new(StringComparer.Ordinal),
                "NEW source PFX packet observer: exact producer metadata has no old CSharp observer. Existing native/emitter masks are untouched. Begin at actual acknowledged prefix; pending self-PFX packets remain eligible for the actual normal consumer. No historical override/counter completion is claimed.");
        }
    }
}
