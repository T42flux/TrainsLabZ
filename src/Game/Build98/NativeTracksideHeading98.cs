#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Backend20;

namespace TrainzLab.Engine;

internal static class NativeTracksideHeading98
{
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
            var frame = Matrix4.CreateRotationY(yaw) * Matrix4.CreateTranslation(position);
            foreach (var index in indices.EnumerateArray()) frames.Add(index.GetInt32(), frame);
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
