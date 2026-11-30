#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorAuthoring93
{
    private static void ValidateDriverHudIcons98(JsonElement original, JsonElement changed)
    {
        ValidatePropertyShape(original, changed);
        var edited = SurveyorSetHtmlPages98.Parse(changed);
        var baseline = SurveyorSetHtmlPages98.Parse(original);
        var flag = edited[DriverHudRules98.IconMode]![DriverHudRules98.BoolField]!.AsArray();
        if (flag[0]!.GetValue<int>() is not (0 or 1))
            throw new InvalidDataException("Invalid HUD action.");
        flag[0] = baseline[DriverHudRules98.IconMode]![DriverHudRules98.BoolField]![0]!.DeepClone();
        foreach (var (field, _) in DriverHudRules98.IconGroups)
        {
            var items = edited[field]![DriverHudRules98.IconItems]!.AsObject();
            var expected = baseline[field]![DriverHudRules98.IconItems]!.AsObject();
            foreach (var item in expected)
            {
                string originalItem = item.Value!.GetValue<string>();
                string editedItem = items[item.Key]!.GetValue<string>();
                if (editedItem.Length != originalItem.Length || editedItem[0] is not ('0' or '1') ||
                    !editedItem.AsSpan(1).SequenceEqual(originalItem.AsSpan(1)))
                    throw new InvalidDataException("A HUD icon identity changed.");
                items[item.Key] = originalItem;
            }
        }
        if (!JsonNode.DeepEquals(edited, baseline))
            throw new InvalidDataException("Unexpected HUD icon rule property.");
    }
}
#endif
