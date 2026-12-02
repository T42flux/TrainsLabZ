using System.Text.Json;

namespace TrainzLab.Engine;

public sealed record NativeJunctionVisualDefinition89(uint RecordId,int PlacementIndex,
    uint Handle,float Distance,bool Forward,int[] ModeMeshes);

/// <summary>Original record/attachment/mesh-table join. Static point motors
/// with no authored mode table deliberately remain static, as in the source.</summary>
public static class NativeJunctionVisualCatalogue89
{
    public static Dictionary<int,NativeJunctionVisualDefinition89> Load(string directory)
        =>LoadEffective93(directory,null);
    public static Dictionary<int,NativeJunctionVisualDefinition89> Load(TrainzLab.Assets.SceneAssets assets)
        =>LoadEffective93(NativeEffectiveMetadata93.DirectoryFor(assets),assets);
    private static Dictionary<int,NativeJunctionVisualDefinition89> LoadEffective93(string directory,TrainzLab.Assets.SceneAssets? assets)
    {
        using var scenery=JsonDocument.Parse(NativeEffectiveMetadata93.Read(assets,directory,"source_scenery.json"));
        using var attachments=JsonDocument.Parse(NativeEffectiveMetadata93.Read(assets,directory,"source_attachments.json"));
        using var assembly=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"scenery_assembly.json")));
        var attached=attachments.RootElement.GetProperty("instances").EnumerateArray()
            .Where(r=>r.GetProperty("tag").GetString()=="bOnj").ToDictionary(r=>(Bank(r),r.GetProperty("recordOffset").GetInt32()));
        var result=new Dictionary<int,NativeJunctionVisualDefinition89>();
        bool northbay = NorthbayJunctionScene98.IsVerified(directory);
        foreach(var record in scenery.RootElement.GetProperty("records").EnumerateArray())
        {
            if(record.GetProperty("tag").GetString()!="bOnj")continue;
            string kuid=record.GetProperty("kuid").GetString()!;
            // An original locator without an installed drawable provider cannot own a render batch.
            if (record.GetProperty("placementIndices").GetArrayLength()==0) continue;
            if (record.TryGetProperty("sourceModeMeshes98", out var sourceModes))
            {
                int sourceOffset = record.GetProperty("recordOffset").GetInt32();
                if (!northbay || !NorthbayJunctionScene98.SupportsLegacyAsset(kuid) ||
                    !attached.TryGetValue((Bank(record), sourceOffset), out var sourceAttachment) ||
                    sourceAttachment.GetProperty("kuid").GetString() != kuid)
                    throw new InvalidDataException("A multipart Junction lacks its exact original source owner.");
                int[][] sourceMeshModes = sourceModes.EnumerateArray()
                    .Select(mode => mode.EnumerateArray().Select(part => part.GetInt32()).ToArray()).ToArray();
                int[] sourcePlacements = record.GetProperty("placementIndices").EnumerateArray()
                    .Select(part => part.GetInt32()).ToArray();
                if (sourceMeshModes.Length != 2 || sourcePlacements.Length != 5 ||
                    sourceMeshModes.Any(mode => mode.Length != sourcePlacements.Length))
                    throw new InvalidDataException("Original Northbay Junction mode parts differ.");
                uint actor = record.GetProperty("recordId").GetUInt32();
                uint handle = sourceAttachment.GetProperty("resolvedHandle").GetUInt32();
                float distance = sourceAttachment.GetProperty("resolvedDistance").GetSingle();
                bool forward = sourceAttachment.GetProperty("resolvedForward").GetBoolean();
                for (int i = 0; i < sourcePlacements.Length; i++)
                {
                    int part = sourcePlacements[i];
                    result.Add(part, new(actor, part, handle, distance, forward, [sourceMeshModes[0][i], sourceMeshModes[1][i]]));
                }
                continue;
            }
#if TRAINZLAB_SURVEYOR_90S1
            if (record.TryGetProperty("manualModePartMeshes98", out var installedModes))
            {
                var authored = assets?.LocalAddons98.Trackside.Where(pair => pair.Value.JunctionModeParts98 is not null &&
                    NativeDomainBytes93.Kuid(pair.Key) == kuid).Select(pair => pair.Value).SingleOrDefault();
                var parts = record.GetProperty("placementIndices").EnumerateArray().Select(part => part.GetInt32()).ToArray();
                int[][] partModes = installedModes.EnumerateArray()
                    .Select(mode => mode.EnumerateArray().Select(part => part.GetInt32()).ToArray()).ToArray();
                int localOffset = record.GetProperty("recordOffset").GetInt32();
                if (authored?.JunctionModeParts98 is not { } validModes || partModes.Length != 2 ||
                    !validModes[0].SequenceEqual(partModes[0]) || !validModes[1].SequenceEqual(partModes[1]) ||
                    parts.Length != partModes[0].Length || partModes[0].Length != partModes[1].Length ||
                    !attached.TryGetValue((Bank(record), localOffset), out var localAttachment) ||
                    localAttachment.GetProperty("kuid").GetString() != kuid)
                    throw new InvalidDataException("A local Junction's model modes differ from its exact installed parts.");
                uint actor = record.GetProperty("recordId").GetUInt32();
                uint handle = localAttachment.GetProperty("resolvedHandle").GetUInt32();
                float distance = localAttachment.GetProperty("resolvedDistance").GetSingle();
                bool forward = localAttachment.GetProperty("resolvedForward").GetBoolean();
                for (int i = 0; i < parts.Length; i++)
                    result.Add(parts[i], new(actor, parts[i], handle, distance, forward, [partModes[0][i], partModes[1][i]]));
                continue;
            }
#endif
            if (record.TryGetProperty("manualModeMeshes98",out var manualModes))
            {
                int[] manualMeshes=manualModes.EnumerateArray().Select(item=>item.GetInt32()).ToArray();
                if (manualMeshes.Length == 0) continue;
                int manualOffset=record.GetProperty("recordOffset").GetInt32();
                var manualAttachment=attached[(Bank(record),manualOffset)];
                int manualPlacement=record.GetProperty("placementIndices").EnumerateArray().Single().GetInt32();
                result.Add(manualPlacement,new(record.GetProperty("recordId").GetUInt32(),manualPlacement,
                    manualAttachment.GetProperty("resolvedHandle").GetUInt32(),
                    manualAttachment.GetProperty("resolvedDistance").GetSingle(),
                    manualAttachment.GetProperty("resolvedForward").GetBoolean(),manualMeshes));
                continue;
            }
            var asset=assembly.RootElement.GetProperty("assets").GetProperty(kuid);
            if(!asset.TryGetProperty("meshTable",out var table)||table.ValueKind==JsonValueKind.Null)continue;
            var modes=table.EnumerateObject().Where(p=>p.Name.StartsWith("mode",StringComparison.Ordinal))
                .OrderBy(p=>int.Parse(p.Name[4..],System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            if(modes.Length<2)continue;
            var meshes=new int[modes.Length];
            for(int i=0;i<modes.Length;i++)
            {
                if(modes[i].Name!="mode"+i)throw new InvalidDataException("Non-contiguous original junction modes.");
                string file=modes[i].Value.GetProperty("mesh").GetString()!;
                var chunks=asset.GetProperty("meshes").EnumerateArray().Where(m=>m.GetProperty("file").GetString()==file).ToArray();
                if(chunks.Length!=1)throw new InvalidDataException("Junction mode requires its original single mesh chunk.");
                meshes[i]=chunks[0].GetProperty("meshId").GetInt32();
            }
            int offset=record.GetProperty("recordOffset").GetInt32();
            if(!attached.TryGetValue((Bank(record),offset),out var attachment)||attachment.GetProperty("kuid").GetString()!=kuid)
                throw new InvalidDataException("Junction visual has no original attachment.");
            var placements=record.GetProperty("placementIndices").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
            if(placements.Length!=1)throw new InvalidDataException("Junction visual requires its unique original placement.");
            int placement=placements[0];
            result.Add(placement,new(record.GetProperty("recordId").GetUInt32(),placement,
                attachment.GetProperty("resolvedHandle").GetUInt32(),attachment.GetProperty("resolvedDistance").GetSingle(),
                attachment.GetProperty("resolvedForward").GetBoolean(),meshes));
        }
        return result;
    }
    private static string Bank(JsonElement row)=>row.TryGetProperty("bank",out var bank)&&bank.GetString()=="session"?"session":"route";
}
