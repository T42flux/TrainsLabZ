using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static partial class SplineBuilder
{
    private const string NorthbayFittedRailWire98 = "33632005:38242";

    private static bool UsesNorthbayFittedRail98(SceneAssets assets, SplineAssetInfo asset)
        => assets.MapId == NorthbayFreeDrive98.MapId && assets.SourceRailTopology98 &&
            asset.Kuid == NorthbayFittedRailWire98;

    private static void BuildNorthbayFittedRail98(SceneAssets assets, SplineBuildStats stats,
        SplineAssetInfo asset, NativePortCurveState state, NativeAuthoredTrackRoute route, uint handle)
    {
        // This stitched asset declares 4 m cells with a nominal 2.44 m body.
        // Fit the original, shared mesh group inside every authored cell.
        var body = asset.Roles["body"];
        var (firstZ, lastZ) = GroupZSpan(assets, body);
        float bodyLength = lastZ - firstZ;
        var curve = state.Curve ?? throw new InvalidDataException("Northbay rail has no native curve.");
        if (asset.SegmentLengthM != 4f || body.Count != 3 || MathF.Abs(bodyLength - 2.44f) > .001f ||
            !(state.TraversalLength > 0f) || !(curve.Length > 0f))
            throw new InvalidDataException("Northbay's stitched rail source or curve differs from the verified asset.");

        int sections = Math.Max(1, checked((int)(state.TraversalLength / asset.SegmentLengthM + .5f)));
        float pitch = curve.Length / sections;
        int span = checked((int)handle);
        Vector3 Point(float arc) => route.Position(new NativeTrackCoordinate(span, arc, true));
        var frames = new Dictionary<float, (Vector3 Point, Matrix4 Basis)>();
        for (int section = 0; section < sections; section++)
        {
            float start = section * pitch;
            float end = section == sections - 1 ? curve.Length : (section + 1) * pitch;
            Vector3 origin = Point(start);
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
                        float arc = localZ <= firstZ ? start : localZ >= lastZ ? end :
                            start + ((localZ - firstZ) / bodyLength) * (end - start);
                        Vector3 direction = NativeVehicleRenderPlacement.ToRender(curve.PlanarTangentAt(arc));
                        frame = (Point(arc) + new Vector3(0f, TrackLift, 0f), Orient(direction));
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
}
