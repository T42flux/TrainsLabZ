using System.Text.Json;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;
using Carz = TrainzLab.Assets.ClassicSourceGroundTextures98.ClassicCarzAssetBinding98;
using CarzPortable = TrainzLab.Assets.ClassicSourceGroundTextures98.CarzPortable98;

namespace TrainzLab.Assets;

public sealed partial class SceneAssets
{
    internal LocalKuidAddons98 LocalAddons98 { get; init; } = LocalKuidAddons98.Empty;
    internal IReadOnlySet<string> CarriedSplineAliases98 { get; init; } = new HashSet<string>();
}

internal sealed class LocalKuidAddons98
{
    internal static readonly LocalKuidAddons98 Empty = new();
    internal int BuiltInMeshCount98 { get; set; } = int.MaxValue;
    internal readonly HashSet<SurveyorNativeKuid> ValidatedDisplayKeys98 = new();
    internal readonly Dictionary<SurveyorNativeKuid, SurveyorGlobalPalette97f10.Entry> Scenery = new();
    internal readonly Dictionary<SurveyorNativeKuid, Carz.Binding> Carz98 = new();
#if TRAINZLAB_SURVEYOR_90S1
    internal readonly Dictionary<SurveyorNativeKuid, SurveyorS1Resource> NightScenery98 = new();
    internal readonly Dictionary<SurveyorNativeKuid, TrainzLab.Engine.PlacedSceneryPfxCatalog27.Resource> Smoke98 = new();
    internal readonly Dictionary<SurveyorNativeKuid, TracksideWorldName98> SceneryNames98 = new();
    internal readonly Dictionary<int, (ClassicSceneryDetail98 Detail, ClassicSceneryDetail98.Part Part)> ClassicDetailMeshes98 = new();
    internal readonly Dictionary<int, PreparedVehicleBumpPart98> ClassicTracksideBump98 = new();
    // Claude, 2 Dec 2026: imported scenery SoundScripts by the sound catalogue's version-less KUID.
    internal readonly Dictionary<string, LocalScenerySound98> Sounds98 = new(StringComparer.Ordinal);
    internal readonly Dictionary<SurveyorNativeKuid, TrainzLab.Engine.InstalledSignals98.Entry> Trackside = new();
    internal int RosworthMeshOffset98 { get; set; }
    internal int ContextSceneryMeshOffset98 { get; set; }
    internal int? TrackObjectMeshOffset98 { get; set; }
    internal int? FreshSpeedboardMeshOffset98 { get; set; }
    internal int? FreshSignalMeshOffset98 { get; set; }
    internal int? FreshDecorationMeshOffset98 { get; set; }
    internal int? FixedTrackMarkMeshOffset98 { get; set; }
    internal readonly Dictionary<SurveyorNativeKuid, LocalRigidCompound98> RigidCompounds98 = new();
    internal readonly Dictionary<SurveyorNativeKuid, ClassicSceneryGroundOpening98> SceneryGroundOpenings98 = new();
    internal int? DriverCompoundMeshOffset98 { get; set; }
    internal int DriverCompoundMeshCount98 { get; set; }
    internal int? DriverIndustryMeshOffset98 { get; set; }
    internal int DriverIndustryMeshCount98 { get; set; }
#endif
    internal RosworthUkPointMotorResource98? UkPointMotor98 { get; set; }
    internal readonly Dictionary<SurveyorNativeKuid, BlankGroundTexture97f1> Ground = new();
    internal readonly Dictionary<SurveyorNativeKuid, string> GroundNames = new();
    internal readonly Dictionary<SurveyorNativeKuid, (string? Region, OpenTK.Mathematics.Vector3? Minimap)> ClassicGround98 = new();
    internal readonly Dictionary<SurveyorNativeKuid, LocalPreparedConsist98> Consists = new();
    internal readonly List<(string Source, string Message, string Detail)> Failures = [];
    internal readonly Dictionary<SurveyorNativeKuid, string[]> MissingSceneryTextures98 = new();
}

public static partial class AssetLoader
{
    private static LocalKuidAddons98 LoadLocalAddons98(string assets, string? stateDir,
        List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, Dictionary<string, SplineAssetInfo> splines, GroundData? ground)
    {
        var loaded = new LocalKuidAddons98();
        LoadStockRuntimeSplines98(assets, materials, meshes, textures, splines, loaded);
        if (stateDir is null)
        {
            LoadInstalledSurveyorScenery98(assets, loaded, materials, meshes, textures);
            LoadInstalledSurveyorPaint98(assets, loaded, materials, textures, ground);
            return loaded;
        }
        string userData = TrainzLab.Engine.PlayerDataLayout98.UserData(stateDir);
        string legacy = TrainzLab.Engine.PlayerDataLayout98.LocalAddons(stateDir);
        string legacyIndex = Path.Combine(legacy, "index.json");
        string localIndex = TrainzLab.Engine.PlayerDataLayout98.LocalIndex(stateDir);
        // Android publishes its staged packages before starting a new game host.
        if (!OperatingSystem.IsAndroid())
            AdmitLocalKuidInbox98(assets, userData, legacyIndex, localIndex, loaded, textures, ground);
        var seen = loaded.ValidatedDisplayKeys98;
        // Legacy rows keep their ordering and existing material/mesh IDs.
        ReadLocalStore98(assets, legacyIndex, legacy, loaded, seen, materials, meshes, textures, splines, ground);
        ReadLocalStore98(assets, localIndex, Path.Combine(userData, "local"), loaded, seen, materials, meshes, textures, splines, ground);
        LoadInstalledSurveyorScenery98(assets, loaded, materials, meshes, textures);
        LoadInstalledSurveyorPaint98(assets, loaded, materials, textures, ground);
        return loaded;
    }

