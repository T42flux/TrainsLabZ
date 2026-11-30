using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class AudioEngine
{
    internal void BindNorthbayJunctionAudio98(SceneAssets assets)
    {
        if (assets.MapId != NorthbayFreeDrive98.MapId) return;
        string map = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
        if (!NorthbayJunctionScene98.IsVerified(map)) return;

        string directory = Path.Combine(map, "external-junction-sources");
        using var definition = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(
            Path.Combine(directory, "manifest.json"), 512 * 1024, NorthbayJunctionScene98.AssetProof));
        var root = definition.RootElement;
        var members = root.GetProperty("members");
        var mappings = new Dictionary<string, string>(StringComparer.Ordinal);
        var clips = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var asset in root.GetProperty("assets").EnumerateObject())
        {
            if (!NorthbayJunctionScene98.SupportsLegacyAsset(asset.Name)) continue;
            var sound = asset.Value.GetProperty("toggledSound");
            string sha = sound.GetProperty("sha256").GetString()!;
            string file = "sounds/" + sha + ".wav";
            if (sound.GetProperty("file").GetString() != file || members.GetProperty(file).GetString() != sha)
                throw new InvalidDataException("Northbay's switch WAV does not match its original asset.");
            string id = "northbay_junction_" + sha;
            if (!clips.ContainsKey(id))
                clips.Add(id, PreparedLocalVehicleStore98.Read(Path.Combine(directory, file), 1024 * 1024, sha));
            mappings.Add(asset.Name, id);
        }
        if (mappings.Count != 7 || clips.Count != 3)
            throw new InvalidDataException("Northbay's original switch sound bank is incomplete.");

        foreach (var (id, pcm) in clips)
        {
            if (_preparedWaves98.ContainsKey(id)) continue;
            _preparedWaves98.Add(id, pcm);
            _files.Add(id, id + ".wav");
            _gains.Add(id, 1);
            _logical.Add(id, id);
        }
        foreach (var (kuid, id) in mappings)
        {
            if (_leverByKuid.TryGetValue(kuid, out var old) && old != id)
                throw new InvalidDataException("Northbay switch sound conflicts with the original asset.");
            _leverByKuid[kuid] = id;
        }
        Prewarm(clips.Keys);
    }
}
