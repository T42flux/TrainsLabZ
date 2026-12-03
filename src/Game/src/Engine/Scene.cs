using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Material resolved to GPU state: base colour tint, texture, culling.</summary>
public sealed class SceneMaterial
{
    public Vector3 AmbientRatio { get; init; } = Vector3.One;
    public Vector3 Emissive { get; init; } = Vector3.Zero;
    internal ClassicSceneryLighting98? ClassicLighting98 { get; init; }
    internal WorldMaterialFinish97f12? Finish97f12 { get; init; }
    internal Texture? FinishTexture97f12 { get; init; }
    internal StockBumpSurface98? StockBump98 { get; init; }
    public bool TextureAlphaIsOpacity { get; init; } = true;
    internal bool Unlit98 { get; init; }
    internal bool AmbientOnly98 { get; init; }
    public required int Id { get; init; }
    public required string Name { get; init; }
    private Texture? _texture;
    public Texture? Texture { get => _texture; init => _texture = value; }
    internal SceneMaterial WithNumberTexture98(Texture texture)
    {
        var material = (SceneMaterial)MemberwiseClone();
        material._texture = texture;
        material._alphaCut = TextureAlphaIsOpacity && texture.HasAlpha && BaseColor.W >= 1f;
        return material;
    }
    public Vector4 BaseColor { get; init; } = Vector4.One;
    public bool DoubleSided { get; init; }
    public bool Blend { get; init; }       // baseColor.a < 1 -> alpha blend
    private bool _alphaCut;
    public bool AlphaCut { get => _alphaCut; init => _alphaCut = value; }    // texture carries meaningful alpha
    internal bool SunShadowAlphaCaster98 { get; init; }
    internal bool SuppressSunShadow98 { get; init; }
    /// <summary>Signal asset material: the head textures carry the G/A/R lamp
    /// circles as their only saturated pixels. The shader boosts those so the
    /// aspect reads lit (round 6 lights fix).</summary>
    public bool SignalGlow { get; init; }
    /// <summary>Lamp asset material (report 25 lights extension): the opaque
    /// texture keeps the lamp bulb (saturated) or the near-white lamp strip as
    /// its only bright texels. The shader boosts those; posts and walls stay
    /// grey.</summary>
    public bool LampGlow { get; init; }
    /// <summary>Corona / light-cone material: the glow lives in the texture's
    /// alpha channel (station light cones, corona strips, silo night lights).
    /// Drawn unshaded and blended additively so it reads as emission, not
    /// paint.</summary>
    public bool AdditiveGlow { get; init; }
}

/// <summary>All placements of one shared catalog mesh, drawn instanced.</summary>
public sealed class SceneryBatch
{
    public required InstancedMesh Mesh { get; init; }
    public required SceneMaterial Material { get; init; }
    public required Matrix4[] Models { get; init; }
    public required Vector3[] WorldMin { get; init; }
    public required Vector3[] WorldMax { get; init; }
    public required string MeshName { get; init; }
    public int Count => Models.Length;
    public bool[]? HiddenSlots89 {get;set;}
#if TRAINZLAB_SURVEYOR_90S1
    // Exact original slots are replaced by actual current editor instances.
    // Other shared-mesh occurrences retain their original lifetime/batch.
    internal bool[]? SurveyorReplacedSlots21;
    internal ClassicSceneryDetailInstance98.Slot?[]? ClassicDetailSlots98;
    internal bool[]? SurveyorOriginalHiddenSlots26;
    internal Dictionary<int,Matrix4>? SurveyorTracksideMoves98;
    internal Dictionary<int,Matrix4>? SurveyorTracksidePreview98;
    internal bool SurveyorTracksideTransformed98 => SurveyorTracksideMoves98 is { Count: > 0 } ||
        SurveyorTracksidePreview98 is { Count: > 0 };
#endif
}

/// <summary>World anchor of one script-driven signal lamp (report 33): the
/// signal's head position, resolved from the scenery placements whose mesh
/// name matches the asset. Purely visual; the aspect colour comes from the
/// VM sidecar each frame.</summary>
public sealed class SignalLampAnchor
{
    public required int ObjId { get; init; }
    public required Vector3 Position { get; init; }
    public Vector3? Facing { get; init; }
}

/// <summary>Round 55: one animatable crossing barrier gate. The gate's catalog
/// mesh is in bone space; <see cref="Placement"/> is the crossing placement
/// transform (scale * yaw * position, with the source rCbo yaw applied) and
/// <see cref="Frames"/> the decoded source KIN frames (frame 0 = closed bind,
/// last frame = open).</summary>
public sealed class CrossingGate
{
    public required string Kuid { get; init; }
    public required string Bone { get; init; }
    public required SceneryBatch Batch { get; init; }
    public required int Slot { get; init; }
    public required Matrix4 Placement { get; init; }
    public required Matrix4[] Frames { get; init; }
    public required Vector3 AabbMin { get; init; }
    public required Vector3 AabbMax { get; init; }
    internal int? PublishedPhaseBits98 { get; set; }
}

/// <summary>One placed crossing: its gates and the live barrier phase
/// (0 = closed bind .. Frames-1 = open, at the source animation rate).</summary>
public sealed class CrossingVisual
{
    public required string Kuid { get; init; }
    public required string Username { get; init; }
    public required Vector3 Position { get; init; }
    public required int FrameCount { get; init; }
    public required float FramesPerSecond { get; init; }
    public List<CrossingGate> Gates { get; } = new();
    internal string? NativeOwner98 { get; init; }
    internal float? NativeDuration98 { get; init; }
    internal int OpenPhase98 => NativeDuration98.HasValue ? FrameCount : FrameCount - 1;
    public float Phase { get; set; }
    public bool Closed { get; set; } = true;
    public int Updates { get; set; }
}

/// <summary>One body/bogey part of one vehicle at its resolved world transform.
/// <see cref="LocalModel"/> / <see cref="LocalMin"/> / <see cref="LocalMax"/>
/// keep the part-local data so the sim can recompute the world transform while
/// the train moves (report 21); viewer mode never touches them.</summary>
public sealed class ConsistDraw
{
    internal bool LodHidden { get; set; }
    internal ConsistDraw[]? LodAlternates { get; set; }
    /// <summary>Ordered source mesh-table world instances. Null retains the
    /// single Model path; an empty list means no visible source instance.
    /// Instances share this exact geometry/material, never animation clocks.</summary>
    public IReadOnlyList<Matrix4>? SourceInstanceModels {get;set;}
    /// <summary>Per-draw rigid bone pose, separate for each shared mesh occurrence.</summary>
    public Matrix4 BoneMatrix {get;set;}=Matrix4.Identity;
    public bool Hidden { get; set; }
    public required Mesh Mesh { get; init; }
    internal SceneMaterial OriginalMaterial98 { get; private init; } = null!;
    internal SceneMaterial? NumberMaterial98 { get; set; }
    public required SceneMaterial Material { get => NumberMaterial98 ?? OriginalMaterial98; init => OriginalMaterial98 = value; }
    public required Matrix4 Model { get; set; }
    public required string Name { get; init; }
    public required bool IsBogey { get; init; }
    internal int StockMeshId98 { get; init; } = -1;
    internal bool QueueInstanceCargo98 { get; init; }
    private Vector3 _worldMin,_worldMax;
    private IDeferredDrawBounds? _deferredBounds;
    private bool _minDeferred,_maxDeferred;
    public required Vector3 WorldMin {get{ResolveDeferredBounds();return _worldMin;}set{_worldMin=value;_minDeferred=false;if(!_maxDeferred)_deferredBounds=null;}}
    public required Vector3 WorldMax {get{ResolveDeferredBounds();return _worldMax;}set{_worldMax=value;_maxDeferred=false;if(!_minDeferred)_deferredBounds=null;}}
    internal void DeferBounds(IDeferredDrawBounds bounds){_deferredBounds=bounds;_minDeferred=_maxDeferred=true;}
    internal void ResolveDeferredBounds()
    {
        if(_deferredBounds is not {} pending)return;
        var bounds=pending.ResolveBounds();
        if(_minDeferred)_worldMin=bounds.Min;if(_maxDeferred)_worldMax=bounds.Max;
        _minDeferred=_maxDeferred=false;_deferredBounds=null;
    }
    /// <summary>Part-local matrix: RotY(part yaw) * Translate(part offset).</summary>
    public required Matrix4 LocalModel { get; init; }
    public required Vector3 LocalMin { get; init; }
    public required Vector3 LocalMax { get; init; }
}

/// <summary>One of the three v3 consists, with all vehicle parts resolved.</summary>
public sealed class ConsistInstance
{
    public bool Hidden { get; set; }
    public required string Name { get; init; }
    public required Vector3 Anchor { get; init; }
    public required int VehicleCount { get; init; }
    public required int ReversedVehicles { get; init; }
    public required List<ConsistDraw> Parts { get; init; }
    /// <summary>Per-vehicle part ranges into <see cref="Parts"/> (vehicles are
    /// appended in order, so each range is contiguous).</summary>
    public required int[] VehiclePartStarts { get; init; }
    public required int[] VehiclePartCounts { get; init; }
    /// <summary>CAB-CATALOGUE: the vehicle name of every consist slot, parallel to
    /// <see cref="VehiclePartStarts"/>. This is the identity the archive's
    /// config.chump interior declaration is keyed on.</summary>
    public string[] VehicleNames { get; init; } = Array.Empty<string>();
    internal (TrackPose? Pose, TrackNetwork? Network, bool OffTrack)[]? ShadowSupports98 { get; set; }
    internal void SetShadowSupport98(int vehicle, TrackPose? pose, TrackNetwork? network, bool offTrack = false)
    {
        ShadowSupports98 ??= new (TrackPose?, TrackNetwork?, bool)[VehicleCount];
        ShadowSupports98[vehicle] = (pose, network, offTrack);
    }

    public int PartCount => Parts.Count;
    public int BogeyCount => Parts.Count(p => p.IsBogey);

    /// <summary>Consist slot owning one part index (bodies and bogeys alike).</summary>
    public int VehicleIndexForPart(int partIndex)
    {
        if (VehiclePartStarts.Length == 0)
            return 0;
        int lo = 0, hi = VehiclePartStarts.Length - 1, found = 0;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (VehiclePartStarts[mid] <= partIndex)
            {
                found = mid;
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }
        return found;
    }

    public string VehicleName(int vehicleIndex) =>
        VehicleNames.Length == 0 ? Name
            : VehicleNames[Math.Clamp(vehicleIndex, 0, VehicleNames.Length - 1)];
}

/// <summary>
/// Owns the loaded scene translated to GPU resources: ground-splatted terrain,
/// ballast bed + textured rails + instanced sleepers, instanced scenery batches
/// and all 3 consists. All exported v3 transforms are used directly.
/// </summary>
public sealed partial class Scene : IDisposable
{
    private readonly Dictionary<(int Consist,int Vehicle),GameplayNativeActor> _nativeActors = new();
    private GameplayNativeActor NativeActor(int consistIndex,int vehicleIndex)
    {
        var key=(consistIndex,vehicleIndex);
        if(!_nativeActors.TryGetValue(key,out var actor))
        {
            var consist=Consists[consistIndex];int start=consist.VehiclePartStarts[vehicleIndex];
            // build97-fix9: a part the selected original LOD level does not use stays hidden when the actor shows the car
            actor=new(consist.VehiclePartCounts[vehicleIndex],(index,visible)=>consist.Parts[start+index].Hidden=!visible);
            _nativeActors.Add(key,actor);
            actor.SetVisible(!consist.Parts.Skip(start).Take(consist.VehiclePartCounts[vehicleIndex]).All(p=>p.Hidden));
        }
        return actor;
    }
    /// <summary>Ground palette tiling: one texture repeat per this many metres,
    /// matching the native terrain vertex grid (72 cells x 10 m per 720 m
    /// section) so palette patterns align with the splat grid.</summary>
    public const float GroundTileMetres = 10f;

    private const int TerrainSectionGrid = 73;
    private const int TerrainVertexFloats = 12; // pos3 nrm3 col3 splatUv2 section1

    /// <summary>Ground blend packing: every palette texture owns one weight
    /// channel; 4 channels pack into one RGBA8 texel and 8 array layers (per
    /// section) cover the 32-slot palette budget. The fields are rebuilt as
    /// per-texture sums, so no nearest-index snapping exists anymore.</summary>
    public int GroundWeightLayers { get; private set; } = 8;
    public GroundWeightAtlas922? GroundWeightAtlasLayout922 { get; private set; }

