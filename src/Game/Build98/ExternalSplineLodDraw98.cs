using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

// Placements come from the route's spline stitcher. One projection is required for each
// reachable source mesh. A stitched part includes the bind and terrain transformation,
// deformed vertices and matching tangents. Rigid source geometry takes its bind here.
internal readonly record struct ExternalSplineLodProjection98(MeshData Geometry, float[]? Tangents, Matrix4 Model);

internal sealed record ExternalSplineLodModule98(ExternalSplineLodAsset98 Asset, Vector3 ChordStart,
    Vector3 ChordEnd, IReadOnlyDictionary<int, ExternalSplineLodProjection98> Parts);

internal readonly record struct ExternalSplineLodView98(Vector3 Eye, byte SeasonIndex,
    float DistanceScale, float MinimumDistanceSquared)
{
    internal Matrix4? LegacyCameraView98 { get; init; }

    // ANG1 0x1a9698 after a positive observer update interval.
    internal static ExternalSplineLodView98 FromObserver(Vector3 eye, byte season, float detail, float observerSpeed)
        => new(eye, season, (2f - detail) * .5f + 1f, MathF.Max(observerSpeed + observerSpeed, (1f - detail) * 20f));
}

internal sealed class ExternalSplineLodDraw98 : IDisposable
{
    private readonly record struct MeshKey(ExternalSplineLodAsset98 Asset, MeshData Geometry, float[]? Tangents);
    private readonly record struct Instance(MeshKey Key, Matrix4 Model, Vector3 Min, Vector3 Max);
    private sealed record Module(ExternalSplineLodModule98 Source, Dictionary<string, Instance[]> Leaves)
    {
        internal HashSet<ExternalSplineLodNode98> PreviousHigh { get; set; } = new(ReferenceEqualityComparer.Instance);
        internal HashSet<ExternalSplineLodNode98> CurrentHigh { get; set; } = new(ReferenceEqualityComparer.Instance);
    }

    private sealed record Batch(InstancedMesh Mesh, SceneMaterial Material)
    {
        internal int Visible { get; set; }
    }

    private readonly List<Module> _modules = new();
    private readonly Dictionary<MeshKey, Batch> _batches = new();
    private readonly Dictionary<string, Texture> _textures = new(StringComparer.Ordinal);
    private bool _disposed;

