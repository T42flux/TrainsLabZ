using System.Globalization;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

internal sealed record HighlandSearchlight98(string Kuid, int Placement, IReadOnlyDictionary<int, HighlandSearchlight98.Aspect> Aspects)
{
    internal string CoronaKey { get; } = "highland-signal:" + Placement;

    internal sealed record Aspect(Vector3 Position, Vector3 Facing, string Texture, float Frequency, float Offset, float Duty);

    internal static IReadOnlyDictionary<int, Aspect> ReadAspects(string assets, JsonElement model)
    {
        var config = model.GetProperty("actualSignalSource");
        var sockets = model.GetProperty("lightAttachments");
        var originalMembers = model.GetProperty("sourceMembers").EnumerateArray().ToDictionary(
            row => row.GetProperty("path").GetString()!, row => row.GetProperty("sha256").GetString()!, StringComparer.Ordinal);
        var aspects = new Dictionary<int, Aspect>();
        foreach (var state in config.GetProperty("signals").EnumerateObject())
        {
            var row = state.Value;
            int index = row.GetProperty("light").EnumerateArray().Single().GetInt32();
            string number = index.ToString(CultureInfo.InvariantCulture);
            var socket = sockets.GetProperty("a.light" + number);
            var native = PreparedLocalVehicleStore98.Vector(socket.GetProperty("position"));
            var position = new Vector3(native.X, native.Z, -native.Y);
            float[] rotation = socket.GetProperty("orientation").EnumerateArray().Select(value => value.GetSingle()).ToArray();
            string corona = config.GetProperty("lights").GetProperty(number).GetProperty("corona").GetString()!;
            string texture = Path.Combine(assets, "lighting", originalMembers[corona][..20] + ".png");
            if (!File.Exists(texture)) throw new InvalidDataException("Highland searchlight corona is missing: " + corona);
            aspects.Add(int.Parse(state.Name, CultureInfo.InvariantCulture), new(position, NativeLighting.AttachmentFacing(position, rotation),
                texture, Read("flash", 0), Read("flash-offset", 0), Read("flash-duty-cycle", .5f)));

            float Read(string key, float fallback) => row.TryGetProperty(key, out var value) ? value[0].GetSingle() : fallback;
        }
        return aspects;
    }
}

public sealed partial class SceneAssets
{
    internal IReadOnlyDictionary<string, HighlandSearchlight98>? HighlandSearchlights98 { get; init; }
}
