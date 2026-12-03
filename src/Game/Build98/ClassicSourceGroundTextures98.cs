using System.Buffers.Binary;

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using StbImageSharp;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

/// <summary>Prepares independently supplied Classic ground textures for the ordinary local KUID receiver.</summary>
public static partial class ClassicSourceGroundTextures98
{
    private const int MiB = 1024 * 1024;
    private const int MaximumMember = 64 * MiB;
    private const int MaximumMembers = 8192;
    internal const int MaximumTextureBytes = 128 * MiB;
    private const int MaximumPackageBytes = 256 * MiB;
    private const string Kind = "groundtexture";

    private sealed record Source(Dictionary<string, byte[]> Members, SurveyorNativeKuid? Expected = null,
        string? DownloadStationId = null);
    internal sealed record Registration(int User, uint Content, uint Version, string Name, string Kind,
        string Folder, string Converted, string[] Dependencies);
    private sealed record Image(int Width, int Height, byte[] Pixels, bool HasAlpha)
    {
        internal string? AuthoredTile { get; init; }
        internal string? AuthoredAlphaHint { get; init; }
    }

    private static readonly UTF8Encoding Utf8 = new(false, true);
    // Claude, 2 Dec 2026: a licence that forbids payware use is not a payware claim (ClassicRightsText98).
    private static readonly ClassicRightsText98 RestrictedText = new();
    private static readonly HashSet<string> Metadata = new(StringComparer.Ordinal)
    {
        "kuid", "kind", "username", "asset-filename", "description", "author", "contact-email", "contact-website",
        "license", "organisation", "trainz-build", "category-class", "category-era", "category-region", "thumbnails",
        "kuid-table", "optional-kuid-table", "obsolete-table", "texture", "texture-variants",
        "name", "thumbnail", "region", "rgb",
    };
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public sealed class Package
    {
        private readonly Dictionary<string, byte[]> members;
        internal Package(Dictionary<string, byte[]> members, IReadOnlyList<Registration> rows)
        {
            this.members = members;
            Rows = rows;
        }
        internal IReadOnlyList<Registration> Rows { get; }
        internal IReadOnlyDictionary<string, byte[]> Members => members;
        public IReadOnlyList<string> Names => members.Keys.ToArray();
        public Stream? OpenMember(string name) => members.TryGetValue(name, out var bytes)
            ? new MemoryStream(bytes, writable: false) : null;
        public void Queue(string userData, CancellationToken cancellation = default) =>
            AssetLoader.QueuePreparedLocalKuidFolder98(userData, OpenMember, cancellation);
    }

#if CLASSIC_GROUND_STANDALONE_PROBE
    /// <summary>Reads the complete listing of one asset directory, relative to that asset's root.</summary>
    public static Package PrepareFolder(IEnumerable<(string Name, Func<Stream> Open)> files,
        SurveyorNativeKuid? expected = null, CancellationToken cancellation = default)
    {
        var members = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        int total = 0;
        foreach (var (name, open) in files)
        {
            cancellation.ThrowIfCancellationRequested();
            string path = SourcePath(name);
            if (members.Count >= MaximumMembers || members.ContainsKey(path))
                throw new InvalidDataException("Too many or repeated Classic source members: " + path);
            using var input = open();
            var bytes = ReadBounded(input, Math.Min(MaximumPackageBytes - total,
                IsConfig(path) ? MiB : MaximumMember), cancellation);
            total += bytes.Length;
            members.Add(path, bytes);
        }
        return Prepare([new(members, expected)], cancellation);
    }

    /// <summary>Reads an ACS$ CDP or CDP2 asset archive with supported ground texture payloads.</summary>
    public static Package PrepareCdp(Stream input, CancellationToken cancellation = default) =>
        Prepare(ReadCdp(ReadBounded(input, MaximumPackageBytes, cancellation), cancellation), cancellation);

#endif

    internal static Package ConvertOwner(Dictionary<string, byte[]> members, SurveyorNativeKuid? expected,
        string? downloadStationId, CancellationToken cancellation) =>
        Prepare([new(members, expected, downloadStationId)], cancellation);

    internal static string ReadOwnerKind(string configName, byte[] bytes) =>
        (IsConfig(configName) && configName.EndsWith(".chump", StringComparison.OrdinalIgnoreCase)
            ? new SurveyorNativeConfig(bytes).ReadText("kind")
            : Text(TextConfig(bytes), "kind"))?.ToLowerInvariant() ??
        throw new InvalidDataException("Classic source has no authored kind.");