    public SceneAssets Assets { get; }
    public TrainzLab.Engine.Surveyor.SceneIntegration.SurveyorSceneryScene? SurveyorScenery {get;}
#if TRAINZLAB_SURVEYOR_90S1
    internal TrainzLab.Engine.Surveyor.Backend20.SurveyorSourcePacket20? ReopenTrack97f11 { get; set; }
    internal TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorEditorTerrain.ReopenGeometry97f11? ReopenTerrain97f11 { get; set; }
#endif
    private readonly Func<byte,byte>? _surveyorLayerFlags;
    public TrackNetwork Network { get; private set; } = null!;
    private VehicleRailSupport _vehicleSupport = null!;
    private VehicleTrackGeometry _vehicleGeometry = null!;
    public TurntableNetwork Turntables { get; private set; } = null!;
    public TrainSim? ViewerSim => _viewerSim;
    public Mesh TerrainMesh { get; private set; }
    public List<(Mesh Mesh, Vector3 Centre)> WaterMeshes { get; } = new();
    public Texture? WaterOpacity { get; private set; }
    /// <summary>report 19/20: every real spline asset repetition (track, roads,
    /// fences, wires, trees) as instanced batches.</summary>
    public List<SceneryBatch> SplineBatches { get; } = new();
#if TRAINZLAB_SURVEYOR_90S1
    internal HashSet<SceneryBatch> PendingSurveyorPoseCells98 { get; } = new();
#endif
    public int SplineInstanceCount { get; private set; }
    public SplineBuildStats SplineStats { get; }
    /// <summary>report 29: bridge modules skinned along their span curve,
    /// merged per material (one static mesh + material per bucket).</summary>
    public List<(Mesh Mesh, SceneMaterial Material)> SplineStructureMeshes { get; } = new();
    /// <summary>Legacy bridges.bin fallback decks (spans bridges2 does not cover).</summary>
    public Mesh? BridgeStoneMesh { get; }
    public Mesh? BridgeSteelMesh { get; }
    public Mesh? PortalMesh { get; }
    public int BridgeCount => Assets.Bridges2.Count;
    public int LegacyFallbackCount { get; }
    public int BridgeTriangleCount =>
        (BridgeStoneMesh?.IndexCount ?? 0) / 3 + (BridgeSteelMesh?.IndexCount ?? 0) / 3;
    public int PortalTriangleCount => (PortalMesh?.IndexCount / 3 ?? 0) +
                                      SplineStats.PortalTriangles;
    public Texture2DArray? GroundArray { get; private set; }
    public Texture2DArray? GroundWeights { get; private set; }
    public SceneMaterial? BridgeStoneMaterial { get; }
    public SceneMaterial? BridgeSteelMaterial { get; }
    public SceneMaterial? PortalMaterial { get; }
    public List<SceneryBatch> SceneryBatches { get; } = new();
    /// <summary>Report 72 E01: source-tagged night-only meshes (night windows,
    /// night lights) built with their authored placements but kept out of the
    /// daylight batches. The renderer draws them only when the environment
    /// clock reaches night.</summary>
    public List<SceneryBatch> NightSceneryBatches { get; } = new();
    /// <summary>Placements whose mesh is a source-tagged night mesh.</summary>
    public int NightSceneryPlacementCount { get; private set; }
    /// <summary>report 33: head anchors for the VM-driven signal lamps.</summary>
    public List<SignalLampAnchor> SignalLamps { get; } = new();
    private float[] _sceneryYaws = Array.Empty<float>();
    public List<ConsistInstance> Consists { get; } = new();
    /// <summary>CAB-CATALOGUE: imported original interiors (one per asset) plus the
    /// per-traincar interior binding (null when the asset tree has no cab
    /// manifest).</summary>
    public CabCatalogueSet? Cabs => Assets.Cabs;
    private readonly Dictionary<string, CabInterior> _cabInteriors =
        new(StringComparer.Ordinal);
    /// <summary>CAB-CATALOGUE: the interior the last placed cockpit belongs to, and
    /// the vehicle/consist it was bound to (-1/"" when no cockpit was placed).</summary>
    public string PlacedCabKuid { get; private set; } = "";
    public string PlacedCabVehicle { get; private set; } = "";
    public int PlacedCabConsistIndex { get; private set; } = -1;
    public int PlacedCabVehicleIndex { get; private set; } = -1;
    /// <summary>Reason no cockpit is drawn for the internal view (named, never a
    /// silent substitution). Empty when the bound interior is placed.</summary>
    public string CabRefusalReason { get; private set; } = "";
    /// <summary>True when the bound vehicle's own config declares no interior, so
    /// the internal view draws no cockpit at all.</summary>
    public bool CabNoInteriorDeclared { get; private set; }
    public List<SceneMaterial> Materials { get; } = new();
    public Vector3 TerrainCentre { get; }
    public int ConsistPartCount { get; private set; }
    public int SceneryPlacementCount { get; private set; }

    private readonly List<Texture> _textures = new();
    private StockBumpMaterials98? _stockBump98;

    internal InstancedMesh CreatePlacedSceneryMesh98(int meshId, MeshData mesh, int count, bool stream)
    {
#if TRAINZLAB_SURVEYOR_90S1
        if (Assets.LocalAddons98.ClassicTracksideBump98.ContainsKey(meshId))
            return _stockBump98!.CreateInstancedScenery98(meshId, mesh, count, stream)!;
#endif
        return new(mesh.Vertices, mesh.Indices, MeshData.VertexStrideFloats, count, stream);
    }

#if TRAINZLAB_SURVEYOR_90S1
    internal Mesh? CreateTracksideBumpPreview98(int meshId)
        => Assets.LocalAddons98.ClassicTracksideBump98.ContainsKey(meshId)
            ? _stockBump98!.CreateMesh(meshId, Assets.Meshes[meshId]) : null;
#endif
    private readonly Dictionary<int, Mesh> _consistMeshes = new();
    private TrainSim? _viewerSim;

    // ---- round 55: crossing animation + source placement data -------------
    private sealed class CrossingAssetAnim
    {
        public string Kuid = "";
        public string Username = "";
        public int FrameCount;
        public float Fps = 30f;
        public float? NativeDuration98;
        /// <summary>parent bone -> catalog material string of its chunk.</summary>
        public Dictionary<string, string> ChunkMaterial = new();
        /// <summary>gate bone -> decoded source KIN frames (GL, bone space).</summary>
        public Dictionary<string, List<Matrix4>> GateFrames = new();
        public Matrix4 RootFrame = Matrix4.Identity;
    }

    private readonly Dictionary<string, CrossingAssetAnim> _crossingAssets = new();
    private readonly Dictionary<string, CrossingAssetAnim> _freshCrossingAnimations98 = new(StringComparer.Ordinal);
    private readonly List<(string Kuid, Vector3 Position, float Rot)> _crossingInstances = new();
    private readonly List<(SceneryBatch Batch, int Slot, MeshData Source,
        Matrix4 Placement, Matrix4[]? Frames, float Fps, ClassicSceneryBone98? Kin)> _sceneryAnimations = new();
    private double? _classicSceneryStart98;

    public void UpdateSceneryAnimation(double elapsed)
    {
        UpdateIndustryVisuals922();
#if TRAINZLAB_SURVEYOR_90S1
        UpdateSurveyorAnimations97f11(elapsed);
#endif
        foreach (var a in _sceneryAnimations)
        {
            Matrix4 pose = a.Kin is { } kin
                ? kin.Pose(elapsed - (_classicSceneryStart98 ??= elapsed))
                : a.Frames![(int)(elapsed * a.Fps % a.Frames.Length)];
            Matrix4 model = pose * a.Placement;
            if(SurveyorScenery is not null)model=SurveyorScenery.ApplyAnimatedPose(a.Batch,a.Slot,model);
            a.Batch.Models[a.Slot] = model;
            (a.Batch.WorldMin[a.Slot], a.Batch.WorldMax[a.Slot]) =
                TransformAabb(a.Source.AabbMin, a.Source.AabbMax, model);
        }
    }

    private static Dictionary<int, (Matrix4[] Frames, float Fps, bool Loop)>
        LoadSceneryAssembly(SceneAssets assets, JsonDocument? doc)
    {
        var result = new Dictionary<int, (Matrix4[], float, bool)>();
        if (doc is not null && doc.RootElement.GetProperty("schema").GetString() != "source-scenery-assembly/1")
            throw new InvalidDataException("Unsupported scenery assembly schema");
        if (doc is not null)
        foreach (JsonElement row in doc.RootElement.GetProperty("instances").EnumerateArray())
        {
            int index = row.GetProperty("placementIndex").GetInt32();
            if (index < 0 || index >= assets.Placements.Count ||
                assets.Placements[index].MeshId != row.GetProperty("meshId").GetInt32())
                throw new InvalidDataException("Scenery assembly placement mismatch");
            JsonElement authoredFrames = row.GetProperty("frames");
            float fps = row.GetProperty("fps").GetSingle();
            bool loop = row.GetProperty("loop").GetBoolean();
            bool legacyPose = loop && SceneryKin100Direction98.UsesLegacyRotation(doc.RootElement, row,
                authoredFrames.GetArrayLength(), fps);
            Matrix4[] frames = authoredFrames.EnumerateArray().Select(f =>
            {
                float[] values = f.EnumerateArray().Select(v => v.GetSingle()).ToArray();
                if (values.Length != 12 || values.Any(v => !float.IsFinite(v)))
                    throw new InvalidDataException("Invalid scenery bone frame");
                if (legacyPose) SceneryKin100Direction98.ApplyNativeRotation(values);
                return CrossingFrame(values);
            }).ToArray();
            if (frames.Length == 0 || !float.IsFinite(fps) || (loop && fps <= 0))
                throw new InvalidDataException("Invalid scenery animation rate");
            result.Add(index, (frames, fps, loop));
        }
        if (assets.NativeRemainingPlan93?.Scenery.PlacementPrototypes97f11 is { } prototypes)
            foreach (var (index, original) in prototypes)
                if (result.TryGetValue(original, out var animation))
                {
                    if (assets.Placements[index].MeshId != assets.Placements[original].MeshId)
                        throw new InvalidDataException("Saved animated scenery changed its source mesh.");
                    result.Add(index, animation);
                }
#if TRAINZLAB_SURVEYOR_90S1
        if (assets.NativeRemainingPlan93?.Scenery.InstalledSceneryParts98 is { } installed)
            foreach (var (index, part) in installed)
                if (part.Frames is { Length: > 0 } frames) result.Add(index, (frames, part.Fps, part.Loop));
#endif
        Console.WriteLine($"source scenery assembly: {result.Count} bone pieces");
        return result;
    }
    /// <summary>Placed crossings with animatable source barrier gates.</summary>
    public List<CrossingVisual> CrossingVisuals { get; } = new();

