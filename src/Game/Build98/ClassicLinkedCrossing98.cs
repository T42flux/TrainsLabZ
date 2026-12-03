using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    internal static class RawLinkedCrossing98
    {
        // ANG1 0x5fd414 returns the global Missing Spline TrackSpec identity.
        internal static readonly SurveyorNativeKuid MissingSpline = new(1124, 523);
        internal static readonly string MissingSplineWire = LocalBridgeDefinition98.Wire(MissingSpline);

        internal sealed record Attachment(string Anchor, SurveyorNativeKuid Provider);
        internal sealed record BoundAttachment(SurveyorNativeKuid Provider, Matrix4 Local);

        internal static Attachment? Read(Dictionary<string, object> slot)
        {
            if (!slot.TryGetValue("effects", out var effects)) return null;
            if (effects is not Dictionary<string, object> { Count: 1 } table ||
                table.Values.Single() is not Dictionary<string, object> { Count: 3 } effect ||
                Text(effect, "kind") != "attachment" || Text(effect, "att") is not { Length: > 0 } anchor ||
                !effect.TryGetValue("default-mesh", out var child))
                throw new InvalidDataException("Classic crossing needs one authored scenery attachment effect.");
            var provider = Kuid(child);
            if (provider.IsNullResource97f11)
                throw new InvalidDataException("Classic crossing attachment needs a real scenery provider.");
            return new(anchor, provider);
        }

        internal static BoundAttachment Bind(Attachment attachment, IReadOnlyList<ClassicStaticIm98.Attachment> points)
        {
            var matches = points.Where(point => string.Equals(point.Name, attachment.Anchor, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length != 1)
                throw new InvalidDataException("Classic crossing attachment needs its exact mesh frame: " + attachment.Anchor);
            var point = matches[0];
            var local = VehicleBoneCatalogue.ToRenderMatrix(Vector3.Zero, point.Orientation);
            local.Row3 = new(point.Position[0], point.Position[1], point.Position[2], 1f);
            if (!float.IsFinite(local.Determinant) || MathF.Abs(local.Determinant - 1f) > .001f ||
                MathF.Abs(local.Row0.Xyz.LengthSquared - 1f) > .001f ||
                MathF.Abs(local.Row1.Xyz.LengthSquared - 1f) > .001f ||
                MathF.Abs(local.Row2.Xyz.LengthSquared - 1f) > .001f)
                throw new InvalidDataException("Classic crossing attachment has a nonrigid authored frame: " + attachment.Anchor);
            return new(attachment.Provider, local);
        }
    }
}

#if TRAINZLAB_SURVEYOR_90S1
internal sealed record LocalCrossingChildPart98(int MeshId, Matrix4 Local, SurveyorSceneryPart97f11 Animation);

internal static class LocalCrossingChild98
{
    internal static bool HasExactRail(SceneAssets assets, string wire) =>
        assets.SplineAssets.TryGetValue(wire, out var spline) && spline.Kuid == wire &&
        spline.Class == "rail" && spline.Spline && assets.HasSplineGeometry98(spline);

    internal static LocalCrossingChildPart98[]? Resolve(SceneAssets assets,
        ClassicSourceGroundTextures98.RawLinkedCrossing98.BoundAttachment child)
    {
        var addons = assets.LocalAddons98;
        if (!addons.Scenery.TryGetValue(child.Provider, out var provider) ||
            !addons.NightScenery98.TryGetValue(child.Provider, out var resource) ||
            resource.AnimatedParts97f11 is not { } animations || animations.Count != provider.Meshes.Length ||
            provider.Meshes.Length < 2 || !animations.Any(part => part.Kin98 is not null) ||
            animations.Any(part => part.Night || part.Frames is not null || part.Base != Matrix4.Identity) ||
            addons.Smoke98.ContainsKey(child.Provider) || addons.SceneryNames98.ContainsKey(child.Provider) ||
            addons.Sounds98.ContainsKey(child.Provider.User + ":" + child.Provider.Content))
            return null;
        return provider.Meshes.Select((mesh, i) => new LocalCrossingChildPart98(mesh, child.Local, animations[i])).ToArray();
    }
}
#endif
