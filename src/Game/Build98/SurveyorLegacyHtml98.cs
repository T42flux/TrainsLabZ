#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorAuthoring93
{
    private static void ValidateLegacyHtmlProperties98(JsonElement original, JsonElement edited,bool video = false)
    {
        string assetField = video ? LegacyHtmlRule98.VideoHtmlAsset : LegacyHtmlRule98.HtmlAsset;
        string pageField = video ? LegacyHtmlRule98.VideoPageName : LegacyHtmlRule98.PageName;
        var before = SurveyorSetHtmlPages98.Parse(original);
        var after = SurveyorSetHtmlPages98.Parse(edited);
        if (after[assetField] is { } asset)
        {
            if (asset.AsObject().Count != 2 ||
                !LegacyHtmlRule98.Sources.Any(row => row.Key == asset["kuid"]!.GetValue<string>() &&
                    row.Version == asset["version"]!.GetValue<int>()) ||
                after[pageField] is null)
                throw new InvalidDataException("Display HTML requires an installed original HTML asset and page name.");
            Text(after[pageField]!.GetValue<string>(), 32768);
        }
        else if (after.ContainsKey(pageField))
            throw new InvalidDataException("An unselected HTML asset has no source page field.");
        foreach (var data in new[] { before, after })
        {
            data.Remove(pageField);
            data.Remove(assetField);
        }
        ValidatePropertyShape(JsonSerializer.SerializeToElement(before), JsonSerializer.SerializeToElement(after));
    }
}
#endif
