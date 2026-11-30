#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.ManagedS1;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed class SurveyorResourceCatalogue98
{
    internal sealed record Product(string Kuid, int Version, string Name);
    internal sealed record Queue(string Name, int Capacity, Product[] Products);
    internal sealed record Target(string Name, bool Industry, Queue[] Queues);

    private readonly Dictionary<string, Product> _products = new(StringComparer.Ordinal);
    internal Target[] Targets { get; }
    internal Product? FindProduct(string kuid) => _products.GetValueOrDefault(kuid);
    internal Product[] ProductsForRules98() => _products.Values.Distinct().OrderBy(product => product.Name, StringComparer.Ordinal).ToArray();

    internal SurveyorResourceCatalogue98(string assets, string map, IEnumerable<NativeObsActor93> industryActors,
        IEnumerable<(string Name, string Asset)> vehicles)
    {
        using var details = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets, "backend", "vehicle-details-products78.json")));
        using var commodity = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets, "catalog", NativeRouteContent111.CommodityFile(map))));
        var root = commodity.RootElement;
        foreach (var entry in details.RootElement.GetProperty("assets").EnumerateObject())
            ReadProduct(entry.Value);
        foreach (var entry in root.GetProperty("assets").EnumerateObject())
            ReadProduct(entry.Value);
        foreach (var alias in details.RootElement.GetProperty("aliases").EnumerateObject())
            _products[alias.Name] = _products[alias.Value.GetString()!];

        var configs = root.GetProperty("assets").EnumerateObject().ToDictionary(
            entry => entry.Value.GetProperty("kuid").GetString()!, entry => entry.Value.GetProperty("config"), StringComparer.Ordinal);
        var placed = root.GetProperty("routes").TryGetProperty(map, out var route)
            ? route.GetProperty("industries").EnumerateArray().ToDictionary(item => item.GetProperty("recordId").GetUInt32())
            : new Dictionary<uint, JsonElement>();
        var vehicleCatalog = new NativeProductCatalog(assets);
        var targets = new List<Target>();
        foreach (var actor in industryActors)
        {
            string kuid = SurveyorTrackside97.Wire(actor.Resource);
            if (actor.Name.Length == 0 || !configs.TryGetValue(kuid, out var config)) continue;
            if (placed.TryGetValue(actor.Key.Id, out var source) && source.GetProperty("kuid").GetString() != kuid) source = default;
            targets.Add(new(actor.Name, true, IndustryQueues(config, source)));
        }
        foreach (var (name, asset) in vehicles)
        {
            if (name.Length == 0) continue;
            var queues = vehicleCatalog.QueueDefinitions98(asset)
                .Select(queue => new Queue(queue.Name, checked((int)queue.Capacity), Products([queue.ProductKuid]))).ToArray();
            targets.Add(new(name, false, queues));
        }
        Targets = targets.ToArray();
    }

    private void ReadProduct(JsonElement asset)
    {
        var config = asset.GetProperty("config");
        if (CompiledSessionProperties83.Text(config, "kind") != "product") return;
        string kuid = asset.GetProperty("kuid").GetString()!;
        int version = config.GetProperty("kuid").GetProperty("version").GetInt32();
        _products[kuid] = new(kuid, version, config.GetProperty("username").GetString()!);
    }

    private Product[] Products(IEnumerable<string?> kuids)
        => kuids.Where(kuid => !string.IsNullOrEmpty(kuid)).Distinct(StringComparer.Ordinal)
            .Select(kuid => _products.GetValueOrDefault(kuid!)).OfType<Product>().ToArray();

    private Queue[] IndustryQueues(JsonElement config, JsonElement placement)
    {
        if (!config.TryGetProperty("queues", out var queues)) return [];
        var capacities = new Dictionary<string, int>(StringComparer.Ordinal);
        var products = new Dictionary<string, List<string?>>(StringComparer.Ordinal);
        if (placement.ValueKind == JsonValueKind.Object && placement.TryGetProperty("properties", out var properties))
        {
            int groups = checked((int)CompiledSessionProperties83.Number(properties, "baseindustry.ipiccollectionsize"));
            for (int i = 0; i < groups; i++)
            {
                var item = properties.GetProperty("baseindustry.ipiccollection" + i);
                string product = CompiledSessionProperties83.Text(item, "product.productkuid");
                int count = checked((int)CompiledSessionProperties83.Number(item, "queues.size"));
                for (int j = 0; j < count; j++)
                {
                    var queue = item.GetProperty("queues" + j);
                    string name = CompiledSessionProperties83.Text(queue, "queue.queuename");
                    capacities[name] = checked((int)CompiledSessionProperties83.Number(queue, "queue.queuesize"));
                    if (!products.TryGetValue(name, out var list)) products.Add(name, list = []);
                    list.Add(product);
                }
            }
        }
        var result = new List<Queue>();
        foreach (var field in queues.EnumerateObject())
        {
            int capacity = capacities.TryGetValue(field.Name, out int placedCapacity) ? placedCapacity :
                checked((int)CompiledSessionProperties83.Number(field.Value, "size"));
            var allowed = products.TryGetValue(field.Name, out var placedProducts) ? placedProducts : [];
            if (CompiledSessionProperties83.Find(field.Value, "product-kuid") is { } initial)
                allowed.Add(CompiledSessionProperties83.Scalar(initial));
            if (CompiledSessionProperties83.Find(field.Value, "allowed-products") is { ValueKind: JsonValueKind.Object } folder)
                allowed.AddRange(folder.EnumerateObject().Select(product => CompiledSessionProperties83.Scalar(product.Value)));
            result.Add(new(field.Name, capacity, Products(allowed)));
        }
        return result.ToArray();
    }
}

