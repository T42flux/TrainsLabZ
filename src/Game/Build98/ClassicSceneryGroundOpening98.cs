using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.Native;
using Raw = TrainzLab.Assets.ClassicSourceGroundTextures98;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine;
#endif

namespace TrainzLab.Assets;

internal sealed record ClassicSceneryGroundOpening98(Raw.RawRotaryTurntable98.GroundOpening? Opening, bool CenterOnCell)
{
    internal const string ManifestField = "classicSceneryGroundOpening";

    internal static ClassicSceneryGroundOpening98? Read(Dictionary<string, object> config, byte[]? binary)
    {
        bool hasOpening = config.ContainsKey("dighole");
        if (!hasOpening && !config.ContainsKey("snapmode") && !config.ContainsKey("snapgrid")) return null;
        bool center = config.GetValueOrDefault("snapmode", 0) switch
        {
            0 or "0" => false,
            2 or "2" => true,
            _ => throw new InvalidDataException("Classic scenery needs a supported cell snap mode.")
        };
        if (config.TryGetValue("snapgrid", out object? grid) && (!center || grid is not (10 or 10f or "10")))
            throw new InvalidDataException("Classic scenery needs a supported 10 m cell snap grid.");
        if (!hasOpening) return new(null, center);

        var framed = binary is null ? null : new SurveyorNativeConfig(binary);
        float[] extents = Raw.RawRotaryTurntable98.Numbers(config, framed, "dighole", "Classic scenery");
        if (extents.Length != 2 ||
            extents.Any(length => length < 1 || length >= 64 || length != MathF.Truncate(length)) ||
            extents[0] * extents[1] >= 64)
            throw new InvalidDataException("Classic scenery needs supported whole-cell terrain opening dimensions.");
        return new(new((int)extents[0], (int)extents[1]), center);
    }

#if TRAINZLAB_SURVEYOR_90S1
    internal static ClassicSceneryGroundOpening98? ReadInstalled(JsonElement asset, string original, SurveyorNativeKuid key)
    {
        if (!asset.TryGetProperty(ManifestField, out var terrain)) return null;
        string? config = terrain.GetProperty("config").GetString();
        if (config is not ("config.txt" or "config.chump"))
            throw new InvalidDataException("Classic scenery opening requires its original config.");
        string path = Path.Combine(original, config);
        UserSessionRegistry93.NoLinks(path);
        using var input = File.OpenRead(path);
        byte[] bytes = Raw.ReadBounded(input, 1024 * 1024, CancellationToken.None);
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(
                terrain.GetProperty("configSha256").GetString(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Classic scenery opening config changed after preparation.");
        return Raw.RawScenery.ReadOwner(config, bytes, key).GroundOpening98 ??
            throw new InvalidDataException("Classic scenery opening is absent from its original config.");
    }

    internal static bool HasInstalledCuts(SceneAssets assets) =>
        LocalRotaryTurntable98.HasInstalled(assets) ||
        assets.LocalAddons98.SceneryGroundOpenings98.Values.Any(value => value.Opening is not null);

    internal static LocalRotaryTurntable98.Cut[] TerrainCuts(SceneAssets assets, IEnumerable<NativeObsActor93> actors)
    {
        var cuts = LocalRotaryTurntable98.TerrainCuts(assets, actors);
        var ordinary = assets.LocalAddons98.SceneryGroundOpenings98;
        if (ordinary.Count == 0) return cuts;
        var result = cuts.ToList();
        foreach (var actor in actors)
        {
            if (actor.Tag != ClassicSceneryActorNames98.MapObject ||
                ordinary.GetValueOrDefault(actor.Resource)?.Opening is not { } opening) continue;
            var p = actor.Position;
            var bounds = opening.Bounds(p.SectorX * 720d + p.X, p.SectorY * 720d + p.Y);
            result.Add(new(actor.Key, bounds.MinX, bounds.MaxX, bounds.MinZ, bounds.MaxZ));
        }
        return result.OrderBy(cut => cut.Owner.Member, StringComparer.Ordinal).ThenBy(cut => cut.Owner.Id).ToArray();
    }
#endif
}
