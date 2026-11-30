#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorAuthoring93
{
    private static void ValidateMultiResource98(JsonElement original, JsonElement edited)
    {
        var before = SurveyorSetHtmlPages98.Parse(original);
        var after = SurveyorSetHtmlPages98.Parse(edited);
        var resource = after[MultiResourceRule98.Resource]!.AsObject();
        if (resource[MultiResourceRule98.Product] is { } asset)
        {
            if (asset is not JsonObject { Count: 2 } || asset["kuid"] is null || asset["version"] is null)
                throw new InvalidDataException("The product requires an original KUID and version.");
            ValidateDriverCommandKeys98([new(asset["kuid"]!.GetValue<string>(), asset["version"]!.GetValue<int>())]);
        }
        var rows = MultiResourceRule98.ReadObjects(edited);
        if (rows.Length > 4096 || rows.Select(row => MultiResourceRule98.ObjectPrefix(row.Name))
                .Distinct(StringComparer.Ordinal).Count() != rows.Length)
            throw new InvalidDataException("Multiple resource rows have repeated source prefixes.");
        foreach (var row in rows)
        {
            Text(row.Name, 32768);
            Text(row.Queue, 32768);
        }
        var list = after[MultiResourceRule98.Objects]!.AsObject();
        if (!JsonNode.DeepEquals(list, MultiResourceRule98.WriteObjects(list, rows)))
            throw new InvalidDataException("Multiple resource rows differ from the original paired writer.");

        foreach (var data in new[] { before, after })
        {
            data[MultiResourceRule98.Resource]!.AsObject().Remove(MultiResourceRule98.Product);
            data[MultiResourceRule98.Objects] = MultiResourceRule98.WriteObjects(data[MultiResourceRule98.Objects]!.AsObject(), []);
        }
        ValidatePropertyShape(JsonSerializer.SerializeToElement(before), JsonSerializer.SerializeToElement(after));
    }
}
#endif
