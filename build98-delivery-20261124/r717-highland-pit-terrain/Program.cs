using System.Reflection;
using System.Collections;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Backend21;

if (args.Length is < 2 or > 3) throw new ArgumentException("Provide TrainzResources, result file and optional map ID.");
const int stride = 12;
var assets = AssetLoader.Load(args[0], args.Length == 3 ? args[2] : "highland-valley-industries-legacy", routeQuickDrive115: true);
var terrain = assets.Terrain;
var input = new float[terrain.VertexCount * stride];
for (int s = 0; s < terrain.Sections.Count; s++)
{
    var sector = terrain.Sections[s];
    for (int i = 0; i < sector.VertexCount; i++)
    {
        int v = sector.VertexStart + i;
        Array.Copy(terrain.Vertices, v * TerrainData.VertexStrideFloats, input, v * stride, 9);
        input[v * stride + 9] = (i % 73 + 0.5f) / 73;
        input[v * stride + 10] = (i / 73 + 0.5f) / 73;
        input[v * stride + 11] = s;
    }
}
var nativeProperty = typeof(SceneAssets).GetProperty("NativeCompletion93", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
var native = nativeProperty.GetValue(assets);
var sceneMethod = typeof(Scene).GetMethod("PrepareTerrainData926", BindingFlags.Static | BindingFlags.NonPublic)!;
var prepared = ((float[] Vertices, uint[] Indices))sceneMethod.Invoke(null, [assets])!;
var fitted = native is null ? RailGroundFit.Fit(assets, input, terrain.Indices, stride)
    : RailGroundFit.FitSurveyor21((SurveyorTerrainInputs21)native.GetType().GetProperty("TerrainInputs93", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(native)!, input, terrain.Indices, stride);
var pits = TurntableRecord.LoadFromMap(assets).Select(pit =>
{
    Vector3 pivot = pit.Pivot;
    float span = MathF.Max(30, pit.DeckLengthM);
    Vector3 eye = pivot + new Vector3(.76f * span, .74f * span, -1.05f * span);
    var camera = new Camera(eye, 0, 0) { FovDegrees = 53, Zoom = 1 };
    camera.LookAt(pivot);
    Vector3 up = Vector3.Cross(camera.Right, camera.Forward);
    float scale = MathF.Tan(MathHelper.DegreesToRadians(camera.EffectiveFovDegrees / 2));
    var source = LocalTriangles(fitted, pivot);
    var result = LocalTriangles(prepared, pivot);
    object Pixel(float x, float y)
    {
        Vector3 ray = camera.Forward + scale * ((2 * x - 918) / 693) * camera.Right + scale * (1 - 2 * y / 693) * up;
        var before = Hit(source, eye, ray);
        var after = Hit(result, eye, ray);
        return new { x, y, before = Fact(before, pivot), after = Fact(after, pivot) };
    }
    var outside = new List<object>();
    int insideMissing = 0, outsideMissing = 0, samples = 0;
    for (float x = -span; x <= span; x += .5f)
    for (float z = -span; z <= span; z += .5f)
    {
        var origin = pivot + new Vector3(x, 100, z);
        var before = Hit(source, origin, -Vector3.UnitY);
        if (before is null) continue;
        samples++;
        if (Hit(result, origin, -Vector3.UnitY) is not null) continue;
        float radius = MathF.Sqrt(x*x + z*z);
        if (radius <= pit.RingRadiusM) insideMissing++;
        else
        {
            outsideMissing++;
            if (outside.Count < 20) outside.Add(Fact(before, pivot)!);
        }
    }
    var isolation = pit.Kuid == "-1:100568" ? Isolate(pit, fitted, 306766) : null;
    return new { pit.Kuid, pit.RecordOffset, pit.RingRadiusM, pivot = Xyz(pivot), eye = Xyz(eye),
        sourceTriangles = source.Count, preparedTriangles = result.Count, samples, insideMissing, outsideMissing, outside,
        pixels = new[] { Pixel(426, 599), Pixel(400, 605), Pixel(424, 609), Pixel(499, 541), Pixel(460, 380), Pixel(460, 520) }, isolation };
}).ToArray();
var identity = typeof(Scene).Assembly.Location;
File.WriteAllText(args[1], JsonSerializer.Serialize(new { runtime = identity,
    assemblySha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(identity))),
    resources = args[0], map = assets.MapId, nativeTerrain = native is not null,
    fitted = StreamFact(fitted), clipped = StreamFact(prepared), pits, synthetic = SyntheticCases() }, new JsonSerializerOptions { WriteIndented = true }));

static object StreamFact((float[] Vertices, uint[] Indices) stream) => new
{
    vertices = stream.Vertices.Length / stride, triangles = stream.Indices.Length / 3,
    vertexSha256 = Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(stream.Vertices.AsSpan()))),
    indexSha256 = Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(stream.Indices.AsSpan()))),
};

