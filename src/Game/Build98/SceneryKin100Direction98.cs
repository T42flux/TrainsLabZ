using System.Text.Json;

namespace TrainzLab.Engine;

internal static class SceneryKin100Direction98
{
    // The companion audit checks every frame of these unique legacy baked
    // assets against the absolute FRAM pose in the installed KIN100 resource.
    private static readonly Dictionary<string,(string Archive,string Directory,int Frames)> Sources = new(StringComparer.Ordinal)
    {
        ["-1:100386"] = ("builtin/mobile-1.ja", "hash-ab/kuid _1 100386", 36),
        ["-1:100659"] = ("builtin/android-1.ja", "hash-bb/kuid _1 100659", 101),
        ["-1:100869"] = ("builtin/android-1.ja", "hash-8e/kuid _1 100869", 601),
        ["-1:101049"] = ("builtin/android-1.ja", "hash-32/kuid _1 101049", 301),
        ["-1:101105"] = ("builtin/android-1.ja", "hash-7a/kuid _1 101105", 101),
        ["-1:101106"] = ("builtin/android-1.ja", "hash-79/kuid _1 101106", 1001),
        ["-1:101250"] = ("builtin/android-1.ja", "hash-08/kuid _1 101250", 101),
        ["-1:101319"] = ("builtin/android-1.ja", "hash-4d/kuid _1 101319", 701),
        ["-1:101320"] = ("builtin/android-1.ja", "hash-42/kuid _1 101320", 1501),
        ["-1:101335"] = ("builtin/android-1.ja", "hash-5d/kuid _1 101335", 33),
        ["60238:26144"] = ("content-source/rosworth-compatible-dependencies-r2.ja", "hash-f2/kuid2 60238 26144 1", 76),
    };

    internal static bool UsesLegacyRotation(JsonElement assembly,JsonElement row,int frameCount,float fps)
    {
        if (fps != 30 || !row.TryGetProperty("kuid",out var keyNode) || keyNode.GetString() is not { } key ||
            !Sources.TryGetValue(key,out var source) || frameCount != source.Frames ||
            !assembly.TryGetProperty("assets",out var assets) || !assets.TryGetProperty(key,out var asset)) return false;
        string? archive = asset.GetProperty("archive").GetString()?.Replace('\\','/');
        string? directory = asset.GetProperty("directory").GetString()?.Replace('\\','/');
        return string.Equals(directory,source.Directory,StringComparison.OrdinalIgnoreCase) &&
            archive is not null && (archive.Equals(source.Archive,StringComparison.OrdinalIgnoreCase) ||
                archive.EndsWith("/"+source.Archive,StringComparison.OrdinalIgnoreCase));
    }

    internal static void ApplyNativeRotation(float[] pose)
    {
        // 0x99b338 conjugates KIN100 XYZ. 0x9919c0 converts absolute poses
        // to parent-local and 0x9f508c/0x9f5388 compose them back at keyframes.
        // 0x19108c consumes the resulting active rotation directly. The legacy
        // exporter stored absolute rotations in renderer coordinates, so the
        // inverse is the 3x3 transpose with the absolute pivot left intact.
        (pose[4],pose[6]) = (pose[6],pose[4]);
        (pose[5],pose[9]) = (pose[9],pose[5]);
        (pose[8],pose[10]) = (pose[10],pose[8]);
    }
}
