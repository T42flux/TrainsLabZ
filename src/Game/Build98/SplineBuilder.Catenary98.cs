#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static partial class SplineBuilder
{
    private static void EmitCatenary98(SceneAssets assets, SplineBuildStats stats,
        List<SplinePlacement> placements, SplineAssetInfo asset, List<Vector3> path,
        float length, bool carriedWires)
    {
        if (!asset.Roles.TryGetValue("body", out var body) || asset.SegmentLengthM <= 0)
            throw new InvalidDataException($"Catenary {asset.Kuid} has no authored body and segment length.");

        int spans = Math.Max(1, (int)MathF.Ceiling(length / asset.SegmentLengthM));
        float span = length / spans;
        if (carriedWires)
        {
            // BridgeSpec owns separate wire children. Its body is a pole and
            // crossarm module, so the wire interval must not stretch that mesh.
            for (int i = 0; i < spans; i++) Support(body, i * span);
            return;
        }

        var fit = GroupZSpan(assets, body);
        if (fit.Z1 <= fit.Z0)
            throw new InvalidDataException($"Catenary {asset.Kuid} wire body has no longitudinal extent.");
        for (int i = 0; i < spans; i++)
            foreach (var mesh in body)
                BendModule(assets, stats, path, length, mesh, i * span, fit.Z0,
                    0, 0, span / (fit.Z1 - fit.Z0));

        if (asset.Roles.TryGetValue("initiator", out var initiator)) Support(initiator, 0);
        if (asset.Roles.TryGetValue("divider", out var divider))
            for (int i = 1; i < spans; i++) Support(divider, i * span);
        if (asset.Roles.TryGetValue("terminator", out var terminator)) Support(terminator, length);

        void Support(List<SplineAssetMeshInfo> meshes, float seat)
        {
            Sample(path, seat, out var position, out var tangent);
            float yaw = MathF.Atan2(tangent.X, tangent.Z);
            var model = Matrix4.CreateRotationY(yaw) * Matrix4.CreateTranslation(position);
            foreach (var mesh in meshes)
                Add(assets, placements, mesh.MeshId, model, "wire", asset.Kuid);
        }
    }
}
#endif