static List<Triangle> LocalTriangles((float[] Vertices, uint[] Indices) stream, Vector3 pivot)
{
    Vector3 P(uint i) => new(stream.Vertices[i * stride], stream.Vertices[i * stride + 1], stream.Vertices[i * stride + 2]);
    var local = new List<Triangle>();
    for (int i = 0; i < stream.Indices.Length; i += 3)
    {
        var a = P(stream.Indices[i]);
        var b = P(stream.Indices[i + 1]);
        var c = P(stream.Indices[i + 2]);
        var min = Vector3.ComponentMin(a, Vector3.ComponentMin(b, c));
        var max = Vector3.ComponentMax(a, Vector3.ComponentMax(b, c));
        if (min.X > pivot.X + 50 || max.X < pivot.X - 50 || min.Z > pivot.Z + 50 || max.Z < pivot.Z - 50) continue;
        local.Add(new(i / 3, a, b, c));
    }
    return local;
}

static (Triangle Triangle, Vector3 Point)? Hit(List<Triangle> triangles, Vector3 origin, Vector3 ray)
{
    float nearest = float.PositiveInfinity;
    Triangle? hit = null;
    foreach (var t in triangles)
    {
        Vector3 e1 = t.B - t.A, e2 = t.C - t.A;
        Vector3 p = Vector3.Cross(ray, e2);
        float det = Vector3.Dot(e1, p);
        if (MathF.Abs(det) < 1e-8f) continue;
        Vector3 a = origin - t.A;
        float u = Vector3.Dot(a, p) / det;
        if (u < -1e-6f || u > 1.000001f) continue;
        Vector3 q = Vector3.Cross(a, e1);
        float v = Vector3.Dot(ray, q) / det;
        if (v < -1e-6f || u + v > 1.000001f) continue;
        float distance = Vector3.Dot(e2, q) / det;
        if (distance < 0 || distance >= nearest) continue;
        nearest = distance;
        hit = t;
    }
    return hit is null ? null : (hit, origin + nearest * ray);
}

static object? Fact((Triangle Triangle, Vector3 Point)? hit, Vector3 pivot) => hit is { } found
    ? new { triangle = found.Triangle.Index, point = Xyz(found.Point),
        depth = (new Vector2(found.Point.X - pivot.X, found.Point.Z - pivot.Z)).Length,
        corners = new[] { Xyz(found.Triangle.A), Xyz(found.Triangle.B), Xyz(found.Triangle.C) } }
    : null;

static float[] Xyz(Vector3 point) => [point.X, point.Y, point.Z];

static IList Volumes() => (IList)Activator.CreateInstance(typeof(List<>)
    .MakeGenericType(typeof(TerrainOpenings).GetNestedType("Volume", BindingFlags.NonPublic)!))!;

static (float[] Vertices, uint[] Indices) Clip(IList volumes, float[] vertices, uint[] indices, bool preview = false)
    => ((float[] Vertices, uint[] Indices))typeof(TerrainOpenings)
        .GetMethod("CutVolumes21", BindingFlags.Static | BindingFlags.NonPublic)!
        .Invoke(null, [volumes, vertices, indices, stride, preview, null])!;

static object[] SyntheticCases()
{
    var halfspace = Volumes();
    var tunnel = Volumes();
    var volumeType = halfspace.GetType().GetGenericArguments()[0];
    halfspace.Add(Activator.CreateInstance(volumeType, Vector3.Zero, new[] { Vector3.UnitX }, new[] { 0f },
        new Vector3(-10), new Vector3(0, 10, 10)));
    tunnel.Add(Activator.CreateInstance(volumeType, Vector3.Zero,
        new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ, Vector3.UnitY, -Vector3.UnitY },
        new[] { 1f, 1f, 1f, 1f, .5f, .4f }, new Vector3(-1, -.4f, -1), new Vector3(1, .5f, 1)));

    object Case(string name, IList volumes, float expectedArea, bool sameInput, Vector3[] points,
        bool? insideExpected = null, bool? outsideExpected = null)
    {
        var input = new float[points.Length * stride];
        for (int i = 0; i < points.Length; ++i) Array.Copy(Xyz(points[i]), 0, input, i * stride, 3);
        uint[] indices = [0, 1, 2];
        var actual = Clip(volumes, input, indices);
        var preview = Clip(volumes, input, indices, preview: true);
        var triangles = LocalTriangles(actual, Vector3.Zero);
        var area = triangles.Sum(t => Vector3.Cross(t.B - t.A, t.C - t.A).Length * .5f);
        bool keptInput = ReferenceEquals(actual.Vertices, input) && ReferenceEquals(actual.Indices, indices);
        bool? inside = insideExpected is null ? null : Hit(triangles, new(.3f, 5, .4f), -Vector3.UnitY) is not null;
        bool? outside = outsideExpected is null ? null : Hit(triangles, new(1.45f, 5, .23f), -Vector3.UnitY) is not null;
        bool previewMatches = actual.Vertices.AsSpan().SequenceEqual(preview.Vertices)
            && actual.Indices.AsSpan().SequenceEqual(preview.Indices);
        bool passed = MathF.Abs(area - expectedArea) < 1e-5f && keptInput == sameInput && previewMatches
            && inside == insideExpected && outside == outsideExpected;
        return new { name, expectedArea, area, expectedSameInput = sameInput, keptInput,
            insideExpected, inside, outsideExpected, outside, previewMatches, passed, stream = StreamFact(actual) };
    }

    Vector3 zero = Vector3.Zero, left = new(-2, 0, 2), right = new(2, 0, 2);
    return [
        Case("exact on-plane vertex and two opposite signs", halfspace, 2, false, [zero, left, right]),
        Case("reversed winding on-plane vertex", halfspace, 2, false, [zero, right, left]),
        Case("ordinary crossing with all nonzero signed distances", halfspace, 1, false, [new(-2, 0, 0), left, right]),
        Case("fully coplanar historical inside ownership", halfspace, 0, false, [zero, new(0, 1, 0), new(0, 0, 2)]),
        Case("outside contact at one vertex", halfspace, 2, true, [zero, new(2, 0, 0), right]),
        Case("outside contact along one edge", halfspace, 2, true, [zero, right, new(0, 0, 2)]),
        Case("tunnel corridor with exterior ground", tunnel, 2, false, [new(-2, 0, 0), new(2, 0, 0), new(0, 0, 2)], false, true),
        Case("tunnel wall crossing with one exact boundary vertex", tunnel, .375f, false, [new(1, 0, 0), new(0, 0, .75f), new(2, 0, .75f)]),
        Case("terrain above tunnel roof", tunnel, 4, true, [new(-2, 2, 0), new(2, 2, 0), new(0, 2, 2)], true, true),
    ];
}

