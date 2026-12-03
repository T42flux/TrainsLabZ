using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static partial class SplineBuilder
{
    internal static IReadOnlyList<ExternalSplineLodModule98> BuildExternalRouteLod98(SceneAssets assets)
    {
        var context = assets.ExternalSplineLod98 ?? throw new InvalidDataException("Missing verified external spline LOD catalogue.");
        var required = context.Styles.Where(style => !style.Value.IsLocalDistanceLod98).Select(style => style.Key).ToArray();
        if (required.Length == 0 && (assets.AuthoredRoute is not { } route ||
            !route.Links.Values.Any(link => context.Styles.ContainsKey(link.Kuid))))
            return Array.Empty<ExternalSplineLodModule98>();
        var source = assets.AuthoredRoute ?? throw new InvalidDataException("External spline LOD requires the actual source track bank.");
        var terrain = assets.AuthoredTerrain ?? throw new InvalidDataException("External spline LOD requires the native terrain bank.");
        if (!assets.NativeSplineIdentities || assets.NativeCompletion93 is not null)
            throw new InvalidDataException("External spline LOD requires the current authored route graph.");

        var resources = new NativeRouteResourceOwner(source);
        if (!NativeRouteResourceAcquisition.Initialize(resources, assets).Complete)
            throw new InvalidDataException("External spline LOD requires all original attached shape owners.");
        var sectors = new NativeRouteSectorOwner(source, terrain);
        NativeRouteSectorAdmission.AdmitAll(sectors, terrain);
        var binding = NativeAuthoredRouteBinding.FromLiveScene(assets, UserTrackSourceInput93.ReadRouteBytes(assets),
            resources, sectors, new HashSet<uint>(), (_, _) => throw new InvalidOperationException("A render build cannot publish a point."));

        var covered = new HashSet<string>(StringComparer.Ordinal);
        var modules = new List<ExternalSplineLodModule98>();
        foreach (var link in source.Links.Values.OrderBy(link => link.RecordOffset))
        {
            if (!context.Styles.TryGetValue(link.Kuid, out var asset)) continue;
            covered.Add(link.Kuid);
            var state = binding.Catalog.Build(link.Id);
            int handle = checked((int)link.Id);
            EmitExternalRouteLodLink98(source, link, asset, assets.Terrain, state,
                arc => binding.Route.Position(new NativeTrackCoordinate(handle, arc, true)), modules);
        }
        if (!covered.IsSupersetOf(required)) throw new InvalidDataException("Authored route did not consume all three verified spline LOD styles.");
        return modules;
    }

    internal static void EmitExternalRouteLodLink98(AuthoredRouteData source, AuthoredRouteLink link,
        ExternalSplineLodAsset98 asset, TerrainData terrain, NativePortCurveState state,
        Func<float, Vector3> position, List<ExternalSplineLodModule98> modules)
    {
        if (asset.AttachedSplines.ValueKind == System.Text.Json.JsonValueKind.Object)
        {
            if (link.Kind != "rBkt" || link.Children.Count != asset.AttachedSplines.EnumerateObject().Count())
                throw new InvalidDataException("Authored LOD bridge has a different carried-track owner.");
            for (int i = 0; i < link.Children.Count; ++i)
            {
                var child = asset.AttachedSplines.GetProperty(i.ToString(System.Globalization.CultureInfo.InvariantCulture))
                    .GetProperty("spline-kuid");
                var words = child.GetProperty("kuid").GetString()!.Split(':');
                int user = int.Parse(words[0], System.Globalization.CultureInfo.InvariantCulture);
                int revision = child.GetProperty("version").GetInt32();
                string wire = FormattableString.Invariant($"{(user & 0x1ffffff) | revision << 25}:{words[1]}");
                if (source.Links[link.Children[i].Link].Kuid != wire)
                    throw new InvalidDataException("Authored LOD bridge has a different carried-track resource.");
            }
        }
        else if (link.Kind != "tSkt")
            throw new InvalidDataException("Authored LOD rail has a different source placement owner.");

        EmitExternalRouteLodModules98(asset, terrain, state, position, modules);
    }

    internal static void EmitExternalRouteLodModules98(ExternalSplineLodAsset98 asset, TerrainData terrain,
        NativePortCurveState state, Func<float, Vector3> position, List<ExternalSplineLodModule98> modules)
    {
        var curve = state.Curve ?? throw new InvalidDataException("External LOD source link has no native curve.");
        if (!(state.TraversalLength > 0f) || !float.IsFinite(state.TraversalLength) || !(curve.Length > 0f))
            throw new InvalidDataException("External LOD source link has an invalid native length.");
        // TrackStretch 0x606a2c fits the legacy cells with a floor count. The modern LOD
        // projector at 0x1a5950 uses the rounded repeat convention.
        bool legacy = asset.LegacyUnitDistance98.HasValue;
        int count = Math.Max(1, checked((int)(state.TraversalLength / asset.ModuleLength + (legacy ? 0f : .5f))));
        float pitch = curve.Length / count;
        var parts = asset.Leaves.Values.SelectMany(leaf => leaf.Parts.Select(part => (leaf, part)))
            .DistinctBy(pair => pair.part.MeshId).ToArray();
        float floorThreshold = !legacy && asset.SourceTrack.TryGetProperty("adjust-height-to-ground-threshold", out var threshold)
            ? threshold[0].GetSingle() : float.MinValue;
        var unit = legacy ? asset.Leaves[asset.Tree.Low!.Mesh!] : null;
        float unitScale = state.TraversalLength / count / asset.ModuleLength;

        for (int i = 0; i < count; i++)
        {
            float start = i * pitch;
            float end = i == count - 1 ? curve.Length : (i + 1) * pitch;
            Vector3 from = position(start), to = position(end);
            var projected = new Dictionary<int, ExternalSplineLodProjection98>();
            var frames = new Dictionary<float, (Vector3 Base, Matrix4 Rotation)>();
            foreach (var (leaf, part) in parts)
            {
                MeshData shape = asset.Meshes[part.MeshId];
                if (ReferenceEquals(leaf, unit))
                {
                    // MeshReducingTrackObject 0x5b179c aims along the 3D chord and uses the
                    // fitted planar length for its longitudinal scale.
                    var chord = to - from;
                    if (!(chord.LengthSquared > 0f))
                        throw new InvalidDataException("Legacy unit-mesh cell has coincident endpoints.");
                    var model = Matrix4.CreateScale(1f, 1f, unitScale) * Orient(chord.Normalized()) * Matrix4.CreateTranslation(from);
                    projected.Add(part.MeshId, new(shape, null, model));
                    continue;
                }
                Matrix4 bind = ExternalSplineLodDraw98.RigidModel(leaf, part, Matrix4.Identity);
                float[] geometry = new float[shape.Vertices.Length];
                var originalTangents = asset.BumpMaterials.GetValueOrDefault(part.MeshId)?.Tangents;
                float[]? tangents = originalTangents is null ? null : new float[originalTangents.Length];
                Vector3 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
                for (int v = 0; v < shape.Vertices.Length; v += MeshData.VertexStrideFloats)
                {
                    var vertex = Vector3.TransformPosition(Read(shape.Vertices, v), bind);
                    if (!frames.TryGetValue(vertex.Z, out var frame))
                    {
                        float arc = start + vertex.Z / asset.ModuleLength * (end - start);
                        // These source tracks omit follows-spline-gradient. Their
                        // cross sections use the native planar tangent and route altitude.
                        var direction = NativeVehicleRenderPlacement.ToRender(curve.PlanarTangentAt(arc));
                        frame = (position(arc), Orient(direction));
                        frames.Add(vertex.Z, frame);
                    }
                    Vector3 point = frame.Base + Vector3.TransformVector(new Vector3(vertex.X, vertex.Y, 0f), frame.Rotation);
                    if (vertex.Y < floorThreshold)
                    {
                        float ground = terrain.SampleSurfaceHeight(point.X, point.Z) ??
                            throw new InvalidDataException("Authored spline ground-adjust vertex leaves source terrain.");
                        point.Y = ground + vertex.Y + asset.GroundOffset.GetValueOrDefault();
                    }
                    point -= from;
                    Vector3 normal = Vector3.TransformVector(Vector3.TransformVector(Read(shape.Vertices, v + 3), bind), frame.Rotation);
                    Write(geometry, v, point);
                    Write(geometry, v + 3, normal);
                    geometry[v + 6] = shape.Vertices[v + 6];
                    geometry[v + 7] = shape.Vertices[v + 7];
                    if (tangents is not null)
                    {
                        int at = (v / MeshData.VertexStrideFloats) * 3;
                        var tangent = Vector3.TransformVector(Vector3.TransformVector(Read(originalTangents!, at), bind), frame.Rotation);
                        Write(tangents, at, tangent);
                    }
                    min = Vector3.ComponentMin(min, point);
                    max = Vector3.ComponentMax(max, point);
                }
                projected.Add(part.MeshId, new(new MeshData { Name = shape.Name, MaterialId = shape.MaterialId,
                    Vertices = geometry, Indices = shape.Indices, AabbMin = min, AabbMax = max }, tangents,
                    Matrix4.CreateTranslation(from)));
            }
            modules.Add(new(asset, from, to, projected));
        }

        static Vector3 Read(float[] stream, int at) => new(stream[at], stream[at + 1], stream[at + 2]);
        static void Write(float[] stream, int at, Vector3 value)
        { stream[at] = value.X; stream[at + 1] = value.Y; stream[at + 2] = value.Z; }
    }
}