public sealed partial class SurveyorEditorSession
{
    internal SurveyorResourceCatalogue98 ResourceCatalogue98(string assets, string map)
        => new(assets, map, ReadNamedTrackside98(0x6d494e44), TriggerFilterVehicles98());
}

public sealed partial class SurveyorAuthoring93
{
    internal const string ResourceCheckGroup98 = "queueinfo/";
    private static readonly string[] ResourceCheckFields98 = ["queue", "product", "amount", "target-object", "watch-type", "queue-exceed"];

    internal void SetResourceCheck98(string sourceKey, JsonObject values)
    {
        var (rule, index) = HudOptionRule98(sourceKey, "-18:1208:0");
        var saved = SurveyorSetHtmlPages98.Parse(rule.Instance);
        saved[ResourceCheckGroup98] = values.DeepClone();
        var encoded = JsonSerializer.SerializeToElement(saved);
        ValidateResourceCheck98(rule.Instance, encoded);
        CommitHudOption98(rule, index, encoded, "Edit Resource Check");
    }

    private static void ValidateResourceCheck98(JsonElement original, JsonElement edited)
    {
        var before = SurveyorSetHtmlPages98.Parse(original);
        var after = SurveyorSetHtmlPages98.Parse(edited);
        if (JsonNode.DeepEquals(before, after)) return;
        var group = edited.GetProperty(ResourceCheckGroup98);
        foreach (string name in ResourceCheckFields98)
        {
            var field = group.GetProperty(name);
            bool valid = name switch
            {
                "queue" or "target-object" => field.ValueKind == JsonValueKind.String,
                "watch-type" or "queue-exceed" => Word(field, out int flag) && flag is 0 or 1,
                "amount" => Word(field, out _),
                _ => field.ValueKind == JsonValueKind.Null || Word(field, out int empty) && empty == 0 ||
                     OriginalProduct(field)
            };
            if (!valid) throw new InvalidDataException("Invalid Resource Check property " + name);
            before[ResourceCheckGroup98]![name] = after[ResourceCheckGroup98]![name]?.DeepClone();
        }
        if (!JsonNode.DeepEquals(before, after))
            throw new InvalidDataException("Resource Check changed a field outside the original editor.");

        static bool Word(JsonElement field, out int word)
        {
            word = 0;
            return field.ValueKind == JsonValueKind.Array && field.GetArrayLength() == 1 &&
                   field[0].ValueKind == JsonValueKind.Number && field[0].TryGetInt32(out word);
        }

        static bool OriginalProduct(JsonElement field) => field.ValueKind == JsonValueKind.Object &&
            field.EnumerateObject().Count() == 2 &&
            field.TryGetProperty("kuid", out var kuid) && kuid.ValueKind == JsonValueKind.String &&
            field.TryGetProperty("version", out var version) && version.ValueKind == JsonValueKind.Number &&
            version.TryGetInt32(out int revision) && revision >= 0;
    }
}
#endif