    public Scene(SceneAssets assets, bool legacyBridges = false, bool fix22 = true,
        bool fix23 = true, bool fix24 = true,
        TrainzLab.Engine.Surveyor.SceneIntegration.SurveyorSceneryScene? surveyorScenery=null,
        Func<byte,byte>? surveyorLayerFlags=null)
    {
        using var totalTiming = new LoadTiming("scene total");
        Assets = assets;
        if (RoutePreparation926.AllowPreparedGeometry97f11 && !EditorLoad94 &&
            assets.MapId is "rosworth-vale-sp2" or "british-midlands" && assets.NativeCompletion93 is null)
            PreparedGeometry97f11.MarkImmutableDriver(assets);
        if(surveyorScenery is not null&&surveyorLayerFlags is null)throw new ArgumentException("Original Surveyor layer owner is required.");
        SurveyorScenery=surveyorScenery;_surveyorLayerFlags=surveyorLayerFlags;
        _vehicleBones=VehicleBoneCatalogue.LoadOptional(assets.AssetsDir);
        // Terrain, physical graph and rail mesh must consume the same cold
        // source-owned cubic geometry, rather than independent export refits.




        var preparedGeometry = PreparedGeometry97f11.TryRead(assets, legacyBridges, fix22, fix23, fix24);
        bool exportGeometry = preparedGeometry is null && PreparedGeometry97f11.Exporting(assets, legacyBridges, fix22, fix23, fix24);
        // Packed baseboards hold only bounds and slice descriptors here. The
        // network can build on one worker while the CPU queues visual resources.
        TrackNetwork BuildNetwork()
        {
            using var timing = new LoadTiming("simulation network");
            return TrackNetwork.CreateSimNetwork(assets, fix22);
        }
        bool parallelLoad = preparedGeometry is not null && !EditorLoad94 && assets.MapId == NativeRouteContent111.Rosworth;
        using var junctionOverlay = parallelLoad && PreparedGeometry97f11.IsImmutableDriver(assets)
            ? new RoutePreparation926.Joined<JunctionOverlay>(() => new JunctionOverlay(assets)) : null;
        using var contactRows = parallelLoad && assets.AuthoredRoute is { } authored
            ? new RoutePreparation926.Joined<TracksideObjectLoadResult>(() => PreparedGeometry97f11.PrepareFreshDriverMetadata(assets, authored)) : null;
        using var preparedJunctionTargets = parallelLoad && assets.RouteQuickDrive115 is not null
            ? new RoutePreparation926.Joined<bool>(() => NativeJunctionTargetOwner83.PrepareInputs97f11(assets)) : null;
        using var preparedPlacement = parallelLoad && assets.RouteQuickDrive115 is not null
            ? new RoutePreparation926.Joined<RosworthPlacementAssets97f11?>(() => RosworthPlacementAssets97f11.Prepare(assets)) : null;
        using var staticScenery = parallelLoad && OperatingSystem.IsWindows() &&
            PreparedGeometry97f11.IsImmutableDriver(assets) &&
            Environment.GetEnvironmentVariable("TRAINZLAB_PREPARE_STATIC_SCENERY97F11") != "0"
            ? new RoutePreparation926.Joined<StaticSceneryTransform97f11[]>(() => PrepareStaticScenery97f11(assets)) : null;
        void PrepareRails()
        {
            using var timing = new LoadTiming("source rail preparation");
            NativeSourceSplineGeometry.Prepare(assets);
        }
        // The packed baseboard path reads no rail positions. Prepare ground,
        // water and materials while the worker completes the same ordered rail
        // binding and network construction; join before any graph consumer.
        using var pendingNetwork = parallelLoad ? new RoutePreparation926.Joined<TrackNetwork>(() =>
        {
            PrepareRails();
            return BuildNetwork();
        }) : null;
        if (pendingNetwork is null) PrepareRails();
        TrackNetwork? savedRosworthNetwork = null;
        if (assets.MapId == NativeRouteContent111.Rosworth && assets.NativeCompletion93 is not null)
        {
            GpuUploadQueue.CollectCompletedBuildPhase();
            savedRosworthNetwork = BuildNetwork();
            GpuUploadQueue.CollectCompletedBuildPhase();
        }
        Console.WriteLine("spline accuracy: warning: native bridge owner controls and micrometre parity remain unverified; source knots are retained");

        bool useOriginalGroundPages = assets.MapId == NativeRouteContent111.Rosworth &&
            assets.NativeCompletion93 is { } edited && !edited.Snapshot.ChangedMembers.Contains("route/mapfile.gnd") &&
            ReferenceEquals(assets.Ground, edited.Original.Ground) && ReferenceEquals(assets.Terrain, edited.Original.Terrain);
        using (new LoadTiming("ground texture arrays"))
            BuildGroundArrays(assets, preparedGeometry is not null || useOriginalGroundPages);

        if (assets.Water?.Opacity is { } waterOpacity)
            WaterOpacity = new Texture(waterOpacity);
        var editedGround98 = assets.NativeCompletion93 is { } editedTopology98 &&
            editedTopology98.Snapshot.ChangedMembers.Contains("route/mapfile.gnd")
                ? editedTopology98.TerrainInputs93.Snapshot : null;
        if (editedGround98 is not null)
        {
            foreach (var packet in editedGround98.Water)
            {
                var mesh = Mesh.Create(packet.Vertices,packet.Indices,8,PrimitiveType.Triangles);
                WaterMeshes.Add((mesh,packet.Centre));
                WaterBounds927[mesh]=Bounds927(packet.Vertices,8);
            }
        }
        else if (assets.Water is { Cells.Length: > 0 } water)
        {
            foreach(var group in water.Cells.GroupBy(c=>(c.BoardH,c.BoardV,c.Height)))
            {
                var geo=WaterData.Geometry(group);
                var waterMesh927=Mesh.Create(geo.Vertices,geo.Indices,8,PrimitiveType.Triangles);
                WaterMeshes.Add((waterMesh927,
                    new Vector3(group.Average(c=>c.Origin.X)+10,group.Key.Height,group.Average(c=>c.Origin.Z)-10)));
                WaterBounds927[waterMesh927]=Bounds927(geo.Vertices,8); // fix6: draw-distance culling of water
            }
            Console.WriteLine($"water: {water.Cells.Length} source cells, {WaterMeshes.Count} board/height batches, source colour and opacity");
        }

        using (new LoadTiming("terrain coverage"))
            Coverage87 = RenderCoverage87.Build(assets.Terrain.Vertices, TerrainData.VertexStrideFloats,
                assets.Terrain.Sections.Select(s => (s.VertexStart, s.VertexCount)));
        using (new LoadTiming("terrain fit/boards"))
        {
            if (preparedGeometry is not null) Boards97f1 = preparedGeometry.Terrain;
            else if (assets.NativeCompletion93 is { ReusableEditorTerrain97f11: { } published } conversion &&
                published.Match(conversion.Original, assets.Terrain) is { } reused)
            {
                Boards97f1 = reused;
                Console.WriteLine("loading: reused exact Rosworth editor terrain boards for saved Driver");
            }
            else
            {
                var terrain = PrepareTerrainData926(assets);
                var authoredGrids = assets.AuthoredTerrain?.Grids;
                Boards97f1 = TerrainBoards97f1.Build(terrain.Vertices, terrain.Indices, assets.Terrain.Sections,
                    sector => authoredGrids?.GetValueOrDefault(sector)?.Board);
            }
            TerrainMesh = TerrainBoards97f1.CreateToken();
            TerrainChunks136 = TerrainBoards97f1.TokenChunks;
        }

        using (new LoadTiming("material textures")) { BuildMaterials(assets); }

        // report 32 (fix22): one smooth centerline per chain, shared by the
        // renderer and the sim. The union network (rail + the game's class
        // links) owns the <see cref="SmoothRailPath"/>; the rail edges keep
        // their indices, so track repetition and TrainSim sample the exact
        // same curve. The network is also reused for the viewer consist bind
        // below (built once).
        TrackNetwork simNetwork = savedRosworthNetwork ?? pendingNetwork?.Result ?? BuildNetwork();
        Network = simNetwork;
        using (new LoadTiming("attach turntables"))
        {
            Turntables = new TurntableNetwork(TurntableRecord.LoadFromMap(assets));
            Turntables.Attach(simNetwork);
        }
        using var wheelSupport = parallelLoad && PreparedGeometry97f11.IsImmutableDriver(assets) &&
            assets.RouteQuickDrive115 is not null &&
            Environment.GetEnvironmentVariable("TRAINZLAB_PREPARE_RAIL_SUPPORT97F11") != "0"
                ? new RoutePreparation926.Joined<VehicleRailSupport>(() =>
                    new VehicleRailSupport(assets, simNetwork).Prepare97f11())
                : null;
        using var railReferences = parallelLoad && PreparedGeometry97f11.IsImmutableDriver(assets) &&
            assets.MapId == NativeRouteContent111.Rosworth
            ? new RoutePreparation926.Joined<bool>(() =>
            {
                bool prepared = NativeRailPoseMap.PrepareReferences97f11(assets, simNetwork);
                simNetwork.PrepareProjectionIndex97f11();
                RouteAuxiliarySources97f11.Prepare(assets);
                return prepared;
            })
            : parallelLoad
                ? new RoutePreparation926.Joined<bool>(() => NativeRailPoseMap.PrepareReferences97f11(assets, simNetwork))
                : null;

        // report 20: real spline assets repeated along every class polyline.
        var splinePlacements = preparedGeometry?.Instances ?? new List<SplinePlacement>();
        // report 34 (fix23): bent track pieces (continuous curved rails) and
        // road terrain conform ride on the smooth path; --fix23-off restores
        // the v14 rigid-seat placement for matched before shots. fix24 adds
        // the mesh-variant/span selection + rail-corridor clearance gate.
        using (new LoadTiming("spline generation"))
        SplineStats = preparedGeometry?.Stats ?? SplineBuilder.Build(assets, splinePlacements,
            fix22 ? simNetwork.Smooth : null, fix23, fix24, simNetwork);
        using (new LoadTiming("spline instances upload")) { BuildSplineBatches(assets, splinePlacements); }
        if (assets.ExternalSplineLod98 is not null)
        {
            using var timing = new LoadTiming("authored spline LOD projection");
            if (assets.NativeCompletion93?.Geometry is { ExternalLodModules98: { } editedModules } editedSplines)
            {
                bool Visible(uint handle)
                {
                    if (assets.NativeRemainingPlan93 is not { } layers) return true;
                    var visited = new HashSet<uint>();
                    while (visited.Add(handle))
                    {
                        if (!layers.TrackVisible(handle)) return false;
                        if (!editedSplines.Source!.CompositeParents.TryGetValue(handle, out uint owner)) return true;
                        handle = owner;
                    }
                    throw new InvalidDataException("Current external spline render ownership cycles.");
                }
                var visible = editedModules.Where(row => row.Value.Length != 0 && Visible(row.Key) &&
                        (!assets.SplineAssets.TryGetValue(editedSplines.Links[row.Key].Kuid, out var style) || EditorLoad94 || !style.InvisibleInDriver98))
                    .OrderBy(row => editedSplines.Links[row.Key].RecordOffset).SelectMany(row => row.Value);
                ExternalSplineLodDraw = CreateExternalSplineLodDraw98(visible);
            }
            else ExternalSplineLodDraw = CreateExternalSplineLodDraw98(SplineBuilder.BuildExternalRouteLod98(assets));
        }
        if (assets.HighlandProceduralTrack98 is { } highlandPlan) HighlandProceduralDraw98 = new(highlandPlan, assets.Terrain);
        using (new LoadTiming("turntable rails")) { BuildTurntableRails(assets); }

        // report 29: bridge modules bent along the span curve, merged per
        // material into static meshes (rigid chords read as jagged).
        // fix4: each deferred source chunk is hashed and compressed on its own, so build them on all cores (same
        // bytes, same order). Rosworth spent about 8 s here on one thread. GL-queue work below stays on this thread.
        // build94: Surveyor builds compiled this out for every load; only editor loads need the editable sources.
        // Rosworth also needs bounded graphics residency in Surveyor.
        // The editor's native source sockets and CPU geometry remain live.
        bool driverDefer94 = DeferDriverStructures94 &&
            (!EditorLoad94 || assets.MapId == NativeRouteContent111.Rosworth);
        Mesh[]? deferred924=null;
        if((SplineStats.SpatialChunks922&&driverDefer94) || exportGeometry)
        {
            var bents=SplineStats.BentMeshes;var built=new Mesh[bents.Count];
            try{System.Threading.Tasks.Parallel.For(0,bents.Count,i=>built[i]=Mesh.CreateDeferredSplineSurface98(bents[i].Vertices,bents[i].Indices,bents[i].Tangents98));}
            catch(AggregateException e)when(e.InnerExceptions.Count>0)
            {System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerExceptions[0]).Throw();throw;}
            deferred924=built;
        }
        bool spatialGeometry = assets.AuthoredTerrain?.Grids.Count > 64 || Renderer.TrackDetail94 < 2;
        if (preparedGeometry is not null)
        {
            foreach (var (id, source) in preparedGeometry.Chunks)
            {
                var material = Materials[id];
                material.Texture?.EnsureGpuUpload();
                var mesh = spatialGeometry ? source : source.RestorePreparedImmediate97f11();
                if (!spatialGeometry)
                {
                    _structureBounds94.AddOrUpdate(mesh, new((source.WorldMin922, source.WorldMax922)));
                    source.Dispose();
                }
                SplineStructureMeshes.Add((mesh, material));
            }
        }
        foreach (var (id, packed) in SplineStats.NativePackedMeshes97f11)
        {
            var material = Materials[id];
            material.Texture?.EnsureGpuUpload();
            SplineStructureMeshes.Add((packed.ShareDeferredWorld97f11(), material));
        }
        SplineStats.NativePackedMeshes97f11.Clear();
        var exportedChunks = exportGeometry ? new List<(int, Mesh)>() : null;
        int bentIndex924=0;
        foreach (BentSplineMesh bent in SplineStats.BentMeshes)
        {
            Materials[bent.MaterialId].Texture?.EnsureGpuUpload();
            var compressed = deferred924?[bentIndex924++];
            if (compressed is not null) exportedChunks?.Add((bent.MaterialId, compressed));
            bool deferred = SplineStats.SpatialChunks922 && driverDefer94;
            Mesh actualGpu = deferred ? compressed! : Mesh.CreateSplineSurface98(bent.Vertices, bent.Indices, bent.Tangents98);
            if (!deferred) RegisterStructureBounds94(actualGpu, bent.Vertices);
            SplineStructureMeshes.Add((actualGpu,Materials[bent.MaterialId]));
#if TRAINZLAB_SURVEYOR_90S1
            if(!driverDefer94)RegisterSurveyorBentSource18(bent,actualGpu,Materials[bent.MaterialId]);
#endif
        }
        // The upload queue now owns the exact completed arrays; the retained
        // draw meshes own their GPU buffers afterward. No live physics consumer
        // reads this render-build list. Surveyor keeps its source/edit geometry.
        if(driverDefer94)SplineStats.BentMeshes.Clear();
        if (exportedChunks is not null)
        {
            PreparedGeometry97f11.Export(assets, Boards97f1, SplineStats, splinePlacements, exportedChunks);
            if (!spatialGeometry) foreach (var (_, mesh) in exportedChunks) mesh.Dispose();
        }

        // Legacy bridges.bin fallback (off by default since round 6: the
        // procedural boxes read as bridges on level ground). Spans whose
        // endpoint vertices sit in a bridges2 span are skipped either way;
        // --legacy-bridges restores the report-16 procedural decks.
        int fallbacks = 0;
        if (assets.Structures is StructureMaterialIds sm)
        {
            BridgeStoneMaterial = Materials[sm.BridgeStone];
            BridgeSteelMaterial = Materials[sm.BridgeSteel];
            PortalMaterial = Materials[sm.Portal];
            var covered = new HashSet<int>();
            foreach (BridgeSpan2 span in assets.Bridges2)
                for (int v = 0; v < span.VertexCount; v++)
                    covered.Add(span.StartVertex + v);
            var fallbackSpans = new List<BridgeSpan>();
            int staleLegacy = 0;
            if (legacyBridges)
                foreach (BridgeSpan span in assets.LegacyBridges)
                {
                    // bridges.bin still describes the pre-struct21 graph (4530
                    // vertices); struct21 track.bin has 4052, so the tail of its
                    // vertex table no longer exists. Skip those spans instead of
                    // reading out of range (fallback pass only).
                    if (span.StartVertex >= assets.Track.VertexCount ||
                        span.EndVertex >= assets.Track.VertexCount)
                    {
                        staleLegacy++;
                        continue;
                    }
                    if (!covered.Contains(span.StartVertex) &&
                        !covered.Contains(span.EndVertex))
                        fallbackSpans.Add(span);
                }
            if (legacyBridges && staleLegacy > 0)
                Console.WriteLine($"legacy bridges: {staleLegacy} stale spans " +
                                  "reference the pre-struct21 track graph, skipped");
            // The route's catalog portal entrance is emitted in the spline pass.
            // Keep the old box frame only as a fallback for an unresolved KUID.
            IReadOnlyList<PortalPlacement> fallbackPortals =
                SplineStats.PortalTriangles > 0
                    ? Array.Empty<PortalPlacement>() : assets.Portals;
            StructureGeometry structures =
                TrackBuilder.BuildStructures(assets.Track, fallbackSpans,
                    fallbackPortals, covered);
            fallbacks = structures.BridgeSpans;
            if (structures.StoneIndices.Length > 0)
                BridgeStoneMesh = Mesh.Create(structures.StoneVertices,
                    structures.StoneIndices, 8, PrimitiveType.Triangles);
            if (structures.SteelIndices.Length > 0)
                BridgeSteelMesh = Mesh.Create(structures.SteelVertices,
                    structures.SteelIndices, 8, PrimitiveType.Triangles);
            if (structures.PortalIndices.Length > 0)
                PortalMesh = Mesh.Create(structures.PortalVertices,
                    structures.PortalIndices, 8, PrimitiveType.Triangles);
            SplineStats.LegacyFallbackSpans = fallbacks;
            SplineStats.Notes.Add(legacyBridges
                ? $"legacy bridges: {fallbacks} procedural fallback spans of " +
                  $"{assets.LegacyBridges.Count} (bridges2 covers the rest)"
                : $"legacy bridges: disabled by default " +
                  $"({assets.LegacyBridges.Count} in bridges.bin; " +
                  "--legacy-bridges restores)");
        }
        LegacyFallbackCount = fallbacks;

