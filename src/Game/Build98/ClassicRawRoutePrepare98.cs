using System.Text.Json;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static partial class ClassicRawRouteNative98
{
    internal readonly record struct TrackMaterials98(int Rail, int Sleeper, int Ballast);
    internal const string EditorDescriptor98 = "surveyor-content.json";

    internal static TrackMaterials98 InstalledTrackMaterials(string stock)
    {
        using var template = JsonDocument.Parse(ReadRouteResource(stock, "maps/new-route/manifest.json", 1024 * 1024));
        var materials = template.RootElement.GetProperty("trackMaterials");
        return new(materials.GetProperty("rail").GetInt32(), materials.GetProperty("sleeper").GetInt32(),
            materials.GetProperty("ballast").GetInt32());
    }

    /// <summary>Prepare an independently authored ordinary rail route with linked empty profiles and exact source dependencies.</summary>
    internal static ClassicRawRouteSceneWriter98.Scene Prepare(string stock, Owner route, IReadOnlyList<Owner> profiles,
        TrackMaterials98 track, IReadOnlyDictionary<string, Dictionary<string, byte[]>> paintSources, CancellationToken cancellation,
        SplineCompanion98? companion = null,
        IReadOnlyDictionary<SurveyorNativeKuid, ClassicSourceGroundTextures98.Package>? fixedTrackCompanions = null)
    {
        NativePair pair = Read(route, profiles, cancellation);
        byte[] registry = ReadRouteResource(stock, "manifest.json", 8 * 1024 * 1024);
        using var registration = JsonDocument.Parse(registry);
        if (registration.RootElement.GetProperty("maps").EnumerateArray().Any(row => row.GetProperty("id").GetString() == pair.Map))
            throw new InvalidDataException("An installed map already owns the Classic route identity: " + pair.Map);
        using var stockMaterials = JsonDocument.Parse(ReadRouteResource(stock, "catalog/manifest.json", 32 * 1024 * 1024));
        var materials = stockMaterials.RootElement.GetProperty("materials");
        if (new[] { track.Rail, track.Sleeper, track.Ballast }.Any(id => (uint)id >= (uint)materials.GetArrayLength() ||
            !materials[id].TryGetProperty("texture", out var image) || string.IsNullOrEmpty(image.GetString())))
            throw new InvalidDataException("Classic track materials must identify three installed catalogue materials.");
        var terrain = ProjectTerrain(pair.Ground, cancellation);
        var unusedPaint = paintSources.Keys.Where(key => !terrain.PaintResources.ContainsKey(key)).ToArray();
        if (unusedPaint.Length != 0)
            throw new InvalidDataException("Classic route drop contains unrelated paint providers: " + string.Join(", ", unusedPaint));
        var roles = ReadInstalledSplineRoles(stock, pair, cancellation, companion);
        var rail = ProjectOrdinaryRail(pair.MapGraph, roles, cancellation);
        var geometry = ProjectOrdinaryRailMetadata(pair, terrain, rail, cancellation);
        var files = new Dictionary<string, byte[]>(
            ProjectEmptyScene(pair, geometry, rail, roles, cancellation, fixedTrackCompanions), StringComparer.Ordinal);
        if (companion is not null) files.Add(companion.Path, companion.Archive);
        foreach (var (name, data) in rail.Render) files.Add(name, data);
        foreach (var (name, data) in ProjectPaintProviders(stock, pair, terrain, paintSources, cancellation))
            files.Add(name, data);
        foreach (var (name, data) in pair.Route.Files) files.Add("native-source/route/" + name, data);
        foreach (var (name, data) in ProjectEditorBanks(stock, pair, cancellation)) files.Add(name, data);
        files.Add("import_coverage.json", Compact(new
        {
            sourceHashes = pair.Route.Files.ToDictionary(row => row.Key, row => NativeBytes.Hash(row.Value), StringComparer.Ordinal)
        }));
        files.Add("terrain.bin", terrain.Render);
        files.Add("source_ground_paint.bin", terrain.Paint);
        files.Add("source_ground_water.bin", terrain.Water);
        var water = ProjectInstalledWater(stock, pair, cancellation);
        var available = roles.Keys.Select(key => key.ToString()).Concat(terrain.PaintResources.Keys)
            .Append(water.MaterialKuid).Concat(profiles.Select(profile => profile.Key.ToString()))
            .Append(route.Key.ToString()).ToHashSet(StringComparer.Ordinal);
        if (fixedTrackCompanions is not null)
            available.UnionWith(fixedTrackCompanions.Keys.Select(key => key.ToString()));
        var missing = profiles.Append(route).SelectMany(owner => owner.Dependencies ?? [])
            .Where(key => !available.Contains(key)).Distinct(StringComparer.Ordinal).ToArray();
        if (missing.Length != 0)
            throw new InvalidDataException("Unsupported or missing exact Classic route dependencies: " + string.Join(", ", missing));
        files.Add("water.json", water.Source);
        files.Add(WaterOpacity98, water.Opacity);
        var classes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["rail"] = "track", ["road"] = "roads", ["fence"] = "fences", ["wire"] = "wires",
            ["trees"] = "trees", ["other"] = "other"
        };
        files.Add("manifest.json", Compact(new
        {
            id = pair.Map, name = route.Title,
            sourceRoute = new { kuid = route.Key.ToString(), revision = route.Key.Version, config = "native-source/route" },
            routePreparationOnly98 = true, terrain = "terrain.bin", track = "track.bin", scenery = "scenery.bin",
            consists = "consists.bin", bridges2 = "bridges2.bin", linkHandles = "link_handles.json",
            connectorPolicy = "explicit", splineIdentityModel = "record-prefix", linkVerdicts = Array.Empty<object>(),
            trackMaterials = new { rail = track.Rail, sleeper = track.Sleeper, ballast = track.Ballast },
            water = new { file = "water.json", schema = WaterSchema, sourceSha256 = water.SourceGndSha, cellCount = water.CellCount },
            splineClasses = classes.ToDictionary(row => row.Key, row =>
                new { file = row.Value + ".bin", stylesFile = row.Value + "_styles.bin" }, StringComparer.Ordinal),
            externalGroundCatalogue98 = new { manifestSha256 = Hash(PaintManifest98), sourceGndSha256 = water.SourceGndSha },
            externalMapNames98 = new
            {
                manifestSha256 = Hash("external-map-names.json"),
                junctionSourceMembers = new Dictionary<string, string>
                {
                    ["source_scenery.json"] = Hash("source_scenery.json"),
                    ["source_attachments.json"] = Hash("source_attachments.json")
                }
            },
            externalBridgeSpecs98 = new { manifestSha256 = Hash("source_bridge_specs.json") }
        }));
        string prefix = "maps/" + pair.Map + "/";
        string stockSha = NativeBytes.Hash(registry);
        var pins = new List<object> { new { path = "manifest.json", sha256 = stockSha } };
        foreach (string name in files.Keys.OrderBy(name => name, StringComparer.Ordinal))
        {
            cancellation.ThrowIfCancellationRequested();
            pins.Add(new { path = prefix + name, sha256 = Hash(name) });
        }
        files.Add(EditorDescriptor98, Compact(new
        {
            schema = "trainslabz-surveyor-content/1", mapId = pair.Map, user = route.Key.User,
            profiles = pair.Profiles.Select(profile => new
            {
                sourceIdentity = profile.Source.Key.ToString(), bundle = prefix + "surveyor/bundles/" + profile.Session,
                runtimeSessionId = profile.Session, profileSha256 = NativeBytes.Hash(profile.Source.Files["profile.dat"])
            }).ToArray(),
            resources = prefix + "surveyor/resources",
            sceneObs = prefix + "native-source/route/mapfile.obs",
            sceneGround = prefix + "native-source/route/mapfile.gnd",
            sceneTrack = prefix + "native-source/route/mapfile.trk",
            mapping = prefix + "source_scenery.json", assembly = prefix + "scenery_assembly.json", files = pins
        }));
        return ClassicRawRouteSceneWriter98.Seal(pair.Map, route.Key, stockSha, files, [EditorDescriptor98], cancellation);

        string Hash(string name) => NativeBytes.Hash(files[name]);
    }
}
