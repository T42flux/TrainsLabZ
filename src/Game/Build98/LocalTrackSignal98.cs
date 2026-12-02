#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal sealed record LocalTrackSignal98(string Root, LocalTrackSignal98.Lamp[] Lamps,
    Dictionary<int, int[]> Aspects, JsonElement Config)
{
    internal sealed record Lamp(int Index, Vector3 Position, Vector3 Facing, string Texture);
    internal TracksideWorldName98? WorldName98 { get; init; }

    internal string TexturePath(Lamp lamp) => Path.Combine(Root, lamp.Texture["addons/".Length..]);

    internal static string ScriptKuid(SceneAssets assets, SurveyorNativeKuid resource)
        => assets.LocalAddons98.Trackside.GetValueOrDefault(resource)?.LocalSignal98 is not null
            ? SurveyorTrackside97.Wire(resource) : NativeDomainBytes93.Kuid(resource);
}

public static partial class AssetLoader
{
    private static LocalTrackSignal98 ReadLocalTrackSignal98(JsonElement row, string root, bool buffer)
    {
        var points = row.GetProperty("lights");
        var states = row.GetProperty("aspects");
        if (buffer)
        {
            if (points.GetArrayLength() != 0 || states.EnumerateObject().Any())
                throw new InvalidDataException("A local rail buffer has its original default unlit Signal.");
        }
        else if (points.GetArrayLength() is < 1 or > 64)
            throw new InvalidDataException("A local signal needs 1–64 authored lights.");
        var lamps = new List<LocalTrackSignal98.Lamp>();
        var lampIndices = new HashSet<int>();
        foreach (var point in points.EnumerateArray())
        {
            int index = point.GetProperty("index").GetInt32();
            string? texture = point.GetProperty("texture").GetString();
            var xyz = point.GetProperty("position");
            var rotation = point.GetProperty("orientation").EnumerateArray().Select(word => word.GetSingle()).ToArray();
            if (index is < 0 or > 63 || !lampIndices.Add(index) || !LocalTexturePath98(texture) ||
                xyz.GetArrayLength() != 3 || rotation.Length != 9 || rotation.Any(word => !float.IsFinite(word)))
                throw new InvalidDataException("Invalid authored local signal lamp.");
            var position = new Vector3(xyz[0].GetSingle(), xyz[1].GetSingle(), xyz[2].GetSingle());
            var facing = NativeLighting.AttachmentFacing(position, rotation);
            if (!float.IsFinite(position.LengthSquared) || !float.IsFinite(facing.LengthSquared))
                throw new InvalidDataException("Nonfinite authored local signal lamp.");
            lamps.Add(new(index, position, facing, texture!));
        }

        var aspects = new Dictionary<int, int[]>();
        var signals = new JsonObject();
        foreach (var entry in states.EnumerateObject())
        {
            if (!int.TryParse(entry.Name, NumberStyles.None, CultureInfo.InvariantCulture, out int state) ||
                state is < 0 or > 15 || entry.Name != state.ToString(CultureInfo.InvariantCulture) ||
                entry.Value.GetArrayLength() is < 1 or > 64)
                throw new InvalidDataException("Invalid authored local signal aspect.");
            int[] indices = entry.Value.EnumerateArray().Select(index => index.GetInt32()).ToArray();
            if (!aspects.TryAdd(state, indices) || indices.Distinct().Count() != indices.Length ||
                indices.Any(index => !lampIndices.Contains(index)))
                throw new InvalidDataException("A local signal aspect needs distinct authored lamps.");
            signals.Add(entry.Name, new JsonObject { ["light"] = JsonSerializer.SerializeToNode(indices) });
        }
        if (!buffer && aspects.Count == 0)
            throw new InvalidDataException("A local signal needs an authored aspect.");

        var config = new JsonObject();
        if (!buffer) config.Add("signals", signals);
        foreach (var option in row.GetProperty("options").EnumerateObject())
        {
            float number = option.Value.GetSingle();
            bool valid = option.Name switch
            {
                "overlap" => float.IsFinite(number) && number >= 0,
                "overlap-track-circuited" or "double-blocking" or "always-controlled" => number is 0 or 1,
                _ => false
            };
            if (!valid || config.ContainsKey(option.Name))
                throw new InvalidDataException("Unsupported authored local signal option.");
            config.Add(option.Name, JsonValue.Create(number));
        }
        TracksideWorldName98? worldName = null;
        if (row.TryGetProperty("nameEffect", out var nameEffect))
        {
            if (buffer) throw new InvalidDataException("The local rail buffer has no authored name effect receiver.");
            worldName = TracksideWorldName98.Read(nameEffect);
        }
        return new(root, lamps.ToArray(), aspects, JsonSerializer.SerializeToElement(config)) { WorldName98 = worldName };
    }
}
#endif
