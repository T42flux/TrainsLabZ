using System.Globalization;
using System.Text.Json;

namespace TrainzLab.Engine;

internal static class SourceHudOptions98
{
    internal const string PanelIndexKey = "enumeratedpropertyhandler.itemindex";
    internal const string ShowPanelKey = "showhidehudpanel.showhide";
    internal const string MapItemsKey = "checklistpropertyhandler.items";
    internal const string MapHeadingKey = "checklistpropertyhandler.displayname";

    // Installed ShowHideHUDPanelHandler and CheckListPropertyHandler populate
    // their item names from the original config, before loading the soup values.
    internal static IReadOnlyList<string> Panels { get; } =
    [
        "panel-bottom-right", "panel-cabin-controls", "panel-camera-controls",
        "panel-dcc-controls", "panel-speed-time-display", "panel-driver-order-bar"
    ];

    internal static IReadOnlyList<(string Id, string Setting)> MapItems { get; } =
    [
        ("map-background", "Map Background"), ("gradients", "Gradients"),
        ("junctions", "Junctions"), ("signals", "Signals"), ("triggers", "Triggers"),
        ("trackmarks", "Markers"), ("trackside-labels", "Trackside Labels"),
        ("terrain-objects", "Terrain Objects"), ("industry-names", "Industry Names"),
        ("named-objects", "Named Objects"), ("consist", "Consists")
    ];

    internal static int PanelIndex(JsonElement source) =>
        checked((int)CompiledSessionProperties83.Number(source, PanelIndexKey, -1));

    internal static string? Panel(int index) => index >= 0 && index < Panels.Count ? Panels[index] : null;

    internal static bool[] MapSettings(JsonElement source)
    {
        var settings = new bool[MapItems.Count];
        Array.Fill(settings, true);
        if (CompiledSessionProperties83.Find(source, MapItemsKey) is not { ValueKind: JsonValueKind.Object } items)
            return settings;
        for (int index = 0; index < settings.Length; index++)
        {
            if (!items.TryGetProperty(IndexKey(index), out var item)) break;
            string tag = CompiledSessionProperties83.Scalar(item);
            if (tag.Length == 0) break;
            int slash = tag.IndexOf('/');
            string value = slash < 0 ? tag : tag[..slash];
            settings[index] = SourceAuthoredTimeCheck89.ReadInteger(value) != 0;
        }
        return settings;
    }

    internal static string IndexKey(int index) => index.ToString(CultureInfo.InvariantCulture);
}