static object Isolate(TurntableRecord pit, (float[] Vertices, uint[] Indices) fitted, int triangle)
{
    const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
    var helper = typeof(TerrainOpenings);
    var volumes = Volumes();
    helper.GetMethod("AppendPit21", flags)!.Invoke(null, [volumes, pit]);
    var volume = volumes[0]!;
    Vector3 origin = (Vector3)volume.GetType().GetProperty("Origin")!.GetValue(volume)!;
    var normals = (Vector3[])volume.GetType().GetProperty("Normals")!.GetValue(volume)!;
    var limits = (float[])volume.GetType().GetProperty("Limits")!.GetValue(volume)!;
    uint[] indices = fitted.Indices.AsSpan(triangle * 3, 3).ToArray();
    var points = indices.Select(i => new Vector3(fitted.Vertices[i * stride], fitted.Vertices[i * stride + 1], fitted.Vertices[i * stride + 2])).ToList();
    var actual = Clip(volumes, fitted.Vertices, indices);
    var missing = new Vector3(2214.9446f, 100, -78.06175f);
    var actualHit = Hit(LocalTriangles(actual, origin), missing, -Vector3.UnitY);
    return new { triangle, actualHit = Fact(actualHit, origin), emitted = actual.Indices.Length / 3,
        baseline = Trace(false), withBoundaryRetained = Trace(true) };

    object Trace(bool retainBoundary)
    {
        var inside = points;
        var outside = new List<Triangle>();
        var exactBoundary = new List<object>();
        for (int plane = 0; plane < normals.Length && inside.Count >= 3; plane++)
        {
            var keep = new List<Vector3>();
            var reject = new List<Vector3>();
            var signed = new List<float>();
            for (int i = 0; i < inside.Count; i++)
            {
                var a = inside[i];
                var b = inside[(i + 1) % inside.Count];
                float da = Vector3.Dot(a - origin, normals[plane]) - limits[plane];
                float db = Vector3.Dot(b - origin, normals[plane]) - limits[plane];
                signed.Add(da);
                if (da <= 0) keep.Add(a);
                if (da > 0 || (retainBoundary && da == 0)) reject.Add(a);
                if ((da < 0 && db > 0) || (da > 0 && db < 0))
                {
                    float t = da / (da - db);
                    var edge = new Vector3(a.X + t * (b.X - a.X), a.Y + t * (b.Y - a.Y), a.Z + t * (b.Z - a.Z));
                    keep.Add(edge);
                    reject.Add(edge);
                }
            }
            if (signed.Contains(0) && signed.Any(v => v > 0))
                exactBoundary.Add(new { plane, normal = Xyz(normals[plane]), limit = limits[plane],
                    inside = inside.Select(Xyz).ToArray(), signed, kept = keep.Count, rejected = reject.Count });
            for (int i = 1; i + 1 < reject.Count; i++)
                outside.Add(new(outside.Count, reject[0], reject[i], reject[i + 1]));
            inside = keep;
        }
        return new { exactBoundary, hit = Fact(Hit(outside, missing, -Vector3.UnitY), origin),
            count = outside.Count, remaining = inside.Select(Xyz).ToArray() };
    }
}

sealed record Triangle(int Index, Vector3 A, Vector3 B, Vector3 C);