    private static void ReadLocalStore98(string assets, string index, string root,
        LocalKuidAddons98 loaded, HashSet<SurveyorNativeKuid> seen,
        List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, Dictionary<string, SplineAssetInfo> splines, GroundData? ground)
    {
        if (!File.Exists(index)) return;
        try
        {
            TrainzLab.Engine.UserSessionRegistry93.NoLinks(index);
            using var store = JsonDocument.Parse(File.ReadAllBytes(index));
            if (store.RootElement.GetProperty("schema").GetString() != "trainzlab-local-addons/1")
                throw new InvalidDataException("Unknown local add-on store version.");
            var localRows = store.RootElement.GetProperty("assets");
            var carzLibraries = new Dictionary<SurveyorNativeKuid, Carz.Library>();
            foreach (var row in localRows.EnumerateArray())
            {
                string identity = "(invalid KUID)";
                try
                {
                    int user = row.GetProperty("user").GetInt32();
                    uint content = row.GetProperty("content").GetUInt32();
                    uint version = row.GetProperty("version").GetUInt32();
                    if (user is < -16777216 or > 16777215 || version > 127)
                        throw new InvalidDataException("KUID is outside native bounds.");
                    var key = new SurveyorNativeKuid(content, (unchecked((uint)user) & 0x1FFFFFF) | (version << 25));
                    identity = key.ToString();
                    if (seen.Contains(key) || key.IsNullResource97f11)
                        throw new InvalidDataException("Duplicate or null local add-on KUID.");
                    string folder = Path.Combine(root, "converted",
                        FormattableString.Invariant($"{user}-{content}-{version}"));
                    string? kind = row.TryGetProperty("kind", out var kindValue) ? kindValue.GetString() : null;
                    if (kind is "traincar" or ClassicSourceGroundTextures98.HtmlAsset.Kind or
                        ClassicSourceGroundTextures98.DriverCharacter.Kind or ClassicSourceGroundTextures98.DriverMesh.Kind or
                        ClassicSourceGroundTextures98.ModelLibrary98.Kind) continue;
                    if (kind == CarzPortable.Kind)
                    {
                        var dependencies = row.GetProperty("dependencies").EnumerateArray()
                            .Select(reference => PortableKey98(reference.GetString()));
                        var source = CarzPortable.ReadInstalled(PortablePath98(root, PortableOriginalFolder98(key)), folder,
                            key, PreparedLocalVehicleStore98.Text(row, "name"), dependencies);
                        if (!carzLibraries.TryGetValue(source.Provider, out var library))
                        {
                            var provider = localRows.EnumerateArray().SingleOrDefault(item =>
                                item.TryGetProperty("kind", out var providerKind) &&
                                providerKind.GetString() == ClassicSourceGroundTextures98.ModelLibrary98.Kind &&
                                ImportedContentKey98(item) == source.Provider);
                            if (provider.ValueKind == JsonValueKind.Undefined)
                                throw new InvalidDataException("Moving Carz is missing its exact installed library: " + source.Provider);
                            var original = ReadClassicLibraryMembers98(root, source.Provider,
                                PreparedLocalVehicleStore98.Text(provider, "name"),
                                provider.GetProperty("dependencies").EnumerateArray().Select(reference => reference.GetString()!),
                                CancellationToken.None);
                            library = new(original, source.Provider);
                            carzLibraries.Add(source.Provider, library);
                        }
                        loaded.Carz98.Add(key, CarzPortable.BindInstalled(source, library));
                    }
                    else if (kind == "consist")
                    {
                        var dependencies = row.GetProperty("dependencies").EnumerateArray()
                            .Select(reference => PortableKey98(reference.GetString()));
                        var consist = ReadLocalConsist98(PortablePath98(root, PortableOriginalFolder98(key)), folder, key,
                            PreparedLocalVehicleStore98.Text(row, "name"), dependencies);
                        loaded.Consists.Add(key, consist);
                    }
                    else LoadLocalAddonCore98(root, folder, key, materials, meshes, textures, splines, ground, loaded,
                        startup: false, assets, packagePreview: false);
                    seen.Add(key);
                }
                catch (Exception e) when (LocalAddonDataError98(e))
                {
                    string message = $"Local add-on {identity}: {e.Message}";
                    loaded.Failures.Add((identity, message, e.ToString()));
                    Console.Error.WriteLine(message);
                }
            }
        }
        catch (Exception e) when (LocalAddonDataError98(e))
        {
            string message = $"Local add-on index {Path.GetFileName(index)}: {e.Message}";
            loaded.Failures.Add((Path.GetFileName(index), message, e.ToString()));
            Console.Error.WriteLine($"Local add-on index {index}: {e.Message}");
        }
    }

    private static bool LocalAddonDataError98(Exception e) => e is IOException or UnauthorizedAccessException
        or JsonException or InvalidDataException or ArgumentException or InvalidOperationException
        or KeyNotFoundException or FormatException or OverflowException or NotSupportedException;

    private static void LoadLocalAddon98(string root, string folder, SurveyorNativeKuid key,
        List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, Dictionary<string, SplineAssetInfo> splines,
        GroundData? ground, LocalKuidAddons98 loaded, bool startup = false) =>
        LoadLocalAddonCore98(root, folder, key, materials, meshes, textures, splines, ground, loaded, startup,
            assets: null, packagePreview: false);

