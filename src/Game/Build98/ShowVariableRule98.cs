using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

internal static class ShowVariableRule98
{
    internal const string Kuid = "-3:10207";
    internal const string NameKey = "showvariablerule.variablename";
    internal const string LegacyLabelKey = "showvariablerule.displayname";
    internal const string ShowKey = "showvariablerule.show";

    // Source labels are keyed by the original session and native record,
    // following the installed configs in show-variable-original-r3.json.
    internal static string? OriginalLabel(string? session, int? record) => (session, record) switch
    {
        ("447264-100002" or "447264-100004", 6) or ("61119-100001", 38) => "Session Score",
        _ => null
    };

    internal static string Name(string value) => value.Length == 0 ? "score" : value;
    internal static string Name(JsonElement properties) => Name(CompiledSessionProperties83.Text(properties, NameKey));
    internal static bool Visible(JsonElement properties) => CompiledSessionProperties83.Flag(properties, ShowKey, true);
    internal static string Label(JsonElement properties, string? localized) =>
        string.IsNullOrEmpty(localized) ? CompiledSessionProperties83.Text(properties, LegacyLabelKey) : localized;
}

public sealed partial class TrainzLabWindow
{
    private void DrawDriverVariableRows98(IReadOnlyList<SourceDisplayedVariable83> variables,
        float left, float right, float top, float bottom, Vector4 color, float density)
    {
        var ui = _ui!;
        // Original ScriptHUD.UpdateHTML starts a separate full-width table.
        // Its nowrap value cell starts with "--". Size this table independently
        // from the fixed next-signal/gradient columns above it.
        float valueWidth = Math.Max(ui.AndroidTextWidth("--", density),
            variables.Max(row => ui.AndroidTextWidth(row.Value, density)));
        float valueLeft = Math.Max(left, right - valueWidth);
        float labelRight = Math.Max(left, valueLeft - ui.AndroidTextWidth(" ", density));
        for (int i = 0; i < variables.Count; i++)
        {
            var row = variables[i];
            float y = top + 18f * i * density;
            float height = Math.Min(18f * density, bottom - y + 2f * density);
            if (height <= 0) break;
            if (labelRight > left)
            {
                ui.BeginClip(left, y - 2f * density, labelRight - left, height);
                try { DriverHudText(labelRight, y, row.DisplayName + ":", color, density, rightAlign: true); }
                finally { ui.EndClip(); }
            }
            ui.BeginClip(valueLeft, y - 2f * density, right - valueLeft, height);
            try { DriverHudText(valueLeft, y, row.Value, color, density); }
            finally { ui.EndClip(); }
        }
    }
}