    internal ExternalSplineLodDraw98(IEnumerable<ExternalSplineLodModule98> modules, StockBumpMaterials98? sourceBump)
    {
        var counts = new Dictionary<MeshKey, int>();
        try
        {
            foreach (var section in modules)
            {
                var leaves = new Dictionary<string, Instance[]>(StringComparer.Ordinal);
                var distinct = new HashSet<string>(StringComparer.Ordinal);
                ReadLeaves(section.Asset.Tree, distinct);
                var maxPerMesh = new Dictionary<MeshKey, int>();
                foreach (string name in distinct)
                {
                    var sourceLeaf = section.Asset.Leaves[name];
                    var parts = sourceLeaf.Parts.Select(part => MakeInstance(section, sourceLeaf, part)).ToArray();
                    leaves.Add(name, parts);
                    foreach (var meshes in parts.GroupBy(part => part.Key))
                    {
                        int count = meshes.Count();
                        if (count > maxPerMesh.GetValueOrDefault(meshes.Key)) maxPerMesh[meshes.Key] = count;
                    }
                }
                foreach (var pair in maxPerMesh) counts[pair.Key] = checked(counts.GetValueOrDefault(pair.Key) + pair.Value);
                _modules.Add(new(section, leaves));
            }

            var materials = new Dictionary<(ExternalSplineLodAsset98, int), SceneMaterial>();
            foreach (var (key, count) in counts)
            {
                var source = key.Geometry;
                var materialKey = (key.Asset, source.MaterialId);
                if (!materials.TryGetValue(materialKey, out var material))
                {
                    var data = key.Asset.Materials[source.MaterialId];
                    var texture = data.Texture is not null ? TextureFor(key.Asset.TextureFiles[data.Texture]) : null;
                    var bump = key.Asset.BumpMaterials.Values.SingleOrDefault(part => part.MaterialId == source.MaterialId);
                    string? normalPath = bump?.Textures.Single(map => map.Type == 8).Path;
                    ClassicSceneryLighting98? lighting = key.Asset.LocalLighting98?.TryGetValue(data.Id, out var sourceLighting) == true
                        ? sourceLighting : null;
                    material = new SceneMaterial { Id = data.Id, Name = data.Name, Texture = texture,
                        BaseColor = data.BaseColor, DoubleSided = data.DoubleSided, Blend = data.BaseColor.W < 1f,
                        AlphaCut = texture is { HasAlpha: true } && data.BaseColor.W >= 1f,
                        Emissive = lighting?.Emissive ?? Vector3.Zero,
                        ClassicLighting98 = lighting,
                        Finish97f12 = lighting is { } terms && terms.Specular != Vector3.Zero
                            ? new(WorldFinishMode.ClassicDirectSpecular, null, 0, terms.SpecularAndPower) : null,
                        StockBump98 = bump is not null && normalPath is not null
                            ? (sourceBump ?? throw new InvalidDataException("Missing original spline bump lookup."))
                                .ResolveExternalSpline98(TextureFor(normalPath), bump.Terms)
                            : null };
                    materials.Add(materialKey, material);
                }
                var mesh = InstancedMesh.CreateExternalSpline98(Interleave(source.Vertices, key.Tangents),
                    source.Indices, count, key.Tangents is not null);
                _batches.Add(key, new(mesh, material));
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    // For a rigid placement, apply the source IM bind before the caller's spline transform.
    // IM stores a direct quaternion here. KIN's inverse-quaternion reader is a separate path.
    internal static Matrix4 RigidModel(ExternalSplineLodMesh98 leaf, ExternalSplineLodPart98 part, Matrix4 model)
    {
        if (part.RigidBone is null) return model;
        var bits = leaf.RigidPoseBits ?? throw new InvalidDataException("Missing authored spline mesh bind.");
        float F(int i) => BitConverter.UInt32BitsToSingle(bits[i]);
        var rotation = new Quaternion(F(3), F(4), F(5), F(6));
        rotation.Normalize();
        var translation = NativeVehicleRenderPlacement.ToRender(new(F(0), F(1), F(2)));
        return NativeVehicleRenderPlacement.Rotation(rotation) * Matrix4.CreateTranslation(translation) * model;
    }

    internal void Prepare(ExternalSplineLodView98 view, Func<Vector3, Vector3, bool> visible,
        ExternalRouteSplineClimate98? climate = null)
    {
        if (!(view.DistanceScale > 0f) || !float.IsFinite(view.DistanceScale) ||
            view.MinimumDistanceSquared < 0f || !float.IsFinite(view.MinimumDistanceSquared))
            throw new ArgumentOutOfRangeException(nameof(view));
        foreach (var batch in _batches.Values) batch.Visible = 0;
        foreach (var module in _modules)
        {
            var source = module.Source;
            var current = climate is { } season && !source.Asset.IsLocalDistanceLod98 ? view with {
                SeasonIndex = season.Select(source.Asset, (source.ChordStart.Y + source.ChordEnd.Y) * .5f)
            } : view;
            string? name = source.Asset.LegacyUnitDistance98 is float unitDistance
                ? SelectLegacyUnitMesh98(source.Asset.Tree, source.ChordStart, source.ChordEnd,
                    view.LegacyCameraView98 ?? throw new InvalidDataException("Legacy unit mesh needs the active camera view."),
                    unitDistance)
                : Select(source.Asset.Tree, DistanceSquared(source.ChordStart, source.ChordEnd, view.Eye),
                    current, module.PreviousHigh, module.CurrentHigh);
            (module.PreviousHigh, module.CurrentHigh) = (module.CurrentHigh, module.PreviousHigh);
            module.CurrentHigh.Clear();
            if (name is null) continue;
            foreach (var part in module.Leaves[name])
            {
                if (!visible(part.Min, part.Max)) continue;
                var batch = _batches[part.Key];
                batch.Mesh.Scratch[batch.Visible++] = part.Model;
            }
        }
    }

    internal IEnumerable<(InstancedMesh Mesh, SceneMaterial Material, int Count)> VisibleBatches()
    {
        foreach (var batch in _batches.Values)
            if (batch.Visible > 0) yield return (batch.Mesh, batch.Material, batch.Visible);
    }

    // MeshReducingTrackObject 0x5b07f0 keeps the detailed mesh while either fitted edge is near.
    internal static string? SelectLegacyUnitMesh98(ExternalSplineLodNode98 tree, Vector3 from, Vector3 to,
        Matrix4 camera, float distance)
    {
        float first = MathF.Abs(Vector3.TransformPosition(from, camera).Z);
        float last = MathF.Abs(Vector3.TransformPosition(to, camera).Z);
        return (first <= distance || last <= distance ? tree.High : tree.Low)?.Mesh;
    }

    // ANG1 0x1a5950 and 0x1a5410 choose from the closest point on each spline section's
    // chord, with half weighting on the vertical delta after the projection.
    internal static float DistanceSquared(Vector3 from, Vector3 to, Vector3 eye)
    {
        var chord = to - from;
        float length = MathF.Sqrt(Dot(chord, chord));
        if (!(length > 0f) || !float.IsFinite(length))
            throw new InvalidDataException("Invalid authored external spline chord.");
        var direction = chord / length;
        float step = Dot(eye - from, direction);
        Vector3 closest = step <= 0f ? from : step > Dot(chord, direction) ? to : from + step * direction;
        var difference = closest - eye;
        difference.Y *= 0.5f;
        return Dot(difference, difference);

        static float Dot(Vector3 a, Vector3 b) => a.Z * b.Z + a.X * b.X + a.Y * b.Y;
    }

    internal static string? Select(ExternalSplineLodNode98 node, float distanceSquared, ExternalSplineLodView98 view,
        ISet<ExternalSplineLodNode98> previousHigh, ISet<ExternalSplineLodNode98> nextHigh)
    {
        float scaled = view.DistanceScale * view.DistanceScale * distanceSquared;
        while (node.High is { } high)
        {
            float cutoff = node.Distance.GetValueOrDefault();
            float cutoffSquared = cutoff * cutoff;
            bool detailed = node.SeasonIndex is int season ? season != 255 && season <= view.SeasonIndex :
                scaled < cutoffSquared && (view.MinimumDistanceSquared < cutoffSquared || previousHigh.Contains(node));
            if (detailed) nextHigh.Add(node);
            node = detailed ? high : node.Low ?? throw new InvalidDataException("Missing authored LOD low branch.");
        }
        return node.Mesh; // The authored empty far branch emits no geometry.
    }

    private static Instance MakeInstance(ExternalSplineLodModule98 module, ExternalSplineLodMesh98 leaf,
        ExternalSplineLodPart98 part)
    {
        var projection = module.Parts[part.MeshId];
        var authored = module.Asset.Meshes[part.MeshId];
        var mesh = projection.Geometry;
        if (mesh.MaterialId != authored.MaterialId || mesh.Vertices.Length != authored.Vertices.Length ||
            !mesh.Indices.AsSpan().SequenceEqual(authored.Indices))
            throw new InvalidDataException("Projected spline part differs from its authored mesh topology.");
        var original = module.Asset.BumpMaterials.GetValueOrDefault(part.MeshId);
        bool rigid = ReferenceEquals(mesh, authored);
        if (rigid && module.Asset.GroundOffset.HasValue)
            throw new InvalidDataException("External spline requires the authored terrain projection.");
        if (rigid && projection.Tangents is { } tangent &&
            (original is null || !tangent.AsSpan().SequenceEqual(original.Tangents)))
            throw new InvalidDataException("A rigid external spline changed its source tangents.");
        var tangents = rigid ? original?.Tangents : projection.Tangents;
        if (original is not null && (tangents is null || tangents.Length != original.Tangents.Length))
            throw new InvalidDataException("Missing authored or projected spline tangents.");
        if (original is null && tangents is not null)
            throw new InvalidDataException("A plain spline mesh has an unexpected tangent stream.");
        var model = rigid ? RigidModel(leaf, part, projection.Model) : projection.Model;
        var (min, max) = Scene.TransformAabb(mesh.AabbMin, mesh.AabbMax, model);
        return new(new(module.Asset, mesh, tangents), model, min, max);
    }

    private static void ReadLeaves(ExternalSplineLodNode98 node, HashSet<string> result)
    {
        if (node.Subdivisions is int split && split != 1)
            throw new NotSupportedException("The external spline projection must provide authored subdivisions.");
        if (node.Mesh is { } name) result.Add(name);
        if (node.High is { } high) ReadLeaves(high, result);
        if (node.Low is { } low) ReadLeaves(low, result);
    }

    internal static float[] Interleave(float[] vertices, float[]? tangents)
    {
        if (tangents is null) return vertices;
        int count = vertices.Length / MeshData.VertexStrideFloats;
        var joined = new float[checked(count * 11)];
        for (int i = 0; i < count; i++)
        {
            vertices.AsSpan(i * 8, 8).CopyTo(joined.AsSpan(i * 11));
            tangents.AsSpan(i * 3, 3).CopyTo(joined.AsSpan(i * 11 + 8));
        }
        return joined;
    }

    private Texture TextureFor(string path)
    {
        if (_textures.TryGetValue(path, out var existing)) return existing;
        var texture = new Texture(AssetLoader.LoadExternalSplineLodTexture98(path), deferGpuUpload: true);
        _textures.Add(path, texture);
        return texture;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var batch in _batches.Values) batch.Mesh.Dispose();
        foreach (var texture in _textures.Values) texture.Dispose();
    }
}

public sealed partial class Scene
{
    internal ExternalSplineLodDraw98 CreateExternalSplineLodDraw98(IEnumerable<ExternalSplineLodModule98> modules)
        => new(modules, _stockBump98);
}

public sealed partial class Renderer
{
    // Call during the spline pass, with the active scene shader and its camera/light inputs bound.
    internal void DrawExternalSplineLod98(ExternalSplineLodDraw98 draw, ExternalSplineLodView98 view,
        Frustum frustum, bool debugFlat, ExternalRouteSplineClimate98? climate = null)
    {
        _shader.SetInt("uInstanced", 1);
        _shader.SetInt("uUseVertexColor", 0);
        draw.Prepare(view, (min, max) => !BeyondDrawDistance927(min, max) && !BeyondBatchLimit94(min, max) &&
            frustum.IntersectsAabb(min, max), climate);
        MaterialSubmission89 submission = default;
        foreach (bool blended in new[] {false, true})
        {
            foreach (var (mesh, material, count) in draw.VisibleBatches())
            {
                if (material.Blend != blended) continue;
                ApplyMaterialScoped89(material, debugFlat, false, ref submission);
                mesh.Upload(count);
                mesh.Draw(count);
                Count(mesh.IndexCount, count);
            }
        }
        BindStockBump98(null);
        SetBlend(false);
    }
}
