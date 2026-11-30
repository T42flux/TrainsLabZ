using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class HighlandTracksideClassification98
{
    internal const string FileName = "highland-trackside-classification.json";
    private const string Receipt = "b080251b90c0082e53f2d7be54520794422461b67f483415d8012e7aa4c8c275";
    private const string Track = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";

    internal static NativeAuthoredClassification Load(SceneAssets assets, string mapDirectory)
    {
        if (assets.MapId != HighlandCompoundDriver98.Map || assets.AuthoredRoute?.Sha256 != Track)
            throw new InvalidDataException("Highland trackside classification belongs to another source route.");
        using var proof = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, FileName), 16 * 1024, Receipt));
        var source = proof.RootElement;
        if (source.GetProperty("schema").GetString() != "trainzlab-highland-source-mesh-classification/1" ||
            source.GetProperty("route").GetString() != HighlandSplineRenderSpans98.RouteKuid ||
            source.GetProperty("graphSha256").GetString() != Track)
            throw new InvalidDataException("Highland trackside classification source differs.");
        var bytes = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, "scenery_assembly.json"), 64 * 1024,
            source.GetProperty("sceneryAssemblySha256").GetString()!);
        var meshes = AuthoredAssetMeshes.LoadVerified98(bytes);
        var buffers = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (var row in source.GetProperty("authoredBufferSpeeds").EnumerateObject())
        {
            float speed = row.Value.GetSingle();
            if (!float.IsFinite(speed) || speed <= 0 || meshes(row.Name).Count == 0)
                throw new InvalidDataException("Invalid Highland source buffer-speed definition: " + row.Name);
            buffers.Add(row.Name, speed);
        }
        return new(meshes, buffers);
    }
}
