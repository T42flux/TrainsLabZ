using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static LocalBridgeDefinition98 ReadLocalBridge98(JsonElement spline, string root,
        SurveyorNativeKuid key, string name) =>
        ReadLocalBridgeOwner98(spline, root, key, name).Bridge;

    private static ClassicSourceGroundTextures98.RawBridge.Owner ReadLocalBridgeOwner98(JsonElement spline,
        string root, SurveyorNativeKuid key, string name)
    {
        string directory = PortablePath98(root, PortableOriginalFolder98(key));
        string configName = File.Exists(Path.Combine(directory, "config.chump")) ? "config.chump" : "config.txt";
        string path = Path.Combine(directory, configName);
        UserSessionRegistry93.NoLinks(path);
        using var file = File.OpenRead(path);
        if (file.Length is < 1 or > 1024 * 1024)
            throw new InvalidDataException("Prepared Classic bridge config exceeds its size limit.");
        byte[] bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        var owner = ClassicSourceGroundTextures98.RawBridge.ReadOwner(configName, bytes, key);
        var expected = owner.Bridge;
        var row = spline.GetProperty("bridge");
        if (row.GetProperty("sourceSha256").GetString() != expected.SourceSha256 ||
            PortableKey98(row.GetProperty("carried").GetString()) != expected.Carried ||
            (row.TryGetProperty("alias", out var alias) ? PortableKey98(alias.GetString()) : (SurveyorNativeKuid?)null) != owner.Alias ||
            Bits(row.GetProperty("height").GetSingle()) != Bits(expected.Height) ||
            Bits(row.TryGetProperty("endLength", out var endLength) ? endLength.GetSingle() : 0f) != Bits(expected.EndLength) ||
            row.TryGetProperty("castsShadows", out _) && Flag("castsShadows") != expected.CastsShadows ||
            !SameWords(row.GetProperty("trackoffsets"), owner.OffsetWords) ||
            !SameWords(row.GetProperty("trackdirections"), owner.DirectionWords) ||
            Flag("istrack") != expected.IsTrack || Flag("isroad") != expected.IsRoad ||
            row.GetProperty("istunnel").GetBoolean() != expected.IsTunnel || name != owner.Name ||
            spline.GetProperty("type").GetString() != owner.Type ||
            Bits(spline.GetProperty("length").GetSingle()) != Bits(owner.Length) ||
            spline.GetProperty("upright").GetInt32() != owner.Upright ||
            spline.GetProperty("silent").GetBoolean() != owner.Silent ||
            ReadGrounded() != owner.Grounded)
            throw new InvalidDataException("Prepared Classic bridge metadata differs from its original config: " + key);
        return owner;

        bool? Flag(string field) => row.GetProperty(field) is { ValueKind: not JsonValueKind.Null } flag ? flag.GetBoolean() : null;
        float? ReadGrounded() => spline.GetProperty("grounded") is { ValueKind: not JsonValueKind.Null } grounded
            ? grounded.GetSingle() : null;

        static uint Bits(float word) => BitConverter.SingleToUInt32Bits(word);
        static bool SameWords(JsonElement value, float[] words) => value.GetArrayLength() == words.Length &&
            value.EnumerateArray().Select(item => Bits(item.GetSingle())).SequenceEqual(words.Select(Bits));
    }
}
