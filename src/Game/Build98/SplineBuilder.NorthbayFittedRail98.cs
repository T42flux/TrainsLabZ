using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static partial class SplineBuilder
{
    private const string NorthbayFittedRailWire98 = "33632005:38242";

    internal static bool UsesNorthbayFittedRail98(SceneAssets assets, SplineAssetInfo asset)
        => assets.MapId == NorthbayFreeDrive98.MapId && assets.SourceRailTopology98 &&
            asset.Kuid is NorthbayFittedRailWire98 or "33632005:38180" or "67186437:38232";

    private static void BuildNorthbayFittedRail98(SceneAssets assets, SplineBuildStats stats,
        SplineAssetInfo asset, NativePortCurveState state, NativeAuthoredTrackRoute route, uint handle)
        => EmitNorthbayFittedRail98(assets, stats, asset, state, handle,
            arc => route.Position(new NativeTrackCoordinate(checked((int)handle), arc, true)));

    private static void EmitNorthbayFittedRail98(SceneAssets assets, SplineBuildStats stats,
        SplineAssetInfo asset, NativePortCurveState state, uint handle, Func<float, Vector3> pointAt)
    {
        // The short stitched body must fill its entire cell. The two trestles
        // have exact rail heads at the authored period and longer timber parts.
        var body = asset.Roles["body"];
        var (firstZ, lastZ) = GroupZSpan(assets, body);
        bool shortBody = asset.Kuid == NorthbayFittedRailWire98;
        float authoredPeriod = asset.Kuid switch
        {
            NorthbayFittedRailWire98 => 4f,
            "33632005:38180" => 5.4864f,
            "67186437:38232" => 4.88f,
            _ => throw new InvalidDataException("Unknown fitted Northbay rail style."),
        };
        var curve = state.Curve ?? throw new InvalidDataException("Northbay rail has no native curve.");
        if (MathF.Abs(asset.SegmentLengthM - authoredPeriod) > .00001f || body.Count != 3 ||
            shortBody && MathF.Abs(lastZ - firstZ - 2.44f) > .001f ||
            !(state.TraversalLength > 0f) || !(curve.Length > 0f))
            throw new InvalidDataException("Northbay's stitched rail source or curve differs from the verified asset.");

        float localOrigin = shortBody ? firstZ : 0f;
        float localLength = shortBody ? lastZ - firstZ : asset.SegmentLengthM;
        int sections = Math.Max(1, checked((int)(state.TraversalLength / asset.SegmentLengthM + .5f)));
        float pitch = curve.Length / sections;
        var frames = new Dictionary<float, (Vector3 Point, Matrix4 Basis)>();
        for (int section = 0; section < sections; section++)
        {
            float start = section * pitch;
            float end = section == sections - 1 ? curve.Length : (section + 1) * pitch;
            Vector3 origin = pointAt(start);
            frames.Clear();
            foreach (var part in body)
            {
                MeshData mesh = assets.Meshes[part.MeshId];
                var tessellated = RailMeshTessellation.Get(mesh);
                var (vertices, indices) = stats.BentBucket(mesh.MaterialId, origin);
                uint firstVertex = (uint)(vertices.Count / MeshData.VertexStrideFloats);
#if TRAINZLAB_SURVEYOR_90S1
                int firstIndex = indices.Count;
#endif
                float[] input = tessellated.Vertices;
                for (int i = 0; i < input.Length; i += MeshData.VertexStrideFloats)
                {
                    float localZ = input[i + 2];
                    if (!frames.TryGetValue(localZ, out var frame))
                    {
                        float fraction = (localZ - localOrigin) / localLength;
                        float arc = fraction == 0f ? start : fraction == 1f ? end : start + fraction * (end - start);
                        float sample = Math.Clamp(arc, 0f, curve.Length);
                        Vector3 direction = NativeVehicleRenderPlacement.ToRender(curve.PlanarTangentAt(sample));
                        Vector3 centerlinePoint = pointAt(sample) + direction.Normalized() * (arc - sample);
                        frame = (centerlinePoint + new Vector3(0f, TrackLift, 0f), Orient(direction));
                        frames.Add(localZ, frame);
                    }
                    var point = frame.Point + Vector3.TransformVector(new Vector3(input[i], input[i + 1], 0f), frame.Basis);
                    var normal = Vector3.TransformVector(new Vector3(input[i + 3], input[i + 4], input[i + 5]), frame.Basis);
                    vertices.Add(point.X);
                    vertices.Add(point.Y);
                    vertices.Add(point.Z);
                    vertices.Add(normal.X);
                    vertices.Add(normal.Y);
                    vertices.Add(normal.Z);
                    vertices.Add(input[i + 6]);
                    vertices.Add(input[i + 7]);
                }
                foreach (uint index in tessellated.Indices)
                    indices.Add(firstVertex + index);
#if TRAINZLAB_SURVEYOR_90S1
                stats.NativeTrackRanges18.Add(new(handle, mesh.MaterialId, firstIndex, tessellated.Indices.Length));
#endif
                stats.TrackPieces++;
                stats.BentTrackPieces++;
            }
        }
    }

#if TRAINZLAB_SURVEYOR_90S1
    internal static IReadOnlyList<Surveyor.Backend20.SurveyorSourceMesh20> BuildNorthbaySurveyorFittedRail98(
        SceneAssets assets, SplineAssetInfo asset, NativePortCurveState state, uint handle, Func<float, Vector3> pointAt)
    {
        var stats = new SplineBuildStats();
        EmitNorthbayFittedRail98(assets, stats, asset, state, handle, pointAt);
        stats.FinishBentMeshes();
        return Surveyor.Backend20.SurveyorSourceMesh20.FromProduction(handle, assets, stats.BentMeshes,
            Array.Empty<SplinePlacement>());
    }
#endif
}
