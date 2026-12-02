#if TRAINZLAB_SURVEYOR_90S1
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal sealed record LocalFixedTrack98(SurveyorCompositeShape98 Shape, uint Rotation,
    DriverCompoundModels98.Entry Model)
{
    internal const uint ActorTag = 0x6d465854;

    internal bool HasTrack(SceneAssets assets) => Shape.Spans98.All(span =>
        assets.SplineAssets.TryGetValue(LocalBridgeDefinition98.Wire(span.Resource), out var spline) &&
        spline.Class == "rail" && (spline.ChunkyTrack is not null || assets.HasSplineGeometry98(spline)));
}

public static partial class AssetLoader
{
    private static LocalFixedTrack98 ReadLocalFixedTrack98(JsonElement asset, string root,
        SurveyorNativeKuid key, string name, int firstMesh, IReadOnlyList<MeshData> meshes)
    {
        var declaration = asset.GetProperty("fixedTrack");
        if (declaration.GetProperty("schema").GetString() != "trainzlab-classic-fixed-track-placement/1")
            throw new InvalidDataException("Unknown Classic fixed-track placement record.");
        string original = PortablePath98(root, PortableOriginalFolder98(key));
        string config = Path.Combine(original, "config.chump");
        if (!File.Exists(config)) config = Path.Combine(original, "config.txt");
        byte[] bytes = PreparedLocalVehicleStore98.Read(config, 1024 * 1024);
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(declaration.GetProperty("configSha256").GetString(),
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Fixed-track config differs from the placement source: " + key);
        var shape = SurveyorCompositeShapes98.ReadShape(declaration.GetProperty("shape"));
        byte[] frame = shape.OriginalObs.ToArray();
        if (shape.Kind != "fixedtrack" || shape.Name != name || NativeBytes.U32(frame, 4) != LocalFixedTrack98.ActorTag ||
            shape.Spans98.Count == 0 || shape.Spans98.Any(span => span.Flags != 0x84u || span.Resource.IsNullResource97f11) ||
            shape.Spans98.Count != SurveyorCompositeObs98.OwnedSpans(frame, key).Length ||
            shape.NodeSlots98.Count != 2 * shape.Spans98.Count)
            throw new InvalidDataException("Fixed-track shape differs from the original native owner: " + key);
        float rotation = asset.GetProperty("rotationRadians").GetSingle();
        if (!float.IsFinite(rotation) || rotation < 0)
            throw new InvalidDataException("Invalid fixed-track rotation step.");
        var parts = meshes.Select((mesh, index) => new DriverCompoundModels98.Part(firstMesh + index,
            mesh.Name, null, false, null)).ToArray();
        return new(shape, BitConverter.SingleToUInt32Bits(rotation), new("fixedtrack", name, parts, null));
    }
}
#endif