    internal static SurveyorNativeKuid ValidateOwnerMetadata(string configName, byte[] bytes, SurveyorNativeKuid? expected = null)
    {
        var config = configName.Equals("config.chump", StringComparison.OrdinalIgnoreCase)
            ? BinaryConfig(bytes) : TextConfig(bytes);
        RequireEligible(config);
        _ = ReadLegacyGround(config);
        _ = Dependencies(config, "kuid-table");
        _ = Dependencies(config, "optional-kuid-table");
        return OwnerKuid(config.GetValueOrDefault("kuid"), expected);
    }

    private static Package Prepare(List<Source> sources, CancellationToken cancellation)
    {
        if (sources.Count is < 1 or > 256) throw new InvalidDataException("Classic package needs 1–256 grounds.");
        var converted = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var rows = new List<Registration>();
        var keys = new HashSet<SurveyorNativeKuid>();
        int total = 0, decoded = 0;
        foreach (var source in sources)
        {
            cancellation.ThrowIfCancellationRequested();
            var files = source.Members;
            foreach (string path in files.Keys)
                for (int slash = path.IndexOf('/'); slash >= 0; slash = path.IndexOf('/', slash + 1))
                    if (files.ContainsKey(path[..slash]))
                        throw new InvalidDataException("A Classic member is also used as a folder: " + path[..slash]);
            var config = files.TryGetValue("config.chump", out var binary) ? BinaryConfig(binary) :
                files.TryGetValue("config.txt", out var text) ? TextConfig(text) :
                throw new InvalidDataException("Classic ground texture has no original config.chump or config.txt.");
            RequireEligible(config);
            var key = OwnerKuid(config.GetValueOrDefault("kuid"), source.Expected);
            if (source.Expected is { } expected && key != expected || !keys.Add(key))
                throw new InvalidDataException("Repeated or conflicting Classic ground KUID " + key);
            var (region, minimapRgb) = ReadLegacyGround(config);
            string name = FirstText(config, "username", "asset-filename") ?? Text(config, "name") ?? key.ToString();
            if (name.Length is < 1 or > 512 || name.Contains('\0'))
                throw new InvalidDataException("Invalid Classic ground texture name.");

            var dependencies = Dependencies(config, "kuid-table");
            // Optional references remain byte-exact in the source config; only required keys gate publication.
            _ = Dependencies(config, "optional-kuid-table");
            string primary = GroundBinding(config, files);
            var image = ReadTexture(files, primary, cancellation);
            byte[] png = EncodePng(image);
            string textureMember = "textures/" + Hash(png) + ".png";
            string original = OriginalFolder(key);
            string target = FormattableString.Invariant($"converted/{key.User}-{key.Content}-{key.Version}");
            var description = new Dictionary<string, object>
            {
                ["kind"] = Kind, ["name"] = name,
                ["materials"] = new[] { new { id = 0, name, texture = "addons/" + textureMember,
                    baseColor = new[] { 1, 1, 1, 1 }, doubleSided = false } },
                ["dimensions"] = new[] { image.Width, image.Height },
            };
            if (region is not null || minimapRgb is not null)
            {
                var groundMetadata = new Dictionary<string, object>();
                if (region is not null) groundMetadata.Add("region", region);
                if (minimapRgb is not null) groundMetadata.Add("minimapRgb", minimapRgb);
                description.Add("classicGround", groundMetadata);
            }
            if (source.DownloadStationId is { } dsid) description.Add("downloadStationId", dsid);
            foreach (var (path, bytes) in files) Add(original + "/" + path, bytes);
            Add(target + "/asset.json", JsonSerializer.SerializeToUtf8Bytes(description));
            if (!converted.ContainsKey(textureMember))
            {
                if ((decoded += image.Pixels.Length) > MaximumTextureBytes)
                    throw new InvalidDataException("Classic package exceeds the portable decoded texture limits.");
                Add(textureMember, png);
            }
            rows.Add(new(key.User, key.Content, key.Version, name, Kind, original, target, dependencies));
        }

        return CreatePreparedPackage(converted, rows);

        void Add(string name, byte[] bytes)
        {
            if (name.Length > 450 || bytes.Length > MaximumMember || converted.Count >= MaximumMembers ||
                bytes.Length > MaximumPackageBytes - total || !converted.TryAdd(name, bytes))
                throw new InvalidDataException("Classic package member exceeds the portable limits: " + name);
            total += bytes.Length;
        }
    }

