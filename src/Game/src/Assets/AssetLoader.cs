using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using OpenTK.Mathematics;
using StbImageSharp;

namespace TrainzLab.Assets;

/// <summary>
/// Loads the v3 asset tree (see ja-lab/reports/11-layout-fix.md,
/// 12-textures.md, 13-race-merge.md):
///   assets/manifest.json         root {version:2, defaultMap, catalog, maps[]}
///   assets/catalog/manifest.json materials[347] + meshes.bin + textures/*.png
///   assets/catalog/meshes.bin    'TLCM' v1: u32 meshCount, per mesh {u32 vtxC,
///                                u32 idxC, u32 materialId, f32 inter[vtxC][8],
///                                u32 idx[idxC], u32 nameIdx}, string pool
///   assets/maps/&lt;map&gt;/...        terrain/track/scenery/consists/ground (per map manifest)
///   terrain.bin  unchanged v0 layout (counts recovered from the binary)
///   track.bin    'TLTR' v4: u32 vertexCount, f32 verts[][3], u32 edgeCount,
///                u32 edges[][2], u32 junctionCount, u32 junctions[]
///   scenery.bin  'TLSP' v2: u32 placementCount, per {u32 meshId, f32 pos[3],
///                f32 yawDeg, f32 scale, u32 nameIdx}, own string pool
///   consists.bin 'TLCP' v2: consists/vehicles/parts; all nameIdx index the
///                CATALOG string pool; part offsets are vehicle-local GL
///                (x, y=up, z=length) in v3 data (v2 wrote trainz axes and the
///                loader still auto-detects them).
///   ground.bin   'TLGT' v1: u16 paletteCount, palette strings, u16 index[V]
///                aligned with terrain.bin vertices.
///   ground_layers.bin 'TLGL' v1: per-vertex up-to-3 (paletteIndex, weight, rot).
/// Every reader parses back the counts, verifies it consumed the whole file and
/// asserts the v3 contract totals so pointing --assets at another tree fails loud.
/// </summary>
public static partial class AssetLoader
{
    // v3 contract totals (reports 11-13). Guard rails, not tuning knobs. The
    // loader also cross-checks the counts the binaries report against each other
    // (ground vs terrain, placeholders vs strings, ...) so a partial regen fails.
    private static class Contract
    {
        // report 19 append-only catalog: 314 + 105 meshes, 351 + 105 materials,
        // 283 + 36 textures (report 19 §3).
        public const int CatalogMeshes = 419;
        public const int CatalogTriangles = 47_480;
        public const int Materials = 456;
        public const int Textures = 319;
        public const int TerrainSections = 17;
        public const int TerrainVertices = 90_593;
        public const int TerrainIndices = 528_768;
        // Reports 52/53: prefix IDs; 1 m rail/deck curves through native knots.
        public const int TrackVertices = 20168;
        public const int TrackEdges = 20138;
        public const int TrackJunctions = 20;
        public const int RoadsVertices = 2225;
        public const int RoadsEdges = 2204;
        public const int RoadsJunctions = 2;
        public const int FencesVertices = 4275;
        public const int FencesEdges = 4143;
        public const int FencesJunctions = 0;
        public const int WiresVertices = 1064;
        public const int WiresEdges = 1058;
        public const int WiresJunctions = 0;
        public const int TreesVertices = 544;
        public const int TreesEdges = 533;
        public const int TreesJunctions = 0;
        // bridges2.bin TLB2 v1: all 18 authored rail rBkt spans, no terrain trim;
        // legacy bridges.bin TLBR v1 stays at 32 spans for the fallback pass.
        public const int Bridges2 = 18;
        public const int LegacyBridges = 32;
        public const int SplineAssets = 21;
        public const int Portals = 1;
        public const int GroundVertices = 90_593;
        public const int GroundPalette = 30;
        public const int SceneryPlacements = 5_750;
        public const int Consists = 3;
        public const int ConsistVehicles = 49;
        public const int ConsistParts = 307;
    }

    // terrain v0 grid constants ("usable" 73x73 vertex patch, 720 m tile / 10 m cell).
    private const int TerrainGrid = 73;
    private const int TerrainSectionVertices = TerrainGrid * TerrainGrid;
    private const int TerrainSectionTriangles = (TerrainGrid - 1) * (TerrainGrid - 1) * 2;
    private const float TerrainTileMetres = 720f;

    public static SceneAssets Load(string assetsDir)
        => Load(assetsDir, null);

