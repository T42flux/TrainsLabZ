using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static void OffsetAuthorizedPointMotorDisplays98(string mapDirectory, JsonElement attachments,
        List<SceneryPlacementData> placements)
    {
        Dictionary<int, float>? presentationYaws = null;
        foreach (var attachment in attachments.EnumerateArray())
        {
            if (StringField(attachment, "tag") != "bOnj" ||
                StringField(attachment, "logicalSourceKuid") != "67906:24166" ||
                StringField(attachment, "renderAssetKuid") != "46415:28155" ||
                StringField(attachment, "replacementAuthorization") != "explicit-user-authorized-existing-port-motor" ||
                !attachment.TryGetProperty("resolvedAsset", out var asset) ||
                StringField(asset, "configSha256") != "8b332e835711de72f0585c195f221257378b93985b58c19459e05c82295e2648")
                continue;

            // The admitted replacement config's mojunction trackside value is +2.1 m.
            // The serialized origin lies on the centreline. Keep it and the
            // TrackCoordinate for gameplay; apply the replacement's
            // offset only to the occurrence, using its decoded source facing.
            const float trackside = 2.1f;
            presentationYaws ??= TracksideOrientation.LoadPresentationOrientations926(mapDirectory, placements);
            foreach (var occurrence in attachment.GetProperty("placementIndices").EnumerateArray())
            {
                int index = occurrence.GetInt32();
                if (!presentationYaws.TryGetValue(index, out float yaw)) continue;
                var placement = placements[index];
                var (sin, cos) = MathF.SinCos(MathHelper.DegreesToRadians(yaw));
                placements[index] = new SceneryPlacementData
                {
                    MeshId = placement.MeshId,
                    Name = placement.Name,
                    Scale = placement.Scale,
                    Position = placement.Position + new Vector3(trackside * cos, 0f, -trackside * sin),
                    YawDeg = placement.YawDeg,
                    SourceAttached = placement.SourceAttached,
                };
            }
        }

        static string? StringField(JsonElement item, string key) => item.ValueKind == JsonValueKind.Object &&
            item.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.String ? field.GetString() : null;
    }
}
