using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    private static readonly byte[] RosworthMotorRailSource98 =
        Convert.FromHexString("4c44894142355fe48539c1ffeb71b6f3bbbd27cc47704c9bdfb4a9c316c82ac3");
    // Older APK layouts also list the identical Surveyor placement offsets
    // at the root of the shared catalogue. The render inputs all match.
    private static readonly byte[] RosworthMotorRailApkSource98 =
        Convert.FromHexString("512e200f2662cf41db90e981ab9ae477b847d35a2975b9464916237eac70fcf7");

    private static bool UseStockPointMotorMounts98(SceneAssets assets, bool stockRailGeometry)
    {
        if (!stockRailGeometry || assets.MapId != NativeRouteContent111.Rosworth ||
            assets.NativeCompletion93 is not null || assets.NativeRemainingPlan93 is not null)
            return false;
        ReadOnlySpan<byte> source = PreparedGeometry97f11.SourceDigest(assets);
        return source.SequenceEqual(RosworthMotorRailSource98) || source.SequenceEqual(RosworthMotorRailApkSource98);
    }

    private static Matrix4 MountStockPointMotor98(int index, SceneryPlacementData placement,
        Matrix4 model, float yaw)
    {
        if (!placement.SourceAttached || placement.MeshId != 298)
            return model;

        // Mounted QR replacement geometry measured against this rail pack.
        // See replacement-motor-fit-r202.json. The source actor is independent
        // of the render instance and keeps its authored handle and position.
        float lateral = index switch
        {
            58622 => 2.07f, // AR01
            58625 => -2.23f, // AR10
            58587 or 58590 or 58591 or 58626 or 58635 or 58638 or
                58658 or 58665 or 58670 or 58672 => -2.1f,
            _ => float.NaN
        };
        if (float.IsNaN(lateral))
            return model;

        // AssetLoader already applied the config's positive lateral offset.
        // Recover the same local axis and move only the submitted instance.
        var (sin, cos) = MathF.SinCos(MathHelper.DegreesToRadians(yaw));
        var shift = lateral - 2.1f;
        var position = placement.Position + new Vector3(shift * cos, 0f, -shift * sin);
        if (lateral > 0f)
        {
            model.Row3 = new Vector4(position, 1f);
            return model;
        }

        return Matrix4.CreateScale(placement.Scale == 0f ? 1f : placement.Scale) *
            Matrix4.CreateRotationY(MathHelper.DegreesToRadians(yaw + 180f)) * Matrix4.CreateTranslation(position);
    }
}
