using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal sealed record ClassicRoadTrafficDefinition98(string SourceSha256, float RateSeconds, float SpeedMetersPerSecond)
{
    // SplineBaseSpec's config reader, Trainz 12 0x9d67bf..0x9d6843.
    internal float EffectiveRateSeconds => RateSeconds == 0 ? 0 : Math.Max(3f, RateSeconds);

    internal object PackageRow() => new
    {
        sourceSha256 = SourceSha256,
        rateSeconds = RateSeconds,
        speedMetersPerSecond = SpeedMetersPerSecond
    };
}

public static partial class ClassicSourceGroundTextures98
{
    internal static ClassicRoadTrafficDefinition98? ReadRoadTraffic98(
        Dictionary<string, object> config, byte[] bytes, bool road)
    {
        float rate = config.TryGetValue("carrate", out var value) ? RawSpline.Number(value, "carrate") : 0f;
        float speed = config.TryGetValue("traffic-speed", out value) ? RawSpline.Number(value, "traffic-speed") : 10f;
        if (rate == 0 && !config.ContainsKey("traffic-speed"))
            return null;
        if (!road || RawSpline.Integer(config, "isroad") == 0 || RawSpline.Integer(config, "istrack") != 0 ||
            RawSpline.Integer(config, "isfreeway") != 0 || RawSpline.Integer(config, "numlanes") != 0 ||
            speed <= 0 || !float.IsFinite(1.1f * speed) || !float.IsFinite(3f * Math.Max(3f, rate)))
            throw new InvalidDataException("Classic road traffic requires an authored road and a finite positive driving speed.");
        return new(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), rate, speed);
    }

    internal static ClassicRoadTrafficDefinition98? ReadRoadTraffic98(
        string name, byte[] data, SurveyorNativeKuid expected, bool road)
    {
        if (!IsConfig(name) || data.Length is < 1 or > MiB)
            throw new InvalidDataException("Classic road traffic needs its original source config.");
        var config = name.Equals("config.chump", StringComparison.OrdinalIgnoreCase) ? BinaryConfig(data) : TextConfig(data);
        if (OwnerKuid(config.GetValueOrDefault("kuid"), expected) != expected)
            throw new InvalidDataException("Classic road traffic config owns another asset.");
        bool sourceRoad = Text(config, "kind")?.ToLowerInvariant() is "track" or "bridge";
        return ReadRoadTraffic98(config, data, road && sourceRoad);
    }
}

public static partial class AssetLoader
{
    private static ClassicRoadTrafficDefinition98? ReadLocalRoadTraffic98(JsonElement spline,
        string root, SurveyorNativeKuid key, LocalBridgeDefinition98? bridge)
    {
        bool hasPackaged = spline.TryGetProperty("roadTraffic", out var row) && row.ValueKind != JsonValueKind.Null;
        bool road = spline.GetProperty("class").GetString() == "road" || bridge is { IsRoad: true, IsTrack: false, IsTunnel: false };
        if (!hasPackaged && !road) return null;
        string directory = PortablePath98(root, PortableOriginalFolder98(key));
        string name = File.Exists(Path.Combine(directory, "config.chump")) ? "config.chump" : "config.txt";
        string path = Path.Combine(directory, name);
        UserSessionRegistry93.NoLinks(path);
        using var file = File.OpenRead(path);
        if (file.Length is < 1 or > 1024 * 1024)
            throw new InvalidDataException("Prepared Classic road config exceeds its size limit.");
        byte[] bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        var source = ClassicSourceGroundTextures98.ReadRoadTraffic98(name, bytes, key, road);
        if (source is null && !hasPackaged) return null;
        if (source is null || !hasPackaged || row.GetProperty("sourceSha256").GetString() != source.SourceSha256 ||
            Bits(row.GetProperty("rateSeconds").GetSingle()) != Bits(source.RateSeconds) ||
            Bits(row.GetProperty("speedMetersPerSecond").GetSingle()) != Bits(source.SpeedMetersPerSecond))
            throw new InvalidDataException("Prepared Classic road traffic differs from its original config: " + key);
        return source;

        static uint Bits(float word) => BitConverter.SingleToUInt32Bits(word);
    }
}
