using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static partial class ClassicRawRouteNative98
{
    internal sealed record SplineRole98(string BindingKuid, string CatalogueKey, string Class, string Source, JsonElement Config,
        bool Supplied = false);
    internal sealed record SplineCompanion98(string Path, byte[] Archive, IReadOnlyDictionary<SurveyorNativeKuid, SplineRole98> Roles);

    internal static SplineCompanion98 ReadSplineCompanion(byte[] archive,
        IEnumerable<(SurveyorNativeKuid Key, byte[] Descriptor)> descriptors)
    {
        string path = "companion-packages/" + NativeBytes.Hash(archive) + ".tlkuid";
        var roles = new Dictionary<SurveyorNativeKuid, SplineRole98>();
        foreach (var (key, bytes) in descriptors)
        {
            using var document = JsonDocument.Parse(bytes);
            var config = document.RootElement;
            if (config.GetProperty("kind").GetString() != "track" ||
                config.GetProperty("spline").GetProperty("class").GetString() != "rail")
                throw new InvalidDataException("Raw Classic route requires an ordinary rail companion: " + key);
            string logical = key.ToString();
            roles.Add(key, new(logical, logical, "rail", path, config.Clone(), Supplied: true));
        }
        return new(path, archive, roles);
    }

    /// <summary>Choose only an exact registered spline style, recording every missing native provider together.</summary>
    internal static IReadOnlyDictionary<SurveyorNativeKuid, SplineRole98> ReadInstalledSplineRoles(
        string stock, NativePair pair, CancellationToken cancellation, SplineCompanion98? companion = null)
    {
        string[] names = ["catalog/spline_assets.json", "catalog/surveyor-splines98/spline_assets.json"];
        var catalogues = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (string name in names)
        {
            cancellation.ThrowIfCancellationRequested();
            string path = Path.Combine(stock, name);
            UserSessionRegistry93.NoLinks(path);
            using var file = File.OpenRead(path);
            if (file.Length is < 1 or > 64 * 1024 * 1024)
                throw new InvalidDataException("The installed Classic spline catalogue exceeds its size limit.");
            using var document = JsonDocument.Parse(file);
            catalogues.Add(name, document.RootElement.Clone());
        }
        var result = new Dictionary<SurveyorNativeKuid, SplineRole98>();
        var missing = new List<string>();
        var keys = pair.MapGraph.Track.RawLinks.Concat(pair.Profiles.SelectMany(profile => profile.Track.RawLinks))
            .Select(row => row.Asset).Distinct().OrderBy(key => key.User).ThenBy(key => key.Content).ThenBy(key => key.Version).ToArray();
        if (companion is not null)
        {
            var unused = companion.Roles.Keys.Except(keys).OrderBy(key => key.User).ThenBy(key => key.Content).ThenBy(key => key.Version).ToArray();
            if (unused.Length != 0)
                throw new InvalidDataException("Classic route drop contains unrelated rail providers: " + string.Join(", ", unused));
        }
        foreach (var key in keys)
        {
            cancellation.ThrowIfCancellationRequested();
            SplineRole98? role = null;
            string logical = key.ToString();
            string packed = FormattableString.Invariant($"{unchecked((int)key.PackedUser)}:{key.Content}");
            foreach (string alias in new[] { logical, packed })
            {
                foreach (string name in names)
                {
                    if (!catalogues[name].TryGetProperty(alias, out var row)) continue;
                    if (companion is not null && companion.Roles.ContainsKey(key))
                        throw new InvalidDataException("Classic route rail companion conflicts with an exact installed provider: " + logical);
                    if (row.TryGetProperty("class", out var clazz) && clazz.GetString() is
                            "rail" or "road" or "fence" or "wire" or "trees" or "other" or "bridge" &&
                        row.TryGetProperty("configSummary", out var config) && config.ValueKind == JsonValueKind.Object &&
                        config.EnumerateObject().Any() && row.TryGetProperty("meshes", out var meshes) &&
                        meshes.ValueKind == JsonValueKind.Array && meshes.GetArrayLength() > 0)
                        role = new(logical, alias, clazz.GetString()!, name, config);
                    // An explicitly registered identity owns its row, even if
                    // malformed. Its packed synonym cannot hide the fault.
                    goto Chosen;
                }
            }
        Chosen:
            if (role is null && companion is not null && companion.Roles.TryGetValue(key, out var supplied))
                role = supplied;
            if (role is null) missing.Add(logical);
            else result.Add(key, role);
        }
        if (missing.Count != 0)
            throw new InvalidDataException("Missing exact Classic spline catalogue providers: " + string.Join(", ", missing));
        return result;
    }
}