        LoadCrossingData(assets);
        using (new LoadTiming("scenery"))
            BuildScenery(assets, fix22 ? simNetwork.Smooth : null, fix22, staticScenery?.Result,
                stockRailGeometry: fix22 && fix23 && fix24 && !legacyBridges);
        BuildDriverStationRepair20261104(assets);
        using (new LoadTiming("consists")) { BuildConsists(assets, simNetwork, preparedSupport: wheelSupport?.Result); }
#if TRAINZLAB_SURVEYOR_90S1
        if(assets.NativeRemainingPlan93 is{}editedDomains93)ConsumeEditedDomainLayers93(editedDomains93);
#endif
        // The live registry uses the cached immutable rows for this same route
        // and coordinate mode. No world or script state runs on the worker.
        if (contactRows is not null) _ = contactRows.Result;
        if (preparedJunctionTargets is not null) _ = preparedJunctionTargets.Result;
        _preparedJunctionOverlay97f11 = junctionOverlay?.Result;
        // CAB-CATALOGUE: interiors are built from catalog mesh ids on first use, so a
        // route only pays for the cockpit it actually binds (and a vehicle whose
        // config declares none never gets a substitute).

        if (assets.Terrain.Sections.Count > 0)
        {
            float minX = assets.Terrain.Sections.Min(s => s.WorldX);
            float maxX = assets.Terrain.Sections.Max(s => s.WorldX);
            float minY = assets.Terrain.Sections.Min(s => s.WorldY);
            float maxY = assets.Terrain.Sections.Max(s => s.WorldY);
            TerrainCentre = new Vector3(
                (minX + maxX) / 2f + 360f,
                assets.Terrain.HeightMax,
                -((minY + maxY) / 2f + 360f));
        }
    }

    /// <summary>
    /// Terrain GPU stream: pos3 nrm3 col3 splatUv2 section1. The splat UV maps the
    /// vertex into its section's 73x73 ground-layers texel grid; section selects
    /// the texture-array slice.
    /// </summary>
    public IReadOnlyList<TerrainChunk136> TerrainChunks136 { get; private set; }
    public RenderCoverage87 Coverage87 { get; }
    private static Mesh BuildTerrainMesh(SceneAssets assets, out IReadOnlyList<TerrainChunk136> chunks136)
    {
        var cut=PrepareTerrainData926(assets);
        chunks136=TerrainChunk136.Build(cut.Vertices,cut.Indices,TerrainVertexFloats);
        return Mesh.CreateTerrain(cut.Vertices, cut.Indices, TerrainVertexFloats,
            PrimitiveType.Triangles,
            new VertexAttribute(0, 3, 0),
            new VertexAttribute(1, 3, 3),
            new VertexAttribute(2, 3, 6),
            new VertexAttribute(3, 2, 9),
            new VertexAttribute(8, 1, 11));
    }

    internal static (float[] Vertices,uint[] Indices) PrepareTerrainData926(SceneAssets assets)
    {
        TerrainData t = assets.Terrain;
        var prepared926=RoutePreparation926.Terrain(assets,()=>
        {
        var data = new float[t.VertexCount * TerrainVertexFloats];
        System.Threading.Tasks.Parallel.For(0,t.Sections.Count,new ParallelOptions{MaxDegreeOfParallelism=RoutePreparation926.Workers,CancellationToken=GpuUploadQueue.ColdToken926},s=>
        {
            SectionInfo sec = t.Sections[s];
            if (sec.VertexCount != TerrainSectionGrid * TerrainSectionGrid)
                throw new InvalidDataException(
                    $"terrain section {sec.H}:{sec.V} has {sec.VertexCount} vertices, " +
                    $"expected {TerrainSectionGrid * TerrainSectionGrid}");
            for (int local = 0; local < sec.VertexCount; local++)
            {
                int v = sec.VertexStart + local;
                int src = v * TerrainData.VertexStrideFloats;
                int dst = v * TerrainVertexFloats;
                Array.Copy(t.Vertices, src, data, dst, 9); // pos3 nrm3 col3
                int lx = local % TerrainSectionGrid;
                int ly = local / TerrainSectionGrid;
                data[dst + 9] = (lx + 0.5f) / TerrainSectionGrid;
                data[dst + 10] = (ly + 0.5f) / TerrainSectionGrid;
                data[dst + 11] = s;
            }
        });
        if(assets.NativeCompletion93 is{}native93)
        {
            // Native handles/curves own the new generation. The old exported
            // curve_geometry vertex indices cannot index this rebuilt graph.
            var current=native93.TerrainInputs93;
            var nativeFit=RailGroundFit.FitSurveyor21(current,data,t.Indices,TerrainVertexFloats);
            var nativeCut=TerrainOpenings.CutSurveyor21(current,nativeFit.Vertices,nativeFit.Indices,TerrainVertexFloats);
            return(nativeCut.Vertices,nativeCut.Indices);
        }
        var fit = RailGroundFit.Fit(assets, data, t.Indices, TerrainVertexFloats);
        var cut = TerrainOpenings.Cut(assets, fit.Vertices, fit.Indices, TerrainVertexFloats);
        return(cut.Vertices,cut.Indices);
        });
        return prepared926;
    }

    /// <summary>
    /// Ground blend data (report 17). The per-vertex blend runs are unfolded
    /// into one bilinearly interpolated weight field per palette texture
    /// instead of a nearest-sampled per-vertex slot list. Weights are packed 4
    /// per RGBA8 texel; field = section * GroundWeightLayers + layer, losslessly
    /// tiled into array pages to avoid thousands of tiny GPU allocations.
    /// Border vertices are shared between neighbouring sections, so the two
    /// copies are averaged first to guarantee identical fields across seams.
    /// </summary>
    private void BuildGroundArrays(SceneAssets assets, bool preferPreparedWeights = false)
    {
        GroundData? ground = assets.Ground;
        if (ground is null)
            return; // terrain falls back to vertex colours

        GroundWeightLayers = Math.Max(1, (ground.Palette.Count + 3) / 4);

        GroundArray = BuildGroundPalette98(ground, assets.Textures);

        int sections = assets.Terrain.Sections.Count;
        var atlas = GroundWeightAtlas922.Create(checked(sections * GroundWeightLayers));
        GroundWeightAtlasLayout922 = atlas;
        var prepared = preferPreparedWeights ? PreparedGroundWeights97f11.Read(assets, atlas) : null;
        var weightsTex = new Texture2DArray(atlas.Width, atlas.Height,
            atlas.Pages, TextureMinFilter.Linear,
            TextureMagFilter.Linear, mipmaps: false, repeat: false);
        GroundWeights = weightsTex;
        weightsTex.PaintLayers98 = GroundPaintLayers98.Build(ground, assets.Terrain);
        if (prepared is not null)
        {
            for (int i = 0; i < prepared.Length; i++)
                weightsTex.UploadLayer97f11(i, prepared[i], transferPixels: true, generateMipmaps: false);
            GroundWeights = weightsTex;
            return;
        }
        int texels = TerrainSectionGrid * TerrainSectionGrid;
        int channels = GroundWeightLayers * 4;
        var sectionWeights = new float[sections][];
        var sectionAt = new Dictionary<(int H, int V), int>();
        for (int s = 0; s < sections; s++)
        {
            SectionInfo sec = assets.Terrain.Sections[s];
            sectionAt[(sec.H, sec.V)] = s;
            var weights = new float[texels * channels];
            var vertex = new float[channels];
            for (int local = 0; local < sec.VertexCount; local++)
            {
                Array.Clear(vertex);
                foreach (GroundLayer layer in ground.Layers[sec.VertexStart + local])
                    vertex[layer.TextureIndex] += layer.Weight;
                Array.Copy(vertex, 0, weights, local * channels, channels);
            }
            sectionWeights[s] = weights;
        }

        for (int s = 0; s < sections; s++)
        {
            SectionInfo sec = assets.Terrain.Sections[s];
            if (sectionAt.TryGetValue((sec.H + 1, sec.V), out int east))
                for (int k = 0; k < TerrainSectionGrid; k++)
                    AverageGroundVertex(sectionWeights[s],
                        k * TerrainSectionGrid + TerrainSectionGrid - 1,
                        sectionWeights[east], k * TerrainSectionGrid, channels);
            if (sectionAt.TryGetValue((sec.H, sec.V + 1), out int south))
                for (int k = 0; k < TerrainSectionGrid; k++)
                    AverageGroundVertex(sectionWeights[s],
                        (TerrainSectionGrid - 1) * TerrainSectionGrid + k,
                        sectionWeights[south], k, channels);
        }

        var rgba = new byte[texels * 4];
        var page = new byte[atlas.Width * atlas.Height * 4];
        for (int s = 0; s < sections; s++)
        {
            float[] weights = sectionWeights[s];
            for (int l = 0; l < GroundWeightLayers; l++)
            {
                for (int t = 0; t < texels; t++)
                {
                    int src = t * channels + l * 4;
                    int dst = t * 4;
                    rgba[dst] = ToWeightByte(weights[src]);
                    rgba[dst + 1] = ToWeightByte(weights[src + 1]);
                    rgba[dst + 2] = ToWeightByte(weights[src + 2]);
                    rgba[dst + 3] = ToWeightByte(weights[src + 3]);
                }
                int field = s * GroundWeightLayers + l;
                atlas.CopyField(field,rgba,page);
                if ((field+1)%atlas.FieldsPerPage==0 || field==atlas.Fields-1)
                {
                    weightsTex.UploadLayer97f11(field / atlas.FieldsPerPage, page,
                        transferPixels: true, generateMipmaps: false);
                    if (field + 1 < atlas.Fields) page = new byte[page.Length];
                }
            }
        }
        GroundWeights = weightsTex;
    }

    private static byte ToWeightByte(float weight) =>
        (byte)Math.Clamp((int)MathF.Round(weight), 0, 255);

    private static void AverageGroundVertex(float[] a, int ai, float[] b, int bi,
        int channels)
    {
        int ao = ai * channels;
        int bo = bi * channels;
        for (int i = 0; i < channels; i++)
        {
            float avg = (a[ao + i] + b[bo + i]) * 0.5f;
            a[ao + i] = avg;
            b[bo + i] = avg;
        }
    }

    private void BuildMaterials(SceneAssets assets)
    {
        var sourceTerms = SourceMaterialEffects96.LoadMaterialAdjustments(
            assets.AssetsDir, assets.Meshes, assets.Materials);
        var authoredShades = SourceMaterialEffects96.AuthoredShadeMaterials(assets);
        var finishes = WorldMaterialFinish97f12.Load(assets);
#if TRAINZLAB_SURVEYOR_90S1
        _stockBump98 = StockBumpMaterials98.LoadWorld98(assets.AssetsDir, assets.Meshes, assets.PreparedVehicles98,
            assets.LocalAddons98.ClassicTracksideBump98.Values);
#else
        _stockBump98 = StockBumpMaterials98.Load(assets.AssetsDir, assets.Meshes, assets.PreparedVehicles98);
#endif
        var textureCache = new Dictionary<string, Texture>(StringComparer.Ordinal);
        Texture BumpTexture(TextureImage image)
        {
            if (textureCache.TryGetValue(image.Path, out var cached)) return cached;
            var texture = new Texture(image, deferGpuUpload: true);
            textureCache.Add(image.Path, texture);
            _textures.Add(texture);
            return texture;
        }
        Func<TextureImage,Texture> uploadBumpTexture = BumpTexture;
        var signalMaterials = new HashSet<int>();
        var lampMaterials = new HashSet<int>();
        var additiveMaterials = new HashSet<int>();
        foreach (MeshData mesh in assets.Meshes)
        {
            string name = mesh.Name;
            if (name.Contains("signal", StringComparison.OrdinalIgnoreCase))
            {
                signalMaterials.Add(mesh.MaterialId);
                continue;
            }
            // report 25 lights extension: the route's lamp/light scenery is
            // the pub lamps, the station night lights and the station light
            // cones / corona strips. Opaque-texture lamps get the bright-texel
            // emissive boost; alpha-texture coronas blend additively.
            bool lightClass =
                name.Contains("lamp", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("lightcone", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("nightlight", StringComparison.OrdinalIgnoreCase) ||
                // Report 72 E01: source-tagged night window meshes
                // (*_nightwindows) self-illuminate; their materials are only
                // used by meshes drawn on the night schedule.
                name.Contains("nightwindow", StringComparison.OrdinalIgnoreCase);
            if (!lightClass)
                continue;
            MaterialData md = assets.Materials[mesh.MaterialId];
            bool texturedAlpha = md.Texture is not null &&
                assets.Textures.TryGetValue(md.Texture, out TextureImage? image) &&
                image.HasAlpha;
            if (texturedAlpha)
                additiveMaterials.Add(mesh.MaterialId);
            else
                lampMaterials.Add(mesh.MaterialId);
        }
        foreach (MaterialData m in assets.Materials)
        {
            Texture? texture = null;
            if (m.Texture is not null &&
                assets.Textures.TryGetValue(m.Texture, out TextureImage? image))
            {
                if (!textureCache.TryGetValue(m.Texture, out texture))
                {
                    texture = new Texture(image,deferGpuUpload:true);
                    textureCache[m.Texture] = texture;
                    _textures.Add(texture);
                }
            }
            // report 37 (fix24): cable/wire sheets draw thin catenary curves
            // on wide alpha quads (tex_0296: 256x32, 3% coverage). The hard
            // alpha cut (alpha < 0.5 discard) ate the thin curves at distance
            // and left "chunky black dashes"; blend them instead so the wires
            // read as thin cables.
            bool wireSheet = m.Name.Contains("*wire*", StringComparison.OrdinalIgnoreCase);
            bool authoredShade = authoredShades.Contains(m.Id);
            // Legacy glossy/reflective diffuse alpha is a reflection mask,
            // not coverage. Uniform material opacity still controls blending.
            var bump98 = m.GeneratedBallastNormal98 is { } normalPath
                ? (_stockBump98 ?? throw new InvalidDataException("Generated ballast requires the original bump material receiver."))
                    .ResolveGeneratedBallast98(BumpTexture(assets.Textures[normalPath]))
                : _stockBump98?.Resolve(m.Id, uploadBumpTexture);
            // The generated ballast material stores opaque mode explicitly. Its companion rail follows the atlas hint.
            bool textureAlphaIsOpacity = m.GeneratedBallastNormal98 is null && bump98?.PullmanParameters98 is null &&
                !m.Name.EndsWith("m.gloss", StringComparison.OrdinalIgnoreCase) &&
                !m.Name.EndsWith("m.reflect", StringComparison.OrdinalIgnoreCase);
            bool alphaCut = textureAlphaIsOpacity && texture is { HasAlpha: true } && m.BaseColor.W >= 1f &&
                            !wireSheet && !authoredShade && !m.UnlitAlphaSurface98 && !m.GeneratedBumpRail98;
            var source = sourceTerms.TryGetValue(m.Id, out var terms)
                ? terms : new SourceMaterialAdjustment96(Vector3.One, Vector3.Zero);
            Texture? finishTexture = null;
            finishes.TryGetValue(m.Id, out var finish);
            if (finish is null && m.ClassicLighting98 is { } lighting && lighting.Specular != Vector3.Zero)
                finish = new(WorldFinishMode.ClassicDirectSpecular, null, 0, lighting.SpecularAndPower);
            if (finish?.Map is { } finishMap &&
                !textureCache.TryGetValue(finishMap.Path, out finishTexture))
            {
                finishTexture = new Texture(finishMap, deferGpuUpload: true);
                textureCache.Add(finishMap.Path, finishTexture);
                _textures.Add(finishTexture);
            }
            Materials.Add(new SceneMaterial
            {
                Finish97f12 = finish,
                FinishTexture97f12 = finishTexture,
                StockBump98 = bump98,
                AmbientRatio = source.AmbientRatio,
                Emissive = m.ClassicLighting98?.Emissive ?? source.Emissive,
                ClassicLighting98 = m.ClassicLighting98,
                Id = m.Id,
                Name = m.Name,
                TextureAlphaIsOpacity = textureAlphaIsOpacity,
                Unlit98 = m.UnlitAlphaSurface98,
                AmbientOnly98 = m.AmbientOnly98,
                Texture = texture,
                BaseColor = m.BaseColor,
                DoubleSided = m.DoubleSided,
                Blend = m.GeneratedBumpRail98 || m.BaseColor.W < 1f || additiveMaterials.Contains(m.Id) || authoredShade ||
                        ((wireSheet || m.UnlitAlphaSurface98) && texture is { HasAlpha: true }),
                AlphaCut = alphaCut,
                SuppressSunShadow98 = m.SuppressSunShadow98,
                SunShadowAlphaCaster98 = wireSheet && textureAlphaIsOpacity && texture is { HasAlpha: true } &&
                    m.BaseColor.W >= 1f && !authoredShade && !additiveMaterials.Contains(m.Id),
                SignalGlow = signalMaterials.Contains(m.Id),
                LampGlow = lampMaterials.Contains(m.Id),
                AdditiveGlow = additiveMaterials.Contains(m.Id),
            });
        }
    }

    /// <summary>Groups the generated spline/bridge placements by catalog mesh
    /// into instanced batches (same draw path as the scenery placements).</summary>
    private void LoadCrossingData(SceneAssets assets)
    {
        try
        {
            if (assets.AssetsDir.Length == 0)
                return;
            string path = Path.Combine(assets.AssetsDir, "maps", assets.MapId,
                "crossing_data.json");
            if (!File.Exists(path))
                return;
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            JsonElement root = doc.RootElement;
            if (root.GetProperty("schema").GetString() !=
                "trainzlab-crossing-data/1")
                return;
            foreach (JsonProperty prop in root.GetProperty("assets")
                         .EnumerateObject())
            {
                var a = new CrossingAssetAnim { Kuid = prop.Name };
                JsonElement v = prop.Value;
                a.Username = v.GetProperty("username").GetString() ?? "";
                JsonElement anim = v.GetProperty("anim");
                a.FrameCount = anim.GetProperty("frames").GetInt32();
                a.Fps = anim.GetProperty("fps").GetSingle();
                if (v.TryGetProperty("rootFrame", out JsonElement rootFrame))
                    a.RootFrame = CrossingFrame(rootFrame.EnumerateArray()
                        .Select(x => x.GetSingle()).ToArray());
                foreach (JsonElement ch in v.GetProperty("chunks")
                             .EnumerateArray())
                {
                    if (!ch.TryGetProperty("parent", out var parent) ||
                        parent.ValueKind != JsonValueKind.String)
                        continue;
                    string p = parent.GetString()!;
                    string mat = ch.TryGetProperty("material", out var m)
                        ? m.GetString() ?? "" : "";
                    if (p.Length > 0)
                        a.ChunkMaterial[p] = mat;
                }
                foreach (JsonElement g in v.GetProperty("gates")
                             .EnumerateArray())
                {
                    string bone = g.GetProperty("bone").GetString()!;
                    var frames = new List<Matrix4>();
                    foreach (JsonElement fr in g.GetProperty("frames")
                                 .EnumerateArray())
                    {
                        float[] vals = fr.EnumerateArray()
                            .Select(x => x.GetSingle()).ToArray();
                        frames.Add(CrossingFrame(vals));
                    }
                    a.GateFrames[bone] = frames;
                }
                if (a.FrameCount > 0 && a.GateFrames.Count > 0)
                    _crossingAssets[a.Kuid] = a;
            }
            foreach (JsonElement inst in root.GetProperty("instances")
                         .EnumerateArray())
            {
                string kuid = inst.GetProperty("kuid").GetString()!;
                JsonElement pos = inst.GetProperty("pos_gl");
                _crossingInstances.Add((kuid, new Vector3(
                    pos[0].GetSingle(), pos[1].GetSingle(),
                    pos[2].GetSingle()), inst.GetProperty("rot_deg")
                    .GetSingle()));
            }
            if (_crossingAssets.Count > 0)
                Console.WriteLine($"crossing data: {_crossingAssets.Count} " +
                    $"crossing assets, {_crossingInstances.Count} instances, " +
                    $"{_crossingAssets.Values.Sum(a => a.GateFrames.Count)} gates");
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(
                "crossing_data.json ignored: " + e.Message);
        }
    }

    /// <summary>Source KIN frame -> OpenTK row-vector matrix. The build script
    /// emits translation + the row-major math matrix (v' = M v); OpenTK
    /// transforms row vectors (v' = v * M), so the rotation is transposed.</summary>
    internal static Matrix4 CrossingFrame(float[] f)
    {
        if (f.Length != 12)
            return Matrix4.Identity;
        return new Matrix4(
            f[3], f[6], f[9], 0f,
            f[4], f[7], f[10], 0f,
            f[5], f[8], f[11], 0f,
            f[0], f[1], f[2], 1f);
    }

    /// <summary>Round 55: adopt the VM-decided barrier state for one crossing
    /// and animate its source gate frames (0 = closed bind, last = open).</summary>
    public void SetCrossingVisual(string kuid, Vector3 pos, bool closed,
        float dt, string? nativeOwner98 = null)
    {
        CrossingVisual? visual = null;
        foreach (CrossingVisual v in CrossingVisuals)
            if (v.Kuid == kuid && (nativeOwner98 is null
                ? v.NativeOwner98 is null && (v.Position - pos).Length <= 3f
                : v.NativeOwner98 == nativeOwner98))
            {
                visual = v;
                break;
            }
        if (visual is null || visual.Gates.Count == 0)
            return;
        visual.Closed = closed;
        float target = closed ? 0f : visual.OpenPhase98;
        if (MathF.Abs(visual.Phase - target) > 1e-4f)
        {
            // Local mode-0 clips use the native 0x500288 transition duration.
            // The existing stock barrier receiver keeps its three-second stroke.
            float rate = visual.OpenPhase98 / (visual.NativeDuration98 ?? 3f);
            float dir = MathF.Sign(target - visual.Phase);
            visual.Phase += dir * rate * MathF.Max(dt, 0f);
            if ((dir > 0f && visual.Phase > target) ||
                (dir < 0f && visual.Phase < target))
                visual.Phase = target;
        }
        float sample = MathF.Min(visual.Phase, visual.FrameCount - 1);
        int frame = Math.Clamp((int)MathF.Floor(sample), 0, visual.FrameCount - 1);
        int next = Math.Min(frame + 1, visual.FrameCount - 1);
        float blend = sample - frame;
        int phaseBits = BitConverter.SingleToInt32Bits(visual.Phase);
        foreach (CrossingGate gate in visual.Gates)
        {
            // Initial placement uses the raw KIN matrix. Cache only a pose
            // already published by this interpolation path into this gate slot.
            if (gate.PublishedPhaseBits98 == phaseBits)
                continue;
            Matrix4 a = gate.Frames[frame], b = gate.Frames[next];
            Matrix4 motion = Matrix4.CreateFromQuaternion(Quaternion.Slerp(
                a.ExtractRotation(), b.ExtractRotation(), blend)) *
                Matrix4.CreateTranslation(Vector3.Lerp(a.ExtractTranslation(),
                    b.ExtractTranslation(), blend));
            Matrix4 model = motion * gate.Placement;
            gate.Batch.Models[gate.Slot] = model;
            (gate.Batch.WorldMin[gate.Slot], gate.Batch.WorldMax[gate.Slot]) =
                TransformAabb(gate.AabbMin, gate.AabbMax, model);
            gate.PublishedPhaseBits98 = phaseBits;
        }
        visual.Updates++;
    }

    /// <summary>Barrier phase of one placed crossing (diagnostics).</summary>
    public (float Phase, bool Closed, int Updates)? CrossingPhase(string kuid,
        Vector3 pos, string? nativeOwner98 = null)
    {
        foreach (CrossingVisual v in CrossingVisuals)
            if (v.Kuid == kuid && (nativeOwner98 is null
                ? v.NativeOwner98 is null && (v.Position - pos).Length <= 3f
                : v.NativeOwner98 == nativeOwner98))
                return (v.Phase, v.Closed, v.Updates);
        return null;
    }

    /// <summary>Groups the generated spline/bridge placements by catalog mesh
    /// into instanced batches (same draw path as the scenery placements).</summary>
    internal static bool StreamScenery97f11(SceneAssets assets) =>
        assets.MapId == "rosworth-vale-sp2" && (EditorLoad94 || assets.NativeRemainingPlan93 is not null ||
            PreparedGeometry97f11.IsImmutableDriver(assets)) &&
        Environment.GetEnvironmentVariable("TRAINZLAB_STREAM_SCENERY97F11") != "0";

    private void BuildSplineBatches(SceneAssets assets, List<SplinePlacement> placements)
    {
        bool stream = StreamScenery97f11(assets);
        // Add source alpha shade companions only after the foliage spacing and
        // corridor decisions, including the existing style-gallery consumer.
        SourceMaterialEffects96.AppendAuthoredShades(assets, placements);
        SplineInstanceCount = placements.Count;

        var counts = new int[assets.Meshes.Count];
        foreach (SplinePlacement p in placements)
            counts[p.MeshId]++;

        var batchById = new SceneryBatch?[assets.Meshes.Count];
        var fill = new int[assets.Meshes.Count];
        for (int i = 0; i < assets.Meshes.Count; i++)
        {
            if (counts[i] == 0)
                continue;
            MeshData src = assets.Meshes[i];
            batchById[i] = new SceneryBatch
            {
                Mesh = new InstancedMesh(src.Vertices, src.Indices,
                    MeshData.VertexStrideFloats, counts[i], stream),
                Material = Materials[src.MaterialId],
                Models = new Matrix4[counts[i]],
                WorldMin = new Vector3[counts[i]],
                WorldMax = new Vector3[counts[i]],
                MeshName = src.Name,
            };
            if (!stream) Materials[src.MaterialId].Texture?.EnsureGpuUpload();
        }

        foreach (SplinePlacement p in placements)
        {
            SceneryBatch batch = batchById[p.MeshId]!;
            int slot = fill[p.MeshId]++;
            batch.Models[slot] = p.Model;
            batch.WorldMin[slot] = p.WorldMin;
            batch.WorldMax[slot] = p.WorldMax;
        }

        SplineBatches.AddRange(
            batchById.Where(b => b is not null).Select(b => b!)
                .OrderBy(b => b.Material.Id));
    }

    /// <summary>
    /// TRACKTRUTH2 (--style-gallery): swap the route's spline batches for one
    /// straight demo run per catalog style (report 36), so the style gallery
    /// renders the exact mesh + texture selection of the live renderer.
    /// </summary>
    public List<SplineBuilder.StyleGalleryTile> BuildStyleGallery()
    {
        var placements = new List<SplinePlacement>();
        List<SplineBuilder.StyleGalleryTile> tiles =
            SplineBuilder.BuildStyleGallery(Assets, placements);
        foreach (SceneryBatch b in SplineBatches)
            b.Mesh.Dispose();
        SplineBatches.Clear();
        // the route's bent bridge modules/portal stay out of the gallery
        foreach ((Mesh mesh, SceneMaterial _) in SplineStructureMeshes)
            mesh.Dispose();
        SplineStructureMeshes.Clear();
        BuildSplineBatches(Assets, placements);
        return tiles;
    }

    private readonly record struct StaticSceneryTransform97f11(Matrix4 Model, Vector3 Min, Vector3 Max);

    internal static Matrix4 SceneryModel97f11(SceneryPlacementData placement, Matrix4 root, float yaw)
    {
        float scale = placement.Scale == 0f ? 1f : placement.Scale;
        Matrix4 orientation = placement.NativeSceneryOrientation98 is { } authored
            ? Matrix4.CreateFromQuaternion(authored)
            : Matrix4.CreateRotationY(MathHelper.DegreesToRadians(yaw));
        return root * Matrix4.CreateScale(scale) * orientation * Matrix4.CreateTranslation(placement.Position);
    }

    private static StaticSceneryTransform97f11[] PrepareStaticScenery97f11(SceneAssets assets)
    {
        using var timing = new LoadTiming("prepared static scenery transforms");
        var transforms = new StaticSceneryTransform97f11[assets.Placements.Count];
        for (int i = 0; i < transforms.Length; i++)
        {
            if ((i & 1023) == 0) GpuUploadQueue.CheckColdCancellation922();
            var placement = assets.Placements[i];
            var source = assets.Meshes[placement.MeshId];
            var model = SceneryModel97f11(placement, Matrix4.Identity, placement.YawDeg);
            var (min, max) = TransformAabb(source.AabbMin, source.AabbMax, model);
            transforms[i] = new(model, min, max);
        }
        return transforms;
    }

    private void BuildScenery(SceneAssets assets, SmoothRailPath? railPath,
        bool fix22, StaticSceneryTransform97f11[]? preparedTransforms, bool stockRailGeometry)
    {
        SceneryPlacementCount = assets.Placements.Count;
        bool stream = StreamScenery97f11(assets);
        // The current environment renderer is daylight. Retain night meshes in
        // the source catalog and placement file, but respect their source mode.
        var nightOnlyMeshes = assets.HighlandStaticExpansion98 is { } authoredNight
            ? new HashSet<int>(authoredNight.NightMeshes) : new HashSet<int>();
        if (assets.NorthbayNightMeshes98 is { } northbayNight)
            nightOnlyMeshes.UnionWith(northbayNight);
        string assemblyPath=Path.Combine(assets.AssetsDir,"maps",assets.MapId,"scenery_assembly.json");
        using var assemblySource = File.Exists(assemblyPath)
            ? JsonDocument.Parse(File.ReadAllBytes(assemblyPath))
            : null;
        var assemblyAssets = assemblySource?.RootElement.GetProperty("assets") ?? default;
        if (assemblySource is not null)
        {
            foreach(var asset in assemblyAssets.EnumerateObject())
                if(asset.Value.TryGetProperty("nightMode",out var mode) && mode.GetString() is "lamp" or "home")
                    foreach(var mesh in asset.Value.GetProperty("meshes").EnumerateArray())
                        if(mesh.TryGetProperty("nightMesh",out var night) && night.GetBoolean())
                            nightOnlyMeshes.Add(mesh.GetProperty("meshId").GetInt32());
        }

        bool NightPlacement(int index)
        {
#if TRAINZLAB_SURVEYOR_90S1
            if (assets.NativeRemainingPlan93?.Scenery.InstalledSceneryParts98.TryGetValue(index, out var part) == true)
                return part.Night;
#endif
            return nightOnlyMeshes.Contains(assets.Placements[index].MeshId);
        }

        // report 32 (fix22): the special obs records (signals, speed boards,
        // track marks, crossings...) were written with yaw 0 by the v2
        // pipeline (build_v2_assets.py hardcodes rot=0 for bOgs/2Ost/bOnj/
        // rCbo: the rotation field was never located in those payloads). The
        // game aligns these to their host track; derive the missing yaw from
        // the rail centerline (report 32 §orientation).
        float[] yaws = assets.Placements.Select(p => p.YawDeg).ToArray();
        if (fix22)
        {
            yaws = TracksideOrientation.Resolve(assets, assets.Placements,
                railPath, out int oriented, out int viaJunction, out int viaSource);
            if (oriented > 0)
                Console.WriteLine(
                    $"scenery orientation: {oriented} trackside pieces " +
                    "re-oriented from yaw 0 (signals/signage/track marks; " +
                    $"{viaSource} from saved TrackCoordinate facing, " +
                    $"{viaJunction} by the junction-ahead rule, " +
                    $"{oriented - viaSource - viaJunction} by the side rule)");
        }

        // round 55: match crossing chunks to their source data. Two effects:
        //  * the placement yaw is restored from the map's own rCbo record
        //    (the v2 pipeline wrote 0; the source rot aligns the model's road
        //    axis with the road spline - verified on both assets),
        //  * the barrier gate chunks are pulled out of the static scenery so
        //    they can animate with the decoded source KIN frames.
        var crossingYaw = new Dictionary<int, float>();
        var crossingRoot = new Dictionary<int, Matrix4>();
        _sceneryYaws = yaws;
        var gatePlacements = new List<(int Index, CrossingVisual Visual,
            string Bone, float Yaw)>();
#if TRAINZLAB_SURVEYOR_90S1
        var freshParts98 = assets.NativeRemainingPlan93?.Scenery.DriverCrossingParts98;
        if (freshParts98 is not null)
        {
            foreach (var pair in freshParts98)
            {
                int placement = pair.Key;
                var part = pair.Value;
                var p = assets.Placements[placement];
                string key = "route:compound-crossing:" + part.Owner.Member + ":" + part.Owner.Id;
                if (!_freshCrossingAnimations98.TryGetValue(key, out var clip))
                {
                    clip = new CrossingAssetAnim
                    {
                        Kuid = part.Kuid, Username = part.Name, Fps = part.Animation.Fps,
                        FrameCount = part.Animation.Gates.Values.First().Length,
                        NativeDuration98 = part.Animation.NativeDuration98,
                        RootFrame = CrossingFrame(part.Animation.Root),
                        GateFrames = part.Animation.Gates.ToDictionary(gate => gate.Key,
                            gate => gate.Value.Select(CrossingFrame).ToList(), StringComparer.Ordinal)
                    };
                    _freshCrossingAnimations98.Add(key, clip);
                }
                crossingYaw[placement] = p.YawDeg;
                crossingRoot[placement] = clip.RootFrame;
                if (part.Bone is string bone && clip.GateFrames.ContainsKey(bone))
                {
                    var visual = GetOrAddCrossingVisual(part.Kuid, clip, p.Position, key);
                    gatePlacements.Add((placement, visual, bone, p.YawDeg));
                }
            }
        }
#endif
        if (_crossingAssets.Count > 0)
        {
            for (int i = 0; i < assets.Placements.Count; i++)
            {
#if TRAINZLAB_SURVEYOR_90S1
                if (freshParts98?.ContainsKey(i) == true) continue;
#endif
                SceneryPlacementData p = assets.Placements[i];
                string meshName = assets.Meshes[p.MeshId].Name;
                foreach (KeyValuePair<string, CrossingAssetAnim> kv in
                         _crossingAssets)
                {
                    CrossingAssetAnim a = kv.Value;
                    if (!meshName.StartsWith(a.Username + "/",
                            StringComparison.Ordinal))
                        continue;
                    float rot = float.NaN;
                    Vector3 instancePos = Vector3.Zero;
                    foreach ((string kuid, Vector3 ipos, float irot) in
                             _crossingInstances)
                        if (kuid == kv.Key &&
                            (ipos - p.Position).Length <= 3f)
                        {
                            rot = irot;
                            instancePos = ipos;
                            break;
                        }
                    if (float.IsNaN(rot))
                        continue;
                    crossingYaw[i] = rot;
                    crossingRoot[i] = a.RootFrame;
                    CrossingVisual visual = GetOrAddCrossingVisual(
                        kv.Key, a, instancePos);
                    foreach (KeyValuePair<string, string> boneKv in
                             a.ChunkMaterial)
                    {
                        if (boneKv.Value.Length > 0 &&
                            meshName.Contains(boneKv.Value,
                                StringComparison.Ordinal) &&
                            a.GateFrames.ContainsKey(boneKv.Key) &&
                            !gatePlacements.Any(g => g.Index == i))
                            gatePlacements.Add((i, visual, boneKv.Key, rot));
                    }
                    break;
                }
            }
        }
        var gateIndices = new HashSet<int>(gatePlacements.Select(g => g.Index));
#if TRAINZLAB_SURVEYOR_90S1
        _stockSignalTranslations98 = StockSignalTranslations98(assets);
#endif
        var localPointMotors98 = AddLocalUkPointMotorBatches98(assets, yaws, fix22, stream);
        bool useStockMotorMounts98 = UseStockPointMotorMounts98(assets, stockRailGeometry);

        // ANG1 0x4dd9e4 checks Surveyor mode independently of track traversal.
        // The scene still registers each source occurrence for editor and save readback.
        bool driver = !EditorLoad94;
#if TRAINZLAB_SURVEYOR_90S1
        var details98 = PrepareClassicDetails98();
#endif
        var counts = new int[assets.Meshes.Count];
        var assembly = LoadSceneryAssembly(assets, assemblySource);
        for (int i = 0; i < assets.Placements.Count; i++)
        {
            if (gateIndices.Contains(i) || NightPlacement(i))
                continue;
            counts[assets.Placements[i].MeshId]++;
        }

        var batchById = new SceneryBatch?[assets.Meshes.Count];
        var fill = new int[assets.Meshes.Count];
        for (int i = 0; i < assets.Meshes.Count; i++)
        {
            if (counts[i] == 0)
                continue;
            MeshData src = assets.Meshes[i];
            var shared = CreatePlacedSceneryMesh98(i, src, counts[i], stream);
            if (!stream) Materials[src.MaterialId].Texture?.EnsureGpuUpload();
            batchById[i] = new SceneryBatch
            {
                Mesh = shared,
                Material = Materials[src.MaterialId],
                Models = new Matrix4[counts[i]],
                WorldMin = new Vector3[counts[i]],
                WorldMax = new Vector3[counts[i]],
                MeshName = src.Name,
            };
        }

        for (int i = 0; i < assets.Placements.Count; i++)
        {
            if (gateIndices.Contains(i) || NightPlacement(i))
                continue;
            SceneryPlacementData p = assets.Placements[i];
            MeshData src = assets.Meshes[p.MeshId];
            SceneryBatch batch = batchById[p.MeshId]!;
            int slot = fill[p.MeshId]++;
            float yaw = crossingYaw.TryGetValue(i, out float cy) ? cy : yaws[i];
            bool hasCrossingRoot = crossingRoot.TryGetValue(i, out Matrix4 rootModel);
            bool usePrepared = preparedTransforms is not null && !hasCrossingRoot &&
                BitConverter.SingleToInt32Bits(yaw) == BitConverter.SingleToInt32Bits(p.YawDeg);
            Matrix4 model = usePrepared ? preparedTransforms![i].Model :
                SceneryModel97f11(p, hasCrossingRoot ? rootModel : Matrix4.Identity, yaw);
            if (useStockMotorMounts98 && p.MeshId == 298)
            {
                var fitted = MountStockPointMotor98(i, p, model, yaw);
                usePrepared &= fitted == model;
                model = fitted;
            }
#if TRAINZLAB_SURVEYOR_90S1
            if (_stockSignalTranslations98?.TryGetValue(i,out var signalTranslation) == true)
            {
                model *= Matrix4.CreateTranslation(signalTranslation);
                usePrepared = false;
            }
#endif
            BindIndustryVisual922(assets,i,batch,slot,src,model);
            if (p.IndustryIdlePose98 is { } idle)
            {
                model = idle * model;
                usePrepared = false;
            }
            ClassicSceneryBone98? kin = null;
#if TRAINZLAB_SURVEYOR_90S1
            if (assets.NativeRemainingPlan93?.Scenery.InstalledSceneryParts98.TryGetValue(i, out var installedPart) == true)
                kin = installedPart.Kin98;
            if (EditorLoad94)
                _surveyedSceneryParts97f11.Add(i, assembly.TryGetValue(i, out var surveyed)
                    ? new(false, model, surveyed.Frames, surveyed.Fps, surveyed.Loop)
                    : new(false, model, null, 0, false) { Kin98 = kin });
#endif
            if (kin is { } authored)
            {
                usePrepared = false;
                if (authored.Moving) _sceneryAnimations.Add((batch, slot, src, model, null, 0, authored));
                model = authored.Pose(0) * model;
            }
            else if (assembly.TryGetValue(i, out var bone))
            {
                usePrepared = false;
                if (bone.Loop && bone.Frames.Length > 1)
                    _sceneryAnimations.Add((batch, slot, src, model, bone.Frames, bone.Fps, null));
                model = bone.Frames[0] * model;
            }
            batch.Models[slot] = model;
            BindJunctionVisual89(assets,i,p,batch,slot,model);
            if (driver && p.SurveyorOnly98 || localPointMotors98?.Contains(i) == true)
            {
                batch.HiddenSlots89 ??= new bool[batch.Count];
                batch.HiddenSlots89[slot] = true;
            }
            BindTurntableVisual(assets, i, assemblyAssets, p, src, batch, slot, model);
            (batch.WorldMin[slot], batch.WorldMax[slot]) = usePrepared
                ? (preparedTransforms![i].Min, preparedTransforms[i].Max)
                : TransformAabb(src.AabbMin, src.AabbMax, model);
#if TRAINZLAB_SURVEYOR_90S1
            if (details98.TryGetValue(i, out var detail)) detail.Owner.Bind(batch, slot, detail.Part);
            RegisterSurveyorOccurrence21(i,batch,slot,src,false,kin is { Moving: true } ||
                assembly.TryGetValue(i,out var occurrenceAnimation21)&&occurrenceAnimation21.Loop&&occurrenceAnimation21.Frames.Length>1);
#endif
            SurveyorScenery?.RegisterPlacement(i,batch,slot,src,_surveyorLayerFlags!);
        }

        // Group draws by material to keep texture switches down; transparent
        // batches are drawn separately by the renderer.
        SceneryBatches.AddRange(
            batchById.Where(b => b is not null).Select(b => b!)
                .OrderBy(b => b.Material.Id));

        // Report 72 E01: the same instanced path for the source-tagged
        // night-only meshes. They keep their authored placement transforms and
        // stay out of the daylight batches; the renderer draws them when the
        // environment clock crosses the dusk threshold.
        NightSceneryPlacementCount = 0;
        var nightCounts = new int[assets.Meshes.Count];
        for (int i = 0; i < assets.Placements.Count; i++)
        {
            if (gateIndices.Contains(i) || !NightPlacement(i))
                continue;
            nightCounts[assets.Placements[i].MeshId]++;
            NightSceneryPlacementCount++;
        }
        var nightBatchById = new SceneryBatch?[assets.Meshes.Count];
        var nightFill = new int[assets.Meshes.Count];
        for (int i = 0; i < assets.Meshes.Count; i++)
        {
            if (nightCounts[i] == 0)
                continue;
            MeshData src = assets.Meshes[i];
            nightBatchById[i] = new SceneryBatch
            {
                Mesh = new InstancedMesh(src.Vertices, src.Indices,
                    MeshData.VertexStrideFloats, nightCounts[i], stream),
                Material = Materials[src.MaterialId],
                Models = new Matrix4[nightCounts[i]],
                WorldMin = new Vector3[nightCounts[i]],
                WorldMax = new Vector3[nightCounts[i]],
                MeshName = src.Name,
            };
        }
        for (int i = 0; i < assets.Placements.Count; i++)
        {
            SceneryPlacementData p = assets.Placements[i];
            if (gateIndices.Contains(i) || !NightPlacement(i))
                continue;
            MeshData src = assets.Meshes[p.MeshId];
            SceneryBatch batch = nightBatchById[p.MeshId]!;
            int slot = nightFill[p.MeshId]++;
            if (driver && p.SurveyorOnly98)
            {
                batch.HiddenSlots89 ??= new bool[batch.Count];
                batch.HiddenSlots89[slot] = true;
            }
            float yaw = MathHelper.DegreesToRadians(
                crossingYaw.TryGetValue(i, out float cy) ? cy : yaws[i]);
            float scale = p.Scale == 0f ? 1f : p.Scale;
            Matrix4 model = Matrix4.CreateScale(scale) *
                            Matrix4.CreateRotationY(yaw) *
                            Matrix4.CreateTranslation(p.Position);
            batch.Models[slot] = model;
            (batch.WorldMin[slot], batch.WorldMax[slot]) =
                TransformAabb(src.AabbMin, src.AabbMax, model);
#if TRAINZLAB_SURVEYOR_90S1
            if (details98.TryGetValue(i, out var detail)) detail.Owner.Bind(batch, slot, detail.Part);
            RegisterSurveyorOccurrence21(i,batch,slot,src,true,false);
            if (EditorLoad94) _surveyedSceneryParts97f11.Add(i, new(true, model, null, 0, false));
#endif
            SurveyorScenery?.RegisterPlacement(i,batch,slot,src,_surveyorLayerFlags!);
        }
        NightSceneryBatches.AddRange(
            nightBatchById.Where(b => b is not null).Select(b => b!)
                .OrderBy(b => b.Material.Id));
        if (NightSceneryBatches.Count > 0)
            Console.WriteLine($"night meshes: {NightSceneryPlacementCount} " +
                $"source placements in {NightSceneryBatches.Count} batches " +
                "(drawn only on the environment night schedule)");

        BuildCrossingGateBatches(assets, gatePlacements);
#if TRAINZLAB_SURVEYOR_90S1
        SealSurveyorOccurrences21();
#endif
        SurveyorScenery?.SealBindings();
    }

    private CrossingVisual GetOrAddCrossingVisual(string kuid,
        CrossingAssetAnim asset, Vector3 position, string? nativeOwner98 = null)
    {
        foreach (CrossingVisual v in CrossingVisuals)
            if (v.Kuid == kuid && (nativeOwner98 is null
                ? v.NativeOwner98 is null && (v.Position - position).Length <= 3f
                : v.NativeOwner98 == nativeOwner98))
                return v;
        var visual = new CrossingVisual
        {
            Kuid = kuid,
            Username = asset.Username,
            Position = position,
            NativeOwner98 = nativeOwner98,
            FrameCount = asset.FrameCount,
            FramesPerSecond = asset.Fps,
            NativeDuration98 = asset.NativeDuration98,
            // Crossing construction starts at state 2. The native clip begins at frame zero.
            Phase = asset.NativeDuration98.HasValue ? 0 : asset.FrameCount - 1,
            Closed = asset.NativeDuration98.HasValue,
        };
        CrossingVisuals.Add(visual);
        return visual;
    }

    private void BuildCrossingGateBatches(SceneAssets assets,
        List<(int Index, CrossingVisual Visual, string Bone, float Yaw)> gates)
    {
        if (gates.Count == 0)
            return;
        foreach (IGrouping<int, (int Index, CrossingVisual Visual,
                     string Bone, float Yaw)> group in gates.GroupBy(g =>
                     assets.Placements[g.Index].MeshId))
        {
            List<(int Index, CrossingVisual Visual, string Bone, float Yaw)>
                list = group.ToList();
            MeshData src = assets.Meshes[group.Key];
            var batch = new SceneryBatch
            {
                Mesh = new InstancedMesh(src.Vertices, src.Indices,
                    MeshData.VertexStrideFloats, list.Count),
                Material = Materials[src.MaterialId],
                Models = new Matrix4[list.Count],
                WorldMin = new Vector3[list.Count],
                WorldMax = new Vector3[list.Count],
                MeshName = src.Name,
            };
            for (int k = 0; k < list.Count; k++)
            {
                (int index, CrossingVisual visual, string bone, float yaw) =
                    list[k];
                SceneryPlacementData p = assets.Placements[index];
                float scale = p.Scale == 0f ? 1f : p.Scale;
                Matrix4 placement = Matrix4.CreateScale(scale) *
                    Matrix4.CreateRotationY(MathHelper.DegreesToRadians(yaw)) *
                    Matrix4.CreateTranslation(p.Position);
                CrossingAssetAnim asset = visual.NativeOwner98 is string key
                    ? _freshCrossingAnimations98[key] : _crossingAssets[visual.Kuid];
                List<Matrix4> frames = asset.GateFrames[bone];
                int frame = Math.Clamp((int)MathF.Round(visual.Phase), 0,
                    frames.Count - 1);
                Matrix4 model = frames[frame] * placement;
                batch.Models[k] = model;
                (batch.WorldMin[k], batch.WorldMax[k]) =
                    TransformAabb(src.AabbMin, src.AabbMax, model);
#if TRAINZLAB_SURVEYOR_90S1
                RegisterSurveyorOccurrence21(index,batch,k,src,false,true);
#endif
                visual.Gates.Add(new CrossingGate
                {
                    Kuid = visual.Kuid,
                    Bone = bone,
                    Batch = batch,
                    Slot = k,
                    Placement = placement,
                    Frames = frames.ToArray(),
                    AabbMin = src.AabbMin,
                    AabbMax = src.AabbMax,
                });
            }
            SceneryBatches.Add(batch);
        }
    }

    private void BuildConsists(SceneAssets assets, TrackNetwork simNetwork,bool strictSource93=false,
        VehicleRailSupport? preparedSupport = null)
    {
        _vehicleSupport = preparedSupport ?? new VehicleRailSupport(assets,simNetwork);
        _vehicleGeometry = new VehicleTrackGeometry(simNetwork,_vehicleSupport);
        List<ResolvedConsist> resolved = ConsistLayout.Resolve(assets.Consists, assets.Meshes);
        // report 27: the exported vehicle transforms were built on the previous
        // track graph (struct21 moved the rail), so the viewer binds every rake
        // to the struct21 network with the same projection the sim uses and
        // renders the bound poses. Switching the sim on/off therefore does not
        // move the trains. If the bind cannot be made the exported poses stay.
        try
        {
            _viewerSim = TrainSim.Build(simNetwork, resolved);
            _viewerSim.BodyGeometry=_vehicleGeometry;
            foreach (Train train in _viewerSim.Trains)
                Console.WriteLine(
                    $"consist bind: {train.Name} projection " +
                    $"{train.BindProjectionError * 1000:F0} mm, reconstruction " +
                    $"{train.BindReconstructionError * 1000:F2} mm (viewer poses)");
        }
        catch (Exception e)
        {
            if(strictSource93)throw;
            Console.Error.WriteLine($"consist bind failed ({e.Message}); " +
                                    "using exported viewer poses");
            _viewerSim = null;
        }
        for (int consistIndex = 0; consistIndex < resolved.Count; consistIndex++)
        {
            ResolvedConsist rc = resolved[consistIndex];
            Train? bound = _viewerSim is not null && consistIndex < _viewerSim.Trains.Count
                ? _viewerSim.Trains[consistIndex] : null;
            var parts = new List<ConsistDraw>();
            var partStarts = new int[rc.Source.Vehicles.Count];
            var partCounts = new int[rc.Source.Vehicles.Count];
            for (int vi = 0; vi < rc.Source.Vehicles.Count; vi++)
            {
                ConsistVehicleData vehicle = rc.Source.Vehicles[vi];
                _vehicleBones?.Bind(bound?.Vehicles[vi].Spec.Traincar??vehicle.TraincarKuid??
                    TrainPhysicsCatalog.Resolve(vehicle.Name).Traincar,vehicle.Parts);
                Vector3 vehiclePos = bound is not null
                    ? _viewerSim!.Network.PositionAt(bound.Vehicles[vi].Pose)
                    : rc.VehiclePositions[vi];
                // RenderYawDeg converts the exported WorldYawDeg (front-to-back
                // data convention, +Z-forward catalog meshes) to mesh-space yaw; the
                // consist-list car-dir reversal is already baked into the
                // export (report 19 §4). VehicleReversed stays a diagnostic
                // and must never re-apply a 180 deg flip (double-flip bug).
                float dataYaw = bound is not null
                    ? bound.WorldYawDeg(bound.Vehicles[vi])
                    : vehicle.WorldYawDeg;
                vehiclePos = _vehicleSupport.Position(vehiclePos,bound?.Vehicles[vi].Pose);
                Matrix4 vehicleTransform = Matrix4.CreateRotationX(MathHelper.DegreesToRadians(
                        bound is not null ? bound.RenderPitchDeg(bound.Vehicles[vi]) : 0f)) * Matrix4.CreateRotationY(
                        MathHelper.DegreesToRadians(ConsistLayout.RenderYawDeg(dataYaw))) *
                    Matrix4.CreateTranslation(vehiclePos);
                float noseSign=bound is not null && bound.Vehicles[vi].Reversed?1:-1;
                VehicleTrackGeometry.Frame? bodyFrame=null;
                if(bound is not null)
                {
                    bodyFrame=_vehicleGeometry.Body(bound.Vehicles[vi].Pose,noseSign,vehicle.Parts);
                    vehicleTransform=bodyFrame.Value.Model;
                }

                partStarts[vi] = parts.Count;
                foreach (ConsistPartData part in vehicle.Parts)
                {
                    Mesh mesh = GetConsistMesh(part.MeshId);
                    MeshData src = assets.Meshes[part.MeshId];
                    Matrix4 local = Matrix4.CreateRotationY(
                                        MathHelper.DegreesToRadians(part.YawDeg)) *
                                    Matrix4.CreateTranslation(part.Offset);
                    Matrix4 model = part.BoneMatrix * local * vehicleTransform;
                    if(part.IsBogey && bound is not null)
                        model=part.BoneMatrix*Matrix4.CreateRotationY(MathHelper.DegreesToRadians(part.YawDeg))*
                            _vehicleGeometry.Bogie(bound.Vehicles[vi].Pose,noseSign,part.Offset,bodyFrame,part.YawDeg!=0).Model;
                    (Vector3 lo, Vector3 hi) = TransformAabb(src.AabbMin, src.AabbMax, model);
                    parts.Add(new ConsistDraw
                    {
                        Mesh = mesh,
                        Material = Materials[src.MaterialId],
                        Model = model,
                        Name = part.Name,
                        IsBogey = part.IsBogey,
                        StockMeshId98 = part.MeshId,
                        QueueInstanceCargo98 = part.QueueInstanceCargo98,
                        BoneMatrix=part.BoneMatrix,
                        WorldMin = lo,
                        WorldMax = hi,
                        LocalModel = local,
                        LocalMin = src.AabbMin,
                        LocalMax = src.AabbMax,
                    });
                }
                partCounts[vi] = parts.Count - partStarts[vi];
            }

            Consists.Add(new ConsistInstance
            {
                Name = rc.Source.Name,
                Anchor = bound is not null
                    ? _viewerSim!.Network.PositionAt(bound.Vehicles[0].Pose)
                    : rc.Source.Vehicles.Count > 0
                        ? rc.Source.Vehicles[0].Position : rc.Source.Position,
                VehicleCount = rc.Source.Vehicles.Count,
                ReversedVehicles = rc.FlipCount,
                Parts = parts,
                VehiclePartStarts = partStarts,
                VehiclePartCounts = partCounts,
                VehicleNames = rc.Source.Vehicles.Select(v => v.Name).ToArray(),
                ShadowSupports98 = bound?.Vehicles.Select(v => ((TrackPose?)v.Pose, (TrackNetwork?)simNetwork, false)).ToArray(),
            });
            ConsistPartCount += parts.Count;

            Console.WriteLine(
                $"consist: {rc.Source.Name} - {rc.Source.Vehicles.Count} vehicles, " +
                $"{parts.Count} parts ({parts.Count(p => p.IsBogey)} bogey), " +
                $"exported gap error {rc.MinGapError:F2}..{rc.MaxGapError:F2} m, " +
                $"{rc.FlipCount} reversed, " +
                $"max forward yaw delta {rc.MaxForwardYawDeltaDeg:F2} deg");
        }
    }

    /// <summary>
    /// CAB-CATALOGUE: the interior kuid a vehicle's own config declares, or null
    /// when it declares none. Freight/passenger stock and vehicles whose config is
    /// not in the shipped archive set resolve to null and draw no cockpit.
    /// </summary>
    public string? InteriorKuidFor(string? vehicleName) => Cabs?.InteriorFor(vehicleName);

    /// <summary>
    /// CAB-CATALOGUE: the built interior for one asset kuid, created on first use
    /// from the catalog mesh ids (null when that asset was not imported).
    /// </summary>
    public CabInterior? CabFor(string? interiorKuid)
    {
        if (string.IsNullOrEmpty(interiorKuid))
            return null;
        if (_cabInteriors.TryGetValue(interiorKuid, out CabInterior? built))
            return built;
        if (Cabs?.CatalogueFor(interiorKuid) is not { } data)
            return null;
        CabCrashDiagnostics87.Interior(data.AssetKuid,data.CameraEntry);
        CabCrashDiagnostics87.Phase("cab-build");
        try
        {
            using (new LoadTiming("cab interior " + interiorKuid))
                built = CabInterior.Build(data, Materials, GetConsistMesh, Assets.Meshes,Assets.AssetsDir);
        }
        catch(Exception error) { CabCrashDiagnostics87.Report(error); throw; }
        _cabInteriors[interiorKuid] = built;
        Console.WriteLine(
            $"cab interior: built {interiorKuid} '{data.AssetFilename}' " +
            $"{built.PartCount} parts, {built.TriangleCount} triangles, camera " +
            $"{data.CameraEntry} eye {built.EyeLocal.X:F3},{built.EyeLocal.Y:F3}," +
            $"{built.EyeLocal.Z:F3} yaw {built.CameraYawRad:F3} pitch " +
            $"{built.CameraPitchRad:F3} (drawn only on its own vehicles)");
        return built;
    }

    /// <summary>
    /// CAB-CATALOGUE: resolves and places the cockpit for one frame. The interior is
    /// chosen by the kuid of the vehicle whose body contains the eye (the leading
    /// vehicle of the driven consist); a vehicle that declares no interior yields no
    /// cockpit and a named reason instead of a substitute cab.
    /// </summary>
    public CabInterior? PlaceCab(Vector3 eye, Vector3 travelTangent, out CabHost host)
    {
        host = default;
        PlacedCabKuid = "";
        PlacedCabVehicle = "";
        PlacedCabConsistIndex = -1;
        PlacedCabVehicleIndex = -1;
        CabRefusalReason = "";
        CabNoInteriorDeclared = false;
        if(CurrentCabView is {} requested)
        {
            host=requested.Host;
            var selected=CabFor(requested.InteriorKuid);
            if(selected is null){CabRefusalReason="The source interior is not imported: "+requested.InteriorKuid;return null;}
            CabCrashDiagnostics87.Phase("cab-place-animation-admission");
            try
            {
                selected.BindRuntimeAnimations83(requested.Animations83);
                selected.PlaceAt(requested.Model,requested.BodyForward,host,requested.Controls);
            }
            catch(Exception error) { CabCrashDiagnostics87.Report(error); throw; }
            PlacedCabKuid=selected.AssetKuid;PlacedCabVehicle=host.VehicleName;
            PlacedCabConsistIndex=host.ConsistIndex;PlacedCabVehicleIndex=host.VehicleIndex;
            return selected;
        }
        if(!InternalCameraRequested)
        {CabRefusalReason="External camera has no interior target";return null;}
        if(InternalCameraRefusal.Length>0)
        {
            CabRefusalReason=InternalCameraRefusal;CabNoInteriorDeclared=RequestedCabHasNoInterior;
            return null;
        }
        CabRefusalReason="The requested interior target has no published source vehicle frame";
        return null;
    }

    /// <summary>
    /// report 33: resolve the VM signal list to lamp anchors. The signal's
    /// world position from the bridge data is matched against the scenery
    /// placements (the signal asset contributes 2-3 sub-meshes at the same
    /// spot); the head height is the top of those meshes, minus half a metre
    /// so the glow sits on the head. No anchors are added when the VM is
    /// unavailable, so the v13 visuals are untouched.
    /// </summary>
    public int BindSignalLamps(IReadOnlyList<GslSignalInfo> signals)
    {
        SignalLamps.Clear();
        if (signals.Count == 0) return 0;
        var signalMeshes = Assets.Meshes.Select(mesh =>
            mesh.Name.Contains("signal", StringComparison.OrdinalIgnoreCase)).ToArray();
        var candidates = new List<int>();
        for (int i = 0; i < Assets.Placements.Count; i++)
            if (signalMeshes[Assets.Placements[i].MeshId]) candidates.Add(i);

        foreach (GslSignalInfo info in signals)
        {
            int first = -1;
            int count = 0;
            float x = 0f, z = 0f, top = float.MinValue;
            // Keep accumulation and the first matching occurrence in the
            // original placement order, including overlapping meshes.
            foreach (int candidate in candidates)
            {
                SceneryPlacementData p = Assets.Placements[candidate];
                float dx = p.Position.X - info.Position.X;
                float dz = p.Position.Z - info.Position.Z;
                float dy = MathF.Abs(p.Position.Y - info.Position.Y);
                if (!(dx * dx + dz * dz <= 2.25f && dy <= 3f)) continue;
                if (first < 0) first = candidate;
                count++;
                x += p.Position.X;
                z += p.Position.Z;
                float scale = p.Scale == 0f ? 1f : p.Scale;
                top = MathF.Max(top, p.Position.Y + Assets.Meshes[p.MeshId].AabbMax.Y * scale);
            }
            Vector3 position;
            Vector3? facing = null;
            if (first >= 0)
            {
                position = new Vector3(x / count, MathF.Max(top - 0.6f,
                    info.Position.Y + 2f), z / count);
                int placement = Assets.Placements.IndexOf(Assets.Placements[first]);
                float yaw = MathHelper.DegreesToRadians(_sceneryYaws[placement]);
                facing = new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw));
                position += facing.Value * 0.12f;
            }
            else
            {
                position = info.Position + new Vector3(0f, 3f, 0f);
            }
            SignalLamps.Add(new SignalLampAnchor
            {
                ObjId = info.Index,
                Position = position,
                Facing = facing,
            });
        }
        return SignalLamps.Count;
    }

    /// <summary>
    /// Sim hook (report 21): move one vehicle of one consist to a new world
    /// pose, recomputing every part transform and culling box. Viewer mode
    /// never calls this, so the rendered scene stays byte-identical.
    /// <paramref name="yawDeg"/> is a render-space yaw
    /// (<see cref="ConsistLayout.RenderYawDeg"/>), identical at bind to the
    /// static path so sim t=0 reproduces the exported pose.
    /// </summary>
    public void SetConsistVehicleVisible(int consistIndex,int vehicleIndex,bool visible)
    {
        NativeActor(consistIndex,vehicleIndex).SetVisible(visible);
    }
    public void SetConsistVehiclePose(int consistIndex, int vehicleIndex,
        Vector3 position, float yawDeg, float pitchDeg = 0f, TrackPose? supportPose = null,
        NativeVehicleBodyInputs? bodyInputs = null, float speed = 0, float lateral = 0,
        TrackNetwork? supportNetwork = null)
    {
        position = _vehicleSupport.Position(position,supportPose);
        ConsistInstance consist = Consists[consistIndex];
        consist.SetShadowSupport98(vehicleIndex, supportPose, supportNetwork ?? Network);
        int start = consist.VehiclePartStarts[vehicleIndex];
        int count = consist.VehiclePartCounts[vehicleIndex];
        Matrix4 vehicleTransform = Matrix4.CreateRotationX(MathHelper.DegreesToRadians(pitchDeg)) * Matrix4.CreateRotationY(
                MathHelper.DegreesToRadians(yawDeg)) *
            Matrix4.CreateTranslation(position);
        var source=ConsistSource(consistIndex).Vehicles[vehicleIndex];
        float noseSign=supportPose is {} pose?VehicleTrackGeometry.NoseSign(supportNetwork??Network,pose,yawDeg):0;
        VehicleTrackGeometry.Frame? bodyFrame=null;
        if(supportPose is {} bodyPose)
        {
            bodyFrame=_vehicleGeometry.Body(bodyPose,noseSign,source.Parts,bodyInputs,speed,lateral);
            vehicleTransform=bodyFrame.Value.Model;
        }
        void PublishParts(Matrix4 transform)
        {
        for (int i = start; i < start + count; i++)
        {
            ConsistDraw draw = consist.Parts[i];
            Matrix4 model = draw.BoneMatrix * draw.LocalModel * transform;
            var part=source.Parts[i-start];
            if(draw.IsBogey && supportPose is {} bogiePose)
                model=draw.BoneMatrix*Matrix4.CreateRotationY(MathHelper.DegreesToRadians(part.YawDeg))*
                    _vehicleGeometry.Bogie(bogiePose,noseSign,part.Offset,bodyFrame,part.YawDeg!=0).Model;
            draw.Model = model;
            (draw.WorldMin, draw.WorldMax) =
                TransformAabb(draw.LocalMin, draw.LocalMax, model);
        }
        }
        if(bodyFrame is {} nativeBody)
            NativeActor(consistIndex,vehicleIndex).Publish(nativeBody,PublishParts);
        else PublishParts(vehicleTransform);
    }

    /// <summary>Restore a consist to its viewer pose (the struct21 network bind
    /// when available, else the exported transform), used when the sim is
    /// switched off; sim t=0 and the viewer then show the same poses.</summary>
    public void ResetConsistPoses(int consistIndex)
    {
        Consists[consistIndex].Hidden = false;
        if (_viewerSim is not null && consistIndex < _viewerSim.Trains.Count)
        {
            Train train = _viewerSim.Trains[consistIndex];
            for (int vi = 0; vi < train.Vehicles.Count; vi++)
                SetConsistVehiclePose(consistIndex, vi,
                    _viewerSim.Network.PositionAt(train.Vehicles[vi].Pose),
                    ConsistLayout.RenderYawDeg(train.WorldYawDeg(train.Vehicles[vi])),
                    train.RenderPitchDeg(train.Vehicles[vi]),train.Vehicles[vi].Pose,supportNetwork:_viewerSim.Network);
            return;
        }
        List<ConsistVehicleData> vehicles = ConsistSource(consistIndex).Vehicles;
        for (int vi = 0; vi < vehicles.Count; vi++)
        {
            SetConsistVehiclePose(consistIndex, vi, vehicles[vi].Position,
                ConsistLayout.RenderYawDeg(vehicles[vi]));
        }
    }

    private Mesh GetConsistMesh(int meshId)
    {
        Materials[Assets.Meshes[meshId].MaterialId].Texture?.EnsureGpuUpload();
        if (!_consistMeshes.TryGetValue(meshId, out Mesh? mesh))
        {
            MeshData src = Assets.Meshes[meshId];
            mesh = _stockBump98?.CreateMesh(meshId, src) ??
                Mesh.Create(src.Vertices, src.Indices, MeshData.VertexStrideFloats, PrimitiveType.Triangles);
            _consistMeshes[meshId] = mesh;
        }
        return mesh;
    }

    internal static (Vector3 Min, Vector3 Max) TransformAabb(Vector3 min, Vector3 max,
        Matrix4 m)
    {
        Vector3 lo = new(float.MaxValue);
        Vector3 hi = new(float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3(
                (i & 1) == 0 ? min.X : max.X,
                (i & 2) == 0 ? min.Y : max.Y,
                (i & 4) == 0 ? min.Z : max.Z);
            Vector3 world = Vector3.TransformPosition(corner, m);
            lo = Vector3.ComponentMin(lo, world);
            hi = Vector3.ComponentMax(hi, world);
        }
        return (lo, hi);
    }

    private JunctionOverlay? _preparedJunctionOverlay97f11;
    internal JunctionOverlay? TakePreparedJunctionOverlay97f11()
    {
        var result = _preparedJunctionOverlay97f11;
        _preparedJunctionOverlay97f11 = null;
        return result;
    }

    public void Dispose()
    {
        TakePreparedJunctionOverlay97f11()?.Dispose();
#if TRAINZLAB_SURVEYOR_90S1
        _nativeLayerLease93?.Dispose();_nativeLayerLease93=null;
#endif
        UnbindVehicleAnimations();
        foreach(var actor in _nativeActors.Values)actor.Retire();
        // Cached interiors own atlas GPU clones and animation admission leases.
        // Release them on this same live-context Scene disposal path, before shared meshes.
        foreach(var interior in _cabInteriors.Values)interior.Dispose();
        _cabInteriors.Clear();
        TerrainMesh.Dispose();Boards97f1?.Dispose();
        foreach(var water in WaterMeshes) water.Mesh.Dispose();
        WaterOpacity?.Dispose();
        BridgeStoneMesh?.Dispose();
        BridgeSteelMesh?.Dispose();
        PortalMesh?.Dispose();
        GroundArray?.Dispose();
        GroundWeights?.Dispose();
        foreach (SceneryBatch b in SplineBatches)
            b.Mesh.Dispose();
        foreach ((Mesh mesh, SceneMaterial _) in SplineStructureMeshes)
            mesh.Dispose();
        foreach (SceneryBatch b in SceneryBatches)
            b.Mesh.Dispose();
        foreach (SceneryBatch b in NightSceneryBatches)
            b.Mesh.Dispose();
        foreach (Mesh mesh in _consistMeshes.Values)
            mesh.Dispose();
        DisposeClassicCarzSurfaces98();
        foreach (var wheels in _customBogieDraws98.Values)
            if (wheels is not null)
                foreach (var item in wheels) item.Draw.Mesh.Dispose();
        ExternalSplineLodDraw?.Dispose();
        HighlandProceduralDraw98?.Dispose();
        _stockBump98?.Dispose();
        foreach (Texture t in _textures)
            t.Dispose();
    }
}