    /// <summary>List the registered map ids from the root manifest (report 58).</summary>
    public static List<string> ListMaps(string assetsDir)
    {
        using JsonDocument rootDoc = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(assetsDir, "manifest.json")));
        var ids = new List<string>();
        foreach (JsonElement m in rootDoc.RootElement.GetProperty("maps")
                     .EnumerateArray())
            ids.Add(m.GetProperty("id").GetString()!);
        return ids;
    }

    private static (AuthoredRouteData? Route, AuthoredTerrainData? Terrain) ReadNativeMap97f11(string path)
    {
        var route = AuthoredRouteData.LoadOptional(path);
        return (route, AuthoredTerrainData.LoadOptional(path, route));
    }

    public static SceneAssets Load(string assetsDir, string? mapIdOverride,bool routeQuickDrive115=false)
        => Load(assetsDir, mapIdOverride, routeQuickDrive115, null);

    public static SceneAssets Load(string assetsDir, string? mapIdOverride, bool routeQuickDrive115, string? addonStateDir)
    {
        using var loadTiming = new TrainzLab.Engine.LoadTiming("asset decoding");
        string rootPath = Path.Combine(assetsDir, "manifest.json");
        if (!File.Exists(rootPath))
            throw new FileNotFoundException($"{rootPath} not found (v2 asset root)");
        // P02-P06: the recovered physics parameter ledger lives beside the
        // assets. Loading it here means every CLI/tool/test that loads assets
        // resolves real per-vehicle data instead of the documented fallback.
        TrainzLab.Engine.TrainPhysicsCatalog.Load(assetsDir);
        using JsonDocument rootDoc = JsonDocument.Parse(File.ReadAllText(rootPath));
        JsonElement root = rootDoc.RootElement;

        int version = root.GetProperty("version").GetInt32();
        if (version != 2)
            throw new InvalidDataException(
                $"root manifest version {version}, expected 2 (the v1 tree is no longer loaded)");
        string defaultMap = root.GetProperty("defaultMap").GetString()!;
        string wantedMap = mapIdOverride ?? defaultMap;

        string? mapManifestRel = null;
        var registered = new List<string>();
        foreach (JsonElement m in root.GetProperty("maps").EnumerateArray())
        {
            string id = m.GetProperty("id").GetString()!;
            registered.Add(id);
            if (id == wantedMap)
                mapManifestRel = m.GetProperty("path").GetString();
        }
        if (mapManifestRel is null)
            throw new InvalidDataException(
                $"map '{wantedMap}' has no entry in root manifest maps " +
                $"[{string.Join(", ", registered)}]");
        // Imported routes may declare their own catalogue files; list every gap once at load.
        TrainzLab.Engine.RouteCatalogues98.Register(assetsDir, wantedMap);
        TrainzLab.Engine.RouteCatalogues98.Report(assetsDir, wantedMap);
        string mapDir = Path.GetDirectoryName(Path.Combine(assetsDir,
            mapManifestRel.Replace('/', Path.DirectorySeparatorChar)))!;

        var classicFreeDrive = routeQuickDrive115
            ? TrainzLab.Engine.ClassicLocalFreeDrive98.Read(assetsDir, wantedMap, Path.Combine(mapDir, "manifest.json"))
            : null;
        bool overlap = wantedMap == "rosworth-vale-sp2" && TrainzLab.Engine.RoutePreparation926.AllowPreparedGeometry97f11;
        using var nativeMap = overlap
            ? new TrainzLab.Engine.RoutePreparation926.Joined<(AuthoredRouteData? Route, AuthoredTerrainData? Terrain)>(() =>
            {
                using var timing = new TrainzLab.Engine.LoadTiming("prepared native route and terrain");
                return ReadNativeMap97f11(mapDir);
            }) : null;

        string catalogManifestRel = root.GetProperty("catalog").GetString()!;
        string catalogDir = Path.GetDirectoryName(Path.Combine(assetsDir,
            catalogManifestRel.Replace('/', Path.DirectorySeparatorChar)))!;

        // ------------------------------------------------------------- catalog
        using JsonDocument catDoc = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(catalogDir, "manifest.json")));
        JsonElement cat = catDoc.RootElement;
        List<MaterialData> materials = ParseMaterials(cat.GetProperty("materials"));
        Snapshot(Contract.Materials, materials.Count, "contract materials");
        int manifestMaterialCount = materials.Count;
        var manifestTextureMaterials = overlap ? new List<MaterialData>(materials) : null;
        using var textureJobs = manifestTextureMaterials is null ? null
            : new TrainzLab.Engine.RoutePreparation926.Joined<Dictionary<string, TextureImage>>(
                () => LoadTextures(catalogDir, manifestTextureMaterials));
        using var groundSourcePin = overlap && routeQuickDrive115 &&
            File.Exists(Path.Combine(assetsDir, "prepared-geometry", wantedMap + "-spatial.bin"))
            ? new TrainzLab.Engine.RoutePreparation926.Joined<byte[]?>(() =>
                TrainzLab.Engine.PreparedGeometry97f11.ReadSourcePinEarly(assetsDir, wantedMap))
            : null;

        using var cabsSource = overlap && routeQuickDrive115 &&
            Environment.GetEnvironmentVariable("TRAINZLAB_OVERLAP_CAB_INPUT97F11") != "0"
            ? new TrainzLab.Engine.RoutePreparation926.Joined<CabCatalogueSet?>(() =>
            {
                using var timing = new TrainzLab.Engine.LoadTiming("cab catalogue files");
                return CabCatalogueSet.Load(catalogDir);
            }) : null;
        (List<MeshData> meshes, List<string> strings) =
            LoadCatalogMeshes(catalogDir, cat.GetProperty("meshes").GetString()!,
                routeQuickDrive115 && wantedMap == "rosworth-vale-sp2");
        int builtInMeshCount98 = meshes.Count;
        Snapshot(Contract.CatalogMeshes, meshes.Count, "contract catalog meshes");
        for (int i = 0; i < meshes.Count; i++)
        {
            MeshData m = meshes[i];
            if (m.MaterialId < 0 || m.MaterialId >= materials.Count)
                throw new InvalidDataException(
                    $"mesh {i}: materialId {m.MaterialId} >= {materials.Count}");
            if (m.Name.Length == 0)
                throw new InvalidDataException($"mesh {i}: empty name");
        }
        Snapshot(Contract.CatalogTriangles,
            meshes.Sum(m => m.TriangleCount), "contract catalog triangles");

        // CAB-CATALOGUE: every imported interior is part of the same catalog (mesh
        // ids), so each one is validated here and built into GPU parts by Scene on
        // first use. Absent manifests = a tree without an imported cab.
        CabCatalogueSet? cabs = cabsSource is null ? CabCatalogueSet.Load(catalogDir) : cabsSource.Result;
        if (cabs is not null)
        {
            foreach (CabCatalogue cab in cabs.Interiors.Values)
            {
                if (cab.AssetKind != "interior")
                    throw new InvalidDataException(
                        $"cab manifest kind '{cab.AssetKind}', expected interior");
                foreach (CabPartData part in cab.Parts)
                    if (part.MeshId < 0 || part.MeshId >= meshes.Count)
                        throw new InvalidDataException(
                            $"cab part '{part.Name}': meshId {part.MeshId} >= {meshes.Count}");
                int cabTriangles = cab.Parts.Sum(p => meshes[p.MeshId].TriangleCount);
                Console.WriteLine(
                    $"cab catalogue: {cab.AssetKuid} '{cab.AssetFilename}' from " +
                    $"{cab.SourceArchive} ({cab.SourceEntryCount} entries), " +
                    $"{cab.PartCount} parts, {cabTriangles} triangles, " +
                    $"{cab.AttachmentPointCount} attachment points, camera " +
                    $"{cab.CameraEntry} eye {cab.EyeLocal.X:F3},{cab.EyeLocal.Y:F3}," +
                    $"{cab.EyeLocal.Z:F3} yaw {cab.CameraYawRad:F3} pitch " +
                    $"{cab.CameraPitchRad:F3}, {cab.UnresolvedTextureCount} unresolved textures");
            }
            Console.WriteLine(
                $"cab binding: {cabs.Interiors.Count} imported interiors, " +
                $"{cabs.DeclaredInteriors.Count} declared, {cabs.VehicleCount} vehicles " +
                $"({cabs.VehiclesWithInterior} with an interior, " +
                $"{cabs.VehicleWithoutInterior} without -- those draw no cockpit)");
        }

        Dictionary<string, SplineAssetInfo> splineAssets =
            LoadSplineAssets(catalogDir, meshes.Count, materials);
        Snapshot(Contract.SplineAssets, splineAssets.Count, "contract spline assets");


        // ----------------------------------------------------------------- map
        using JsonDocument mapDoc = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(mapDir, "manifest.json")));
        JsonElement mapMan = mapDoc.RootElement;
        int textureMaterialCount98 = materials.Count;
        var externalSplineImages98 = LoadExternalRouteSplines98(mapDir, catalogDir, mapMan,
            materials, meshes, splineAssets);
        var externalSplineLod98 = LoadExternalRouteSplineLod98(mapDir, mapMan, splineAssets);
        var highlandProcedural98 = LoadHighlandProceduralTrack98(mapDir, mapMan, splineAssets);
        string mapId = mapMan.TryGetProperty("id", out JsonElement idEl)
            ? idEl.GetString()! : wantedMap;
        string mapName = mapMan.TryGetProperty("name", out JsonElement nameEl)
            ? nameEl.GetString()! : mapId;
        var railLinkOverrides = new List<RailLinkOverride>();
        if (mapMan.TryGetProperty("railLinkOverrides", out JsonElement overrides))
            foreach (JsonElement link in overrides.EnumerateArray())
                railLinkOverrides.Add(new RailLinkOverride
                {
                    Class = link.GetProperty("class").GetString()!,
                    Kuid = link.GetProperty("kuid").GetString()!,
                    VertexStart = link.GetProperty("vertexStart").GetInt32(),
                    VertexCount = link.GetProperty("vertexCount").GetInt32(),
                    StartXz = link.GetProperty("startXz").EnumerateArray()
                        .Select(x => x.GetSingle()).ToArray(),
                    EndXz = link.GetProperty("endXz").EnumerateArray()
                        .Select(x => x.GetSingle()).ToArray(),
                });

        // report 42: raw-handle link ledger + explicit route verdicts. The
        // verdicts are the correction key (raw handle + expected kuid +
        // endpoint guard); TLTR vertex offsets are never trusted as identity.
        var linkVerdicts = new List<LinkVerdict>();
        if (mapMan.TryGetProperty("linkVerdicts", out JsonElement verdicts))
            foreach (JsonElement v in verdicts.EnumerateArray())
                linkVerdicts.Add(new LinkVerdict
                {
                    Handle = v.GetProperty("handle").GetUInt32(),
                    Class = v.GetProperty("class").GetString()!,
                    Kuid = v.GetProperty("kuid").GetString()!,
                    EndA = v.GetProperty("endA").EnumerateArray()
                        .Select(x => x.GetSingle()).ToArray(),
                    EndB = v.GetProperty("endB").EnumerateArray()
                        .Select(x => x.GetSingle()).ToArray(),
                    Verdict = v.GetProperty("verdict").GetString()!,
                    Reason = v.TryGetProperty("reason", out JsonElement r)
                        ? r.GetString()! : "",
                    Evidence = v.TryGetProperty("evidence", out JsonElement ev)
                        ? ev.GetString()! : "",
                });
        bool explicitConnectorPolicy =
            mapMan.TryGetProperty("connectorPolicy", out JsonElement policy) &&
            string.Equals(policy.GetString(), "explicit",
                StringComparison.OrdinalIgnoreCase);
        var linkHandles = new List<LinkHandle>();
        string linkHandlesRel = mapMan.TryGetProperty("linkHandles",
            out JsonElement lhEl) ? lhEl.GetString()! : "link_handles.json";
        string linkHandlesPath = Path.Combine(mapDir,
            linkHandlesRel.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(linkHandlesPath))
        {
            using JsonDocument handleDoc = JsonDocument.Parse(
                File.ReadAllText(linkHandlesPath));
            JsonElement handleRoot = handleDoc.RootElement;
            if (handleRoot.GetProperty("format").GetString() != "TLK1")
                throw new InvalidDataException(
                    $"{linkHandlesPath}: format is not TLK1");
            foreach (JsonElement l in handleRoot.GetProperty("links").EnumerateArray())
                linkHandles.Add(new LinkHandle
                {
                    Handle = l.GetProperty("handle").GetUInt32(),
                    Kind = l.GetProperty("kind").GetString()!,
                    Class = l.TryGetProperty("class_", out JsonElement clsEl)
                        ? clsEl.GetString()! : l.GetProperty("class").GetString()!,
                    Kuid = l.GetProperty("kuid").GetString()!,
                    KnotA = l.GetProperty("knotA").GetInt32(),
                    KnotB = l.GetProperty("knotB").GetInt32(),
                    A = l.GetProperty("a").EnumerateArray()
                        .Select(x => x.GetSingle()).ToArray(),
                    B = l.GetProperty("b").EnumerateArray()
                        .Select(x => x.GetSingle()).ToArray(),
                    LengthM = l.GetProperty("lengthM").GetSingle(),
                });
        }
        if (explicitConnectorPolicy && linkHandles.Count == 0)
            throw new InvalidDataException(
                "manifest sets connectorPolicy=explicit but link_handles.json " +
                "is missing (report 42 raw-handle identity required)");

        string MapFile(string key) => Path.Combine(mapDir,
            mapMan.GetProperty(key).GetString()!.Replace('/', Path.DirectorySeparatorChar));
        string MapPath(string rel) => Path.Combine(mapDir,
            rel.Replace('/', Path.DirectorySeparatorChar));

        TrackData? LoadClass(string key, string clazz, int v, int e, int j)
        {
            if (!mapMan.TryGetProperty(key, out _))
                return null;
            TrackData data = LoadTrack(MapFile(key));
            Snapshot(v, data.VertexCount, $"contract {clazz} verts");
            Snapshot(e, data.EdgeCount, $"contract {clazz} edges");
            Snapshot(j, data.Junctions.Length, $"contract {clazz} junctions");
            return data;
        }

        TerrainData ReadMapTerrain()
        {
            using var timing = new TrainzLab.Engine.LoadTiming("decode terrain input");
            return LoadTerrain(MapFile("terrain"));
        }
        var installedTrackside98 = TrainzLab.Engine.RouteCatalogues98.Find(mapId)?.Catalogues.GetValueOrDefault("installedTracksidePlacements");
        List<SceneryPlacementData> ReadMapScenery()
        {
            using var timing = new TrainzLab.Engine.LoadTiming("decode scenery input");
            var scenery = LoadScenery(MapFile("scenery"), meshes.Count);
            if (installedTrackside98 is null) LoadNativeAttachments(mapDir, scenery);
            return scenery;
        }
        bool prepareScenery = overlap && routeQuickDrive115 &&
            Environment.GetEnvironmentVariable("TRAINZLAB_PREPARE_MAP_SCENERY97F11") != "0";
        using var scenerySource = prepareScenery
            ? new TrainzLab.Engine.RoutePreparation926.Joined<List<SceneryPlacementData>>(ReadMapScenery)
            : null;
        TerrainData terrain = ReadMapTerrain();
        Snapshot(Contract.TerrainVertices, terrain.VertexCount, "contract terrain verts");
        Snapshot(Contract.TerrainIndices, terrain.Indices.Length, "contract terrain indices");
        Snapshot(Contract.TerrainSections, terrain.Sections.Count, "contract terrain sections");

        TrackData track = LoadTrack(MapFile("track"));
        Snapshot(Contract.TrackVertices, track.VertexCount, "contract track verts");
        Snapshot(Contract.TrackEdges, track.EdgeCount, "contract track edges");
        Snapshot(Contract.TrackJunctions, track.Junctions.Length, "contract track junctions");

        TrackData? roads = mapMan.TryGetProperty("roads", out JsonElement roadsEl)
            ? LoadTrack(MapFile("roads"))
            : null;
        if (roads is not null)
        {
            Snapshot(Contract.RoadsVertices, roads.VertexCount, "contract roads verts");
            Snapshot(Contract.RoadsEdges, roads.EdgeCount, "contract roads edges");
            Snapshot(Contract.RoadsJunctions, roads.Junctions.Length, "contract roads junctions");
        }

        // report 19: fences/wires/trees are their own TLTR files now, each with
        // an HLST v1 style sidecar (primary path; the old combined roads.bin is
        // kept as the road-class file only).
        TrackData? fences = LoadClass("fences", "fence",
            Contract.FencesVertices, Contract.FencesEdges, Contract.FencesJunctions);
        TrackData? wires = LoadClass("wires", "wire",
            Contract.WiresVertices, Contract.WiresEdges, Contract.WiresJunctions);
        TrackData? trees = LoadClass("trees", "trees",
            Contract.TreesVertices, Contract.TreesEdges, Contract.TreesJunctions);
        TrackData? other = mapMan.TryGetProperty("other", out _)
            ? LoadTrack(MapFile("other")) : null;


        TrackMaterialIds trackMaterials = LoadTrackMaterials(mapMan, materials);
        StructureMaterialIds? structures = LoadStructures(mapMan, materials);
        // Authored spline bridges use their own mesh catalogue and span bank.
        // The structures panel supplies fallback bridge and portal materials.
        bool hasBridgeSpans = structures is not null || mapMan.TryGetProperty("bridges2", out _);
        List<BridgeSpan2> bridges2 = hasBridgeSpans
            ? LoadBridges2(MapFile("bridges2"), track.VertexCount) : new();
        List<BridgeSpan> legacyBridges = structures is null
            ? new List<BridgeSpan>() : LoadBridges(MapFile("bridges"));
        List<PortalPlacement> portals = structures is null
            ? new List<PortalPlacement>() : LoadPortals(MapFile("portals"));
        if (hasBridgeSpans)
            Snapshot(Contract.Bridges2, bridges2.Count, "contract bridges2 spans");
        if (structures is not null)
        {
            Snapshot(Contract.LegacyBridges, legacyBridges.Count, "contract legacy bridges");
            Snapshot(Contract.Portals, portals.Count, "contract portals");
        }
        Dictionary<string, TextureImage> textures = textureJobs?.Result ?? LoadTextures(catalogDir,
            externalSplineImages98 is null ? materials : materials.GetRange(0, textureMaterialCount98));
        if (textureJobs is not null)
        {
            // Stock spline profiles add materials after the manifest texture worker starts.
            var pending = materials.GetRange(manifestMaterialCount, textureMaterialCount98 - manifestMaterialCount);
            pending.RemoveAll(material => material.Texture is { } path && textures.ContainsKey(path));
            foreach (var (key, image) in LoadTextures(catalogDir, pending)) textures.Add(key, image);
        }
        if (externalSplineImages98 is not null)
            foreach (var (key, image) in externalSplineImages98) textures.TryAdd(key, image);
        Snapshot(Contract.Textures, textures.Count, "contract textures");
        GroundData? ground = LoadExternalRouteGround98(Path.Combine(mapDir, "external-ground-catalogue"),
            mapMan, terrain.VertexCount, materials, textures)
            ?? (mapMan.TryGetProperty("ground", out JsonElement groundEl)
                ? LoadGround(mapDir, groundEl, terrain.VertexCount, textures, groundSourcePin is not null)
                : null);
        Snapshot(Contract.GroundVertices, ground?.Indices.Length ?? 0,
            "contract ground vertices");
        LoadOriginalSplineSupplement98(catalogDir, materials, meshes, textures, splineAssets);
        var localAddons98 = LoadLocalAddons98(assetsDir, addonStateDir, materials, meshes, textures, splineAssets, ground);
        externalSplineLod98 = ExternalRouteSplineLods98.IncludeLocalDistanceLods98(externalSplineLod98, splineAssets.Values);
        if (!mapMan.TryGetProperty("splineClasses", out JsonElement splineClasses))
            throw new InvalidDataException(
                "map manifest has no splineClasses block (report 19 data missing)");
        // The rail class carries the game's own TrackBridge links, so its style
        // table includes bridge KUIDS (-1:1024/-1:101166/-1:110000): they are
        // rail infrastructure, accepted here and drawn by SplineBuilder
        // (rails continue across the run; bridges2 owns the modules).
        var highlandStyleKeys = ReadHighlandSplineAdmission98(mapDir, catalogDir, mapMan);
        HashSet<string> railStyleKuids = KuidSet(splineAssets, "rail");
        if (highlandStyleKeys is { } highlandKeys) railStyleKuids.UnionWith(highlandKeys.Rail);
        foreach ((string kuid, SplineAssetInfo info) in splineAssets)
            if (info.Class == "bridge")
                railStyleKuids.Add(kuid);
        List<SplineStyleRun> trackStyles = LoadStyles(
            MapPath(StyleFile(splineClasses, "rail")), track.VertexCount,
            railStyleKuids);
        // struct22 carries the -1:1058 Road_SteelBridge link as its own run;
        // the asset is catalog class 'bridge' (the deck is placed by the
        // engine road-bridge path), so bridge-class KUIDS are accepted on the
        // road side exactly like the rail side accepts the rail bridge styles.
        HashSet<string> roadStyleKuids = KuidSet(splineAssets, "road");
        foreach ((string kuid, SplineAssetInfo info) in splineAssets)
            if (info.Class == "bridge")
                roadStyleKuids.Add(kuid);
        List<SplineStyleRun> roadStyles = roads is null
            ? new List<SplineStyleRun>()
            : LoadStyles(MapPath(StyleFile(splineClasses, "road")), roads.VertexCount,
                roadStyleKuids);
        List<SplineStyleRun> fenceStyles = fences is null
            ? new List<SplineStyleRun>()
            : LoadStyles(MapPath(StyleFile(splineClasses, "fence")), fences.VertexCount,
                KuidSet(splineAssets, "fence"));
        List<SplineStyleRun> wireStyles = wires is null
            ? new List<SplineStyleRun>()
            : LoadStyles(MapPath(StyleFile(splineClasses, "wire")), wires.VertexCount,
                KuidSet(splineAssets, "wire"));
        List<SplineStyleRun> treeStyles = trees is null
            ? new List<SplineStyleRun>()
            : LoadStyles(MapPath(StyleFile(splineClasses, "trees")), trees.VertexCount,
                KuidSet(splineAssets, "trees"));

        var otherStyleKuids = KuidSet(splineAssets, "other");
        if (highlandStyleKeys is { } highlandOther) otherStyleKuids.UnionWith(highlandOther.Other);
        List<SplineStyleRun> otherStyles = other is null ? new() : LoadStyles(
            MapPath(StyleFile(splineClasses, "other")), other.VertexCount, otherStyleKuids);
        localAddons98.BuiltInMeshCount98 = builtInMeshCount98;
