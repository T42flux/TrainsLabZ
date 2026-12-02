using System.Globalization;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static class ClassicSourceResourceQueues98
{
    internal sealed record Queue(string Name, SurveyorNativeKuid Product, uint Capacity, uint InitialCount,
        string[]? AttachmentPoints, bool HasExplicitFilter)
    {
        internal Dictionary<string, object> Describe(SurveyorNativeKuid provider, SurveyorNativeKuid? category)
        {
            var requested = Wire(Product);
            var row = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["name"] = Name, ["capacity"] = Capacity, ["requested"] = requested, ["provider"] = Wire(provider),
            };
            if (AttachmentPoints is not null) row.Add("attachmentPoints", AttachmentPoints);
            if (InitialCount != 0)
            {
                if (category is null) throw new InvalidDataException("The authored resource queue has no exact initial Product category.");
                row.Add("initialCount", InitialCount);
                row.Add("activeCategory", Wire(category.Value));
            }
            return row;
        }
    }

    internal static Queue[] ReadTraincar(SurveyorNativeConfig body, SurveyorNativeKuid key)
    {
        var authored = body.Fields.SingleOrDefault(field => field.Name == "queues");
        if (authored is null) return [];
        var fields = PreparedElectricVehicle98.Children(authored).Fields;
        if (fields.Count is < 1 or > ClassicSourceImports98.MaximumAssets)
            throw new InvalidDataException("Raw Classic traincar requires a bounded nonempty queue container: " + key);
        return fields.Select(field => ReadQueue(field, key)).ToArray();
    }

    private static Queue ReadQueue(SurveyorNativeConfigField field, SurveyorNativeKuid key)
    {
        var config = PreparedElectricVehicle98.Children(field);
        string identity = key + "/" + field.Name;
        if (field.Name.Length is < 1 or > 1024 || field.Name.Any(char.IsControl) ||
            config.Fields.Any(item => item.Name is not ("size" or "initial-count" or "product-kuid" or "allowed-products" or "attachment-points")))
            throw new InvalidDataException("Raw Classic queue requires its own filter or attachment receiver: " + identity);
        uint capacity = PreparedVehicleQueues98.ReadQuantity(config, "size");
        uint count = PreparedVehicleQueues98.ReadQuantity(config, "initial-count", optional: true);
        bool hasDefault = config.Fields.Any(item => item.Name == "product-kuid");
        SurveyorNativeKuid? product = hasDefault ? config.ReadKuid("product-kuid") : null;
        var filter = config.Fields.SingleOrDefault(item => item.Name == "allowed-products");
        if (filter is not null)
        {
            var allowed = PreparedElectricVehicle98.Children(filter);
            if (allowed.Fields.Count != 1 || allowed.Fields[0].Name != "0")
                throw new InvalidDataException("Raw Classic queue requires one ordinal allowed Product: " + identity);
            var requested = allowed.ReadKuid("0");
            if (product.HasValue && product.Value != requested)
                throw new InvalidDataException("Raw Classic queue default and allowed Product differ: " + identity);
            product = requested;
        }
        if (product is not { } exact || exact.IsNullResource97f11 || capacity == 0 || count > capacity || count != 0 && !hasDefault)
            throw new InvalidDataException("Raw Classic queue requires one exact Product and an initial count within capacity: " + identity);
        string[]? attachments = null;
        if (config.Fields.SingleOrDefault(item => item.Name == "attachment-points") is { } points)
        {
            var names = PreparedElectricVehicle98.Children(points);
            if (names.Fields.Count == 0 || names.Fields.Count > capacity)
                throw new InvalidDataException("Raw Classic queue attachment extent exceeds capacity: " + identity);
            attachments = Enumerable.Range(0, names.Fields.Count)
                .Select(index => names.ReadText(index.ToString(CultureInfo.InvariantCulture))).ToArray();
            if (!NativeProductInventory.QueueState.ValidAttachmentPoints(attachments, capacity))
                throw new InvalidDataException("Raw Classic queue attachment names must be unique and present: " + identity);
        }
        return new(field.Name, exact, capacity, count, attachments, filter is not null);
    }

    private static long[] Wire(SurveyorNativeKuid key) => [key.User, key.Content, key.Version];
}
