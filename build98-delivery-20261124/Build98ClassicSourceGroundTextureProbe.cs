using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using StbImageSharp;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

internal static class Build98ClassicSourceGroundTextureProbe
{
    private const BindingFlags Hidden = BindingFlags.Static | BindingFlags.NonPublic;

    internal static int Main(string[] args)
    {
        string fixture = Path.GetFullPath(args[0]);
        string stock = Path.GetFullPath(args[1]);
        string evidence = Path.GetFullPath(args[2]);
        Directory.CreateDirectory(evidence);
        var checks = new List<string>();
        var textures = new List<object>();
        var desktop = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", Hidden)!;

        string looseOracle = Path.Combine(fixture, "oracle", "loose");
        foreach (var entry in AssetRows(looseOracle))
        {
            string leaf = Original(entry);
            string folder = Path.Combine(fixture, "loose", leaf);
            var pack = ClassicSourceGroundTextures98.PrepareFolder(Enumerate(folder), Key(entry));
            Compare("loose " + Key(entry), pack, looseOracle, Path.Combine(fixture, "oracle", "loose.json"), entry);
            var state = State("loose-" + Key(entry).Content);
            pack.Queue(state);
            desktop.Invoke(null, [stock, state]);
            Installed("loose " + Key(entry), state, entry);
        }

        string repeatingGround = Path.Combine(fixture, "loose", "hash-0D", "kuid2 8123456 194102 2");
        string declaration = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(repeatingGround, "selected.texture.txt")));
        Check("ground tiling control starts with the authored repeat setting", declaration.Contains("Tile=st", StringComparison.Ordinal));
        var withoutRepeat = Enumerate(repeatingGround).Select(member => member.Item1 == "selected.texture.txt"
            ? (member.Item1, (Func<Stream>)(() => new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
                declaration.Replace("Tile=st", "Tile=none", StringComparison.Ordinal))))) : member);
        Refused("ground texture still refuses nonrepeating Tile=none", () => ClassicSourceGroundTextures98.PrepareFolder(withoutRepeat),
            "requires a repeating primary image");

        Dictionary<string, string>? storedHashes = null;
        foreach (string filename in new[] { "authored.cdp", "authored-mode0.cdp2", "authored-mode1.cdp2", "authored-mode2.cdp2" })
        {
            string source = Path.Combine(fixture, filename);
            string before = Hash(File.ReadAllBytes(source));
            bool documentStream = filename.EndsWith(".cdp2", StringComparison.Ordinal);
            using Stream archive = documentStream ? new DocumentStream(File.ReadAllBytes(source)) : File.OpenRead(source);
            var pack = ClassicSourceGroundTextures98.PrepareCdp(archive);
            Check(filename + " exercised the intended input stream", archive.CanSeek != documentStream);
            Check(filename + " leaves exact input archive bytes", before == Hash(File.ReadAllBytes(source)));
            var hashes = pack.Names.ToDictionary(name => name, name => Hash(Read(pack, name)), StringComparer.Ordinal);
            if (storedHashes is null) storedHashes = hashes;
            else Check(filename + " is byte-identical to native stored archive output", hashes.Count == storedHashes.Count &&
                hashes.All(row => storedHashes.TryGetValue(row.Key, out string? hash) && hash == row.Value));

            string oracle = Path.Combine(fixture, "oracle", filename);
            var rows = AssetRows(oracle);
            foreach (var row in rows)
                Compare(filename + " " + Key(row), pack, oracle, Path.Combine(fixture, "oracle", filename + ".json"), row);
            var state = State(filename);
            pack.Queue(state);
            if (documentStream) AssetLoader.ApplyAndroidLocalContentAtStartup98(stock, state);
            else desktop.Invoke(null, [stock, state]);
            foreach (var row in rows) Installed(filename + " " + Key(row), state, row);

            // Re-queue the other encoder for the same installed source. The ordinary exact-KUID policy should preserve the admitted bytes.
            string local = Path.Combine(state, "local");
            var approved = LocalFiles(local);
            AssetLoader.QueuePreparedLocalKuidFolder98(state, member => File.OpenRead(Path.Combine(oracle, member)), default);
            desktop.Invoke(null, [stock, state]);
            Check(filename + " retains all previously admitted bytes on host-prepared exact KUID retry",
                Pending(state) == 0 && LocalFiles(local).SequenceEqual(approved));
        }

        using var refusals = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, "refusals.json")));
        foreach (var bad in refusals.RootElement.EnumerateArray())
        {
            string label = bad.GetProperty("name").GetString()!;
            string folder = Path.Combine(fixture, bad.GetProperty("folder").GetString()!);
            if (bad.GetProperty("reason").GetString() is { } reason)
                Refused(label, () => ClassicSourceGroundTextures98.PrepareFolder(Enumerate(folder)), reason);
            else
            {
                var state = State(label);
                ClassicSourceGroundTextures98.PrepareFolder(Enumerate(folder)).Queue(state);
                desktop.Invoke(null, [stock, state]);
                Check("missing required dependency stays pending without local publication", Pending(state) == 1 &&
                    !Directory.Exists(Path.Combine(state, "local", "converted")) &&
                    !Directory.EnumerateDirectories(Inbox(state), ".admit-*").Any());
            }
        }
        using (var wrong = File.OpenRead(Path.Combine(fixture, "wrong-key.cdp")))
            Refused("mismatched archive KUID", () => ClassicSourceGroundTextures98.PrepareCdp(wrong), "authored KUID");
        var raw = File.ReadAllBytes(Path.Combine(fixture, "authored-mode2.cdp2"));
        Refused("truncated compressed archive", () => ClassicSourceGroundTextures98.PrepareCdp(new MemoryStream(raw[..^1])), "extent");
        Refused("numbered TZARC member", () => ClassicSourceGroundTextures98.PrepareFolder([
            ("197.tzarc_3", () => new MemoryStream([2, 4, 6]))]), "Unsupported Classic member name");
        Refused("case-colliding members", () => ClassicSourceGroundTextures98.PrepareFolder([
            ("a.png", () => new MemoryStream([2, 4, 6])), ("A.PNG", () => new MemoryStream([2, 4, 6]))]), "repeated");

        Refused("file and directory collision", () => ClassicSourceGroundTextures98.PrepareFolder([
            ("render.png", () => new MemoryStream([2, 4, 6])),
            ("render.png/mask.png", () => new MemoryStream([1, 3, 5]))]), "used as a folder");
        using (var canceled = new CancellationTokenSource())
        {
            canceled.Cancel();
            try
            {
                ClassicSourceGroundTextures98.PrepareCdp(new MemoryStream(raw), canceled.Token);
                throw new InvalidOperationException("Canceled archive preparation read its input.");
            }
            catch (OperationCanceledException)
            {
                Check("archive preparation observes cancellation", true);
            }
        }

        string dll = typeof(AssetLoader).Assembly.Location;
        File.WriteAllText(Path.Combine(evidence, "result.json"), JsonSerializer.Serialize(new
        {
            passed = true, dll, dllSha256 = Hash(File.ReadAllBytes(dll)), checks, textures,
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"{checks.Count} Classic ground texture checks passed.");
        return 0;

        void Compare(string label, ClassicSourceGroundTextures98.Package pack, string oracle, string rgbaPath, JsonElement row)
        {
            string original = Original(row), converted = Converted(row);
            using var nativeManifest = JsonDocument.Parse(Read(pack, "package.json"));
            using var oracleManifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(oracle, "package.json")));
            var native = nativeManifest.RootElement.GetProperty("assets").EnumerateArray().Single(candidate => Key(candidate) == Key(row));
            Check(label + " matches the host registration and dependency keys", EqualJson(native, row));
            var hostMembers = oracleManifest.RootElement.GetProperty("members").EnumerateObject()
                .Where(member => member.Name.StartsWith(original + "/", StringComparison.Ordinal)).ToArray();
            var nativeMembers = nativeManifest.RootElement.GetProperty("members");
            Check(label + " preserves the host's entire original member set and bytes", hostMembers.Length > 0 &&
                pack.Names.Count(name => name.StartsWith(original + "/", StringComparison.Ordinal)) == hostMembers.Length &&
                hostMembers.All(member => EqualJson(member.Value, nativeMembers.GetProperty(member.Name)) &&
                    Read(pack, member.Name).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(oracle, member.Name)))));

            string description = converted + "/asset.json";
            var nativeAsset = JsonNode.Parse(Read(pack, description))!;
            var hostAsset = JsonNode.Parse(File.ReadAllBytes(Path.Combine(oracle, description)))!;
            string nativeTexture = DetachTexture(nativeAsset), hostTexture = DetachTexture(hostAsset);
            Check(label + " matches the host's material, extent and source metadata", JsonNode.DeepEquals(nativeAsset, hostAsset));
            byte[] png = Read(pack, nativeTexture);
            var image = ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha);
            using var reference = JsonDocument.Parse(File.ReadAllBytes(rgbaPath));
            var pixels = reference.RootElement.GetProperty(converted);
            int[] dimensions = pixels.GetProperty("dimensions").EnumerateArray().Select(item => item.GetInt32()).ToArray();
            string rgba = Hash(image.Data);
            Check(label + " matches decoded host RGBA and hashes its own valid PNG", dimensions.SequenceEqual(new[] { image.Width, image.Height }) &&
                rgba == pixels.GetProperty("rgbaSha256").GetString() && Path.GetFileNameWithoutExtension(nativeTexture) == Hash(png));
            textures.Add(new { source = label, dimensions, rgbaSha256 = rgba,
                nativePng = nativeTexture, pythonPng = hostTexture, pngBytesEqual = png.AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(oracle, hostTexture))) });
        }

        void Installed(string label, string state, JsonElement row)
        {
            string local = Path.Combine(state, "local");
            string folder = Path.Combine(local, Converted(row));
            Check(label + " publishes through the ordinary portable receiver", Pending(state) == 0 &&
                File.Exists(Path.Combine(folder, "asset.json")) && Directory.Exists(Path.Combine(local, Original(row))));
            var owner = typeof(AssetLoader).Assembly.GetType("TrainzLab.Assets.LocalKuidAddons98", throwOnError: true)!;
            object loaded = Activator.CreateInstance(owner, nonPublic: true)!;
            var materials = new List<MaterialData>();
            var images = new Dictionary<string, TextureImage>();
            var ground = new GroundData { Palette = ["authored-fixture-baseline"], PaletteMaterials = [0], Indices = [], Layers = [] };
            typeof(AssetLoader).GetMethod("LoadLocalAddon98", Hidden)!.Invoke(null,
                [local, folder, Key(row), materials, new List<MeshData>(), images, new Dictionary<string, SplineAssetInfo>(), ground, loaded, false]);
            var registrations = (IDictionary)owner.GetField("Ground", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(loaded)!;
            Check(label + " cold binds the exact ground palette KUID and decoded texture", registrations.Contains(Key(row)) &&
                materials.Count == 1 && materials[0].Texture is { } reference && images.ContainsKey(reference));
        }

        string State(string tag)
        {
            string state = Path.Combine(evidence, tag, "UserData");
            if (Directory.Exists(state)) throw new InvalidOperationException("Use a fresh output path: " + state);
            return state;
        }

        void Check(string name, bool condition)
        {
            if (!condition) throw new InvalidOperationException(name);
            checks.Add(name);
        }

        void Refused(string name, Action read, string reason)
        {
            try { read(); }
            catch (InvalidDataException error)
            {
                Check(name + " was refused with the exact failure class", error.Message.Contains(reason, StringComparison.OrdinalIgnoreCase));
                return;
            }
            throw new InvalidOperationException(name + " did not refuse malformed or unsupported input.");
        }
    }

    private static IEnumerable<(string, Func<Stream>)> Enumerate(string folder) =>
        Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(path => (Path.GetRelativePath(folder, path).Replace('\\', '/'), (Func<Stream>)(() => File.OpenRead(path))));

    private static JsonElement[] AssetRows(string directory)
    {
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "package.json")));
        return manifest.RootElement.GetProperty("assets").EnumerateArray().Select(row => row.Clone()).ToArray();
    }

    private static byte[] Read(ClassicSourceGroundTextures98.Package package, string name)
    {
        using var member = package.OpenMember(name) ?? throw new InvalidDataException("Missing native package member " + name);
        using var output = new MemoryStream();
        member.CopyTo(output);
        return output.ToArray();
    }

    private static string DetachTexture(JsonNode asset)
    {
        var material = (JsonObject)asset["materials"]![0]!;
        string name = material["texture"]!.GetValue<string>()["addons/".Length..];
        material.Remove("texture");
        return name;
    }

    private static string[] LocalFiles(string root) => Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
        .Order(StringComparer.Ordinal).Select(path => Path.GetRelativePath(root, path) + "=" + Hash(File.ReadAllBytes(path))).ToArray();

    private sealed class DocumentStream(byte[] bytes) : MemoryStream(bytes, writable: false)
    {
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, 113));
    }

    private static string Original(JsonElement row) => row.GetProperty("folder").GetString()!;
    private static string Converted(JsonElement row) => row.GetProperty("converted").GetString()!;
    private static bool EqualJson(JsonElement left, JsonElement right) =>
        JsonNode.DeepEquals(JsonNode.Parse(left.GetRawText()), JsonNode.Parse(right.GetRawText()));
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static SurveyorNativeKuid Key(JsonElement row) => new(row.GetProperty("content").GetUInt32(),
        (unchecked((uint)row.GetProperty("user").GetInt32()) & 0x1ffffff) | (row.GetProperty("version").GetUInt32() << 25));
    private static string Inbox(string state) => Path.Combine(state, "editing", "kuid-inbox");
    private static int Pending(string state) => Directory.EnumerateFiles(Inbox(state), "*.tlkuid").Count();
}
