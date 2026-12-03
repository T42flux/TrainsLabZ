using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static Dictionary<string, SplineAssetInfo> ClassicCarriedSplineAliases98(
        IReadOnlyDictionary<string, SplineAssetInfo> splines, ExternalRouteSplineLods98? lods, LocalKuidAddons98 addons)
    {
        var aliases = new Dictionary<string, SplineAssetInfo>(StringComparer.Ordinal);
        var requests = splines.Values.Select(spline => spline.LocalBridge98)
            .OfType<LocalBridgeDefinition98>().Where(bridge => bridge.Offsets.Length != 0)
            .Select(bridge => bridge.Carried);
#if TRAINZLAB_SURVEYOR_90S1
        var fixedRails = addons.RigidCompounds98.Values.Where(entry => !entry.Crossing).SelectMany(entry => entry.Shape.Spans98)
            .Select(span => span.Resource).ToHashSet();
#else
        var fixedRails = new HashSet<SurveyorNativeKuid>();
#endif
        var bridgeRequests = requests.ToHashSet();
        foreach (var request in bridgeRequests.Concat(fixedRails).Distinct())
        {
            string wire = LocalBridgeDefinition98.Wire(request);
            if (!splines.ContainsKey(wire) && ResolveClassicCarriedSpline98(splines, request, lods) is { } provider &&
                (bridgeRequests.Contains(request) || provider.Class == "rail"))
                aliases.Add(wire, provider);
        }
        return aliases;
    }

    internal static SplineAssetInfo? ResolveClassicCarriedSpline98(
        IReadOnlyDictionary<string, SplineAssetInfo> splines, SurveyorNativeKuid requested, ExternalRouteSplineLods98? lods)
    {
        if (splines.TryGetValue(LocalBridgeDefinition98.Wire(requested), out var exact))
            return HasCarriedGeometry(exact) ? exact : null;
        if (requested.Version != 0) return null;

        // ANG1 resolves the pylon's revision-zero KUID to the physical wire,
        // while the track writer keeps the originally requested lane key.
        string suffix = ":" + requested.Content.ToString(System.Globalization.CultureInfo.InvariantCulture);
        SplineAssetInfo? selected = null;
        foreach (var (wire, asset) in splines)
        {
            if (!wire.EndsWith(suffix, StringComparison.Ordinal) ||
                !int.TryParse(wire.AsSpan(0, wire.Length - suffix.Length),
                    System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture,
                    out int packedUser)) continue;
            var candidate = new SurveyorNativeKuid(requested.Content, unchecked((uint)packedUser));
            if (candidate.User != requested.User) continue;
            if (selected is not null) return null;
            selected = asset;
        }
        return selected is not null && HasCarriedGeometry(selected) ? selected : null;

        bool HasCarriedGeometry(SplineAssetInfo spline) => spline.Class is ("rail" or "road" or "wire" or "other") &&
            (spline.ChunkyTrack is not null || spline.Meshes.Count != 0 || lods?.Styles.ContainsKey(spline.Kuid) == true);
    }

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
        if (owner.RigidRoadDeck)
            throw new InvalidDataException("Childless Classic rigid road deck needs its ordinary spline descriptor.");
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
