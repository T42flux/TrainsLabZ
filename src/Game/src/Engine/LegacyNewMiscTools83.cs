namespace TrainzLab.Engine
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Reflection.Metadata;
    using System.Reflection.PortableExecutable;
    using System.Security.Cryptography;
    using System.Text.Json;

    /// <summary>NEW menu storage with explicit real candidate UI inputs. No
    /// camera/settings/bell history is recovered from unrelated startup state.</summary>
    public static class LegacyNewMiscTools83
    {
        public sealed record Camera83(string? Vehicle,int Mode,bool Interior,int Device,bool Touch);
        public sealed record Ui83(Camera83 Camera,SourceMiscToolsUiContext83? Input,bool Waybills,bool HasBell,bool BellOn,int Pantographs);
        public static void VerifyProducer(byte[] bytes)
        {
            if(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()!="b8ae2f3c612755fe970ee394c13ee664cacc07521592415eb84bac18453dde2c")throw new InvalidDataException("Unknown MiscTools producer.");
            using var stream=new MemoryStream(bytes,false);using var pe=new PEReader(stream);var m=pe.GetMetadataReader();
            foreach(var h in m.TypeDefinitions)
            {
                var t=m.GetTypeDefinition(h);string name=m.GetString(t.Name);
                if(name.StartsWith("SourceMiscTools",StringComparison.Ordinal))throw new InvalidDataException("Original MiscTools owner must be migrated.");
                if(name=="GslHost"&&m.GetString(t.Namespace)=="TrainzLab.Engine")foreach(var f in t.GetFields())
                    if(m.GetString(m.GetFieldDefinition(f).Name).StartsWith("directMisc",StringComparison.Ordinal))throw new InvalidDataException("Original MiscTools host state cannot be replaced.");
            }
        }
        public static JsonElement Prepare(string exactOriginalSnapshotJson,byte[] actualScriptAssets,Ui83 actualCandidateUi)
        {
            _=LegacyLifecycleSource83.Read(exactOriginalSnapshotJson);
            if(actualCandidateUi is null||actualCandidateUi.Camera is null||actualCandidateUi.Camera.Device is <1 or >3||(uint)actualCandidateUi.Pantographs>3)
                throw new InvalidDataException("Actual prospective candidate MiscTools UI inputs are required.");
            using var source=JsonDocument.Parse(actualScriptAssets);
            string? sha=source.RootElement.GetProperty("assets").GetProperty("447264:1103:0").GetProperty("compiledLibrary").GetProperty("sha256").GetString();
            if(sha!="9879c743d8c8dc2a3775ae4c2528681605ddd698fbb23c99dd18a4ea99af6d35")throw new InvalidDataException("MiscTools immutable source differs.");
            using var outer=JsonDocument.Parse(exactOriginalSnapshotJson);using var vm=JsonDocument.Parse(outer.RootElement.GetProperty("vmStatics").GetString()!);
            if(vm.RootElement.GetProperty("nodes").EnumerateArray().Any(n=>n.GetProperty("type").GetString()=="GSObject"&&n.GetProperty("fields").GetProperty("class_name").GetString()=="MiscTools"))
                throw new InvalidDataException("Original MiscTools script must be migrated, not reset.");
            return JsonSerializer.SerializeToElement(new{SourceSha256=sha,Context=Guid.NewGuid().ToString("N"),actualCandidateUi.Camera,Ready=true,
                Open=false,Unread=false,DisableProduct=false,ResourceObserver=false,SelectedProduct=(string?)null,HoverVehicle=(string?)null,
                Generation=0UL,EffectSequence=0UL,EffectAck=0UL,IconRevision=0L,Effects=Array.Empty<object>(),Rows=Array.Empty<object>(),
                Panel=(object?)null,Tooltip=(object?)null,NextBrowser=1000000,actualCandidateUi.Input,actualCandidateUi.Waybills,actualCandidateUi.HasBell,actualCandidateUi.BellOn,actualCandidateUi.Pantographs},
                new JsonSerializerOptions(CompiledCheckpointValues83.Json){PropertyNamingPolicy=JsonNamingPolicy.CamelCase});
        }
    }
}