    private static void LoadLocalAddonCore98(string root, string folder, SurveyorNativeKuid key,
        List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, Dictionary<string, SplineAssetInfo> splines,
        GroundData? ground, LocalKuidAddons98 loaded, bool startup, string? assets, bool packagePreview)
    {
        string assetPath = Path.Combine(folder, "asset.json");
        TrainzLab.Engine.UserSessionRegistry93.NoLinks(assetPath);
        using var document = JsonDocument.Parse(File.ReadAllBytes(assetPath));
        var row = document.RootElement;
        string name = row.GetProperty("name").GetString() ?? key.ToString();
        string kind = row.GetProperty("kind").GetString() ?? "";
        string wire = FormattableString.Invariant($"{unchecked((int)key.PackedUser)}:{key.Content}");
        if (kind is not ("scenery" or "track" or "trackside" or "groundtexture" or "fixedtrack" or "mocrossing" or "turntable"))
            throw new InvalidDataException("Unknown converted add-on kind.");
        if (kind == "track" && splines.ContainsKey(wire) ||
            kind == "scenery" && SurveyorGlobalPalette97f10.TryGet(key, out _))
            throw new InvalidDataException("KUID is already present in installed content.");

        if (kind == "track" && TryLoadClassicBridgeAlias98(row, root, folder, assets, key, name, wire,
                meshes, splines, packagePreview))
            return;

        bool skipBridgeSunShadow = false;
        var materialRows = row.GetProperty("materials");
        var localMaterials = ParseMaterials(materialRows);
        var authoredLighting = ClassicSceneryLighting98.ReadRows(materialRows, localMaterials, kind);
        var authoredFinishes = ReadClassicMeshFinishes98(materialRows, localMaterials);
        bool tracksideLamp98 = kind == "trackside" && row.GetProperty("trackside").TryGetProperty("nightMode", out var lampMode) &&
            lampMode.ValueKind == JsonValueKind.String && lampMode.GetString() == "lamp";
        if (authoredFinishes.Count != 0 && !tracksideLamp98 &&
            kind is not ("scenery" or "track" or "fixedtrack" or "mocrossing" or "turntable"))
            throw new InvalidDataException("Classic mesh finishes require ordinary scenery or spline geometry.");
        bool sceneryTextureWrap = kind == "scenery";
        if (localMaterials.Count == 0 || localMaterials.Any(m =>
            !(sceneryTextureWrap ? LocalSceneryTexturePath98(m.Texture, out _) : LocalTexturePath98(m.Texture)) ||
            !float.IsFinite(m.BaseColor.X) || !float.IsFinite(m.BaseColor.Y) ||
            !float.IsFinite(m.BaseColor.Z) || !float.IsFinite(m.BaseColor.W)))
            throw new InvalidDataException("Invalid add-on material or texture path.");
        var missing = localMaterials.Where(m => !textures.ContainsKey(m.Texture!)).ToList();
        missing.AddRange(authoredFinishes.Where(finish => !textures.ContainsKey(finish.Value.Map))
            .Select(finish => new MaterialData
            {
                Id = finish.Key, Name = localMaterials[finish.Key].Name, Texture = finish.Value.Map
            }));
#if TRAINZLAB_SURVEYOR_90S1
        bool classicTracksideDetail = kind == "trackside" && row.TryGetProperty("classicMeshDetail", out _);
        var normalMaps = PreparedVehicleMaterials98.NormalMaps(materialRows).ToArray();
        if (normalMaps.Length != 0)
        {
            if (!classicTracksideDetail || normalMaps.Any(map => !LocalTexturePath98(map.Texture)))
                throw new InvalidDataException("Classic Track Object normal maps require a passive detail owner and valid texture paths.");
            missing.AddRange(normalMaps.Where(map => !textures.ContainsKey(map.Texture!)));
        }
        LocalTrackSignal98? localSignal = null;
        bool localJunction = false;
        ClassicSourceGroundTextures98.RawTrackside.BoundJunctionAttachment? junctionAttachment = null;
#endif
        bool ambientTrackside = false;
        if (kind == "trackside")
        {
            var trackside = row.GetProperty("trackside");
            if (trackside.TryGetProperty("ambientOnly", out var light) || trackside.TryGetProperty("unlit", out light))
            {
                if (light.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    throw new InvalidDataException("A local Track Object needs a Boolean ambient-only lighting value.");
                ambientTrackside = light.GetBoolean();
            }
#if TRAINZLAB_SURVEYOR_90S1
            localJunction = trackside.TryGetProperty("junctionPartsPerMode", out _);
            if (localJunction)
                junctionAttachment = RequireLocalJunctionSource98(row, trackside, root, key, name, packagePreview);
            if (trackside.TryGetProperty("signal", out var definition))
            {
                localSignal = ReadLocalTrackSignal98(definition, root, trackside.TryGetProperty("bufferSpeedMps", out _));
                missing.AddRange(localSignal.Lamps.Where(lamp => !textures.ContainsKey(lamp.Texture))
                    .Select(lamp => new MaterialData { Id = lamp.Index, Name = name, Texture = lamp.Texture }));
            }
#endif
        }
        SourceChunkyTrackProfile? chunky = null;
        if (kind == "track" && row.GetProperty("spline").TryGetProperty("chunkyTrack", out var chunkyRow))
        {
            chunky = ClassicSourceGroundTextures98.ReadPackagedChunky98(
                PortablePath98(root, PortableOriginalFolder98(key)), key, chunkyRow, materialRows, localMaterials, materials.Count);
            if (chunky.BallastNormal98 is { } normal)
            {
                if (!LocalTexturePath98(normal)) throw new InvalidDataException("Invalid Classic ChunkyTrack normal map path.");
                if (!textures.ContainsKey(normal))
                    missing.Add(new MaterialData { Id = chunky.BallastMaterialId - materials.Count, Name = name, Texture = normal });
            }
        }
        foreach (string path in missing.Select(m => m.Texture!).Distinct(StringComparer.Ordinal))
            TrainzLab.Engine.UserSessionRegistry93.NoLinks(Path.Combine(root, path["addons/".Length..]));
        var whiteFallback = new HashSet<string>(StringComparer.Ordinal);
        if (kind == "scenery" && !startup && !packagePreview)
        {
            // Installed ordinary scenery may lose a diffuse image between launches.
            // A finish or a package still being validated requires all its members.
            var strict = authoredFinishes.Values.Select(finish => finish.Map).Concat(
                localMaterials.Where(material => authoredFinishes.ContainsKey(material.Id))
                    .Select(material => material.Texture!)).ToHashSet(StringComparer.Ordinal);
            foreach (string path in missing.Select(material => material.Texture!).Distinct(StringComparer.Ordinal))
                if (!strict.Contains(path) && AbsentSceneryTexture98(Path.Combine(root, path["addons/".Length..])))
                    whiteFallback.Add(path);
            missing.RemoveAll(material => whiteFallback.Contains(material.Texture!));
        }
        // Keep the content-addressed renderer key stable across storage layouts.
        var localImages = LoadTextures(root, missing, "addons/");
        if (missing.Any(material => !localImages.ContainsKey(material.Texture!)))
            throw new InvalidDataException("An add-on texture could not be decoded.");
        foreach (var (path, image) in localImages)
        {
            if (!string.Equals(Path.GetFileNameWithoutExtension(path), image.SourcePngSha256922, StringComparison.Ordinal))
                throw new InvalidDataException("Converted texture hash does not match its package identity: " + path);
            if (sceneryTextureWrap && LocalSceneryTexturePath98(path, out string? tile))
                image.ClassicSceneryTile98 = tile;
        }
        if (kind == "groundtexture")
        {
            if (localMaterials.Count != 1)
                throw new InvalidDataException("Ground texture must have one material.");
            string texture = localMaterials[0].Texture!;
            var image = textures.TryGetValue(texture, out var existing) ? existing : localImages[texture];
            if (image.Width is < 1 or > 4096 || image.Height is < 1 or > 4096)
                throw new InvalidDataException("Ground texture exceeds the portable package size limit.");
            if (!startup && (ground is null || ground.Palette.Count == 0))
                throw new InvalidDataException("The route has no ground palette.");
            if (row.TryGetProperty("classicGround", out var authoredGround))
            {
                if (authoredGround.ValueKind != JsonValueKind.Object)
                    throw new InvalidDataException("Invalid prepared Classic ground metadata.");
                string? region = null;
                OpenTK.Mathematics.Vector3? minimap = null;
                foreach (var field in authoredGround.EnumerateObject())
                {
                    switch (field.Name)
                    {
                        case "region" when region is null && field.Value.ValueKind == JsonValueKind.String:
                            region = field.Value.GetString();
                            ClassicSourceGroundTextures98.RequireLegacyGroundRegion98(region);
                            break;
                        case "minimapRgb" when minimap is null && field.Value.ValueKind == JsonValueKind.Array &&
                            field.Value.GetArrayLength() == 3:
                            float[] channels = field.Value.EnumerateArray().Select(value =>
                                value.ValueKind == JsonValueKind.Number && value.TryGetSingle(out float channel) ? channel : float.NaN).ToArray();
                            ClassicSourceGroundTextures98.RequireLegacyGroundRgb98(channels);
                            minimap = new OpenTK.Mathematics.Vector3(channels[0], channels[1], channels[2]) / 255f;
                            break;
                        default:
                            throw new InvalidDataException("Invalid prepared Classic ground field: " + field.Name);
                    }
                }
                loaded.ClassicGround98.Add(key, (region, minimap));
            }
            loaded.Ground.Add(key, new(key.ToString(), texture, materials.Count, key.Content, key.PackedUser));
            loaded.GroundNames.Add(key, name);
        }
        else
        {
            TrainzLab.Engine.UserSessionRegistry93.NoLinks(Path.Combine(folder, "meshes.bin"));
            var (localMeshes, _) = LoadCatalogMeshes(folder, "meshes.bin");
            if (localMeshes.Count == 0 || localMeshes.Any(m => (uint)m.MaterialId >= (uint)localMaterials.Count ||
                m.Vertices.Any(v => !float.IsFinite(v))))
                throw new InvalidDataException("Invalid add-on mesh payload.");
#if TRAINZLAB_SURVEYOR_90S1
            HashSet<int>? nightScenery = null;
            Dictionary<int, ClassicSceneryBone98>? sceneryRigs = null;
#endif
            if (kind == "scenery")
            {
                float rotation = row.GetProperty("rotationRadians").GetSingle();
                if (!float.IsFinite(rotation) || rotation < 0)
                    throw new InvalidDataException("Invalid scenery rotation step.");
#if TRAINZLAB_SURVEYOR_90S1
                // Claude, 2 Dec 2026: validate imported night parts and SoundScripts before any shared state changes.
                nightScenery = LocalNightParts98(row, localMeshes.Count);
                sceneryRigs = ReadLocalSceneryAnimation98(row, root, key, localMeshes.Count, nightScenery);
                ReadLocalScenerySound98(row, root, key);
                var smoke = ClassicSourceGroundTextures98.RawScenerySmoke98.ReadInstalled(row, key);
                var sceneryName = ClassicSceneryActorNames98.ReadPortable(row);
                var opening = ClassicSceneryGroundOpening98.ReadInstalled(row,
                    PortablePath98(root, PortableOriginalFolder98(key)), key);
                var detail = row.TryGetProperty("classicMeshDetail", out var meshDetail)
                    ? ClassicSceneryDetail98.Read(meshDetail, localMeshes, nightScenery) : null;
                if (detail is not null && detail.Parts.Any(part => part.NameMount) != (sceneryName is not null))
                    throw new InvalidDataException("Classic scenery detail needs the matching mounted name effect.");
#endif
                loaded.Scenery.Add(key, new(key, name, BitConverter.SingleToUInt32Bits(rotation),
                    Enumerable.Range(meshes.Count, localMeshes.Count).ToArray()));
#if TRAINZLAB_SURVEYOR_90S1
                if (smoke is not null) loaded.Smoke98.Add(key, smoke);
                if (sceneryName is not null) loaded.SceneryNames98.Add(key, sceneryName);
                if (opening is not null) loaded.SceneryGroundOpenings98.Add(key, opening);
                if (detail is not null)
                    for (int index = 0; index < detail.Parts.Length; index++)
                        loaded.ClassicDetailMeshes98.Add(meshes.Count + index, (detail, detail.Parts[index]));
#endif
            }
#if TRAINZLAB_SURVEYOR_90S1
            else if (kind == "trackside")
            {
                var trackside = row.GetProperty("trackside");
                var entry = ReadLocalTrackside98(trackside, key, root, name,
                    meshes.Count, localMeshes.Count, localSignal, junctionAttachment);
                if (classicTracksideDetail)
                {
                    if (localSignal is not null || localJunction || trackside.TryGetProperty("speedMps", out _) ||
                        row.TryGetProperty("nightMeshes", out _) || row.TryGetProperty("nightMode", out _))
                        throw new InvalidDataException("Classic Track Object detail needs a passive day owner.");
                    var detail = ClassicSceneryDetail98.Read(row.GetProperty("classicMeshDetail"), localMeshes, null);
                    var parts = row.TryGetProperty("classicBumpParts", out var partRows)
                        ? partRows.EnumerateArray().ToArray() : Array.Empty<JsonElement>();
                    if (row.TryGetProperty("bumpTangentsSha256", out _))
                        TrainzLab.Engine.UserSessionRegistry93.NoLinks(Path.Combine(folder, "bump_tangents.bin"));
                    var bump = PreparedVehicleMaterials98.ReadBumpParts98(folder, row, parts, localMeshes,
                        meshes.Count, textures, localImages);
                    if (bump.Length != localMeshes.Count(mesh => materialRows[mesh.MaterialId].TryGetProperty("normalTexture", out _)) ||
                        bump.Any(part => !ClassicSceneryLighting98.ValidColor(part.Ambient) ||
                            !ClassicSceneryLighting98.ValidColor(part.Diffuse) || !ClassicSceneryLighting98.ValidColor(part.Specular) ||
                            !ClassicSceneryLighting98.ValidColor(part.Emissive)))
                        throw new InvalidDataException("Classic Track Object normal materials need valid terms and their own tangent streams.");
                    for (int index = 0; index < detail.Parts.Length; index++)
                        loaded.ClassicDetailMeshes98.Add(meshes.Count + index, (detail, detail.Parts[index]));
                    foreach (var part in bump)
                        loaded.ClassicTracksideBump98.Add(part.MeshId, part);
                }
                else if (row.TryGetProperty("classicBumpParts", out _) || row.TryGetProperty("bumpTangentsSha256", out _))
                    throw new InvalidDataException("Classic Track Object bump data requires an authored detail owner.");
                loaded.Trackside.Add(key, entry);
            }
            else if (kind is "fixedtrack" or "mocrossing" or "turntable")
            {
                var compound = ReadLocalRigidCompound98(row, root, key, kind, name, meshes.Count, localMeshes);
                loaded.RigidCompounds98.Add(key, compound);
                ambientTrackside = compound.Rotary?.AmbientOnly ?? false;
            }
#else
            else if (kind is "fixedtrack" or "mocrossing" or "turntable")
                throw new NotSupportedException("Classic attached track requires native compound authoring.");
#endif
            else
            {
                var spline = row.GetProperty("spline");
                var bridge = spline.TryGetProperty("bridge", out _)
                    ? ReadLocalBridge98(spline, root, key, name) : null;
                var info = ReadLocalSpline98(spline, wire, name, meshes.Count, localMeshes.Count, bridge, chunky);
                info.RoadTraffic98 = ReadLocalRoadTraffic98(spline, root, key, bridge);
                if (spline.TryGetProperty("distanceLod", out var lod))
                {
                    if (bridge is not null || chunky is not null || authoredFinishes.Count != 0 ||
                        authoredLighting.Count != 0 && info.Class != "rail")
                        throw new InvalidDataException("Local distance LOD requires supported track materials and roles.");
                    info.LocalDistanceLod98 = ReadLocalDistanceLod98(root, key, info, lod, meshes.Count, localMeshes,
                        localMaterials, authoredLighting);
                }
                if (spline.TryGetProperty("legacyRigidRoad", out var rigidRoad))
                    CheckLocalRigidSpline98(PortablePath98(root, PortableOriginalFolder98(key)), key, info, rigidRoad, "road");
                if (spline.TryGetProperty("legacyRigidOther", out var rigidOther))
                    CheckLocalRigidSpline98(PortablePath98(root, PortableOriginalFolder98(key)), key, info, rigidOther, "other");
                if (info.Class == "road" && !info.RigidLegacyRoad98 && info.Roles.Count == 1)
                    info.FitLegacyBentRoadBody98 = MatchesLegacyBentRoadSource98(
                        PortablePath98(root, PortableOriginalFolder98(key)), key, info);
                if (info.Class == "road" && info.InvisibleInDriver98 && !info.FitLegacyBentRoadBody98)
                    throw new InvalidDataException("Prepared invisible road disagrees with its original spline source.");
                splines.Add(wire, info);
                skipBridgeSunShadow = bridge?.CastsShadows == false;
            }
            foreach (var mesh in localMeshes)
            {
                meshes.Add(new MeshData
                {
                    Name = mesh.Name, MaterialId = materials.Count + mesh.MaterialId,
                    Vertices = mesh.Vertices, Indices = mesh.Indices,
                    AabbMin = mesh.AabbMin, AabbMax = mesh.AabbMax
                });
            }
#if TRAINZLAB_SURVEYOR_90S1
            if (kind == "scenery")
            {
                BindLocalAnimatedScenery98(nightScenery, sceneryRigs, key, loaded, meshes);
                BindLocalScenerySound98(row, root, key, loaded);
            }
            if (localJunction)
                BindLocalScenerySound98(row, root, key, loaded, "mojunction");
#endif
        }
        foreach (var material in localMaterials)
        {
            bool white = whiteFallback.Contains(material.Texture!);
            materials.Add(new MaterialData
            {
                Id = materials.Count, Name = material.Name, Texture = white ? null : material.Texture,
                BaseColor = white ? new(1, 1, 1, material.BaseColor.W) : material.BaseColor, DoubleSided = material.DoubleSided,
                UnlitAlphaSurface98 = material.UnlitAlphaSurface98,
                AmbientOnly98 = ambientTrackside,
                SuppressSunShadow98 = skipBridgeSunShadow,
                ClassicLighting98 = chunky is { BumpBallast98: true } && chunky.RailMaterialId == materials.Count
                    ? new ClassicSceneryLighting98(OpenTK.Mathematics.Vector3.One, new(.3f), OpenTK.Mathematics.Vector3.Zero, 32)
                    : !white && authoredLighting.TryGetValue(material.Id, out var lighting) ? lighting : null,
                GeneratedBallastNormal98 = chunky is { } profile && profile.BallastMaterialId == materials.Count
                    ? profile.BallastNormal98 : null,
                GeneratedBumpRail98 = chunky is { BumpBallast98: true } && chunky.RailMaterialId == materials.Count,
                InstalledSceneryFinish98 = authoredFinishes.TryGetValue(material.Id, out var finish)
                    ? finish.Bind(localImages.TryGetValue(finish.Map, out var environmentImage) ? environmentImage : textures[finish.Map])
                    : null
            });
        }
        foreach (var (path, image) in localImages) textures.Add(path, image);
        if (whiteFallback.Count > 0)
        {
            string[] paths = whiteFallback.Order(StringComparer.Ordinal).ToArray();
            loaded.MissingSceneryTextures98.Add(key, paths);
            foreach (var path in paths)
                Console.Error.WriteLine($"Local scenery {key} is missing {path}; drawing its material white.");
        }
    }

    private static bool AbsentSceneryTexture98(string path)
    {
        try { _ = File.GetAttributes(path); }
        catch (FileNotFoundException) { return true; }
        catch (DirectoryNotFoundException) { return true; }
        return false;
    }

    private static bool LocalTexturePath98(string? path) => LocalTexturePath98(path, false, out _);

    private static bool LocalSceneryTexturePath98(string? path, out string? tile) =>
        LocalTexturePath98(path, true, out tile);

    private static bool LocalTexturePath98(string? path, bool allowSceneryWrap, out string? tile)
    {
        const string prefix = "addons/textures/";
        const string suffix = ".png";
        tile = null;
        if (path is null || path.Length < prefix.Length + 64 + suffix.Length ||
            !path.StartsWith(prefix, StringComparison.Ordinal) || !path.EndsWith(suffix, StringComparison.Ordinal))
            return false;
        var member = path.AsSpan(prefix.Length, path.Length - prefix.Length - suffix.Length);
        if (allowSceneryWrap && member.Length != 64)
        {
            int split = member.IndexOf('/');
            if (split is not (1 or 4) || member.Length != split + 1 + 64) return false;
            tile = member[..split].ToString();
            if (tile is not ("none" or "s" or "t")) return false;
            member = member[(split + 1)..];
        }
        return member.Length == 64 && member.IndexOfAnyExcept("0123456789abcdef".AsSpan()) < 0;
    }

    private static bool MatchesLegacyBentRoadSource98(string original, SurveyorNativeKuid key, SplineAssetInfo asset)
    {
        string config = File.Exists(Path.Combine(original, "config.chump")) ? "config.chump" : "config.txt";
        string path = Path.Combine(original, config);
        if (!File.Exists(path)) return false;
        TrainzLab.Engine.UserSessionRegistry93.NoLinks(path);
        try
        {
            using var stream = File.OpenRead(path);
            byte[] bytes = ClassicSourceGroundTextures98.ReadBounded(stream, 1024 * 1024, CancellationToken.None);
            var owner = ClassicSourceGroundTextures98.RawSpline.ReadOwner(config, bytes, key);
            if (!owner.FitLegacyBentRoadBody || asset.Username != owner.Name || asset.SourceType != owner.Type ||
                asset.SegmentLengthM != owner.Length || asset.GroundedOffsetM != owner.Grounded ||
                asset.Upright != owner.Upright || asset.InvisibleInDriver98 != owner.Invisible)
                return false;
            var members = OriginalMembers(original).Distinct(StringComparer.OrdinalIgnoreCase)
                .ToDictionary(member => member, _ => Array.Empty<byte>(), StringComparer.OrdinalIgnoreCase);
            string body = ClassicStaticIm98.ResolveMember(members, owner.Body, "road spline");
            return asset.Meshes.All(piece => string.Equals(piece.File, body, StringComparison.OrdinalIgnoreCase));
        }
        catch (InvalidDataException)
        {
            // Previously prepared geometry can use a source form outside current raw admission.
            return false;
        }
    }

    private static void CheckLocalRigidSpline98(string original, SurveyorNativeKuid key, SplineAssetInfo asset,
        JsonElement source, string expectedClass)
    {
        string configName = source.GetProperty("config").GetString()!;
        if (configName.ToLowerInvariant() is not ("config.chump" or "config.txt"))
            throw new InvalidDataException("Invalid original config for a prepared Classic rigid spline.");
        string path = Path.Combine(original, configName);
        TrainzLab.Engine.UserSessionRegistry93.NoLinks(path);
        using var stream = File.OpenRead(path);
        byte[] bytes = ClassicSourceGroundTextures98.ReadBounded(stream, 1024 * 1024, CancellationToken.None);
        if (!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))
            .Equals(source.GetProperty("configSha256").GetString(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Classic rigid spline source config SHA-256 mismatch.");
        var owner = ClassicSourceGroundTextures98.RawSpline.ReadOwner(configName, bytes, key);
        if (!owner.RigidLegacy || asset.Class != expectedClass || asset.Class != owner.Class ||
            asset.SegmentLengthM != owner.Length || !asset.SourceType.Equals(owner.Type, StringComparison.OrdinalIgnoreCase) ||
            asset.GroundedOffsetM != owner.Grounded || asset.Upright != owner.Upright)
            throw new InvalidDataException("Prepared Classic rigid spline disagrees with its authored config.");
        var files = OriginalMembers(original).Distinct(StringComparer.OrdinalIgnoreCase)
            .ToDictionary(member => member, _ => Array.Empty<byte>(), StringComparer.OrdinalIgnoreCase);
        var roles = new (string Role, string? File)[]
        {
            ("body", owner.Body), ("initiator", owner.Initiator), ("terminator", owner.Terminator),
        };
        if (asset.Roles.Count != roles.Count(role => role.File is not null))
            throw new InvalidDataException("Prepared Classic rigid spline disagrees with its authored roles.");
        foreach (var (role, file) in roles)
        {
            if (file is null) continue;
            string member = ClassicStaticIm98.ResolveMember(files, file, "rigid spline");
            if (!asset.Roles.TryGetValue(role, out var parts) || parts.Count == 0 ||
                parts.Any(piece => !string.Equals(piece.File, member, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Prepared Classic rigid spline disagrees with its authored role " + role + ".");
        }
    }

    private static ExternalSplineLodAsset98 ReadLocalDistanceLod98(string root, SurveyorNativeKuid key,
        SplineAssetInfo asset, JsonElement receipt, int offset, IReadOnlyList<MeshData> meshes,
        IReadOnlyList<MaterialData> materials, IReadOnlyDictionary<int, ClassicSceneryLighting98> lighting)
    {
        string original = PortablePath98(root, PortableOriginalFolder98(key));
        string config = receipt.GetProperty("config").GetString() ?? "";
        if (config is not ("config.chump" or "config.txt"))
            throw new InvalidDataException("Local distance LOD needs its original config.");
        string configPath = Path.Combine(original, config);
        TrainzLab.Engine.UserSessionRegistry93.NoLinks(configPath);
        using var input = File.OpenRead(configPath);
        byte[] bytes = ClassicSourceGroundTextures98.ReadBounded(input, 1024 * 1024, CancellationToken.None);
        if (!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).Equals(
            receipt.GetProperty("configSha256").GetString(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Local distance LOD config changed after preparation.");
        var source = ClassicSourceGroundTextures98.RawSpline.ReadOwnerWithDistanceLod98(config, bytes, key, out var lod);
        if (lod is null || source.Class != asset.Class || source.Name != asset.Username ||
            source.Length != asset.SegmentLengthM || source.Type != asset.SourceType ||
            source.Grounded != asset.GroundedOffsetM || source.Upright != asset.Upright ||
            source.Silent != asset.Silent || source.VisibleOnMinimap != asset.VisibleOnMinimap98 ||
            asset.InvisibleInDriver98 || asset.RigidLegacyOther98 || asset.RigidLegacyRoad98 ||
            lod.References.Count != asset.Roles.Count ||
            lighting.Count != 0 && (source.Unlit || source.River))
            throw new InvalidDataException("Local distance LOD differs from its authored track config.");
        var members = OriginalMembers(original).Distinct(StringComparer.OrdinalIgnoreCase)
            .ToDictionary(name => name, _ => Array.Empty<byte>(), StringComparer.OrdinalIgnoreCase);
        var leaves = new Dictionary<string, ExternalSplineLodMesh98>(StringComparer.Ordinal);
        foreach (var (slot, file) in lod.References)
        {
            string member = ClassicStaticIm98.ResolveMember(members,
                ClassicSourceGroundTextures98.ResolveRelative(file, ""), "distance LOD track");
            if (!asset.Roles.TryGetValue(lod.Role(slot), out var pieces) || pieces.Count == 0 ||
                pieces.Any(piece => !member.Equals(piece.File, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Local distance LOD mesh differs from its authored slot.");
            string path = PortablePath98(original, member);
            TrainzLab.Engine.UserSessionRegistry93.NoLinks(path);
            string digest = TrainzLab.Engine.UserSessionSourceCoordinator93.HashFile(path, 64 * 1024 * 1024);
            var parts = pieces.Select(piece => new ExternalSplineLodPart98(
                piece.MeshId - offset, member, piece.LengthM, null)).ToArray();
            leaves.Add(slot, new(key.ToString(), key.ToString(), digest, default, parts, null));
        }
        var files = materials.Select(material => material.Texture).OfType<string>().Distinct(StringComparer.Ordinal)
            .ToDictionary(texture => texture, texture => PortablePath98(root, texture["addons/".Length..]), StringComparer.Ordinal);
        return new(asset.Kuid, key.ToString(), asset.Username, lod.Period, null, lod.Tree,
            leaves, meshes, materials, new Dictionary<int, ExternalSplineLodBump98>(), files)
        {
            SourceTrack = lod.SourceTrack, IsLocalDistanceLod98 = true, LegacyUnitDistance98 = lod.LegacyUnitDistance,
            LocalLighting98 = lighting.Count == 0 ? null : lighting,
        };
    }

    private static SplineAssetInfo ReadLocalSpline98(JsonElement row, string wire, string name, int offset, int count,
        LocalBridgeDefinition98? bridge = null, SourceChunkyTrackProfile? chunky = null)
    {
        string clazz = row.GetProperty("class").GetString() ?? "";
        float length = row.GetProperty("length").GetSingle();
        if (clazz is not ("rail" or "road" or "fence" or "wire" or "trees" or "other" or "bridge") ||
            (clazz == "bridge") != (bridge is not null) ||
            chunky is not null && (clazz != "rail" || length != chunky.Period) ||
            !float.IsFinite(length) || length <= 0)
            throw new InvalidDataException("Invalid legacy spline class or source segment length.");
        var meshes = new List<SplineAssetMeshInfo>();
        var roles = new Dictionary<string, List<SplineAssetMeshInfo>>(StringComparer.Ordinal);
        var ids = new HashSet<int>();
        bool distanceLod = row.TryGetProperty("distanceLod", out _);
        foreach (var role in row.GetProperty("roles").EnumerateObject())
        {
            if (role.Name is not ("body" or "initiator" or "divider" or "terminator") &&
                (!distanceLod || !role.Name.StartsWith("lod/", StringComparison.Ordinal)))
                throw new InvalidDataException("Unknown legacy spline mesh role.");
            var pieces = new List<SplineAssetMeshInfo>();
            foreach (var piece in role.Value.EnumerateArray())
            {
                int id = piece.GetProperty("id").GetInt32();
                float meshLength = piece.GetProperty("length").GetSingle();
                if ((uint)id >= (uint)count || !ids.Add(id) || !float.IsFinite(meshLength) || meshLength < 0)
                    throw new InvalidDataException("Invalid legacy spline mesh reference.");
                pieces.Add(new() { MeshId = offset + id, LengthM = meshLength, File = piece.GetProperty("file").GetString()! });
            }
            roles.Add(role.Name, pieces);
            if (!distanceLod || role.Name == "body") meshes.AddRange(pieces);
        }
        if (ids.Count != count || !roles.TryGetValue("body", out var body) || body.Count == 0)
            throw new InvalidDataException("Legacy spline is missing its authored body mesh.");
        if (chunky is not null && roles.Count != 1)
            throw new InvalidDataException("Classic ChunkyTrack can carry only its authored preview body.");
        var groundedValue = row.GetProperty("grounded");
        float? grounded = groundedValue.ValueKind == JsonValueKind.Null ? null : groundedValue.GetSingle();
        if (grounded is { } value && !float.IsFinite(value))
            throw new InvalidDataException("Legacy spline has a nonfinite grounded offset.");
        // Original 0x5b9e80 passes binary32 +0 to 0x871a80 for an absent
        // grounded tag. Preserve that default for earlier converted roads too.
        if (clazz == "road") grounded ??= 0f;
        bool? visibleOnMinimap = bridge?.VisibleOnMinimap;
        if (row.TryGetProperty("visibleOnMinimap", out var visibility))
        {
            if (visibility.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new InvalidDataException("Invalid prepared spline minimap visibility.");
            bool preparedVisibility = visibility.GetBoolean();
            if (visibleOnMinimap is bool authoredVisibility && authoredVisibility != preparedVisibility)
                throw new InvalidDataException("Prepared Classic bridge minimap visibility differs from its original config.");
            if (preparedVisibility && clazz != "rail" && visibleOnMinimap != true)
                throw new InvalidDataException("Visible nonrail splines require their own minimap renderer.");
            visibleOnMinimap = preparedVisibility;
        }
        bool invisible = row.TryGetProperty("invisibleInDriver", out var visibilityInDriver) &&
            visibilityInDriver.GetBoolean();
        if (invisible && (clazz is not ("rail" or "road") || chunky is not null || roles.Count != 1 ||
            clazz == "road" && (bridge is not null || row.TryGetProperty("legacyRigidRoad", out _))))
            throw new InvalidDataException("Invalid prepared invisible spline roles.");
        return new()
        {
            UsesImportedSplineRoles98 = bridge is null,
            RigidLegacyRoad98 = row.TryGetProperty("legacyRigidRoad", out _),
            RigidLegacyOther98 = row.TryGetProperty("legacyRigidOther", out _),
            VisibleOnMinimap98 = visibleOnMinimap,
            InvisibleInDriver98 = invisible,
            Kuid = wire, Class = clazz, Username = name, Spline = bridge is null, SegmentLengthM = length, Meshes = meshes,
            Roles = roles, ChunkyTrack = chunky, SourceType = row.GetProperty("type").GetString() ?? "",
            Upright = row.GetProperty("upright").GetInt32(), Silent = row.GetProperty("silent").GetBoolean(),
            IsTrack97f11 = bridge is null ? clazz == "rail" : bridge.IsTrack, GroundedOffsetM = grounded,
            IsRoadSnap98 = bridge?.IsRoad, IsTunnelSnap98 = bridge?.IsTunnel == true,
            LocalBridge98 = bridge,
            BridgeLaneDirections98 = bridge is null ? [] : ReadBridgeLaneDirections98(row.GetProperty("bridge")),
        };
    }
}
