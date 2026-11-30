using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine;

internal readonly record struct MapViewTransitionSettings98(bool FromChase, int ZoomInPercent, int ZoomOutPercent)
{
    internal static MapViewTransitionSettings98 Default => new(false, 100, 100);
    // A session with no executed rule uses the Driver policy. The unchecked
    // checkbox on a newly added rule still records an explicit opt-out.
    internal static MapViewTransitionSettings98 DriverDefault => new(true, 100, 100);
}

internal static class MapViewTransitionRule98
{
    // Port-only rule identity. The fingerprint versions the built-in settings contract.
    internal const string Asset = "2147483647:980001:0";
    internal const string Class = "MapViewTransitionRule";
    internal const string Title = "Map View Transition";
    private const string ChaseField = "mapviewtransition.chase";
    private const string ZoomInField = "mapviewtransition.zoom-in-percent";
    private const string ZoomOutField = "mapviewtransition.zoom-out-percent";
    internal static readonly string ContractSha256 =
        Convert.ToHexString(SHA256.HashData("TrainzLabZ/MapViewTransition/v1"u8)).ToLowerInvariant();
    internal static readonly int[] Speeds = [25, 50, 75, 100, 125, 150, 200];

    internal static JsonElement Fresh() => Edit(JsonSerializer.SerializeToElement(new JsonObject
    {
        ["scenariobehavior.stateflags"] = new JsonArray(1)
    }), MapViewTransitionSettings98.Default);

    internal static JsonElement Edit(JsonElement original, MapViewTransitionSettings98 settings)
    {
        var edited = JsonNode.Parse(original.GetRawText())!.AsObject();
        edited[ChaseField] = settings.FromChase ? 1 : 0;
        edited[ZoomInField] = settings.ZoomInPercent;
        edited[ZoomOutField] = settings.ZoomOutPercent;
        return JsonSerializer.SerializeToElement(edited);
    }

    internal static MapViewTransitionSettings98 Read(JsonElement instance)
    {
        int Check(string name)
        {
            if (!instance.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number ||
                !value.TryGetInt32(out int number))
                throw new InvalidDataException("Missing or invalid Map View Transition setting.");
            return number;
        }

        int chase = Check(ChaseField), zoomIn = Check(ZoomInField), zoomOut = Check(ZoomOutField);
        if (chase is not (0 or 1) || !Speeds.Contains(zoomIn) || !Speeds.Contains(zoomOut))
            throw new InvalidDataException("Map View Transition settings are outside the supported values.");
        return new(chase == 1, zoomIn, zoomOut);
    }

    internal static void Validate(JsonElement original, JsonElement edited)
    {
        _ = Read(edited);
        if (original.EnumerateObject().Count() != edited.EnumerateObject().Count())
            throw new InvalidDataException("Map View Transition rule property count changed.");
        foreach (var field in original.EnumerateObject())
        {
            if (field.Name is ChaseField or ZoomInField or ZoomOutField) continue;
            if (!edited.TryGetProperty(field.Name, out var saved) ||
                !JsonNode.DeepEquals(JsonNode.Parse(field.Value.GetRawText()),JsonNode.Parse(saved.GetRawText())))
                throw new InvalidDataException("Map View Transition rule metadata changed.");
        }
    }
}

public sealed partial class GslHost
{
    internal MapViewTransitionSettings98 MapViewTransition98 { get; set; } = MapViewTransitionSettings98.DriverDefault;

    private CompiledSessionEffectResult83 ApplyMapViewTransition98(JsonElement properties)
    {
        MapViewTransition98 = MapViewTransitionRule98.Read(properties);
        compiledSessionsBaseCalls83++;
        return new(true);
    }

    internal MapViewTransitionSettings98 ReadRestoredMapViewTransition98() =>
        compiledSessions83?.ReadMapViewTransition98() ?? MapViewTransitionSettings98.DriverDefault;
}

public sealed partial class CompiledSessionRuntime83
{
    internal MapViewTransitionSettings98 ReadMapViewTransition98()
    {
        foreach (var session in Sessions.Values.Reverse())
            for (int index = session.ActivationOrder.Count - 1; index >= 0; index--)
                if (session.Rules.TryGetValue(session.ActivationOrder[index], out var rule) &&
                    rule.ClassName == MapViewTransitionRule98.Class && OwnComplete83(rule) &&
                    session.Entry.Rule(rule.RuleIndex) is { } descriptor)
                    return MapViewTransitionRule98.Read(CompiledSessionProperties83.Object(descriptor));
        return MapViewTransitionSettings98.DriverDefault;
    }
}
