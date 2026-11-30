using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class JunctionOverlay
{
    private static bool SessionLeverBank98(JsonElement row)
        => row.TryGetProperty("bank", out var bank) && bank.GetString() == "session";

    private sealed record JunctionDocuments98(byte[] Attachments, byte[]? Scenery, bool Edited);

    private static JunctionDocuments98? ReadJunctionDocuments98(SceneAssets assets, string attachmentPath)
    {
        const string attachments = "source_attachments.json", scenery = "source_scenery.json";
        string directory = Path.GetDirectoryName(attachmentPath)!;
        if (assets.NativeRemainingPlan93 is not null)
            return new(NativeEffectiveMetadata93.Read(assets, directory, attachments),
                NativeEffectiveMetadata93.Read(assets, directory, scenery), true);
        if (assets.NativeCompletion93 is not null)
        {
            var projection = NativeCompletionBindings93.Require(assets).Junctions;
            if (NativeEditedSnapshot93.Hash(projection.AttachmentsJson) != projection.EffectiveHashes[attachments] ||
                NativeEditedSnapshot93.Hash(projection.SceneryJson) != projection.EffectiveHashes[scenery])
                throw new InvalidDataException("Edited junction metadata escaped its verified graph generation.");
            return new(projection.AttachmentsJson, projection.SceneryJson, true);
        }
        if (!File.Exists(attachmentPath)) return null;
        return new(File.ReadAllBytes(attachmentPath), assets.AuthoredRoute is null
            ? null : File.ReadAllBytes(Path.Combine(directory, scenery)), false);
    }

    private static Dictionary<(bool Session, int Offset), uint> LoadSourceLeverRecordIds89(byte[]? bytes)
    {
        if (bytes is null) return new();
        using var doc = JsonDocument.Parse(bytes);
        return doc.RootElement.GetProperty("records").EnumerateArray()
            .Where(row => row.GetProperty("tag").GetString() == "bOnj")
            .ToDictionary(row => (SessionLeverBank98(row), row.GetProperty("recordOffset").GetInt32()),
                row => row.GetProperty("recordId").GetUInt32());
    }
}