    private static Package CreatePreparedPackage(Dictionary<string, byte[]> members, IReadOnlyList<Registration> rows)
    {
        var manifest = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schema = "trainzlab-prepared-kuid/1",
            assets = rows.OrderBy(row => row.User).ThenBy(row => row.Content).ThenBy(row => row.Version),
            members = members.OrderBy(row => row.Key, StringComparer.Ordinal)
                .ToDictionary(row => row.Key, row => new { size = row.Value.Length, sha256 = Hash(row.Value) }, StringComparer.Ordinal),
        }, JsonOptions);
        if (manifest.Length > 4 * MiB) throw new InvalidDataException("Classic package manifest exceeds 4 MiB.");
        members.Add("package.json", manifest);
        return new(members, rows);
    }

    private static bool CheckUnrestrictedField(string owner, string name, object value)
    {
        // Claude, 2 Dec 2026: numbered archival categories are passive metadata to every Classic reader and the host;
        // name-xx is localized text like username-xx and gets the same rights check.
        if (Regex.IsMatch(name, @"^category-(?:era|region)-[0-9]+$", RegexOptions.CultureInvariant)) return true;
        bool localized = Regex.IsMatch(name, @"^(?:username|description|name)-[a-z]{2,3}$", RegexOptions.CultureInvariant);
        if ((localized || name is "license" or "description" or "username") &&
            (value is not string text || RestrictedText.IsMatch(text)))
            throw new InvalidDataException(owner + " has restricted or ambiguous rights metadata.");
        if (ClassicRightsText98.IsFlag(name))
        {
            if (ClassicRightsText98.IsUnrestrictedFlag(name, value)) return true;
            throw new InvalidDataException(owner + " has rights-restricted metadata: " + name);
        }
        return localized;
    }

    private static void RequireEligible(Dictionary<string, object> config)
    {
        if (!string.Equals(Text(config, "kind"), Kind, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Native Classic ground preparation requires kind groundtexture.");
        foreach (var (name, value) in config)
            if (!CheckUnrestrictedField("Classic ground texture", name, value) && !Metadata.Contains(name))
                throw new InvalidDataException("Unsupported authored ground texture field: " + name);
    }

    private static (string? Region, float[]? MinimapRgb) ReadLegacyGround(Dictionary<string, object> config)
    {
        _ = Text(config, "name");
        _ = Text(config, "thumbnail");
        string? region = Text(config, "region");
        if (region is not null) RequireLegacyGroundRegion98(region);
        if (!config.TryGetValue("rgb", out var value)) return (region, null);

        float[] rgb = value switch
        {
            float[] numbers => numbers,
            string text => text.Split(',').Select(component =>
                double.TryParse(component, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double number) && number is >= 0 and <= 255
                    ? (float)number : float.NaN).ToArray(),
            _ => [],
        };
        RequireLegacyGroundRgb98(rgb);
        return (region, rgb);
    }

    internal static void RequireLegacyGroundRegion98(string? region)
    {
        if (string.IsNullOrWhiteSpace(region) || Utf8.GetByteCount(region) > 512 || region.Any(char.IsControl))
            throw new InvalidDataException("Invalid Classic ground texture region.");
    }

    internal static void RequireLegacyGroundRgb98(float[] rgb)
    {
        if (rgb.Length != 3 || rgb.Any(channel => !(channel is >= 0 and <= 255)))
            throw new InvalidDataException("Classic ground texture rgb needs three components in 0–255.");
    }

    private static string GroundBinding(Dictionary<string, object> config, Dictionary<string, byte[]> files)
    {
        string? chosen = Text(config, "texture");
        if (config.TryGetValue("texture-variants", out var variants))
        {
            if (chosen is not null || variants is not Dictionary<string, object> { Count: 1 } rows ||
                !rows.TryGetValue("0", out var value) || value is not Dictionary<string, object> { Count: 1 } diffuse)
                throw new InvalidDataException("Classic ground texture must have one authored diffuse variant.");
            chosen = Text(diffuse, "diffuse-texture");
            if (string.IsNullOrWhiteSpace(chosen))
                throw new InvalidDataException("Classic ground variant has no authored diffuse binding.");
        }
        if (chosen is null)
        {
            var bases = files.Keys.Where(path => !path.Contains('/') &&
                (path.EndsWith(".texture", StringComparison.OrdinalIgnoreCase) ||
                 path.EndsWith(".texture.txt", StringComparison.OrdinalIgnoreCase)))
                .Select(DeclarationBase).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            string? assetName = Text(config, "asset-filename");
            string[] preferred = string.IsNullOrEmpty(assetName) ? [] : bases.Where(path =>
                path.Equals(assetName, StringComparison.OrdinalIgnoreCase) ||
                path.Equals(assetName + ".texture", StringComparison.OrdinalIgnoreCase)).ToArray();
            chosen = preferred.Length == 1 ? preferred[0] : bases.Length == 1 ? bases[0] :
                throw new InvalidDataException("Classic ground texture has no unambiguous authored primary texture.");
        }
        string reference = ResolveRelative(chosen, "");
        if (files.ContainsKey(reference)) return reference;
        if (files.ContainsKey(reference + ".txt")) return reference + ".txt";
        throw new InvalidDataException("Missing authored ground texture member: " + chosen);
    }

    // The prepared add-on schema carries a white swatch for authored untextured materials.
    internal static byte[] PrepareSceneryTexture(Dictionary<string, byte[]> files, string? member,
        CancellationToken cancellation = default, bool reportMissingImages = false)
        => PrepareSceneryTextureWithWrap98(files, member, cancellation, reportMissingImages, allowSceneryWrap: false).Png;

    internal static (byte[] Png, string? Tile) PrepareSceneryTextureWithWrap98(Dictionary<string, byte[]> files,
        string? member, CancellationToken cancellation, bool reportMissingImages, bool allowSceneryWrap,
        bool normalMap = false)
    {
        var image = member is null ? new Image(1, 1, [255, 255, 255, 255], false) :
            ReadTexture(files, member, cancellation, reportMissingImages, allowSceneryWrap: allowSceneryWrap,
                normalMap: normalMap);
        return (EncodePng(image), image.AuthoredTile);
    }

    private static byte[] EncodePng(Image image)
    {
        using var output = new MemoryStream();
        new StbImageWriteSharp.ImageWriter().WritePng(image.Pixels, image.Width, image.Height,
            StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, output);
        return output.ToArray();
    }

    private static Image ReadTexture(Dictionary<string, byte[]> files, string path, CancellationToken cancellation,
        bool reportMissingImages = false, bool allowNoTiling = false, bool allowSceneryWrap = false,
        bool normalMap = false)
    {
        if (path.EndsWith(".texture", StringComparison.OrdinalIgnoreCase))
            return DecodeBakedTexture(path, files[path], cancellation);
        if (!path.EndsWith(".texture.txt", StringComparison.OrdinalIgnoreCase))
            return DecodeImage(path, files[path]);

        var settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (files[path].Length > MiB) throw new InvalidDataException("Classic texture declaration exceeds 1 MiB.");
        foreach (var line in DecodeText(files[path], allowUnicodeBom: false).Split('\n'))
        {
            var field = line.Trim();
            if (field.Length == 0 || field.StartsWith("//", StringComparison.Ordinal)) continue;
            int equals = field.IndexOf('=');
            if (equals <= 0 || !settings.TryAdd(field[..equals].Trim(), field[(equals + 1)..].Trim().Trim('"')))
                throw new InvalidDataException("Invalid or duplicate Classic texture declaration setting.");
        }
        settings.Remove("Tile", out string? authoredTile);
        string? tile = authoredTile?.ToLowerInvariant();
        bool sceneryWrap = allowSceneryWrap && tile is ("none" or "s" or "t");
        if (tile is not (null or "st") && !(allowNoTiling && tile == "none") && !sceneryWrap ||
            !settings.Remove("Primary", out string? color))
            throw new InvalidDataException("Classic ground texture requires a repeating primary image.");
        if (normalMap && settings.Remove("NormalMapHint", out string? hint) &&
            !string.Equals(hint, "normalmap", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Unsupported Classic texture NormalMapHint: " + hint);
        settings.Remove("Alpha", out var alpha);
        settings.Remove("AlphaHint", out string? alphaHint);
        bool masked = string.Equals(alphaHint, "masked", StringComparison.OrdinalIgnoreCase);
        if (alphaHint is not null && !masked &&
            !string.Equals(alphaHint, alpha is null ? "opaque" : "semitransparent", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Unsupported Classic texture AlphaHint: " + alphaHint);
        if (settings.Count != 0)
            throw new InvalidDataException("Unsupported Classic texture settings: " + string.Join(", ", settings.Keys));

        string parent = path.Contains('/') ? path[..path.LastIndexOf('/')] : "";
        var image = Read(color);
        if (normalMap && alpha is null && alphaHint is null) return image;
        Image? mask = alpha is null ? null : Read(alpha);
        if (mask is not null && (mask.Width != image.Width || mask.Height != image.Height))
            throw new InvalidDataException("Ground texture's declared alpha dimensions disagree.");
        for (int offset = 0; offset < image.Pixels.Length; offset += 4)
        {
            byte coverage = mask is null ? (byte)255 : mask.HasAlpha ? mask.Pixels[offset + 3] :
                (byte)((19595 * mask.Pixels[offset] + 38470 * mask.Pixels[offset + 1] +
                    7471 * mask.Pixels[offset + 2] + 32768) >> 16);
            image.Pixels[offset + 3] = masked ? (coverage >= 128 ? (byte)255 : (byte)0) : coverage;
        }
        return sceneryWrap || alphaHint is not null
            ? image with { AuthoredTile = sceneryWrap ? tile : null, AuthoredAlphaHint = alphaHint } : image;

        Image Read(string binding)
        {
            string member = ResolveRelative(binding, parent);
            if (files.TryGetValue(member, out var bytes)) return DecodeImage(member, bytes);
            string message = "Missing declared ground image: " + member;
            throw reportMissingImages ? new FileNotFoundException(message, member) : new InvalidDataException(message);
        }
    }

    internal static TextureImage ReadVehicleNumberGlyph98(string path, byte[] bytes)
    {
        var image = DecodeImage(path, bytes);
        return new() { Path = path, Width = image.Width, Height = image.Height, Rgba = image.Pixels,
            HasAlpha = image.HasAlpha };
    }

    private static Image DecodeImage(string path, byte[] bytes)
    {
        ReadOnlySpan<byte> data = bytes;
        bool alpha;
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".png" when data.Length >= 33 && data[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
                data[12..16].SequenceEqual("IHDR"u8) && data[24] == 8 && data[25] is 0 or 2 or 3 or 4 or 6:
                alpha = data[25] is 4 or 6;
                break;
            case ".tga" when data.Length >= 18 && data[1] == 0 && data[2] is 2 or 10 &&
                (data[17] & 0xd0) == 0 && data[16] is 24 or 32:
                alpha = data[16] == 32;
                break;
            case ".bmp" when data.Length >= 54 && data[..2].SequenceEqual("BM"u8) &&
                BinaryPrimitives.ReadUInt32LittleEndian(data[14..]) == 40 &&
                BinaryPrimitives.ReadUInt16LittleEndian(data[28..]) == 24 &&
                BinaryPrimitives.ReadUInt32LittleEndian(data[30..]) == 0:
                alpha = false;
                break;
            case ".bmp":
                return DecodeClassicGroundBmp(path, data);
            case ".jpg" or ".jpeg" when data.Length >= 4 &&
                data[0] == 0xff && data[1] == 0xd8 && data[2] == 0xff &&
                data[^2] == 0xff && data[^1] == 0xd9:
                alpha = false;
                break;
            default:
                throw new InvalidDataException("Unsupported Classic ground image encoding: " + path);
        }
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            if (ImageInfo.FromStream(stream) is not { } info || info.Width is < 1 or > 4096 ||
                info.Height is < 1 or > 4096)
                throw new InvalidDataException("Ground image exceeds the portable decoded texture limits: " + path);
            stream.Position = 0;
            var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
            if (image.Width != info.Width || image.Height != info.Height || image.Data.Length != info.Width * info.Height * 4)
                throw new InvalidDataException("Ground image has an inconsistent decoded extent: " + path);
            return new(image.Width, image.Height, image.Data, alpha);
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or IndexOutOfRangeException)
        {
            throw new InvalidDataException("Could not decode Classic ground image: " + path, error);
        }
    }

    private static string DeclarationBase(string path) => path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ? path[..^4] : path;

    internal static string ResolveRelative(string path, string parent)
    {
        string normalized = path.Trim().Replace('\\', '/');
        var parts = parent.Length == 0 ? new List<string>() : parent.Split('/').ToList();
        foreach (string part in normalized.Split('/'))
        {
            if (part == ".") continue;
            if (part == ".." && parts.Count > 0) parts.RemoveAt(parts.Count - 1);
            else parts.Add(SourcePath(part));
        }
        return SourcePath(string.Join('/', parts));
    }

    private static string OriginalFolder(SurveyorNativeKuid key)
    {
        uint hash = unchecked((uint)key.User) ^ key.Content;
        hash ^= hash >> 16;
        uint bucket = (hash ^ (hash >> 8)) & 255;
        return key.Version == 0 || key.User < 0 && key.Version == 127
            ? FormattableString.Invariant($"hash-{bucket:X2}/kuid {key.User} {key.Content}")
            : FormattableString.Invariant($"hash-{bucket:X2}/kuid2 {key.User} {key.Content} {key.Version}");
    }

    private static bool IsConfig(string path) => path.Equals("config.chump", StringComparison.OrdinalIgnoreCase) ||
        path.Equals("config.txt", StringComparison.OrdinalIgnoreCase);
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
