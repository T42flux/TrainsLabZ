#if TRAINZLAB_SURVEYOR_90S1
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal static class InstalledBrickSound98
{
    internal const string Kuid = "-1:100875";
    internal static readonly SurveyorNativeKuid Key = new(100875u, uint.MaxValue);

    internal static JsonElement? Read(SceneAssets assets)
    {
        if (!assets.LocalAddons98.NightScenery98.ContainsKey(Key)) return null;
        const string file = "catalog-new-route.json";
        string root = Path.GetFullPath(assets.AssetsDir);
        string path = Path.Combine(root, "sounds", "scenery", file);
        if (!File.Exists(path) && Directory.GetParent(Path.TrimEndingDirectorySeparator(root)) is
            { Name: "surveyor-contexts", Parent: { } installation })
            path = Path.Combine(installation.FullName, "sounds", "scenery", file);

        byte[] data = File.ReadAllBytes(path);
        if (!Convert.ToHexString(SHA256.HashData(data)).Equals(
                "c7a04f6af74ab446852dc85f6326466b1d6703480f127e7cba1eb4fb46c29a51",
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The shared original Brick Building SoundScript catalogue differs.");
        using var doc = JsonDocument.Parse(data);
        return doc.RootElement.GetProperty("assets").GetProperty(Kuid).Clone();
    }
}
#endif
