using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

internal static class DeveloperRules98
{
    internal const string CustomAsset = "-16:12331:0", CustomClass = "CustomScript";
    internal const string InspectorAsset = "30501:1042:0", InspectorClass = "GenericTreeNodeWindow";
    internal const string InspectorBrowserAsset = "30501:1042", InspectorPage = "live-train-inspector";

    internal static JsonElement Fresh() => JsonSerializer.Deserialize<JsonElement>("{\"scenariobehavior.stateflags\":[1]}");
}

public sealed partial class GslHost
{
    private CompiledSessionEffectResult83 OpenTrainInspector98()
    {
        OpenDirectSessionBrowser83(DeveloperRules98.InspectorBrowserAsset,DeveloperRules98.InspectorPage,
            TrainInspectorHtml98(null),[100,100,540,440],0,[0,0],owner:DeveloperRules98.InspectorClass);
        return new(true,RemainsActive:true);
    }

    private string TrainInspectorHtml98(uint? selected)
    {
        var html = new StringBuilder("<html><body><h3>Train inspector</h3>");
        foreach (var manager in ConditionManagers83())
        {
            uint id = ConditionManagerIdentity83(manager);
            string key = id.ToString(CultureInfo.InvariantCulture);
            string name = manager.Name.Length != 0 ? manager.Name : "Unnamed consist";
            html.Append("<p><a href='live://train-inspector/").Append(selected == id ? "all" : key).Append("'>")
                .Append(WebUtility.HtmlEncode(name)).Append("</a> &middot; ")
                .Append(manager.Members.Count).Append(" vehicles</p>");
            if (selected != id) continue;
            if (NativeServiceWorld is { } world && SourceActiveDriverSelection90.Select(world,manager.Key) is { } driver)
                html.Append("<p>Driver ").Append(WebUtility.HtmlEncode(driver.Name)).Append("</p>");
            html.Append("<ul>");
            foreach (var car in manager.Members)
                html.Append("<li>").Append(WebUtility.HtmlEncode(car.Name)).Append("</li>");
            html.Append("</ul>");
        }
        return html.Append("</body></html>").ToString();
    }

    private bool ApplyTrainInspectorUrl98(int browser,string value)
    {
        if (!directBrowsers83.TryGetValue(browser,out var current) || current.View.Owner != DeveloperRules98.InspectorClass) return false;
        const string prefix = "live://train-inspector/";
        if (!value.StartsWith(prefix,StringComparison.Ordinal)) return false;
        var target = value.AsSpan(prefix.Length);
        uint? selected = uint.TryParse(target,NumberStyles.None,CultureInfo.InvariantCulture,out uint id) ? id : null;
        ChangeDirectBrowser83(browser,view => view with { Html = TrainInspectorHtml98(selected) });
        return true;
    }

    private static bool IsTrainInspectorView98(SourceSessionBrowser83 view) =>
        view.Owner == DeveloperRules98.InspectorClass && view.Asset == DeveloperRules98.InspectorBrowserAsset &&
        view.File == DeveloperRules98.InspectorPage;
}