public sealed partial class Scene
{
    internal ExternalSplineLodDraw98? ExternalSplineLodDraw { get; private set; }
    internal ExternalSplineLodDraw98? SurveyorExternalSplineLod98 { get; set; }
}

public sealed partial class Renderer
{
    private Scene? _externalLodCameraScene98;
    private Vector3 _externalLodEye98;
    private long _externalLodSample98;

    private void DrawExternalRouteLod98(Scene scene, Camera camera, Frustum frustum, bool debugFlat,
        NativeWorldSettings? settings)
    {
        Vector3 eye = camera.Position;
        var externalDraw = scene.SurveyorExternalSplineLod98 ?? scene.ExternalSplineLodDraw;
        if (externalDraw is null && scene.HighlandProceduralDraw98 is null)
        {
            _externalLodCameraScene98 = null;
            return;
        }
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        float speed = 0f;
        if (ReferenceEquals(_externalLodCameraScene98, scene) && now > _externalLodSample98)
            speed = (eye - _externalLodEye98).Length / (float)System.Diagnostics.Stopwatch.GetElapsedTime(_externalLodSample98, now).TotalSeconds;
        _externalLodCameraScene98 = scene;
        _externalLodEye98 = eye;
        _externalLodSample98 = now;
        // The port exposes low, medium and high discrete Track Detail settings.
        var view = ExternalSplineLodView98.FromObserver(eye, 0, TrackDetail94 * .5f, speed)
            with { LegacyCameraView98 = camera.ViewMatrix };
        if (externalDraw is { } draw && scene.Assets.ExternalSplineLod98 is { } lod)
        {
            var climate = lod.Climate;
            if (climate is not null && settings is not null) climate = climate with { SnowLine = settings.SnowLine97f11 };
            DrawExternalSplineLod98(draw, view, frustum, debugFlat, climate);
        }
        if (scene.HighlandProceduralDraw98 is { } highland)
            DrawHighlandProcedural98(highland, view, frustum, debugFlat, settings?.SnowLine97f11);
    }
}
