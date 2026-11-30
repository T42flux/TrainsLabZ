using System.Text.RegularExpressions;

namespace TrainzLab.Engine;

/// <summary>
/// record70 w1-shell prototype: parsed native widget model for HTML containing
/// &lt;trainz-object&gt; elements plus their wrapping &lt;a href&gt; action.
/// Storing the HTML string alone is never treated as a working control: every
/// widget is instantiated, laid out, hit-tested and mapped to a consumer (or an
/// explicit unavailable reason). Element property semantics follow
/// apk/scripts/browser.gs (SetElementFocus / SetElementProperty /
/// GetElementProperty by id, chained ids with '/').
/// </summary>
public sealed class ShellWidget
{
    public string Id = "";
    public string Style = "";
    public float X, Y, W = 64, H = 64;
    public string? Texture;
    public string? ActionUrl;
    public string? Label;
    public bool Enabled = true;
    public bool IsDown;
    public bool IsOn;
    public float Value;
    public float Min, Max, ValueMin = -1, ValueMax = 1, Step, ClickStep;
    public readonly Dictionary<string, string> Props = new();
    public string State => !Enabled ? "disabled" : IsOn ? "on"
        : IsDown ? "down" : "off";
}

public static class ShellWidgetMarkup
{
    private static readonly Regex ObjectTag = new(
        @"<trainz-object(?<attrs>[^>]*)>(?<body>.*?)</trainz-object>",
        RegexOptions.Singleline | RegexOptions.IgnoreCase);
    private static readonly Regex AnchorBefore = new(
        @"<a\s+[^>]*href\s*=\s*(?<q>['""])(?<url>.*?)\k<q>[^>]*>\s*$",
        RegexOptions.Singleline | RegexOptions.IgnoreCase);
    private static readonly Regex Attr = new(
        @"(?<k>[A-Za-z_][\w-]*)\s*=\s*(?:(?<q>['""])(?<vq>.*?)\k<q>|(?<v>[^\s>]+))",
        RegexOptions.Singleline);
    private static readonly Regex FontText = new(
        @"<font[^>]*>(?<text>.*?)</font>",
        RegexOptions.Singleline | RegexOptions.IgnoreCase);

    public static List<ShellWidget> Parse(string html)
    {
        var widgets = new List<ShellWidget>();
        foreach (Match m in ObjectTag.Matches(html))
        {
            var w = new ShellWidget();
            foreach (Match a in Attr.Matches(m.Groups["attrs"].Value))
            {
                string k = a.Groups["k"].Value.ToLowerInvariant();
                string v = a.Groups["vq"].Success
                    ? a.Groups["vq"].Value : a.Groups["v"].Value;
                switch (k)
                {
                    case "id": w.Id = v; break;
                    case "style": w.Style = v.ToLowerInvariant(); break;
                    case "width": w.W = ParseF(v, w.W); break;
                    case "height": w.H = ParseF(v, w.H); break;
                    case "texture": w.Texture = v; break;
                    case "value": w.Value = ParseF(v, w.Value); break;
                    case "min": w.Min = ParseF(v, w.Min); break;
                    case "max": w.Max = ParseF(v, w.Max); break;
                    case "valmin": w.ValueMin = ParseF(v, w.ValueMin); break;
                    case "valmax": w.ValueMax = ParseF(v, w.ValueMax); break;
                    case "step": w.Step = ParseF(v, w.Step); break;
                    case "clickstep": w.ClickStep = ParseF(v, w.ClickStep); break;
                    default: w.Props[k] = v; break;
                }
            }
            // label: nearest <font ...>text</font> inside the element body
            Match ft = FontText.Match(m.Groups["body"].Value);
            if (ft.Success)
                w.Label = Regex.Replace(ft.Groups["text"].Value, "<[^>]+>", "")
                    .Trim();
            // action: nearest preceding <a href='...'> before the element
            Match anchor = AnchorBefore.Match(html[..m.Index]);
            if (anchor.Success)
                w.ActionUrl = anchor.Groups["url"].Value;
            widgets.Add(w);
        }
        return widgets;
    }

    private static float ParseF(string value, float fallback)
        => float.TryParse(value, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out float f)
            ? f : fallback;
}

/// <summary>Parsed menu/action URL. Original schemes observed in the extracted
/// sources: live:// (447264:1006 RoutesMenu is a subclass with
/// "live://button/&lt;fn&gt;", route/N, session/N, savegame/N, favorite/...,
/// sortby/..., viewsessions/N), trainz://install/KUID (DLS), and the mobile
/// menus dispatch child ids directly (Tutorials/Routes/Content/session-N/
/// save-NAME).</summary>
public sealed record ShellAction(string Scheme, string[] Path)
{
    public string Raw { get; init; } = "";
    public string Category => Path.Length > 0 ? Path[0] : "";
    public string Command => Path.Length > 1 ? Path[1] : "";
    public int Index => Path.Length > 1 && int.TryParse(Path[1], out int i)
        ? i : -1;

    public static ShellAction Parse(string url)
    {
        string raw = url;
        string scheme = "";
        string rest = url;
        int split = url.IndexOf("://", StringComparison.Ordinal);
        if (split >= 0)
        {
            scheme = url[..split].ToLowerInvariant();
            rest = url[(split + 3)..];
        }
        string[] path = rest.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return new ShellAction(scheme, path) { Raw = raw };
    }
}
