using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.EditorIntegration;
#endif

namespace TrainzLab.Engine;

internal static partial class LegacyHtmlRule98
{
    internal static readonly HtmlSource[] Sources =
    [
        new("61119:600009", 0, "All Aboard"),
        new("447264:1200", 1, "General Purpose Session HTML"),
        new("447264:100100", 0, "HTML for iPad Sessions"),
        new("447264:1013", 0, "HTML for iPad Tutorialz"),
        new("61119:600001", 0, "HTML for NVDM iPad Sessions City Country Passenger Express"),
    ];
    internal const string Asset = "-16:2031:0";
    internal const string Class = "DisplayHTMLRule";
    internal const string HtmlAsset = "displayhtmlrule.htmlassetkuid";
    internal const string PageName = "displayhtmlrule.pagename";
    internal const string VideoAsset = "-16:4000:0", VideoClass = "DisplayVideoRule";
    internal const string VideoHtmlAsset = "displayvideorule.htmlassetkuid", VideoPageName = "displayvideorule.pagename";

    internal sealed record HtmlSource(string Key, int Version, string Name);

    internal static JsonElement Fresh() => JsonSerializer.Deserialize<JsonElement>("""{"scenariobehavior.stateflags":[1]}""");
    internal static string AssetKey(JsonElement rule,bool video = false) => rule.TryGetProperty(video ? VideoHtmlAsset : HtmlAsset, out var field)
        ? DriverAssignment.Scalar(field) : "";
    internal static string Page(JsonElement rule,bool video = false) => rule.TryGetProperty(video ? VideoPageName : PageName, out var field) &&
        field.GetString() is { Length: > 0 } name
        ? name : "index";
}

public sealed partial class GslHost
{
    private CompiledSessionEffectResult83 BeginLegacyHtml98(CompiledSessionEffectRequest83 request)
    {
        bool video = request.ClassName == LegacyHtmlRule98.VideoClass;
        string source = DirectBrowserHtmlAsset98(request.Properties, video ? LegacyHtmlRule98.VideoHtmlAsset : LegacyHtmlRule98.HtmlAsset);
        if (source.Length == 0 || !LegacyHtmlRule98.Sources.Any(asset => asset.Key == source) && FindDirectClassicHtml98(source) is null)
            return new(true, RemainsActive: true);

        string filename = LegacyHtmlRule98.Page(request.Properties,video) + ".html";
        string html = "";
        // LoadHTMLFile leaves a new Browser empty when its authored file cannot be loaded.
        try { html = RenderDirectPage83(filename, null, source); }
        catch (InvalidDataException error) { Console.Error.WriteLine(request.ClassName + ": " + error.Message); }
        string key = LegacyHtmlCheckpoint98(request.SessionId, request.RuleIndex,video);
        OpenDirectSessionBrowser83(source, filename, html, [66, 87, 566, 437], 1, [0, 0],
            checkpoint: key, owner: request.ClassName);
        return new(true, AwaitCheckpoint: key);
    }

    private static string LegacyHtmlCheckpoint98(string sessionId, int rule,bool video) =>
        (video ? "display-video:" : "display-html:") + sessionId + ":" + rule.ToString(CultureInfo.InvariantCulture);

    private void RetireLegacyHtml98(string sessionId, int ruleIndex,bool video = false)
    {
        string key = LegacyHtmlCheckpoint98(sessionId, ruleIndex,video);
        var owner = directBrowsers83.Values.SingleOrDefault(browser => browser.Checkpoint == key && browser.View.Visible);
        if (owner is null) return;
        directBrowsers83.Remove(owner.View.Id);
        directBrowserCompletions83.Remove(key);
        PublishDirectSessionBrowsers83();
    }

    private void ValidateLegacyHtmlView98(SourceSessionBrowser83 view, string? checkpoint)
    {
        string prefix = view.Owner == LegacyHtmlRule98.VideoClass ? "display-video:" : "display-html:";
        if (checkpoint?.StartsWith(prefix, StringComparison.Ordinal) != true ||
            !LegacyHtmlRule98.Sources.Any(asset => asset.Key == view.Asset) && FindDirectClassicHtml98(view.Asset) is null ||
            !view.File.EndsWith(".html", StringComparison.Ordinal) || view.Style != 1 || !view.Buttons.SequenceEqual(new[] { 0, 0 }))
            throw new InvalidDataException("Invalid authored Display HTML browser checkpoint.");
    }
}

public sealed partial class TrainzLabWindow
{
#if TRAINZLAB_SURVEYOR_90S1
    private void EditLegacyHtml98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title, SvDialog96 profile,
        Action restore, Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var original = SurveyorSetHtmlPages98.Parse(rule.Instance);
        bool video = rule.Kuid == "-16:4000";
        string assetField = video ? LegacyHtmlRule98.VideoHtmlAsset : LegacyHtmlRule98.HtmlAsset;
        string pageField = video ? LegacyHtmlRule98.VideoPageName : LegacyHtmlRule98.PageName;
        string identity = video ? LegacyHtmlRule98.VideoAsset : LegacyHtmlRule98.Asset;
        string text = LegacyHtmlRule98.Page(rule.Instance,video);
        var sources = ReadSurveyorRuleHtmlAssets98();
        int selected = Array.FindIndex(sources, item => JsonNode.DeepEquals(item.Identity, original[assetField]));
        var page = HudOptionsPage98(title, profile, restore);
        page.Ok = () =>
        {
            try
            {
                if (selected < 0) return;
                var values = (JsonObject)original.DeepClone();
                values[assetField] = sources[selected].Identity.DeepClone();
                values[pageField] = text.Length == 0 ? "index" : text;
                if (!JsonNode.DeepEquals(original, values))
                    draft.SetTypedRuleInstance98(rule.SourceKey, identity, JsonSerializer.SerializeToElement(values));
            }
            finally { restore(); }
        };
        Describe();

        void Describe()
        {
            string asset = selected >= 0 ? sources[selected].Name : "click to select";
            page.Commands["asset"] = () =>
                choose("HTML asset", sources.Select(row => row.Name).ToArray(),
                    value => { selected = value; Describe(); }, Describe, Math.Max(selected, 0));
            page.Commands["page"] = () =>
            {
                var edit = NewSurveyorDialog96("PropEditString", "HTML page name");
                edit.RuleBehind98 = page;
                SetText96(edit, "NAME", "HTML page name");
                SetText96(edit, "EDIT", text);
                edit.Ok = () => { text = Text96(edit, "EDIT"); Describe(); };
                edit.Cancel = Describe;
                ShowSurveyorDialog96(edit);
            };
            string name = text.Length == 0 ? "index" : text;
            page.RuleParagraphs98 =
            [
                [new("Display page "), new(name, new("page", "HTML page name", 0)),
                    new(" of html asset "), new(asset, new("asset", "HTML asset", 0)), new(" in a new in-game window.")]
            ];
            ShowSurveyorDialog96(page);
        }
    }
#endif
}
