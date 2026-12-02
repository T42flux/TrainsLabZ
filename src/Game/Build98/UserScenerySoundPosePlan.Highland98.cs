using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

public sealed partial class UserScenerySoundPosePlan93
{
    internal const string HighlandCatalogueSha98 = "3b7095ff82763a22392d1466e03d9259104b603736507a52e05a7dc26ce48b6d";

    internal sealed record HighlandSoundActor98(SurveyorNativeRecord Record, UserScenerySoundResource93 Resource,
        int[] Occurrences, JsonElement CatalogueRow);

    internal static UserScenerySoundPosePlan93? TryOpenHighland98(string assets)
    {
        string path = Path.Combine(assets, "sounds", "scenery", NativeRouteContent111.SceneryFile(HighlandProfile4Placement98.Map));
        return File.Exists(path) ? new(assets, HighlandProfile4Placement98.Map) : null;
    }

    internal IReadOnlyDictionary<uint, HighlandSoundActor98> AdmitHighlandActors98(JsonElement ownership,
        JsonElement installedResources, byte[] originalView)
    {
        if (MapId != HighlandProfile4Placement98.Map || CatalogueSha256 != HighlandCatalogueSha98 || sealedPlan)
            throw new InvalidDataException("Highland sound relocation requires its exact installed catalogue.");
        var original = new SurveyorNativeRecords(originalView, 0, 9);
        var records = original.Records.ToDictionary(record => record.Id);
        var placed = catalogue.GetProperty("placements").GetProperty(MapId).EnumerateArray()
            .ToDictionary(row => row.GetProperty("recordId").GetUInt32());
        var models = installedResources.GetProperty("installedSceneModels").EnumerateObject()
            .SelectMany(model => model.Value.GetProperty("actors").EnumerateArray()
                .Select(actor => (Actor: actor.GetUInt32(), Model: model.Value))).ToDictionary(row => row.Actor, row => row.Model);
        var definitions = catalogue.GetProperty("assets");
        var claimed = new Dictionary<uint, HighlandSoundActor98>();
        foreach (var row in ownership.GetProperty("actors").EnumerateArray())
        {
            if (!row.TryGetProperty("holds", out var holds) || holds.GetArrayLength() != 1 ||
                holds[0].GetString() != "placed SoundScript")
                continue;
            uint actor = row.GetProperty("id").GetUInt32();
            var record = records[actor];
            var pose = original.ReadActor(actor).Position;
            var catalogueRow = placed[actor];
            var model = models[actor];
            string kuid = record.Asset.ToString();
            var occurrences = row.GetProperty("indices").EnumerateArray().Select(item => item.GetInt32()).ToArray();
            var source = catalogueRow.GetProperty("position");
            Vector3 originalPosition = new(source[0].GetSingle(), source[1].GetSingle(), source[2].GetSingle());
            if (record.Tag != 0x6d4f424a || row.GetProperty("tag").GetString() != "JBOm" ||
                row.GetProperty("sourceKuid").GetString() != kuid || model.GetProperty("sourceKuid").GetString() != kuid ||
                catalogueRow.GetProperty("kuid").GetString() != kuid || occurrences.Length == 0 ||
                !catalogueRow.GetProperty("placementIndices").EnumerateArray().Select(value => value.GetInt32()).SequenceEqual(occurrences) ||
                HighlandSavedScenery98.WorldPosition(pose) != originalPosition)
                throw new InvalidDataException("Highland placed SoundScript identity differs: " + actor);

            var asset = definitions.GetProperty(kuid);
            string config = model.GetProperty("configSha256").GetString()!;
            if (asset.GetProperty("kind").GetString() != "scenery" || asset.GetProperty("missingSamples").GetArrayLength() != 0 ||
                config.Length != 64 || !config.All(Uri.IsHexDigit))
                throw new InvalidDataException("Highland sound asset lacks its exact source binding: " + kuid);
            if (!resources.TryGetValue(record.Asset, out var resource))
                resource = AdmitResourceGroups93(record.Asset, config, asset);
            resource.RequireConfig(record.Asset, config);
            claimed.Add(actor, new(record, resource, occurrences, catalogueRow));
        }
        if (claimed.Count != 49 || !claimed.Keys.ToHashSet().SetEquals(placed.Keys))
            throw new InvalidDataException("Incomplete Highland SoundScript occurrence coverage.");
        return claimed;
    }

    internal void AddHighlandMove98(HighlandSoundActor98 owner, SurveyorNativeCoordinate before, SurveyorNativeCoordinate after)
    {
        if (sealedPlan || !resources.TryGetValue(owner.Resource.Key, out var admitted) || !ReferenceEquals(admitted, owner.Resource))
            throw new InvalidOperationException("Highland scenery sound move has no admitted owner.");
        string key = "placed:" + owner.Record.Id;
        Vector3 start = HighlandSavedScenery98.WorldPosition(before);
        Vector3 finish = HighlandSavedScenery98.WorldPosition(after);
        var occurrences = Array.AsReadOnly(owner.Occurrences);
        if (!Finite(start) || !Finite(finish) || !moves.TryAdd(key, new(owner.Record.Id, key, owner.Record.Asset.ToString(),
            owner.Record.Offset + 4, "JBOm", start, finish, occurrences, occurrences, owner.CatalogueRow.Clone(), owner.Resource)))
            throw new InvalidDataException("Invalid or duplicate Highland scenery sound move.");
    }

    private bool MatchesHighlandOwnerRow98(JsonElement actual, UserScenerySoundMove93 move) =>
        MapId == HighlandProfile4Placement98.Map && CatalogueSha256 == HighlandCatalogueSha98 &&
        JsonSerializer.SerializeToUtf8Bytes(actual).AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(move.ActualSourceRow));
}