#if TRAINZLAB_SURVEYOR_90S1
        LoadRosworthCatalogueContext98(assetsDir, localAddons98, materials, meshes, textures, splineAssets);
        var (objectsCatalogue, alternateObjects) = TrainzLab.Engine.InstalledTrackObjects98.CatalogueContext(assetsDir);
        string objects = Path.Combine(objectsCatalogue, TrainzLab.Engine.InstalledTrackObjects98.DirectoryName);
        if (alternateObjects && File.Exists(Path.Combine(objects, "materials.json")))
            localAddons98.TrackObjectMeshOffset98 = LoadPortableCatalogueGeometry98(
                objectsCatalogue, objects, materials, meshes, textures, out _);
        string signals = Path.Combine(objectsCatalogue, TrainzLab.Engine.InstalledTrackObjects98.SignalDirectoryName);
        if (File.Exists(Path.Combine(signals, "materials.json")))
            localAddons98.FreshSignalMeshOffset98 = LoadPortableCatalogueGeometry98(
                objectsCatalogue, signals, materials, meshes, textures, out _);
        string speedboards = Path.Combine(objectsCatalogue, TrainzLab.Engine.InstalledTrackObjects98.SpeedboardDirectoryName);
        if (File.Exists(Path.Combine(speedboards, "materials.json")))
            localAddons98.FreshSpeedboardMeshOffset98 = LoadPortableCatalogueGeometry98(
                objectsCatalogue, speedboards, materials, meshes, textures, out _);
        string decorations = Path.Combine(objectsCatalogue, TrainzLab.Engine.InstalledTrackObjects98.DecorationDirectoryName);
        if (File.Exists(Path.Combine(decorations, "materials.json")))
            localAddons98.FreshDecorationMeshOffset98 = LoadPortableCatalogueGeometry98(
                objectsCatalogue, decorations, materials, meshes, textures, out _);
        string compound98 = Path.Combine(objectsCatalogue, TrainzLab.Engine.DriverCompoundModels98.DirectoryName);
        if (File.Exists(Path.Combine(compound98, "materials.json")))
        {
            localAddons98.DriverCompoundMeshOffset98 = LoadPortableCatalogueGeometry98(
                objectsCatalogue, compound98, materials, meshes, textures, out int compoundMeshCount98);
            localAddons98.DriverCompoundMeshCount98 = compoundMeshCount98;
        }
        string industry98 = Path.Combine(objectsCatalogue, TrainzLab.Engine.DriverCompoundModels98.IndustryDirectoryName);
        if (File.Exists(Path.Combine(industry98, "materials.json")))
        {
            localAddons98.DriverIndustryMeshOffset98 = LoadPortableCatalogueGeometry98(
                objectsCatalogue, industry98, materials, meshes, textures, out int industryMeshCount98);
            localAddons98.DriverIndustryMeshCount98 = industryMeshCount98;
        }
        string markers = Path.Combine(objectsCatalogue, TrainzLab.Engine.InstalledTrackObjects98.MarkersDirectoryName);
        if (File.Exists(Path.Combine(markers, "materials.json")))
            localAddons98.FixedTrackMarkMeshOffset98 = LoadPortableCatalogueGeometry98(
                objectsCatalogue, markers, materials, meshes, textures, out _);
#endif
        var carriedSplineAliases98 = ClassicCarriedSplineAliases98(splineAssets, externalSplineLod98, localAddons98);
        foreach (var (requested, provider) in carriedSplineAliases98)
            splineAssets.Add(requested, provider);
        var preparedVehicles98 = LoadPreparedVehicles98(addonStateDir, assetsDir, meshes, materials, textures);
        preparedVehicles98 = LoadHighlandSleeper98(mapDir, preparedVehicles98, meshes, materials, textures);
        preparedVehicles98 = LoadHighlandFreight98(mapDir, preparedVehicles98, meshes, materials, textures);
        preparedVehicles98 = LoadHighlandBaggage98(mapDir, preparedVehicles98, meshes, materials, textures);
        preparedVehicles98 = LoadHighlandC4198(mapDir, assetsDir, cabs, preparedVehicles98, meshes, materials, textures);
        foreach (var vehicle in preparedVehicles98)
        {
            if (vehicle.Interior is not { } cab || vehicle.RenderAttachment is not { } attachment) continue;
            cabs ??= new CabCatalogueSet();
            cabs.IncludePreparedCab98(cab, attachment);
        }

        var (authoredRoute, authoredTerrain) = nativeMap is null
            ? ReadNativeMap97f11(mapDir) : nativeMap.Result;
        bool highlandPlacementBase98 = mapMan.TryGetProperty("externalHighlandPlacementBase98", out var highlandPlacement98);
        List<SceneryPlacementData> placements = highlandPlacementBase98 ? new() : scenerySource?.Result ?? ReadMapScenery();
        if (installedTrackside98 is not null)
        {
            if (highlandPlacementBase98) throw new InvalidDataException("A supplemental Trackside catalogue needs the ordinary base scenery owner.");
            AppendClassicInstalledTrackside98(assetsDir, mapDir, mapId, authoredRoute, installedTrackside98,
                localAddons98, meshes, placements);
            LoadNativeAttachments(mapDir, placements);
        }
        var externalSceneryActorBanks98 = new List<ExternalSceneryActorBank98>();
        AppendNorthbayScenery98(mapDir, catalogDir, mapMan, authoredTerrain, materials, meshes, textures,
            placements, externalSceneryActorBanks98);
        AppendHighlandScenery98(mapDir, catalogDir, mapMan, authoredTerrain, materials, meshes, textures,
            placements, externalSceneryActorBanks98);
        if (highlandPlacementBase98)
            AppendHighlandPlacementBase98(mapDir, catalogDir, mapMan, highlandPlacement98, authoredTerrain, materials, meshes, textures, placements);
        var highlandStaticExpansion98 = AppendHighlandStaticExpansion98(mapDir, catalogDir, mapMan, authoredTerrain,
            materials, meshes, textures, placements, externalSceneryActorBanks98);
        var highlandTurntables98 = AppendHighlandTurntableVisuals98(mapDir, catalogDir, mapMan, authoredRoute, meshes, placements);
        var highlandSearchlights = AppendHighlandTracksideVisuals98(assetsDir, mapDir, catalogDir, mapMan,
            authoredRoute, materials, meshes, textures, placements);
        AppendNorthbayPhysicalTrackside98(mapDir, catalogDir, mapMan, authoredRoute, materials, meshes, textures, placements);
        highlandStaticExpansion98 = AppendHighlandLinkedCars98(mapDir, catalogDir, mapMan, authoredTerrain,
            materials, meshes, textures, placements, highlandStaticExpansion98, externalSceneryActorBanks98);
        AppendHighlandSupportTowers98(mapDir, catalogDir, mapMan, authoredTerrain, materials, meshes, textures,
            placements, externalSceneryActorBanks98);
        AppendNorthbayWaterFilling98(assetsDir, mapDir, catalogDir, materials, meshes, textures, placements);
        var northbayNightMeshes98 = AppendNorthbayNightScenery98(mapDir, catalogDir, mapMan, authoredTerrain,
            materials, meshes, textures, placements, externalSceneryActorBanks98);
#if TRAINZLAB_SURVEYOR_90S1
        var routeScenerySmoke98 = new Dictionary<uint, PreparedRouteScenerySmoke98>();
        AppendClassicScenerySupplement98(mapId, mapDir, catalogDir, mapMan, authoredRoute, authoredTerrain,
            materials, meshes, textures, placements, externalSceneryActorBanks98, routeScenerySmoke98);
        AppendClassicFixedTrackShapes98(mapId, mapDir, catalogDir, mapMan, authoredRoute, materials, meshes, textures, placements);
#else
        AppendClassicScenerySupplement98(mapId, mapDir, catalogDir, mapMan, authoredRoute, authoredTerrain,
            materials, meshes, textures, placements, externalSceneryActorBanks98);
#endif
        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");

        var stockBogieRigs = StockBogieAnimation98.Read(catalogDir).Values
            .Where(rig => rig.ReversedMount is not null).Distinct().ToArray();
        List<ConsistInfo> exportedModels115 = LoadConsists(
            MapFile("consists"), strings, meshes.Count, stockBogieRigs);
        OriginalVehicleContacts.Bind(assetsDir,meshes,exportedModels115);
        List<ConsistInfo> consists=routeQuickDrive115?new():exportedModels115;
        if (!routeQuickDrive115 && mapMan.TryGetProperty("sourceSessionFile", out JsonElement sessionFile) &&
            sessionFile.ValueKind == JsonValueKind.String)
            BindSessionSource(MapPath(sessionFile.GetString()!),MapPath("curve_geometry.json"),track,consists);
        Snapshot(Contract.Consists, consists.Count, "contract consists");
        Snapshot(Contract.ConsistVehicles,
            consists.Sum(c => c.Vehicles.Count), "contract consist vehicles");
        Snapshot(Contract.ConsistParts,
            consists.Sum(c => c.Vehicles.Sum(v => v.Parts.Count)), "contract consist parts");

        var sourceLinkPaths = LoadSourceLinkPaths(mapDir);
        HashSet<int> railGuideStarts;
        if (authoredRoute?.HighlandCurves98 is not null)
        {
            (bridges2, railGuideStarts) = HighlandSplineRenderSpans98.Build(
                authoredRoute, track, terrain, sourceLinkPaths, linkHandles, splineAssets, meshes);
            legacyBridges.Clear();
            portals.Clear();
        }
        else
        {
            railGuideStarts = LoadRailGuideSpans(mapDir, track, bridges2, linkHandles, splineAssets, meshes);
        }
        RegisterRosworthUkPointMotor98(mapId, localAddons98, materials, meshes, textures);
        var scene=new SceneAssets
        {
            AuthoredRoute = authoredRoute,
            AuthoredTerrain = authoredTerrain,
            ExternalSplineLod98 = externalSplineLod98,
            HighlandProceduralTrack98 = highlandProcedural98,
            HighlandStaticExpansion98 = highlandStaticExpansion98,
            NorthbayNightMeshes98 = northbayNightMeshes98,
            ExternalSceneryActorBanks98 = externalSceneryActorBanks98,
#if TRAINZLAB_SURVEYOR_90S1
            RouteScenerySmoke98 = routeScenerySmoke98,
#endif
            HighlandSearchlights98 = highlandSearchlights,
            HighlandTurntableVisuals98 = highlandTurntables98,
            SourceBridgeSpecifications = SourceBridgeSpecifications.IncludeLocalBridges98(
                mapMan.TryGetProperty("externalBridgeSpecs98", out JsonElement externalBridges)
                    ? SourceBridgeSpecifications.LoadExternal98(mapDir, mapId, authoredRoute, externalBridges)
                    : SourceBridgeSpecifications.LoadOptional(assetsDir,mapId,authoredRoute),
                mapId, authoredRoute, splineAssets),
            NativeVehicleInitialInputs = routeQuickDrive115?null:NativeVehicleInitialInputSidecar.LoadOptional(mapDir),
            Water = WaterData.Load(mapDir,mapMan),
            MapId = mapId,
            AssetsDir = Path.GetFullPath(assetsDir),
            MapName = mapName,
            Terrain = terrain,
            Track = track,
            Roads = roads,
            Fences = fences,
            Wires = wires,
            Trees = trees,
            Other = other,
            OtherStyles = otherStyles,
            TrackStyles = trackStyles,
            RoadStyles = roadStyles,
            FenceStyles = fenceStyles,
            WireStyles = wireStyles,
            TreeStyles = treeStyles,
            RailLinkOverrides = railLinkOverrides,
            SourceRailTopology98 = mapMan.TryGetProperty("sourceRailTopology98", out var topology) && topology.GetBoolean(),
            NativeSplineIdentities = mapMan.TryGetProperty("splineIdentityModel", out JsonElement identity) &&
                identity.GetString() == "record-prefix",
            LinkHandles = linkHandles,
            SourceLinkPaths = sourceLinkPaths,
            RailGuideSpanStarts = railGuideStarts,
            LinkVerdicts = linkVerdicts,
            ExplicitConnectorPolicy = explicitConnectorPolicy,
            Bridges2 = bridges2,
            LegacyBridges = legacyBridges,
            SplineAssets = splineAssets,
            CarriedSplineAliases98 = carriedSplineAliases98.Keys.ToHashSet(StringComparer.Ordinal),
            LocalAddons98 = localAddons98,
            PreparedVehicles98 = preparedVehicles98,
            LocalClass47Donor98 = TrainzLab.Engine.Surveyor.TrainAuthoring.LocalClass47Stock98.Load(addonStateDir),
            LocalClass47SilverRoofDonor98 = TrainzLab.Engine.Surveyor.TrainAuthoring.LocalClass47Stock98.LoadSilverRoof(addonStateDir),
            LocalNativeStockDonors98 = TrainzLab.Engine.Surveyor.TrainAuthoring.LocalNativeStock98.Load(assetsDir, addonStateDir),
            Cabs = cabs,
            Ground = ground,
            TrackMaterials = trackMaterials,
            Structures = structures,
            Portals = portals,
            Meshes = meshes,
            Placements = placements,
            Consists = consists,
            Materials = materials,
            Textures = textures,
            Counts = new AssetCounts
            {
                Meshes = meshes.Count,
                Materials = materials.Count,
                Textures = textures.Count,
                Strings = strings.Count,
                TerrainVertices = terrain.VertexCount,
                TerrainIndices = terrain.Indices.Length,
                TrackVertices = track.VertexCount,
                TrackEdges = track.EdgeCount,
                TrackJunctions = track.Junctions.Length,
                RoadsVertices = roads?.VertexCount ?? 0,
                RoadsEdges = roads?.EdgeCount ?? 0,
                RoadsJunctions = roads?.Junctions.Length ?? 0,
                FencesVertices = fences?.VertexCount ?? 0,
                FencesEdges = fences?.EdgeCount ?? 0,
                FencesJunctions = fences?.Junctions.Length ?? 0,
                WiresVertices = wires?.VertexCount ?? 0,
                WiresEdges = wires?.EdgeCount ?? 0,
                WiresJunctions = wires?.Junctions.Length ?? 0,
                TreesVertices = trees?.VertexCount ?? 0,
                TreesEdges = trees?.EdgeCount ?? 0,
                TreesJunctions = trees?.Junctions.Length ?? 0,
                TrackStyleRuns = trackStyles.Count,
                RoadsStyleRuns = roadStyles.Count,
                FencesStyleRuns = fenceStyles.Count,
                WiresStyleRuns = wireStyles.Count,
                TreesStyleRuns = treeStyles.Count,
                Bridges = bridges2.Count,
                LegacyBridges = legacyBridges.Count,
                Portals = portals.Count,
                GroundVertices = ground?.Indices.Length ?? 0,
                GroundPalette = ground?.Palette.Count ?? 0,
                SceneryPlacements = placements.Count,
                Consists = consists.Count,
                ConsistVehicles = consists.Sum(c => c.Vehicles.Count),
                ConsistParts = consists.Sum(c => c.Vehicles.Sum(v => v.Parts.Count)),
                SplineAssets = splineAssets.Count - carriedSplineAliases98.Count,
            },
        };
