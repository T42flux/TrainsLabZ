#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal static class NativeTracksideHeading98
{
    internal readonly record struct Orientation(uint Yaw, Quaternion? Grade)
    {
        internal Matrix4 Model(SurveyorNativeCoordinate position) => Grade is { } grade
            ? SurveyorWideCatalog97.PoseModel(position, Matrix4.CreateFromQuaternion(grade))
            : SurveyorWideCatalog97.PoseModel(position, Yaw);
    }

    internal static Quaternion GradedOrientation(Vector3 tangent)
    {
        // ANG1 0x4baa6c uses the full tangent and native Z up.
        var native = NativeBodyOrientation.Look(tangent, Vector3.UnitZ);
        return new(native.X, native.Z, -native.Y, native.W);
    }

    internal static Orientation ResolveOrientation(SurveyorSourcePacket20 track, NativeTrackCoordinate coordinate,
        uint fallback, bool followGradient)
    {
        if (!followGradient || coordinate.Edge < 0 || !track.NativeCurves.TryGetValue((uint)coordinate.Edge, out var curve))
            return new(Resolve(track, coordinate, fallback), null);

        float arc = coordinate.Flipped ? coordinate.Distance : curve.TraversalLength - coordinate.Distance;
        var tangent = curve.Cache.SamplingCurve().FullTangentAt98(Math.Clamp(arc, 0, curve.TraversalLength));
        return new(fallback, GradedOrientation(coordinate.Flipped ? tangent : -tangent));
    }

    internal static IReadOnlyDictionary<int, Matrix4> SourcePlacementFrames(SceneAssets assets)
    {
        string directory = NativeEffectiveMetadata93.DirectoryFor(assets);
        const string file = "source_attachments.json";
        var frames = new Dictionary<int, Matrix4>();
        if (assets.NativeRemainingPlan93 is null && !File.Exists(Path.Combine(directory, file))) return frames;
        using var source = JsonDocument.Parse(NativeEffectiveMetadata93.Read(assets, directory, file));
        foreach (var row in source.RootElement.GetProperty("instances").EnumerateArray())
        {
            if (row.GetProperty("tag").GetString() is not ("2Ost" or "bOgs" or "bOnj") ||
                !row.TryGetProperty("trackside", out _) ||
                !row.TryGetProperty("placementIndices", out var indices)) continue;
            var p = row.GetProperty("resolvedPosition");
            Vector3 position = new(p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle());
            float yaw = MathHelper.DegreesToRadians(row.GetProperty("yaw").GetSingle());
            var translation = Matrix4.CreateTranslation(position);
            var flatFrame = Matrix4.CreateRotationY(yaw) * translation;
            bool followsGrade = row.TryGetProperty("followGradient", out var gradient) && gradient.ValueKind == JsonValueKind.True;
            foreach (var index in indices.EnumerateArray())
            {
                int placement = index.GetInt32();
                var frame = followsGrade && assets.Placements[placement].NativeSceneryOrientation98 is { } rotation
                    ? Matrix4.CreateFromQuaternion(rotation) * translation
                    : flatFrame;
                frames.Add(placement, frame);
            }
        }
        return frames;
    }

    internal static uint FromTangent(Vector3 tangent)
        => BitConverter.SingleToUInt32Bits(MathF.Atan2(-tangent.X, tangent.Y));

    internal static uint Resolve(SurveyorSourcePacket20 track, NativeTrackCoordinate coordinate, uint fallback)
    {
        if (coordinate.Edge < 0 || !track.NativeCurves.TryGetValue((uint)coordinate.Edge, out var curve))
            return fallback;
        float arc = coordinate.Flipped ? coordinate.Distance : curve.TraversalLength - coordinate.Distance;
        var tangent = curve.Cache.SamplingCurve().PlanarTangentAt(Math.Clamp(arc, 0, curve.TraversalLength));
        return FromTangent(coordinate.Flipped ? tangent : -tangent);
    }
}
#endif
