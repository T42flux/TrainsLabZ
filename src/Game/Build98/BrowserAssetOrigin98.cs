using System.Globalization;
using System.Text.Json;

namespace TrainzLab.Engine;

internal enum BrowserAssetOrigin98 { Free, Local, BuiltInOrPayware }

internal sealed class BrowserAssetOrigins98
{
    private readonly HashSet<(int Author, uint Content, byte Revision)> _original = [];

    internal BrowserAssetOrigins98(string assets)
    {
        string path = Path.Combine(assets, "prebuilt", "assets-index.json");
        if (!File.Exists(path)) return;
        using var index = JsonDocument.Parse(File.ReadAllBytes(path));
        if (index.RootElement.GetProperty("schema").GetString() != "trainzlab-prebuilt-kuid-index/1") return;
        foreach (JsonElement asset in index.RootElement.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetArrayLength() != 6 || asset[3].GetString() != "backend/assetdb.json") continue;
            string? archive = asset[4].GetString();
            // These are original TrainzResources archives. Other generated
            // index rows do not constitute original built-in/payware evidence.
            if (archive is "Base.ja" or "mobile-1.ja" or "mobile-2.ja" or "mobile-3.ja" or
                "android-1.ja" or "android-2.ja")
                _original.Add((asset[0].GetInt32(), asset[1].GetUInt32(), asset[2].GetByte()));
        }
    }

    internal BrowserAssetOrigin98 Installed(string? identity)
    {
        if (!TryKuid(identity, out var key)) return BrowserAssetOrigin98.Free;
        if (_original.Contains(key)) return BrowserAssetOrigin98.BuiltInOrPayware;
        return key.Author == -2 ? BrowserAssetOrigin98.Local : BrowserAssetOrigin98.Free;
    }

    internal BrowserAssetOrigin98 InstalledRoute(string routeId, string? identity)
    {
        // The registered British Midlands route uses this saved terrain copy
        // as its physical source. Its browser entry still represents stock.
        if (routeId == "british-midlands" && TryKuid(identity, out var key) &&
            key == (-2, 7464738u, (byte)0)) return BrowserAssetOrigin98.BuiltInOrPayware;
        return Installed(identity);
    }

    internal static bool SameIdentity(string? first, string? second)
        => TryKuid(first, out var left) && TryKuid(second, out var right) && left == right;

    internal static BrowserAssetOrigin98 Publication(string? identity, bool imported)
    {
        // ANG1 0x77b850 admits anonymous author -2 as local even when copied
        // from another installation. The port also owns synthetic identities
        // for routes it creates offline from the blank New Route template.
        if (TryKuid(identity, out var key) && key.Author == -2) return BrowserAssetOrigin98.Local;
        return imported ? BrowserAssetOrigin98.Free : BrowserAssetOrigin98.Local;
    }

    private static bool TryKuid(string? identity, out (int Author, uint Content, byte Revision) key)
    {
        key = default;
        if (string.IsNullOrWhiteSpace(identity)) return false;
        string[] parts = identity.Trim().Trim('<', '>').Split(':');
        int start = parts[0] is "kuid" or "kuid2" ? 1 : 0;
        int count = parts.Length - start;
        if (count is < 2 or > 3 ||
            !int.TryParse(parts[start], NumberStyles.Integer, CultureInfo.InvariantCulture, out int author) ||
            !uint.TryParse(parts[start + 1], NumberStyles.None, CultureInfo.InvariantCulture, out uint content))
            return false;
        byte revision = 0;
        if (count == 3 && !byte.TryParse(parts[start + 2], NumberStyles.None, CultureInfo.InvariantCulture, out revision))
            return false;
        key = (author, content, revision);
        return true;
    }
}