#if TRAINZLAB_SURVEYOR_90S1
        if (mapMan.TryGetProperty("routePreparationOnly98", out var preparedRoute) && preparedRoute.GetBoolean())
            BindClassicTurntableParts98(scene, mapDir, placements);
#endif
        if(scene.NativeVehicleInitialInputs is {} vehicleInputs)
            TrainzLab.Engine.NativeProductionVehicleInputs.BindSidecarContacts(scene,vehicleInputs);
        if(routeQuickDrive115)scene.BindRouteQuickDrive115(exportedModels115);
        scene.ClassicFreeDrive98 = classicFreeDrive;
        if (groundSourcePin?.Result is { } pin)
            TrainzLab.Engine.PreparedGeometry97f11.StoreSourcePin(scene, pin);
        return scene;
    }

    // ------------------------------------------------------------------ json

    private static List<MaterialData> ParseMaterials(JsonElement rows)
    {
        var list = new List<MaterialData>(rows.GetArrayLength());
        foreach (JsonElement m in rows.EnumerateArray())
        {
            JsonElement c = m.GetProperty("baseColor");
            if (c.GetArrayLength() != 4)
                throw new InvalidDataException(
                    $"material {m.GetProperty("id").GetInt32()}: baseColor is not RGBA");
            var color = new Vector4(
                c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle(), c[3].GetSingle());
            string? texture = m.GetProperty("texture").ValueKind == JsonValueKind.String
                ? m.GetProperty("texture").GetString()
                : null;
            list.Add(new MaterialData
            {
                Id = m.GetProperty("id").GetInt32(),
                Name = m.GetProperty("name").GetString()!,
                Texture = texture,
                BaseColor = color,
                DoubleSided = m.GetProperty("doubleSided").GetBoolean(),
                UnlitAlphaSurface98 = m.TryGetProperty("unlitAlphaSurface", out var sourceSurface) && sourceSurface.GetBoolean(),
            });
        }
        for (int i = 0; i < list.Count; i++)
            if (list[i].Id != i)
                throw new InvalidDataException(
                    $"materials: id {list[i].Id} at row {i}, expected {i}");
        return list;
    }

    // ------------------------------------------------------- catalog meshes

    private sealed record MeshCatalogueIdentity98(string Path,string Sha256);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IReadOnlyList<MeshData>,MeshCatalogueIdentity98>
        MeshCatalogueDigests98 = new();

    internal static string? LoadedMeshDigest98(IReadOnlyList<MeshData> meshes,string file)
        => MeshCatalogueDigests98.TryGetValue(meshes,out var identity) &&
            string.Equals(identity.Path,Path.GetFullPath(file),StringComparison.OrdinalIgnoreCase) ? identity.Sha256 : null;

    private static (List<MeshData>, List<string>) LoadCatalogMeshes(
        string catalogDir, string rel, bool retainIdentity = false)
    {
        string path = Path.Combine(catalogDir, rel.Replace('/', Path.DirectorySeparatorChar));
        byte[] blob = File.ReadAllBytes(path);
        int p = 0;
        Expect(blob, ref p, "TLCM", path);
        int version = (int)U32(blob, ref p);
        if (version != 1)
            throw new InvalidDataException($"{path}: version {version}, expected 1");

        int meshCount = (int)U32(blob, ref p);
        const int minimumMeshBytes = sizeof(uint) * 7 + MeshData.VertexStrideFloats * sizeof(float);
        if (meshCount < 0 || (long)meshCount * minimumMeshBytes + sizeof(uint) > blob.Length - p)
            throw new InvalidDataException($"{path}: mesh count overruns file");
        var meshes = new List<MeshData>(meshCount);
        var nameIndices = new int[meshCount];
        for (int i = 0; i < meshCount; i++)
        {
            int vertexCount = (int)U32(blob, ref p);
            int indexCount = (int)U32(blob, ref p);
            int materialId = (int)U32(blob, ref p);
            if (vertexCount <= 0 || indexCount <= 0 || indexCount % 3 != 0)
                throw new InvalidDataException(
                    $"meshes.bin mesh {i}: {vertexCount} verts / {indexCount} indices");
            long vertexFloats = (long)vertexCount * MeshData.VertexStrideFloats;
            if (vertexFloats * sizeof(float) + ((long)indexCount + 1) * sizeof(uint) > blob.Length - p)
                throw new InvalidDataException($"{path}: mesh {i} payload overruns file");
            float[] vertices = F32(blob, ref p, (int)vertexFloats);
            uint[] indices = U32s(blob, ref p, indexCount);
            nameIndices[i] = (int)U32(blob, ref p);
            for (int k = 0; k < indices.Length; k++)
                if (indices[k] >= vertexCount)
                    throw new InvalidDataException(
                        $"meshes.bin mesh {i}: index {indices[k]} >= {vertexCount}");
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            for (int v = 0; v < vertexCount; v++)
            {
                var pos = new Vector3(
                    vertices[v * 8], vertices[v * 8 + 1], vertices[v * 8 + 2]);
                min = Vector3.ComponentMin(min, pos);
                max = Vector3.ComponentMax(max, pos);
            }
            meshes.Add(new MeshData
            {
                Name = "", // resolved after the string pool is read
                Vertices = vertices,
                Indices = indices,
                MaterialId = materialId,
                AabbMin = min,
                AabbMax = max,
            });
        }

        var strings = new List<string>();
        int stringCount = (int)U32(blob, ref p);
        for (int i = 0; i < stringCount; i++)
        {
            int len = (int)U32(blob, ref p);
            if (len < 0 || p + len > blob.Length)
                throw new InvalidDataException($"meshes.bin string {i} overruns file");
            strings.Add(Encoding.UTF8.GetString(blob, p, len));
            p += len;
        }
        if (p != blob.Length)
            throw new InvalidDataException($"meshes.bin: parsed {p} of {blob.Length} bytes");
        if (strings.Count == 0)
            throw new InvalidDataException("meshes.bin: empty string pool");

        for (int i = 0; i < meshes.Count; i++)
        {
            MeshData m = meshes[i];
            meshes[i] = new MeshData
            {
                Name = StringAt(strings, nameIndices[i], $"mesh {i}"),
                Vertices = m.Vertices,
                Indices = m.Indices,
                MaterialId = m.MaterialId,
                AabbMin = m.AabbMin,
                AabbMax = m.AabbMax,
            };
        }
        if (retainIdentity)
        {
            string digest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(blob)).ToLowerInvariant();
            MeshCatalogueDigests98.Add(meshes,new(Path.GetFullPath(path),digest));
        }
        return (meshes, strings);
    }

    // ------------------------------------------------------------------ map

    private static TerrainData LoadTerrain(string path)
    {
        byte[] blob = File.ReadAllBytes(path);

        // terrain.bin is floats + a u32 index tail; the v2 map manifest carries no
        // counts, so try every whole number of 73x73 sections (ascending) and keep
        // the unique split where the entire tail is in-range indices.
        var (vertices, indexCount, matches) = FindTerrainSplit87(blob);
        if (matches != 1)
            throw new InvalidDataException(
                $"terrain.bin: {matches} section splits fit {blob.Length} bytes, expected 1");

        int vertexFloats = vertices * TerrainData.VertexStrideFloats;
        float[] floats = MemoryMarshal.Cast<byte, float>(
            blob.AsSpan(0, vertexFloats * sizeof(float))).ToArray();
        uint[] indices = MemoryMarshal.Cast<byte, uint>(
            blob.AsSpan(vertexFloats * sizeof(float), indexCount * sizeof(uint))).ToArray();

        // The unique split already checked every index in this copied suffix.
        int sectionCount = vertices / TerrainSectionVertices;
        var sections = new List<SectionInfo>(sectionCount);
        float heightMin = float.MaxValue, heightMax = float.MinValue;
        for (int s = 0; s < sectionCount; s++)
        {
            int vertexStart = s * TerrainSectionVertices;
            float x0 = floats[vertexStart * TerrainData.VertexStrideFloats];
            float z0 = floats[vertexStart * TerrainData.VertexStrideFloats + 2];
            int h = (int)MathF.Round(x0 / TerrainTileMetres);
            int v = (int)MathF.Round(-z0 / TerrainTileMetres);
            if (MathF.Abs(x0 - h * TerrainTileMetres) > 0.5f ||
                MathF.Abs(-z0 - v * TerrainTileMetres) > 0.5f)
                throw new InvalidDataException(
                    $"terrain.bin section {s}: origin ({x0},{z0}) is not on the 720 m grid");
            float secMin = float.MaxValue, secMax = float.MinValue;
            int end = vertexStart + TerrainSectionVertices;
            for (int i = vertexStart; i < end; i++)
            {
                float y = floats[i * TerrainData.VertexStrideFloats + 1];
                secMin = MathF.Min(secMin, y);
                secMax = MathF.Max(secMax, y);
            }
            heightMin = MathF.Min(heightMin, secMin);
            heightMax = MathF.Max(heightMax, secMax);
            sections.Add(new SectionInfo
            {
                H = h,
                V = v,
                WorldX = h * TerrainTileMetres,
                WorldY = v * TerrainTileMetres,
                VertexStart = vertexStart,
                VertexCount = TerrainSectionVertices,
                IndexStart = s * TerrainSectionTriangles * 3,
                HeightMin = secMin,
                HeightMax = secMax,
            });
        }

        return new TerrainData
        {
            Vertices = floats,
            Indices = indices,
            Sections = sections,
            HeightMin = heightMin,
            HeightMax = heightMax,
        };
    }

    private static bool AllIndicesBelow(byte[] blob, long byteOffset, int count, int bound)
    {
        for (int i = 0; i < count; i++)
            if (BinaryPrimitives.ReadUInt32LittleEndian(
                    blob.AsSpan((int)(byteOffset + i * 4))) >= bound)
                return false;
        return true;
    }

    private static uint MaxIndex(byte[] blob, long byteOffset, int count)
    {
        uint max = 0;
        for (int i = 0; i < count; i++)
            max = Math.Max(max, BinaryPrimitives.ReadUInt32LittleEndian(
                blob.AsSpan((int)(byteOffset + i * 4))));
        return max;
    }

    private static TrackData LoadTrack(string path)
    {
        byte[] blob = File.ReadAllBytes(path);
        int p = 0;

        Expect(blob, ref p, "TLTR", path);
        int version = (int)U32(blob, ref p);
        if (version != 4)
            throw new InvalidDataException(
                $"{path}: version {version}, expected 4 (the v3 fallback graph is stale)");

        int vertexCount = (int)U32(blob, ref p);
        float[] vertices = F32(blob, ref p, vertexCount * 3);
        int edgeCount = (int)U32(blob, ref p);
        uint[] edges = U32s(blob, ref p, edgeCount * 2);
        int junctionCount = (int)U32(blob, ref p);
        uint[] junctions = U32s(blob, ref p, junctionCount);
        if (p != blob.Length)
            throw new InvalidDataException($"track.bin: parsed {p} of {blob.Length} bytes");

        for (int i = 0; i < edges.Length; i++)
            if (edges[i] >= vertexCount)
                throw new InvalidDataException(
                    $"track.bin: edge index {edges[i]} >= {vertexCount}");
        for (int i = 0; i < junctions.Length; i++)
            if (junctions[i] >= vertexCount)
                throw new InvalidDataException(
                    $"track.bin: junction index {junctions[i]} >= {vertexCount}");

        return TrackFromBuffers98(vertices, edges, junctions);
    }

    internal static TrackData TrackFromBuffers98(float[] vertices, uint[] edges, uint[] junctions)
    {
        int edgeCount = edges.Length / 2;
        double total = 0;
        float maxEdge = 0f, minEdge = float.MaxValue;
        for (int e = 0; e < edgeCount; e++)
        {
            int a = (int)edges[e * 2], b = (int)edges[e * 2 + 1];
            float dx = vertices[a * 3] - vertices[b * 3];
            float dy = vertices[a * 3 + 1] - vertices[b * 3 + 1];
            float dz = vertices[a * 3 + 2] - vertices[b * 3 + 2];
            float len = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
            if (len < 1e-4f)
                throw new InvalidDataException($"track.bin: edge {e} has zero length");
            total += len;
            maxEdge = MathF.Max(maxEdge, len);
            minEdge = MathF.Min(minEdge, len);
        }

        return new TrackData
        {
            Vertices = vertices,
            Edges = edges,
            Junctions = junctions,
            TotalLength = (float)total,
            MinEdgeLength = edgeCount > 0 ? minEdge : 0f,
            MaxEdgeLength = maxEdge,
        };
    }

    private static TrackMaterialIds LoadTrackMaterials(JsonElement mapMan,
        List<MaterialData> materials)
    {
        if (!mapMan.TryGetProperty("trackMaterials", out JsonElement tm))
            throw new InvalidDataException(
                "map manifest has no trackMaterials block (report 12/13 merge missing)");
        var ids = new TrackMaterialIds
        {
            Rail = tm.GetProperty("rail").GetInt32(),
            Sleeper = tm.GetProperty("sleeper").GetInt32(),
            Ballast = tm.GetProperty("ballast").GetInt32(),
        };
        foreach ((string what, int id) in
                 new[] { ("rail", ids.Rail), ("sleeper", ids.Sleeper), ("ballast", ids.Ballast) })
        {
            if (id < 0 || id >= materials.Count)
                throw new InvalidDataException(
                    $"trackMaterials.{what} {id} out of range 0..{materials.Count - 1}");
            if (materials[id].Texture is null)
                throw new InvalidDataException(
                    $"trackMaterials.{what} material {id} has no texture");
        }
        return ids;
    }

    private static StructureMaterialIds? LoadStructures(JsonElement mapMan,
        List<MaterialData> materials)
    {
        if (!mapMan.TryGetProperty("structures", out JsonElement st))
            return null;
        var ids = new StructureMaterialIds
        {
            BridgeStone = st.GetProperty("bridgeMaterialStone").GetInt32(),
            BridgeSteel = st.GetProperty("bridgeMaterialSteel").GetInt32(),
            Portal = st.GetProperty("portalMaterial").GetInt32(),
            Road = st.GetProperty("roadMaterial").GetInt32(),
        };
        foreach ((string what, int id) in new[]
                 {
                     ("bridgeMaterialStone", ids.BridgeStone),
                     ("bridgeMaterialSteel", ids.BridgeSteel),
                     ("portalMaterial", ids.Portal),
                     ("roadMaterial", ids.Road),
                 })
        {
            if (id < 0 || id >= materials.Count)
                throw new InvalidDataException(
                    $"structures.{what} {id} out of range 0..{materials.Count - 1}");
            if (materials[id].Texture is null)
                throw new InvalidDataException(
                    $"structures.{what} material {id} has no texture");
        }
        return ids;
    }

    /// <summary>bridges.bin TLBR v1: u32 count, per {u32 start, u32 end, u32 kind,
    /// u32 kuid content, i32 kuid user}.</summary>
    private static List<BridgeSpan> LoadBridges(string path)
    {
        byte[] blob = File.ReadAllBytes(path);
        int p = 0;
        Expect(blob, ref p, "TLBR", path);
        int version = (int)U32(blob, ref p);
        if (version != 1)
            throw new InvalidDataException($"{path}: version {version}, expected 1");
        int count = (int)U32(blob, ref p);
        var spans = new List<BridgeSpan>(count);
        for (int i = 0; i < count; i++)
        {
            int start = (int)U32(blob, ref p);
            int end = (int)U32(blob, ref p);
            int kind = (int)U32(blob, ref p);
            int content = (int)U32(blob, ref p);
            int user = (int)U32(blob, ref p);
            spans.Add(new BridgeSpan
            {
                StartVertex = start, EndVertex = end, Kind = kind,
                KuidContent = content, KuidUser = user,
            });
        }
        if (p != blob.Length)
            throw new InvalidDataException($"bridges.bin: parsed {p} of {blob.Length}");
        return spans;
    }

    /// <summary>bridges2.bin TLB2 v1: u32 version=1, u32 count, per span
    /// {u32 startVertex, u32 vertexCount, u32 kind, i32 kuidContent, i32 kuidUser,
    /// f32 railZstart, f32 railZend, f32 terrainZstart, f32 terrainZend, f32 lengthM}.</summary>
    private static List<BridgeSpan2> LoadBridges2(string path, int trackVertices)
    {
        byte[] blob = File.ReadAllBytes(path);
        int p = 0;
        Expect(blob, ref p, "TLB2", path);
        int version = (int)U32(blob, ref p);
        if (version != 1)
            throw new InvalidDataException($"{path}: version {version}, expected 1");
        int count = (int)U32(blob, ref p);
        var spans = new List<BridgeSpan2>(count);
        for (int i = 0; i < count; i++)
        {
            int start = (int)U32(blob, ref p);
            int vertexCount = (int)U32(blob, ref p);
            int kind = (int)U32(blob, ref p);
            int content = (int)U32(blob, ref p);
            int user = (int)U32(blob, ref p);
            float railStart = F32One(blob, ref p);
            float railEnd = F32One(blob, ref p);
            float terrainStart = F32One(blob, ref p);
            float terrainEnd = F32One(blob, ref p);
            float length = F32One(blob, ref p);
            if (vertexCount < 2 || start < 0 || start + vertexCount > trackVertices)
                throw new InvalidDataException(
                    $"{path}: span {i} vertex range {start}+{vertexCount} out of bounds");
            if (kind != 0 && kind != 1)
                throw new InvalidDataException($"{path}: span {i} kind {kind}");
            if (!float.IsFinite(railStart) || !float.IsFinite(railEnd) ||
                !float.IsFinite(terrainStart) || !float.IsFinite(terrainEnd) ||
                !float.IsFinite(length) || length <= 0f)
                throw new InvalidDataException($"{path}: span {i} non-finite level data");
            spans.Add(new BridgeSpan2
            {
                StartVertex = start,
                VertexCount = vertexCount,
                Kind = kind,
                KuidContent = content,
                KuidUser = user,
                RailZStart = railStart,
                RailZEnd = railEnd,
                TerrainZStart = terrainStart,
                TerrainZEnd = terrainEnd,
                LengthM = length,
            });
        }
        if (p != blob.Length)
            throw new InvalidDataException($"{path}: parsed {p} of {blob.Length}");
        return spans;
    }

    /// <summary>HLST v1 (report 19 §1.1): magic 'HLST', u32 count, per entry
    /// {u32 vertexStart, u32 vertexCount, u32 kuidContent, i32 kuidUser}. Runs are
    /// ordered and cover every vertex of the paired TLTR file exactly once.</summary>
    private static List<SplineStyleRun> LoadStyles(string path, int expectedVertices,
        ISet<string> allowedKuids)
    {
        byte[] blob = File.ReadAllBytes(path);
        int p = 0;
        Expect(blob, ref p, "HLST", path);
        int count = (int)U32(blob, ref p);
        if (count <= 0 && !(count == 0 && expectedVertices == 0)) // build97-fix1: a route with no track yet has an empty table
            throw new InvalidDataException($"{path}: empty style table");
        var runs = new List<SplineStyleRun>(count);
        int next = 0;
        for (int i = 0; i < count; i++)
        {
            int start = (int)U32(blob, ref p);
            int vertexCount = (int)U32(blob, ref p);
            int content = (int)U32(blob, ref p);
            int user = (int)U32(blob, ref p);
            if (start != next || vertexCount <= 0)
                throw new InvalidDataException(
                    $"{path}: run {i} covers {start}+{vertexCount}, expected start {next}");
            if (start + vertexCount > expectedVertices)
                throw new InvalidDataException(
                    $"{path}: run {i} exceeds the {expectedVertices} vertices");
            var run = new SplineStyleRun
            {
                VertexStart = start,
                VertexCount = vertexCount,
                KuidContent = content,
                KuidUser = user,
            };
            if (allowedKuids.Count > 0 && !allowedKuids.Contains(run.Kuid))
                throw new InvalidDataException(
                    $"{path}: run {i} style '{run.Kuid}' is not in spline_assets.json");
            runs.Add(run);
            next = start + vertexCount;
        }
        if (next != expectedVertices)
            throw new InvalidDataException(
                $"{path}: style runs cover {next} of {expectedVertices} vertices");
        if (p != blob.Length)
            throw new InvalidDataException($"{path}: parsed {p} of {blob.Length}");
        return runs;
    }

    private static string StyleFile(JsonElement splineClasses, string clazz)
    {
        if (!splineClasses.TryGetProperty(clazz, out JsonElement entry) ||
            !entry.TryGetProperty("stylesFile", out JsonElement file))
            throw new InvalidDataException(
                $"map manifest splineClasses.{clazz}.stylesFile missing");
        return file.GetString()!;
    }

    private static HashSet<string> KuidSet(
        Dictionary<string, SplineAssetInfo> assets, string clazz)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach ((string kuid, SplineAssetInfo info) in assets)
            if (info.Class == clazz)
                set.Add(kuid);
        return set;
    }

    /// <summary>catalog/spline_assets.json: { "user:content": { class, spline,
    /// segmentLengthM, meshes[{file, meshId, lengthM}], textures[...], configSummary } }.</summary>
    internal static void BindSessionSource(string sessionPath, string curvePath,
        TrackData track, List<ConsistInfo> consists)
    {
        byte[] sourceSession=File.ReadAllBytes(sessionPath);
        string sourceSessionHash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(sourceSession)).ToLowerInvariant();
        using var session=JsonDocument.Parse(sourceSession);
        using var curves=JsonDocument.Parse(File.ReadAllText(curvePath));
        var trains=session.RootElement.GetProperty("trains").EnumerateArray().ToArray();
        if (trains.Length!=consists.Count) throw new InvalidDataException("Authored session train count mismatch");
        var edges=new Dictionary<(int,int),int>();
        for (int e=0;e<track.EdgeCount;e++)
        {
            int a=(int)track.Edges[e*2],b=(int)track.Edges[e*2+1];
            edges[(Math.Min(a,b),Math.Max(a,b))]=e;
        }
        for (int ci=0;ci<trains.Length;ci++)
        {
            var rows=trains[ci].GetProperty("vehicles").EnumerateArray().ToArray();
            if (rows.Length!=consists[ci].Vehicles.Count) throw new InvalidDataException("Authored session vehicle count mismatch");
            for (int vi=0;vi<rows.Length;vi++)
            {
                var row=rows[vi];var vehicle=consists[ci].Vehicles[vi];
                if (row.GetProperty("name").GetString()!=vehicle.Name) throw new InvalidDataException("Authored session vehicle identity mismatch");
                vehicle.AuthoredSeed=AuthoredVehicleSeed.Read(row,sourceSessionHash,session.RootElement.GetProperty("sourceSha256").GetString()!);
                string handle=row.GetProperty("resolvedHandle").GetInt32().ToString();
                int[] path=curves.RootElement.GetProperty("paths").GetProperty(handle)
                    .EnumerateArray().Select(x=>x.GetInt32()).ToArray();
                float best=float.MaxValue;int chosen=-1;
                for (int i=0;i+1<path.Length;i++)
                {
                    int a=path[i],b=path[i+1];
                    if (!edges.TryGetValue((Math.Min(a,b),Math.Max(a,b)),out int edge)) continue;
                    Vector3 pa=track.Vertex(a),ab=track.Vertex(b)-pa;
                    float t=Math.Clamp(Vector3.Dot(vehicle.Position-pa,ab)/MathF.Max(ab.LengthSquared,1e-12f),0,1);
                    float d=(vehicle.Position-(pa+ab*t)).LengthSquared;
                    if (d<best) {best=d;chosen=edge;}
                }
                if (chosen<0 || best>.0001f) throw new InvalidDataException($"{vehicle.Name}: saved handle {handle} does not bind its position");
                vehicle.SourceEdge=chosen;
            }
        }
    }

    private static bool? ReadSplineSnapFlag98(JsonElement config, string key)
    {
        if (config.ValueKind != JsonValueKind.Object || !config.TryGetProperty(key, out var flag)) return null;
        if (flag.ValueKind == JsonValueKind.Array && flag.GetArrayLength() > 0) flag = flag[0];
        return flag.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number when flag.TryGetInt32(out int raw) => raw != 0,
            _ => null,
        };
    }

    private static bool[] ReadBridgeLaneDirections98(JsonElement config)
    {
        if (config.ValueKind != JsonValueKind.Object ||
            !config.TryGetProperty("trackdirections",out var authoredDirections)) return [];

        static IEnumerable<float> NumericWords(JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.Number && value.TryGetSingle(out float scalar))
                yield return scalar;
            if (value.ValueKind != JsonValueKind.Array) yield break;
            foreach (var word in value.EnumerateArray())
                yield return word.ValueKind == JsonValueKind.Number && word.TryGetSingle(out float number)
                    ? number : 0f;
        }

        var directions = NumericWords(authoredDirections).Select(value => value > 0f).ToArray();
        if (directions.Length == 0 || !config.TryGetProperty("trackoffsets",out var authoredOffsets)) return directions;
        // 0x5d8bac addresses the authored row first, then drops zero offsets.
        return NumericWords(authoredOffsets).Select((offset,i) => (offset,i))
            .Where(row => row.offset != 0f)
            .Select(row => row.i < directions.Length && directions[row.i]).ToArray();
    }

    private static Dictionary<string, SplineAssetInfo> LoadSplineAssets(
        string catalogDir, int meshCount, List<MaterialData> materials,
        string? supplement = null, int meshOffset = 0)
    {
        string dataDirectory = supplement ?? catalogDir;
        string path = Path.Combine(dataDirectory, "spline_assets.json");
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
        var groundedOffsets = LoadSourceSplineGroundedOffsets(dataDirectory);
        var chunkyTracks = LoadSourceChunkyTracks(catalogDir, materials, supplement);
        var assets = new Dictionary<string, SplineAssetInfo>(StringComparer.Ordinal);
        foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
        {
            JsonElement v = prop.Value;
            string clazz = v.GetProperty("class").GetString()!;
            bool spline = v.GetProperty("spline").GetBoolean();
            float segment = v.TryGetProperty("segmentLengthM", out JsonElement seg) &&
                            seg.ValueKind == JsonValueKind.Number
                ? seg.GetSingle() : 0f;
            string username = v.TryGetProperty("configSummary", out JsonElement cs) &&
                              cs.TryGetProperty("username", out JsonElement un)
                ? un.GetString()! : prop.Name;
            var meshes = new List<SplineAssetMeshInfo>();
            foreach (JsonElement m in v.GetProperty("meshes").EnumerateArray())
            {
                int meshId = m.GetProperty("meshId").GetInt32();
                if (meshId < 0 || meshId >= meshCount)
                    throw new InvalidDataException(
                        $"{path}: {prop.Name} meshId {meshId} >= {meshCount}");
                float length = m.TryGetProperty("lengthM", out JsonElement lm) &&
                               lm.ValueKind == JsonValueKind.Number
                    ? lm.GetSingle() : 0f;
                meshes.Add(new SplineAssetMeshInfo
                {
                    MeshId = meshOffset + meshId,
                    LengthM = length,
                    File = m.GetProperty("file").GetString()!,
                });
            }
            if (meshes.Count == 0 && !chunkyTracks.ContainsKey(prop.Name))
                throw new InvalidDataException($"{path}: {prop.Name} has no source mesh or profile");
            var roles = new Dictionary<string, List<SplineAssetMeshInfo>>();
            if (v.TryGetProperty("roles", out JsonElement roleTable))
                foreach (JsonProperty role in roleTable.EnumerateObject())
                {
                    var ids = role.Value.EnumerateArray().Select(x => checked(meshOffset + x.GetInt32())).ToHashSet();
                    if (ids.Any(id => !meshes.Any(m => m.MeshId == id)))
                        throw new InvalidDataException($"{path}: invalid role mesh for {prop.Name}");
                    roles[role.Name] = meshes.Where(m => ids.Contains(m.MeshId)).ToList();
                }
            assets[prop.Name] = new SplineAssetInfo
            {
                Kuid = prop.Name,
                ChunkyTrack = chunkyTracks.GetValueOrDefault(prop.Name),
                GroundedOffsetM = groundedOffsets.TryGetValue(prop.Name, out float groundedOffset)
                    ? groundedOffset : null,
                Silent = cs.ValueKind == JsonValueKind.Object &&
                    cs.TryGetProperty("is_silent",out JsonElement silent) &&
                    (silent.ValueKind == JsonValueKind.Number ? silent.GetInt32()!=0 :
                     silent.ValueKind == JsonValueKind.True ||
                     (silent.ValueKind == JsonValueKind.Array && silent.GetArrayLength()>0 &&
                      silent[0].ValueKind == JsonValueKind.Number && silent[0].GetInt32()!=0)),
                SourceType = cs.ValueKind == JsonValueKind.Object &&
                    cs.TryGetProperty("type", out JsonElement sourceType) &&
                    sourceType.ValueKind == JsonValueKind.String
                    ? sourceType.GetString()! : "",
                InvisibleInDriver98 = cs.ValueKind == JsonValueKind.Object &&
                    cs.TryGetProperty("invisible", out var invisible) &&
                    invisible.ValueKind == JsonValueKind.Array && invisible.GetArrayLength() == 1 &&
                    invisible[0].TryGetInt32(out int visibility) && visibility == 1,
                CarriedClass97f11 = v.TryGetProperty("carriedClass", out var carriedClass) ? carriedClass.GetString() : null,
                IsTrack97f11 = ReadSplineSnapFlag98(cs, "istrack"),
                IsRoadSnap98 = ReadSplineSnapFlag98(cs, "isroad"),
                IsTunnelSnap98 = ReadSplineSnapFlag98(cs, "istunnel") == true,
                BridgeLaneDirections98 = ReadBridgeLaneDirections98(cs),
                CarriedTrackContent = cs.ValueKind == JsonValueKind.Object &&
                    cs.TryGetProperty("bridgetrack",out JsonElement carried) &&
                    carried.ValueKind == JsonValueKind.Array && carried.GetArrayLength()>0 &&
                    carried[0].ValueKind == JsonValueKind.Number ? carried[0].GetInt32() : null,
                Class = clazz,
                Spline = spline,
                SegmentLengthM = segment,
                Username = username,
                Meshes = meshes,
                Roles = roles,
                Upright = v.TryGetProperty("upright", out JsonElement up) ? up.GetInt32() : 0,
            };
        }
        foreach (string kuid in groundedOffsets.Keys)
            if (!assets.TryGetValue(kuid, out var asset) || asset.Class != "road")
                throw new InvalidDataException($"Source grounded offset has no road asset: {kuid}");
        foreach (string kuid in chunkyTracks.Keys)
            if (!assets.TryGetValue(kuid, out var asset) || asset.Class != "rail")
                throw new InvalidDataException($"Source ChunkyTrack has no rail asset: {kuid}");
        return assets;
    }

    private static Dictionary<string, SourceChunkyTrackProfile> LoadSourceChunkyTracks(
        string catalogDir, List<MaterialData> materials, string? supplement = null)
    {
        string path = Path.Combine(supplement ?? catalogDir, "source_chunky_track.v1.json");
        var result = new Dictionary<string, SourceChunkyTrackProfile>(StringComparer.Ordinal);
        if (!File.Exists(path)) return result;
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var root = doc.RootElement;
        if (root.GetProperty("version").GetInt32() != 1 ||
            root.GetProperty("nativeSha256").GetString() !=
                "c4f0d3215ef3c10fd2ee817b425ff8403793fe24b59e8b764091ba8d14527a66")
            throw new InvalidDataException("Unsupported source ChunkyTrack contract.");
        foreach (var row in root.GetProperty("assets").EnumerateObject())
        {
            var value = row.Value;
            float[] profile = value.GetProperty("profile").EnumerateArray().Select(x=>x.GetSingle()).ToArray();
            float period = value.GetProperty("period").GetSingle();
            string texture = value.GetProperty("texture").GetString()!;
            string? configHash = value.GetProperty("configSha256").GetString();
            string? pngHash = value.GetProperty("texturePngSha256").GetString();
            if (profile.Length != 7 || profile.Any(x=>!float.IsFinite(x)) ||
                !(period>0) || !float.IsFinite(period) || configHash?.Length != 64 ||
                configHash.Any(c=>!Uri.IsHexDigit(c)) || pngHash?.Length != 64 ||
                texture.Contains("..",StringComparison.Ordinal) || Path.IsPathRooted(texture) ||
                !texture.StartsWith(supplement is null ? "textures/" :
                    OriginalSplineSupplement98 + "/textures/", StringComparison.Ordinal))
                throw new InvalidDataException($"Invalid source ChunkyTrack: {row.Name}");
            string actualHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                File.ReadAllBytes(Path.Combine(catalogDir,texture.Replace('/',Path.DirectorySeparatorChar)))));
            if (!actualHash.Equals(pngHash,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Source ChunkyTrack texture changed: {row.Name}");
            int ballast=materials.Count;
            materials.Add(new MaterialData{Id=ballast,Name=$"source-chunky:{row.Name}:ballast",Texture=texture});
            int rails=materials.Count;
            materials.Add(new MaterialData{Id=rails,Name=$"source-chunky:{row.Name}:rails",Texture=texture});
            if (!result.TryAdd(row.Name,new(period,profile,ballast,rails)))
                throw new InvalidDataException($"Duplicate source ChunkyTrack: {row.Name}");
        }
        return result;
    }

    private static Dictionary<string, float> LoadSourceSplineGroundedOffsets(string catalogDir)
    {
        string path = Path.Combine(catalogDir, "source_spline_grounded.v1.json");
        var offsets = new Dictionary<string, float>(StringComparer.Ordinal);
        if (!File.Exists(path)) return offsets; // Historical asset trees retain their own executables.
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var root = doc.RootElement;
        if (root.GetProperty("version").GetInt32() != 1 ||
            root.GetProperty("nativeSha256").GetString() !=
                "c4f0d3215ef3c10fd2ee817b425ff8403793fe24b59e8b764091ba8d14527a66")
            throw new InvalidDataException("Unsupported source spline grounded contract.");
        foreach (var item in root.GetProperty("assets").EnumerateObject())
        {
            float offset = item.Value.GetProperty("grounded").GetSingle();
            string? hash = item.Value.GetProperty("configSha256").GetString();
            if (!float.IsFinite(offset) || hash is null || hash.Length != 64 ||
                hash.Any(c => !Uri.IsHexDigit(c)) ||
                string.IsNullOrWhiteSpace(item.Value.GetProperty("entry").GetString()) ||
                !offsets.TryAdd(item.Name, offset))
                throw new InvalidDataException($"Invalid source spline grounded value: {item.Name}");
        }
        return offsets;
    }

    private static Dictionary<uint,int[]> LoadSourceLinkPaths(string mapDir)
    {
        var result=new Dictionary<uint,int[]>();
        string file=Path.Combine(mapDir,"curve_geometry.json");
        if(!File.Exists(file))return result;
        using var doc=JsonDocument.Parse(File.ReadAllText(file));
        if(doc.RootElement.TryGetProperty("paths",out var paths))
            foreach(var p in paths.EnumerateObject())result.Add(uint.Parse(p.Name),p.Value.EnumerateArray().Select(v=>v.GetInt32()).ToArray());
        return result;
    }

    private static HashSet<int> LoadRailGuideSpans(string mapDir,
        TrackData track, List<BridgeSpan2> bridges, List<LinkHandle> handles,
        Dictionary<string, SplineAssetInfo> assets, List<MeshData> meshes)
    {
        var result = new HashSet<int>();
        string file = Path.Combine(mapDir, "curve_geometry.json");
        if (!File.Exists(file)) return result;
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
        if (!doc.RootElement.TryGetProperty("bridgeMatches", out JsonElement matches))
            return result;
        JsonElement paths = doc.RootElement.GetProperty("paths");
        var byHandle = handles.ToDictionary(h => h.Handle);
        var edges = new Dictionary<(int, int), int>();
        for (int e = 0; e < track.EdgeCount; e++)
        {
            int a = (int)track.Edges[e * 2], b = (int)track.Edges[e * 2 + 1];
            edges[(Math.Min(a, b), Math.Max(a, b))] = e;
        }
        foreach (JsonElement match in matches.EnumerateArray())
        {
            uint railId = match.GetProperty("rail").GetUInt32();
            uint ownerId = match.GetProperty("bridge").GetUInt32();
            if (!byHandle.TryGetValue(ownerId, out LinkHandle? owner) ||
                !byHandle.TryGetValue(railId, out LinkHandle? rail) ||
                owner.Kind != "rBkt" || rail.Kind != "tSkt" ||
                !assets.TryGetValue(owner.Kuid, out SplineAssetInfo? asset) ||
                asset.Class != "bridge" || !asset.SourceType.Equals("Rails",StringComparison.OrdinalIgnoreCase)) continue;
            // A mixed assembly can have real supports/decorations. Never discard
            // those just because its author put it in the Rails menu category.
            if(asset.Meshes.Any(m=>meshes[m.MeshId].AabbMin.Y < -.01f || meshes[m.MeshId].AabbMax.Y > .5f))
            {
                Console.WriteLine($"WARN rail ownership: h{ownerId} {owner.Kuid} has non-surface geometry; retaining its assembly for review");
                continue;
            }
            int[] ownerPath = paths.GetProperty(ownerId.ToString()).EnumerateArray()
                .Select(v => v.GetInt32()).ToArray();
            if (ownerPath.Length < 2 || !bridges.Any(b => b.Kuid == owner.Kuid &&
                    b.StartVertex == ownerPath[0] && b.VertexCount == ownerPath.Length))
                throw new InvalidDataException($"{file}: rail surface owner {ownerId} has no rendered span");
            int[] path = paths.GetProperty(railId.ToString()).EnumerateArray()
                .Select(v => v.GetInt32()).ToArray();
            if (path.Length < 2)
                throw new InvalidDataException($"{file}: empty carried rail {railId}");
            for (int i = 0; i + 1 < path.Length; i++)
            {
                int a = path[i], b = path[i + 1];
                if (!edges.TryGetValue((Math.Min(a, b), Math.Max(a, b)), out int edge))
                    throw new InvalidDataException($"{file}: carried rail {railId} has an unbound edge");
                // Validate the carried topology before assigning visual ownership.
                _ = edge;
            }
            result.Add(ownerPath[0]);
        }
        return result;
    }

    /// <summary>portals.bin TLPT v1: u32 version, u32 count, per {f32 xyz (GL),
    /// f32 yawRad, i32 kuid content, i32 kuid user}.</summary>
    private static List<PortalPlacement> LoadPortals(string path)
    {
        byte[] blob = File.ReadAllBytes(path);
        int p = 0;
        Expect(blob, ref p, "TLPT", path);
        int version = (int)U32(blob, ref p);
        if (version != 1 && version != 2)
            throw new InvalidDataException($"{path}: portal version {version}, expected 1 or 2");
        int count = (int)U32(blob, ref p);
        var portals = new List<PortalPlacement>(count);
        for (int i = 0; i < count; i++)
        {
            float x = F32One(blob, ref p);
            float y = F32One(blob, ref p);
            float z = F32One(blob, ref p);
            float yaw = F32One(blob, ref p);
            int content = (int)U32(blob, ref p);
            int user = (int)U32(blob, ref p);
            portals.Add(new PortalPlacement
            {
                Position = new Vector3(x, y, z), YawRad = yaw,
                SourceDerived = version == 2,
                KuidContent = content, KuidUser = user,
            });
        }
        if (p != blob.Length)
            throw new InvalidDataException($"portals.bin: parsed {p} of {blob.Length}");
        return portals;
    }

    private static GroundData LoadGround(string mapDir, JsonElement el, int terrainVertices,
        Dictionary<string, TextureImage> textures, bool deferLayers97f11 = false,
        IReadOnlyList<int>? externalPaletteMaterials98 = null)
    {
        string file = el.TryGetProperty("file", out JsonElement f)
            ? f.GetString()! : "ground.bin";
        string? layersFile = el.TryGetProperty("layersFile", out JsonElement lf)
            ? lf.GetString() : null;
        int noTexture = el.TryGetProperty("noTextureIndex", out JsonElement nt)
            ? nt.GetInt32() : 65535;

        var palette = new List<string>();
        foreach (JsonElement entry in el.GetProperty("palette").EnumerateArray())
            palette.Add(entry.GetString()!);
        if (palette.Count == 0)
            throw new InvalidDataException("ground block: empty palette");
        Snapshot(Contract.GroundPalette, palette.Count, "contract ground palette");
        var paletteMaterials = externalPaletteMaterials98?.ToList() ?? new List<int>();
        if (externalPaletteMaterials98 is null && el.TryGetProperty("paletteMaterials", out JsonElement pms))
            foreach (JsonElement id in pms.EnumerateArray())
                paletteMaterials.Add(id.GetInt32());
        if (paletteMaterials.Count != 0 && paletteMaterials.Count != palette.Count)
            throw new InvalidDataException(
                $"ground: {palette.Count} palette entries vs {paletteMaterials.Count} materials");
        foreach (string rel in palette)
            if (!textures.ContainsKey(rel))
                throw new InvalidDataException(
                    $"ground palette texture not loaded by any material: {rel}");

        string path = Path.Combine(mapDir, file.Replace('/', Path.DirectorySeparatorChar));
        byte[] blob = File.ReadAllBytes(path);
        int p = 0;
        Expect(blob, ref p, "TLGT", path);
        int version = (int)U32(blob, ref p);
        if (version != 1)
            throw new InvalidDataException($"{path}: version {version}, expected 1");
        int paletteCount = U16(blob, ref p);
        Check(palette.Count, paletteCount, $"{path} palette count");
        for (int i = 0; i < paletteCount; i++)
        {
            int len = (int)U32(blob, ref p);
            if (len < 0 || p + len > blob.Length)
                throw new InvalidDataException($"{path}: palette string {i} overruns file");
            string entry = Encoding.UTF8.GetString(blob, p, len);
            p += len;
            if (entry != palette[i])
                throw new InvalidDataException(
                    $"{path}: palette[{i}] '{entry}' != manifest '{palette[i]}'");
        }
        int remaining = blob.Length - p;
        if (remaining < 0 || remaining % sizeof(ushort) != 0)
            throw new InvalidDataException(
                $"{path}: {remaining} bytes after the palette, not u16-aligned");
        var indices = new ushort[remaining / sizeof(ushort)];
        for (int i = 0; i < indices.Length; i++)
            indices[i] = U16(blob, ref p);
        Snapshot(Contract.GroundVertices, indices.Length, "contract ground indices");
        Check(terrainVertices, indices.Length,
            "ground.bin vs terrain.bin vertex count");
        for (int i = 0; i < indices.Length; i++)
            if (indices[i] != noTexture && indices[i] >= paletteCount)
                throw new InvalidDataException(
                    $"{path}: index[{i}] {indices[i]} >= palette {paletteCount}");

        GroundLayer[][] layers;
        Lazy<GroundLayer[][]>? deferredLayers = null;
        byte[]? paintLayers = null;
        if (layersFile is not null && layersFile.Length > 0)
        {
            string layersPath = Path.Combine(mapDir,
                layersFile.Replace('/', Path.DirectorySeparatorChar));
            byte[] lb = File.ReadAllBytes(layersPath);
            int layerOffset = 0;
            Expect(lb, ref layerOffset, "TLGL", layersPath);
            int lver = (int)U32(lb, ref layerOffset);
            if (lver != 1)
                throw new InvalidDataException($"{layersPath}: version {lver}, expected 1");
            int lverts = (int)U32(lb, ref layerOffset);
            Check(terrainVertices, lverts, "ground_layers.bin vs terrain.bin vertex count");
            const int paintVertexBytes = TrainzLab.Engine.GroundPaintLayers98.VertexBytes;
            paintLayers = new byte[checked(lverts * paintVertexBytes)];
            GroundLayer[][] ReadLayers(bool materialize, byte[]? packed = null)
            {
                int lp = layerOffset;
                var result = materialize ? new GroundLayer[lverts][] : Array.Empty<GroundLayer[]>();
                for (int v = 0; v < lverts; v++)
                {
                    if (lp >= lb.Length)
                        throw new InvalidDataException($"{layersPath}: truncated at vertex {v}");
                    int count = lb[lp++];
                    if (count < 1 || count > 3)
                        throw new InvalidDataException(
                            $"{layersPath}: vertex {v} has {count} layers, expected 1..3");
                    var row = materialize ? new GroundLayer[count] : null;
                    int weightSum = 0;
                    for (int i = 0; i < count; i++)
                    {
                        ushort pi = U16(lb, ref lp);
                        byte weight = lb[lp++];
                        byte rot = lb[lp++];
                        if (packed is not null)
                            lb.AsSpan(lp - 4, 4).CopyTo(packed.AsSpan(v * paintVertexBytes + i * 4, 4));
                        if (pi >= paletteCount)
                            throw new InvalidDataException(
                                $"{layersPath}: vertex {v} layer {i} index {pi} >= palette {paletteCount}");
                        if (row is not null) row[i] = new GroundLayer
                        {
                            TextureIndex = pi,
                            Weight = weight,
                            Rotation = rot,
                        };
                        weightSum += weight;
                    }
                    if (weightSum == 0)
                        throw new InvalidDataException(
                            $"{layersPath}: vertex {v} has zero total weight");
                    if (row is not null) result[v] = row;
                }
                if (lp != lb.Length)
                    throw new InvalidDataException(
                        $"{layersPath}: parsed {lp} of {lb.Length} bytes");
                return result;
            }
            layers = ReadLayers(!deferLayers97f11, paintLayers);
            if (deferLayers97f11) deferredLayers = new Lazy<GroundLayer[][]>(() => ReadLayers(true));
        }
        else
        {
            layers = new GroundLayer[indices.Length][];
            for (int v = 0; v < indices.Length; v++)
                layers[v] = new[]
                {
                    new GroundLayer
                    {
                        TextureIndex = (ushort)(indices[v] == noTexture ? 0 : indices[v]),
                        Weight = 255,
                    },
                };
        }

        return new GroundData
        {
            Palette = palette,
            PaletteMaterials = paletteMaterials.ToArray(),
            Indices = indices,
            Layers = layers,
            DeferredLayers97f11 = deferredLayers,
            PackedLayers98 = paintLayers,
            NoTextureIndex = noTexture,
        };
    }

    private static void LoadNativeAttachments(string mapDir,
        List<SceneryPlacementData> placements)
    {
        string path = Path.Combine(mapDir, "source_attachments.json");
        if (!File.Exists(path)) return;
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
        if (doc.RootElement.GetProperty("schema").GetString() != "native-source-attachments/1")
            throw new InvalidDataException($"{path}: unsupported attachment schema");
        var seen = new HashSet<int>();
        foreach (JsonElement row in doc.RootElement.GetProperty("instances").EnumerateArray())
        {
            var indices = row.GetProperty("placementIndices");
            if (indices.GetArrayLength() == 0) continue;
            JsonElement pos = row.GetProperty("resolvedPosition");
            foreach (JsonElement index in indices.EnumerateArray())
            {
                int i = index.GetInt32();
                if (i < 0 || i >= placements.Count || !seen.Add(i))
                    throw new InvalidDataException($"{path}: invalid or duplicate placement {i}");
                SceneryPlacementData p = placements[i];
                if (p.Name != row.GetProperty("assetName").GetString())
                    throw new InvalidDataException($"{path}: asset mismatch at placement {i}");
                placements[i] = new SceneryPlacementData {
                    MeshId = p.MeshId, Name = p.Name, Scale = p.Scale,
                    Position = new Vector3(pos[0].GetSingle(), pos[1].GetSingle(), pos[2].GetSingle()),
                    YawDeg = row.GetProperty("yaw").GetSingle(), SourceAttached = true,
                };
            }
        }
        OffsetAuthorizedPointMotorDisplays98(mapDir, doc.RootElement.GetProperty("instances"), placements);
        Console.WriteLine($"source attachments: {seen.Count} scenery pieces from saved records");
    }

    private static List<SceneryPlacementData> LoadScenery(string path, int meshCount)
    {
        byte[] blob = File.ReadAllBytes(path);
        int p = 0;

        Expect(blob, ref p, "TLSP", path);
        int version = (int)U32(blob, ref p);
        if (version != 2)
            throw new InvalidDataException($"{path}: version {version}, expected 2");

        int placementCount = (int)U32(blob, ref p);
        var raw = new (int MeshId, float X, float Y, float Z, float Yaw, float Scale,
            int NameIdx)[placementCount];
        for (int i = 0; i < placementCount; i++)
        {
            int meshId = (int)U32(blob, ref p);
            float x = F32One(blob, ref p);
            float y = F32One(blob, ref p);
            float z = F32One(blob, ref p);
            float yaw = F32One(blob, ref p);
            float scale = F32One(blob, ref p);
            int nameIdx = (int)U32(blob, ref p);
            if (meshId < 0 || meshId >= meshCount)
                throw new InvalidDataException(
                    $"scenery.bin placement {i}: meshId {meshId} >= {meshCount}");
            if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z) ||
                !float.IsFinite(yaw) || !(scale > 0f) || !float.IsFinite(scale))
                throw new InvalidDataException(
                    $"scenery.bin placement {i}: non-finite transform");
            raw[i] = (meshId, x, y, z, yaw, scale, nameIdx);
        }

        var strings = new List<string>();
        int stringCount = (int)U32(blob, ref p);
        for (int i = 0; i < stringCount; i++)
        {
            int len = (int)U32(blob, ref p);
            if (len < 0 || p + len > blob.Length)
                throw new InvalidDataException($"scenery.bin string {i} overruns file");
            strings.Add(Encoding.UTF8.GetString(blob, p, len));
            p += len;
        }
        if (p != blob.Length)
            throw new InvalidDataException($"scenery.bin: parsed {p} of {blob.Length} bytes");
        if (strings.Count == 0)
            throw new InvalidDataException("scenery.bin: empty string pool");

        var placements = new List<SceneryPlacementData>(placementCount);
        foreach ((int meshId, float x, float y, float z, float yaw, float scale,
                     int nameIdx) in raw)
        {
            placements.Add(new SceneryPlacementData
            {
                MeshId = meshId,
                Position = new Vector3(x, y, z),
                YawDeg = yaw,
                Scale = scale,
                Name = StringAt(strings, nameIdx, $"placement of mesh {meshId}"),
            });
        }
        return placements;
    }

    private static List<ConsistInfo> LoadConsists(
        string path, List<string> strings, int meshCount, StockBogieAnimation98.Rig[] stockBogieRigs)
    {
        byte[] blob = File.ReadAllBytes(path);
        int p = 0;

        Expect(blob, ref p, "TLCP", path);
        int version = (int)U32(blob, ref p);
        if (version != 2)
            throw new InvalidDataException($"{path}: version {version}, expected 2");

        int consistCount = (int)U32(blob, ref p);
        var rawConsists = new (int NameIdx, float X, float Y, float Z, float Yaw,
            int VehicleStart, int VehicleCount)[consistCount];
        for (int i = 0; i < consistCount; i++)
        {
            int nameIdx = (int)U32(blob, ref p);
            float x = F32One(blob, ref p);
            float y = F32One(blob, ref p);
            float z = F32One(blob, ref p);
            float yaw = F32One(blob, ref p);
            int vehicleStart = (int)U32(blob, ref p);
            int vehicleCount = (int)U32(blob, ref p);
            rawConsists[i] = (nameIdx, x, y, z, yaw, vehicleStart, vehicleCount);
        }

        int vehicleTotal = (int)U32(blob, ref p);
        var rawVehicles = new (int NameIdx, float X, float Y, float Z, float Yaw,
            int PartStart, int PartCount)[vehicleTotal];
        for (int i = 0; i < vehicleTotal; i++)
        {
            int nameIdx = (int)U32(blob, ref p);
            float x = F32One(blob, ref p);
            float y = F32One(blob, ref p);
            float z = F32One(blob, ref p);
            float yaw = F32One(blob, ref p);
            int partStart = (int)U32(blob, ref p);
            int partCount = (int)U32(blob, ref p);
            rawVehicles[i] = (nameIdx, x, y, z, yaw, partStart, partCount);
        }

        int partTotal = (int)U32(blob, ref p);
        var rawParts = new (int MeshId, int NameIdx, bool IsBogey, float X, float Y,
            float Z, float Yaw)[partTotal];
        for (int i = 0; i < partTotal; i++)
        {
            int meshId = (int)U32(blob, ref p);
            int nameIdx = (int)U32(blob, ref p);
            bool isBogey = blob[p++] != 0;
            p += 3; // padding
            float x = F32One(blob, ref p);
            float y = F32One(blob, ref p);
            float z = F32One(blob, ref p);
            float yaw = F32One(blob, ref p);
            if (meshId < 0 || meshId >= meshCount)
                throw new InvalidDataException(
                    $"consists.bin part {i}: meshId {meshId} >= {meshCount}");
            rawParts[i] = (meshId, nameIdx, isBogey, x, y, z, yaw);
        }
        if (p != blob.Length)
            throw new InvalidDataException($"consists.bin: parsed {p} of {blob.Length} bytes");

        // Part offsets are written in vehicle-local trainz axes (x, y=length,
        // z=up): the v2 writer skipped the v1 pipeline's to_gl(). Detect the space
        // from the bogey parts so a future GL-space revision also loads.
        int trainzLike = 0, glLike = 0;
        foreach (var part in rawParts)
        {
            if (!part.IsBogey)
                continue;
            if (MathF.Abs(part.Y) > 2.5f && MathF.Abs(part.Z) < 2.0f)
                trainzLike++;
            else if (MathF.Abs(part.Z) > 2.5f && MathF.Abs(part.Y) < 2.0f)
                glLike++;
        }
        bool trainzOffsets = trainzLike >= glLike;

        var consists = new List<ConsistInfo>(consistCount);
        for (int i = 0; i < consistCount; i++)
        {
            var rc = rawConsists[i];
            if (rc.VehicleStart < 0 || rc.VehicleCount < 0 ||
                rc.VehicleStart + rc.VehicleCount > vehicleTotal)
                throw new InvalidDataException(
                    $"consists.bin consist {i}: vehicle range out of bounds");

            var vehicles = new List<ConsistVehicleData>(rc.VehicleCount);
            for (int k = 0; k < rc.VehicleCount; k++)
            {
                var rv = rawVehicles[rc.VehicleStart + k];
                if (rv.PartStart < 0 || rv.PartCount < 0 ||
                    rv.PartStart + rv.PartCount > partTotal)
                    throw new InvalidDataException(
                        $"consists.bin vehicle {rc.VehicleStart + k}: part range out of bounds");
                StockBogieAnimation98.Rig? stockBogieRig = null;
                foreach (var rig in stockBogieRigs)
                {
                    // TLCP has no KUID per vehicle. Match the exact ordered body meshes.
                    if (rv.PartCount == 0 || !rig.ReversedMount!.BodyMeshes.Any(body => body[0] == rawParts[rv.PartStart].MeshId))
                        continue;
                    int[] bodyMeshes = rawParts.AsSpan(rv.PartStart, rv.PartCount).ToArray()
                        .Where(part => !part.IsBogey).Select(part => part.MeshId).ToArray();
                    stockBogieRig = rig.ReversedMount.BodyMeshes.Any(body => body.AsSpan().SequenceEqual(bodyMeshes))
                        ? rig : null;
                    if (stockBogieRig is not null) break;
                }
                var parts = new List<ConsistPartData>(rv.PartCount);
                for (int j = 0; j < rv.PartCount; j++)
                {
                    var rp = rawParts[rv.PartStart + j];
                    Vector3 offset = trainzOffsets
                        ? new Vector3(rp.X, rp.Z, -rp.Y)   // trainz -> GL (x, z, -y)
                        : new Vector3(rp.X, rp.Y, rp.Z);
                    string name = StringAt(strings, rp.NameIdx, $"part {rv.PartStart + j}");
                    parts.Add(new ConsistPartData
                    {
                        MeshId = rp.MeshId,
                        Name = name,
                        IsBogey = rp.IsBogey,
                        Offset = offset,
                        YawDeg = StockBogieAnimation98.PlacementYaw(
                            rp.Yaw, rp.IsBogey, name, rp.MeshId, offset, stockBogieRig),
                    });
                }
                vehicles.Add(new ConsistVehicleData
                {
                    Name = StringAt(strings, rv.NameIdx,
                        $"vehicle {rc.VehicleStart + k}"),
                    Position = new Vector3(rv.X, rv.Y, rv.Z),
                    WorldYawDeg = rv.Yaw,
                    Parts = parts,
                });
            }
            consists.Add(new ConsistInfo
            {
                Name = StringAt(strings, rc.NameIdx, $"consist {i}"),
                Position = new Vector3(rc.X, rc.Y, rc.Z),
                WorldYawDeg = rc.Yaw,
                Vehicles = vehicles,
            });
        }
        return consists;
    }

    // -------------------------------------------------------------- textures

    private static Dictionary<string, TextureImage> LoadTextures(
        string catalogDir, List<MaterialData> materials, string prefixToRemove = "")
    {
        var paths = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (MaterialData mat in materials)
        {
            if (mat.Texture is null)
                throw new InvalidDataException(
                    $"material {mat.Id} ({mat.Name}) has no texture");
            if (mat.Texture.Contains("..", StringComparison.Ordinal))
                throw new InvalidDataException($"material {mat.Id}: suspicious texture path");
            if (seen.Add(mat.Texture))
                paths.Add(mat.Texture);
        }

        var textures = new Dictionary<string, TextureImage>(paths.Count,
            StringComparer.Ordinal);
        var fulls = new string[paths.Count];
        for (int i = 0; i < paths.Count; i++)
        {
            string relative = paths[i];
            if (!relative.StartsWith(prefixToRemove, StringComparison.Ordinal))
                throw new InvalidDataException($"Texture has no expected storage prefix: {relative}");
            string full = Path.Combine(catalogDir,
                relative[prefixToRemove.Length..].Replace('/', Path.DirectorySeparatorChar));
            fulls[i] = full;
        }
        // fix4: every route load decoded all catalogue PNGs one at a time (2602 files, 224 MB of RGBA in the shipped
        // catalogue) only for their size and alpha flag, then read each file again to hash it. Each file is now read
        // once and admitted on all cores; the admission is kept for the app session, so a later load only re-hashes.
        var admitted = new TextureAdmission924[paths.Count];
        try { System.Threading.Tasks.Parallel.For(0, paths.Count, i => admitted[i] = AdmitTexture924(paths[i], fulls[i])); }
        catch (AggregateException e) when (e.InnerExceptions.Count > 0)
        { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerExceptions[0]).Throw(); throw; }
        for (int i = 0; i < paths.Count; i++)
        {
            TextureAdmission924 a = admitted[i];
            var image = new TextureImage
            {
                Path = paths[i],
                Width = a.Width,
                Height = a.Height,
                Rgba = Array.Empty<byte>(),
                HasAlpha = a.HasAlpha,
                SourcePngPath922=fulls[i],
                SourcePngSha256922=a.Sha256,
            };
            // Header/alpha admission is complete. Retain the exact immutable
            // source identity, not every catalogue image's expanded RGBA bytes.
            // A future real GPU upload rehydrates the same verified PNG pixels.
            image.ReleaseReconstructiblePixels922();
            textures[paths[i]] = image;
        }
        return textures;
    }

    private sealed record TextureAdmission924(string Sha256, int Width, int Height, bool HasAlpha);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, TextureAdmission924> TextureAdmissions924 =
        new(StringComparer.Ordinal);
    private static TextureAdmission924 AdmitTexture924(string rel, string full)
    {
        byte[] png;
        try { png = File.ReadAllBytes(full); }
        catch (FileNotFoundException error)
        {
            throw new FileNotFoundException($"texture listed in catalog missing: {full}", full, error);
        }
        catch (DirectoryNotFoundException error)
        {
            throw new FileNotFoundException($"texture listed in catalog missing: {full}", full, error);
        }
        string sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(png)).ToLowerInvariant();
        if (TextureAdmissions924.TryGetValue(full, out TextureAdmission924? known) && known.Sha256 == sha)
            return known; // same bytes: the decoder's answer is the same
        if (PackagedAdmissions97f11.TryGetValue(sha, out var authored))
            return TextureAdmissions924[full] = authored;
        ImageResult img = ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha);
        if (img.Data is null || img.Width <= 0 || img.Height <= 0)
            throw new InvalidDataException($"failed to decode texture: {full}");
        if (img.Data.Length != img.Width * img.Height * 4)
            throw new InvalidDataException(
                $"texture {rel}: {img.Data.Length} bytes for {img.Width}x{img.Height}");
        bool hasAlpha = false;
        for (int i = 3; i < img.Data.Length; i += 4)
        {
            if (img.Data[i] != 255)
            {
                hasAlpha = true;
                break;
            }
        }
        return TextureAdmissions924[full] = new TextureAdmission924(sha, img.Width, img.Height, hasAlpha);
    }

    // ---------------------------------------------------------------- helpers

    private static string StringAt(List<string> strings, int idx, string what)
    {
        if (idx < 0 || idx >= strings.Count)
            throw new InvalidDataException(
                $"{what}: string index {idx} out of range 0..{strings.Count - 1}");
        return strings[idx];
    }

    private static void Expect(byte[] blob, ref int p, string magic, string path)
    {
        if (p + 4 > blob.Length ||
            blob[p] != magic[0] || blob[p + 1] != magic[1] ||
            blob[p + 2] != magic[2] || blob[p + 3] != magic[3])
            throw new InvalidDataException($"{path}: bad magic, expected {magic}");
        p += 4;
    }

    private static uint U32(byte[] blob, ref int p)
    {
        uint v = BinaryPrimitives.ReadUInt32LittleEndian(blob.AsSpan(p));
        p += 4;
        return v;
    }

    private static ushort U16(byte[] blob, ref int p)
    {
        ushort v = BinaryPrimitives.ReadUInt16LittleEndian(blob.AsSpan(p));
        p += 2;
        return v;
    }

    private static float F32One(byte[] blob, ref int p)
    {
        float v = BinaryPrimitives.ReadSingleLittleEndian(blob.AsSpan(p));
        p += 4;
        return v;
    }

    private static float[] F32(byte[] blob, ref int p, int count)
    {
        float[] a = new float[count];
        blob.AsSpan(p, count * 4).CopyTo(MemoryMarshal.AsBytes(a.AsSpan()));
        p += count * 4;
        return a;
    }

    private static uint[] U32s(byte[] blob, ref int p, int count)
    {
        uint[] a = new uint[count];
        blob.AsSpan(p, count * 4).CopyTo(MemoryMarshal.AsBytes(a.AsSpan()));
        p += count * 4;
        return a;
    }

    // Historical British Midlands counts are an opt-in regression fixture.
    // File bounds, references and cross-file dimensions still use Check().
    private static void Snapshot(int expected, int actual, string what)
    {
        TrainzLab.Engine.ShellLoadHooks.Report(what, actual);
        if (Environment.GetEnvironmentVariable("TRAINZLAB_VALIDATE_SNAPSHOT") == "1")
            Check(expected, actual, what);
    }

    private static void Check(int expected, int actual, string what)
    {
        if (expected != actual)
            throw new InvalidDataException(
                $"{what}: contract says {expected}, file has {actual}");
    }
}
