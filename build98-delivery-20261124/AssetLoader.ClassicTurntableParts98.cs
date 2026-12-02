#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public sealed partial class SceneAssets
{
    internal IReadOnlyDictionary<int, (uint Actor, bool Spinner)>? ClassicTurntableParts98 { get; set; }
}

public static partial class AssetLoader
{
    private static void BindClassicTurntableParts98(SceneAssets scene, string directory,
        List<SceneryPlacementData> placements)
    {
        string assemblyPath = Path.Combine(directory, "scenery_assembly.json");
        if (!File.Exists(assemblyPath)) return;
        using var assembly = JsonDocument.Parse(File.ReadAllBytes(assemblyPath));
        var prepared = assembly.RootElement.GetProperty("assets").EnumerateObject().Where(asset =>
            asset.Value.TryGetProperty("sourceKuid", out _) &&
            asset.Value.GetProperty("meshes").EnumerateArray().Any(part =>
                part.TryGetProperty("spinner", out var spinner) && spinner.GetBoolean()))
            .ToDictionary(asset => asset.Name, asset => asset.Value, StringComparer.Ordinal);
        if (prepared.Count == 0) return;

        // The prepared assembly numbers identify the original TLSP rows. The
        // mounted bank supplies the real mesh numbers in each loaded scene.
        using var source = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "source_scenery.json")));
        using var special = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "special_records.json")));
        var actors = source.RootElement.GetProperty("records").EnumerateArray()
            .Where(actor => actor.GetProperty("tag").GetString() == "bOtt")
            .ToDictionary(actor => actor.GetProperty("recordId").GetUInt32());
        var installed = DriverCompoundModels98.Read(scene);
        var bound = new Dictionary<int, (uint Actor, bool Spinner)>();
        foreach (var record in special.RootElement.EnumerateArray())
        {
            if (record.GetProperty("classification").GetString() != "turntable" ||
                !prepared.TryGetValue(record.GetProperty("kuid").GetString()!, out var authored)) continue;
            uint id = record.GetProperty("recordId").GetUInt32();
            string kuid = authored.GetProperty("sourceKuid").GetString()!;
            if (!actors.TryGetValue(id, out var actor) ||
                actor.GetProperty("kuid").GetString() != record.GetProperty("kuid").GetString() ||
                actor.GetProperty("recordOffset").GetInt32() != record.GetProperty("offset").GetInt32() ||
                actor.GetProperty("sourceKuid").GetString() != kuid || record.GetProperty("sourceKuid").GetString() != kuid ||
                !installed.TryGetValue(kuid, out var model) || model.Kind != "turntable")
                throw new InvalidDataException($"Prepared turntable actor {id} has no matching installed model for {kuid}.");

            var indices = actor.GetProperty("placementIndices").EnumerateArray().ToArray();
            var authoredParts = authored.GetProperty("meshes").EnumerateArray().ToArray();
            if (indices.Length != model.Parts.Count || authoredParts.Length != model.Parts.Count)
                throw new InvalidDataException($"Prepared turntable actor {id} has a different number of placed and installed parts.");
            for (int i = 0; i < indices.Length; i++)
            {
                int index = indices[i].GetInt32();
                var part = model.Parts[i];
                var authoredPart = authoredParts[i];
                if ((uint)index >= (uint)placements.Count || placements[index].MeshId != authoredPart.GetProperty("meshId").GetInt32() ||
                    part.File != authoredPart.GetProperty("file").GetString() || part.Spinner != authoredPart.GetProperty("spinner").GetBoolean() ||
                    !bound.TryAdd(index, (id, part.Spinner)))
                    throw new InvalidDataException($"Prepared turntable actor {id} disagrees with installed part {i} of {kuid}.");
                var placement = placements[index];
                placements[index] = new SceneryPlacementData
                {
                    MeshId = part.MeshId,
                    Position = placement.Position,
                    YawDeg = placement.YawDeg,
                    Scale = placement.Scale,
                    Name = placement.Name,
                    SourceAttached = placement.SourceAttached,
                    NativeSceneryOrientation98 = placement.NativeSceneryOrientation98,
                    IndustryRecordOffset98 = placement.IndustryRecordOffset98,
                    IndustryBone98 = placement.IndustryBone98,
                    IndustryIdlePose98 = placement.IndustryIdlePose98,
                };
            }
        }
        if (bound.Count != 0) scene.ClassicTurntableParts98 = bound;
    }
}
#endif
