using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static class LocalKuidPackage98
{
    public const string Extension = ".tlkuid";
    public const long MaximumArchiveBytes = 256L * 1024 * 1024;
    internal const string PrepareClassicSource98 =
        "For supported prepared Classic content, use import_local_kuid98.py --package-folder on Windows, then select the resulting folder.";
}

public static partial class AssetLoader
{
    private const int KuidMiB98 = 1024 * 1024;
    private const string KuidStoreSchema98 = "trainzlab-local-addons/1";
    private static readonly object KuidInboxGate98 = new();

    private sealed record PortableKuid98(SurveyorNativeKuid Key, string Original, string Converted,
        string Kind, JsonObject IndexRow, SurveyorNativeKuid[] Dependencies);
    private sealed record PortableMember98(ZipArchiveEntry Entry, string Sha256);
    private sealed class PortableDependencyUnavailable98(string message) : IOException(message) { }

    private static void AdmitLocalKuidInbox98(string assets, string userData, string legacyIndex, string localIndex,
        LocalKuidAddons98 loaded, Dictionary<string, TextureImage> textures, GroundData? ground, bool startup = false)
    {
        string inbox = Path.Combine(userData, "editing", "kuid-inbox");
        if (!Directory.Exists(inbox)) return;

        lock (KuidInboxGate98)
        {
            try
            {
                UserSessionRegistry93.NoLinks(inbox);
                var packages = Directory.EnumerateFiles(inbox).Where(path =>
                    Path.GetExtension(path).Equals(LocalKuidPackage98.Extension, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(path => path, StringComparer.Ordinal).ToArray();
                if (packages.Length == 0) return;
                string local = Path.Combine(userData, "local");
                UserSessionRegistry93.NoLinks(local);
                Directory.CreateDirectory(local);
                string lockPath = Path.Combine(local, "import.lock");
                UserSessionRegistry93.NoLinks(lockPath);
                using var importLock = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                var builtIn = PortableBuiltIns98(assets);
                var bridgeRoadAlias = PortableBridgeRoadAlias98(assets, builtIn)?.Requested;
                var preparedVehicles = PortablePreparedVehicleKeys98(userData);
                while (packages.Length != 0)
                {
                    var deferred = new List<(string Path, PortableDependencyUnavailable98 Error)>();
                    bool admitted = false;
                    foreach (string package in packages)
                    {
                        try
                        {
                            AdmitLocalKuidPackage98(package, local, localIndex, legacyIndex, builtIn, textures, ground,
                                startup, assets, bridgeRoadAlias, preparedVehicles);
                            admitted = true;
                            // The inbox owns this staged copy. Leave the picker source alone.
                            File.Delete(package);
                        }
                        catch (PortableDependencyUnavailable98 error)
                        {
                            deferred.Add((package, error));
                        }
                        catch (Exception error) when (LocalAddonDataError98(error))
                        {
                            AddPackageFailure98(loaded, Path.GetFileName(package), error);
                        }
                    }

                    // Retry only missing dependencies after progress; a missing chain or cycle stays queued.
                    if (!admitted)
                    {
                        foreach (var (path, error) in deferred)
                            AddPackageFailure98(loaded, Path.GetFileName(path), error);
                        break;
                    }
                    packages = deferred.Select(item => item.Path).ToArray();
                }
            }
            catch (Exception error) when (LocalAddonDataError98(error))
            {
                AddPackageFailure98(loaded, "kuid-inbox", error);
            }
        }
    }

    private static void AddPackageFailure98(LocalKuidAddons98 loaded, string source, Exception error)
    {
        string message = $"Local KUID package {source}: {error.Message}";
        loaded.Failures.Add((source, message, error.ToString()));
        Console.Error.WriteLine(message);
    }

    internal static (SurveyorNativeKuid Requested, SurveyorNativeKuid Selected)? PortableBridgeRoadAlias98(
        string assets, HashSet<SurveyorNativeKuid> builtIn)
    {
        // mobile-1.ja config of -1:9100614 explicitly obsoletes -1:100614:127.
        // The typed original spline supplement exposes the old key to the stock bridge.
        var physical = PortableKey98(-1, 9100614, 127);
        if (!builtIn.Contains(physical) ||
            OriginalSplineSupplementDirectory98(Path.Combine(assets, "catalog")) is not { } directory)
            return null;

        string catalog = Path.Combine(directory, "spline_assets.json");
        string meshes = Path.Combine(directory, "meshes.bin");
        try
        {
            UserSessionRegistry93.NoLinks(catalog);
            UserSessionRegistry93.NoLinks(meshes);
            if (!File.Exists(catalog) || !File.Exists(meshes) || new FileInfo(catalog).Length > 2 * KuidMiB98)
                return null;
            using var document = JsonDocument.Parse(File.ReadAllBytes(catalog));
            if (document.RootElement.TryGetProperty("-1:100614", out var road) &&
                road.GetProperty("class").GetString() == "road" &&
                road.GetProperty("meshes").EnumerateArray().Any(mesh => mesh.GetProperty("file").GetString() == "road_bridge.im"))
                return (PortableKey98(-1, 100614, 127), physical);
        }
        catch (Exception error) when (LocalAddonDataError98(error) || error is InvalidOperationException)
        {
            // An unavailable catalogue leaves the authored dependency pending.
        }
        return null;
    }

    private static HashSet<SurveyorNativeKuid> PortablePreparedVehicleKeys98(string userData)
    {
        var keys = new HashSet<SurveyorNativeKuid>();
        try
        {
            foreach (string directory in PreparedLocalVehicleStore98.Directories(userData))
            {
                try
                {
                    using var vehicle = PreparedLocalVehicleStore98.Open(directory, out var key, out _);
                    string meshes = Path.Combine(directory, "meshes.bin");
                    UserSessionRegistry93.NoLinks(meshes);
                    if (File.Exists(meshes) && new FileInfo(meshes).Length is > 0 and <= 64 * KuidMiB98)
                        keys.Add(key);
                }
                catch (Exception error) when (PreparedLocalVehicleStore98.DataError(error)) { }
            }
        }
        catch (Exception error) when (PreparedLocalVehicleStore98.DataError(error)) { }
        return keys;
    }

    private static void AdmitLocalKuidPackage98(string package, string local, string localIndex, string legacyIndex,
        HashSet<SurveyorNativeKuid> builtIn, Dictionary<string, TextureImage> textures, GroundData? ground,
        bool startup, string assets, SurveyorNativeKuid? bridgeRoadAlias, HashSet<SurveyorNativeKuid> preparedVehicles)
    {
        UserSessionRegistry93.NoLinks(package);
        using var input = File.OpenRead(package);
        using var archive = OpenPortableKuidArchive98(input);
        var (rows, members) = ReadPortableKuidArchive98(archive);
        var index = ReadPortableIndex98(localIndex);
        var known = new HashSet<SurveyorNativeKuid>(builtIn);
        known.UnionWith(PortableIndexKeys98(index));
        if (File.Exists(legacyIndex)) known.UnionWith(PortableIndexKeys98(ReadPortableIndex98(legacyIndex)));

        var traincars = rows.Where(row => row.Kind == "traincar").ToDictionary(row => row.Original, StringComparer.Ordinal);
        var indexedTraincars = IndexedPortableTraincars98(index).ToHashSet();
        foreach (var row in traincars.Values)
            if (known.Concat(preparedVehicles).Any(key => SamePortableFamily98(key, row.Key) &&
                (key != row.Key || known.Contains(key) && !indexedTraincars.Contains(key))))
                throw new InvalidDataException($"The prepared traincar {row.Key} conflicts with an installed KUID.");
        var incoming = rows.Where(row => row.Kind != "traincar" && !known.Contains(row.Key)).ToArray();
        foreach (var row in incoming.Where(row => row.Kind != "stockdonor"))
            if (preparedVehicles.Concat(indexedTraincars).Any(key => SamePortableFamily98(key, row.Key)))
                throw new InvalidDataException($"The prepared asset {row.Key} conflicts with an installed traincar.");
        known.UnionWith(incoming.Select(row => row.Key));
        // Use base identities for dependency checks only; installation and duplicates remain exact.
        var available = new HashSet<SurveyorNativeKuid>(known);
        // Indexed traincars reserve their family, but only a verified vehicle is a dependency provider.
        available.ExceptWith(indexedTraincars);
        available.UnionWith(preparedVehicles);
        available.UnionWith(traincars.Values.Select(row => row.Key));
        available.UnionWith(available.ToArray().Select(key => new SurveyorNativeKuid(key.Content, key.PackedUser & 0x01ffffffu)));
        if (bridgeRoadAlias is { } obsolete) available.Add(obsolete);
        foreach (var row in incoming)
            foreach (var dependency in row.Dependencies)
                if (!available.Contains(dependency))
                    throw new PortableDependencyUnavailable98($"{row.Key} requires {dependency}. Import that dependency first or in the same package.");

        // Stage, hash and decode paths under the inbox before touching the local store.
        string scratch = Path.Combine(Path.GetDirectoryName(package)!, ".admit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try
        {
            long decodedTextures = 0;
            foreach (var (name, member) in members)
            {
                string destination = PortablePath98(scratch, name);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                using var source = member.Entry.Open();
                using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write))
                    if (ReadPortableMember98(source, output, member.Entry.Length) != member.Sha256)
                        throw new InvalidDataException($"Archive checksum differs for {name}.");
                if ((name.StartsWith("textures/", StringComparison.Ordinal) ||
                     traincars.TryGetValue(PortableMemberOwner98(name), out var traincar) &&
                     PortableTraincarTexture98(name, traincar.Original)) &&
                    (decodedTextures += CheckPortablePng98(destination)) > 128 * KuidMiB98)
                    throw new InvalidDataException("Prepared textures exceed 128 MiB decoded.");
            }

            if (rows is [{ Kind: "stockdonor" }])
            {
                PublishPortableStockDonor98(scratch, local, assets, rows[0]);
                return;
            }
            if (traincars.Count > 0 && startup) TrainPhysicsCatalog.Load(assets);
            if (rows is [{ Kind: "traincar" } single] && !indexedTraincars.Contains(single.Key))
            {
                PublishPortableTraincar98(scratch, local, assets, single);
                preparedVehicles.Add(single.Key);
                return;
            }

            var vehiclePaths = new List<string>();
            var registrations = incoming.Select(row => row.IndexRow).ToList();
            foreach (var row in traincars.Values)
            {
                CheckPortableTraincarFamily98(local, row);
                ValidatePortableTraincar98(scratch, assets, row);
                if (Directory.Exists(PortablePath98(local, row.Original)) && !indexedTraincars.Contains(row.Key))
                {
                    CheckPortableDestination98(scratch, local, row.Original);
                    continue;
                }

                // Vehicle folders under this subtree are invisible until their index rows commit.
                string relative = IndexedPortableTraincarFolder98(row.Key);
                string destination = PortablePath98(scratch, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                Directory.Move(PortablePath98(scratch, row.Original), destination);
                vehiclePaths.Add(relative);
                if (indexedTraincars.Contains(row.Key)) continue;
                row.IndexRow["folder"] = relative;
                row.IndexRow["converted"] = relative;
                registrations.Add(row.IndexRow);
            }

            var preview = new LocalKuidAddons98();
            var previewMaterials = new List<MaterialData>();
            var previewMeshes = new List<MeshData>();
            var previewTextures = new Dictionary<string, TextureImage>(StringComparer.Ordinal);
            var previewSplines = new Dictionary<string, SplineAssetInfo>(StringComparer.Ordinal);
            if (ground?.Palette.Count > 0 && textures.TryGetValue(ground.Palette[0], out var first))
                previewTextures.Add(ground.Palette[0], first);
            var carzLibraries = new Dictionary<SurveyorNativeKuid, ClassicSourceGroundTextures98.ClassicCarzAssetBinding98.Library>();
            foreach (var row in incoming)
            {
                string converted = PortablePath98(scratch, row.Converted);
                if (row.Kind == ClassicSourceGroundTextures98.CarzPortable98.Kind)
                {
                    var carz = ClassicSourceGroundTextures98.CarzPortable98.ReadInstalled(
                        PortablePath98(scratch, row.Original), converted, row.Key,
                        row.IndexRow["name"]!.GetValue<string>(), row.Dependencies);
                    if (!carzLibraries.TryGetValue(carz.Provider, out var library))
                    {
                        var selected = incoming.SingleOrDefault(item => item.Key == carz.Provider &&
                            item.Kind == ClassicSourceGroundTextures98.ModelLibrary98.Kind);
                        var published = index["assets"]!.AsArray().OfType<JsonObject>().SingleOrDefault(item =>
                            item["kind"]?.GetValue<string>() == ClassicSourceGroundTextures98.ModelLibrary98.Kind &&
                            PortableKey98(item["user"]!.GetValue<int>(), item["content"]!.GetValue<uint>(),
                                item["version"]!.GetValue<uint>()) == carz.Provider);
                        Dictionary<string, byte[]> original;
                        if (published is not null)
                            original = ReadClassicLibraryMembers98(local, carz.Provider, published["name"]!.GetValue<string>(),
                                published["dependencies"]!.AsArray().Select(value => value!.GetValue<string>()), CancellationToken.None);
                        else if (selected is not null)
                            original = ReadClassicLibraryMembers98(scratch, selected.Key, selected.IndexRow["name"]!.GetValue<string>(),
                                selected.Dependencies.Select(reference => reference.ToString()), CancellationToken.None);
                        else throw new PortableDependencyUnavailable98($"{row.Key} requires exact Carz library {carz.Provider}.");
                        library = new(original, carz.Provider);
                        carzLibraries.Add(carz.Provider, library);
                    }
                    _ = ClassicSourceGroundTextures98.CarzPortable98.BindInstalled(carz, library);
                    continue;
                }
                if (row.Kind == "consist")
                {
                    ReadLocalConsist98(PortablePath98(scratch, row.Original), converted, row.Key,
                        row.IndexRow["name"]!.GetValue<string>(), row.Dependencies);
                    continue;
                }
                if (row.Kind == ClassicSourceGroundTextures98.HtmlAsset.Kind)
                {
                    _ = ClassicSourceGroundTextures98.HtmlAsset.ReadInstalled(PortablePath98(scratch, row.Original),
                        converted, row.Key, row.IndexRow["name"]!.GetValue<string>(), row.Dependencies.Select(key => key.ToString()));
                    continue;
                }
                if (row.Kind == ClassicSourceGroundTextures98.ModelLibrary98.Kind)
                {
                    _ = ClassicSourceGroundTextures98.ModelLibrary98.InstalledMembers(PortablePath98(scratch, row.Original),
                        converted, row.Key, row.IndexRow["name"]!.GetValue<string>(), row.Dependencies.Select(key => key.ToString()));
                    continue;
                }
                if (row.Kind == ClassicSourceGroundTextures98.DriverMesh.Kind)
                {
                    _ = ClassicSourceGroundTextures98.DriverMesh.ReadInstalled(PortablePath98(scratch, row.Original),
                        converted, row.Key, row.IndexRow["name"]!.GetValue<string>(), row.Dependencies.Select(key => key.ToString()));
                    continue;
                }
                if (row.Kind == ClassicSourceGroundTextures98.DriverCharacter.Kind)
                {
                    _ = CheckPortablePng98(Path.Combine(converted, ClassicSourceGroundTextures98.DriverCharacter.PortraitMember));
                    _ = ClassicSourceGroundTextures98.DriverCharacter.ReadInstalled(PortablePath98(scratch, row.Original),
                        converted, row.Key, row.IndexRow["name"]!.GetValue<string>(), row.Dependencies.Select(key => key.ToString()));
                    continue;
                }
                var payload = Path.Combine(converted, "asset.json");
                using (var description = JsonDocument.Parse(File.ReadAllBytes(payload)))
                    if (description.RootElement.GetProperty("kind").GetString() != row.Kind)
                        throw new InvalidDataException($"Converted kind differs for {row.Key}.");
                LoadLocalAddonCore98(scratch, converted, row.Key, previewMaterials, previewMeshes, previewTextures,
                    previewSplines, ground, preview, startup, assets, packagePreview: true);
            }
            if (registrations.Count == 0 && vehiclePaths.Count == 0) return;

            // Validate every destination before the first move. Any orphan from an interrupted publication
            // is reused only if every path and byte agrees with this exact package.
            // The preview verifies the normalized keys for diffuse, finish, lamp and normal images.
            var textureMembers = previewTextures.Keys.Where(texture => LocalSceneryTexturePath98(texture, out _))
                .Select(texture => texture["addons/".Length..])
                .Where(members.ContainsKey).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
            var paths = incoming.SelectMany(row => new[] { row.Original, row.Converted })
                .Concat(textureMembers).Concat(vehiclePaths).ToArray();
            foreach (string name in paths) CheckPortableDestination98(scratch, local, name);
            foreach (string name in paths) PublishPortableMember98(scratch, local, name);
            preparedVehicles.UnionWith(traincars.Values.Where(row => indexedTraincars.Contains(row.Key)).Select(row => row.Key));
            if (registrations.Count == 0) return;

            var indexRows = index["assets"]!.AsArray();
            foreach (var row in registrations) indexRows.Add(row);
            string nextIndex = Path.Combine(scratch, "assets-index.json");
            File.WriteAllText(nextIndex, index.ToJsonString());
            if (File.Exists(localIndex))
            {
                string backup = Path.Combine(Path.GetDirectoryName(localIndex)!, "assets-index.bku");
                UserSessionRegistry93.NoLinks(backup);
                string nextBackup = Path.Combine(scratch, "assets-index.bku");
                File.Copy(localIndex, nextBackup);
                File.Move(nextBackup, backup, overwrite: true);
            }
            File.Move(nextIndex, localIndex, overwrite: true);
            preparedVehicles.UnionWith(traincars.Values.Select(row => row.Key));
        }
        finally
        {
            Directory.Delete(scratch, recursive: true);
        }
    }

    // The picker calls this on its private copy after checking route and profile ZIPs.
    // Admission at startup still verifies the original member bytes and local dependencies.
    public static void ValidatePreparedLocalKuidDocument98(string package, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        UserSessionRegistry93.NoLinks(package);
        using var input = File.OpenRead(package);
        using var archive = OpenPortableKuidArchive98(input);
        try
        {
            _ = ReadPortableKuidArchive98(archive, cancellation);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new InvalidDataException("Invalid prepared asset package manifest.", error);
        }
        cancellation.ThrowIfCancellationRequested();
    }

    private static ZipArchive OpenPortableKuidArchive98(FileStream input)
    {
        if (input.Length > LocalKuidPackage98.MaximumArchiveBytes)
            throw new InvalidDataException("Archive exceeds 256 MiB.");
        try { return new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true); }
        catch (InvalidDataException error)
        {
            throw new InvalidDataException("The document is not a prepared asset ZIP. " +
                LocalKuidPackage98.PrepareClassicSource98, error);
        }
    }

    private static (PortableKuid98[] Rows, Dictionary<string, PortableMember98> Members) ReadPortableKuidArchive98(
        ZipArchive archive, CancellationToken cancellation = default)
    {
        if (archive.Entries.Count > 8193) throw new InvalidDataException("Archive has too many members.");
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
            if (!PortableMemberPath98(entry.FullName) || !entries.TryAdd(entry.FullName, entry))
                throw new InvalidDataException("Invalid or duplicate archive member name.");
        if (!entries.Remove("package.json", out var manifest) || manifest.FullName != "package.json")
            throw new InvalidDataException("The asset archive is missing package.json. " + LocalKuidPackage98.PrepareClassicSource98);
        if (manifest.Length > 4 * KuidMiB98)
            throw new InvalidDataException("Package manifest exceeds 4 MiB.");

        using var manifestStream = manifest.Open();
        using var manifestBytes = new MemoryStream();
        ReadPortableMember98(manifestStream, manifestBytes, manifest.Length, cancellation);
        using var document = JsonDocument.Parse(manifestBytes.ToArray());
        var root = document.RootElement;
        if (root.GetProperty("schema").GetString() != "trainzlab-prepared-kuid/1")
            throw new InvalidDataException("Unsupported prepared package format.");
        var rows = ReadPortableKuids98(root.GetProperty("assets"));
        return (rows, ReadPortableMembers98(root.GetProperty("members"), entries, rows));
    }

    private static PortableKuid98[] ReadPortableKuids98(JsonElement rows)
    {
        if (rows.GetArrayLength() is < 1 or > 256) throw new InvalidDataException("Package KUID count is outside 1–256.");
        var result = new List<PortableKuid98>();
        var seen = new HashSet<SurveyorNativeKuid>();
        foreach (var row in rows.EnumerateArray())
        {
            var key = PortableKey98(row.GetProperty("user").GetInt32(), row.GetProperty("content").GetUInt32(),
                row.GetProperty("version").GetUInt32());
            if (!seen.Add(key)) throw new InvalidDataException($"Repeated package KUID {key}.");
            string kind = row.GetProperty("kind").GetString() ?? "";
            bool traincar = kind == "traincar", stockDonor = kind == "stockdonor";
            string leaf = FormattableString.Invariant($"{key.User}-{key.Content}-{key.Version}");
            string original = stockDonor ? "stock" : traincar ? "vehicles/" + leaf : PortableOriginalFolder98(key);
            string converted = traincar || stockDonor ? original : "converted/" + leaf;
            if (row.GetProperty("folder").GetString() != original || row.GetProperty("converted").GetString() != converted ||
                kind is not ("scenery" or "track" or "trackside" or "groundtexture" or "traincar" or "consist" or "stockdonor" or "fixedtrack" or "mocrossing" or "turntable" or
                    ClassicSourceGroundTextures98.HtmlAsset.Kind or ClassicSourceGroundTextures98.DriverCharacter.Kind or
                    ClassicSourceGroundTextures98.DriverMesh.Kind or ClassicSourceGroundTextures98.ModelLibrary98.Kind or
                    ClassicSourceGroundTextures98.CarzPortable98.Kind) ||
                stockDonor && rows.GetArrayLength() != 1)
                throw new InvalidDataException($"Invalid package paths or kind for {key}.");
            var references = row.GetProperty("dependencies");
            if (references.GetArrayLength() > 4096 || traincar && references.GetArrayLength() != 0)
                throw new InvalidDataException($"Invalid portable dependencies for {key}. Prepared traincars must include their source dependencies.");
            if (stockDonor && references.GetArrayLength() != 0)
                throw new InvalidDataException($"A portable stock donor uses its exact installed model KUID {key}.");
            var dependencies = references.EnumerateArray().Select(reference => PortableKey98(reference.GetString())).ToArray();
            string name = row.GetProperty("name").GetString() ?? key.ToString();
            var indexRow = new JsonObject
            {
                ["user"] = key.User, ["content"] = key.Content, ["version"] = key.Version,
                ["name"] = name, ["kind"] = kind, ["folder"] = original, ["converted"] = converted,
                ["dependencies"] = JsonNode.Parse(references.GetRawText())
            };
            result.Add(new(key, original, converted, kind, indexRow, dependencies));
        }
        foreach (var row in result.Where(row => row.Kind == "traincar"))
            if (result.Any(other => other.Key != row.Key && SamePortableFamily98(other.Key, row.Key)))
                throw new InvalidDataException($"Several package rows claim the traincar family {row.Key.User}:{row.Key.Content}.");
        return result.ToArray();
    }

    private static bool SamePortableFamily98(SurveyorNativeKuid left, SurveyorNativeKuid right) =>
        left.User == right.User && left.Content == right.Content;

    private static string PortableMemberOwner98(string name)
    {
        int slash = name.IndexOf('/');
        int folder = slash < 0 ? -1 : name.IndexOf('/', slash + 1);
        return folder >= 0 ? name[..folder] : "";
    }

    private static Dictionary<string, PortableMember98> ReadPortableMembers98(JsonElement rows,
        Dictionary<string, ZipArchiveEntry> entries, PortableKuid98[] assets)
    {
        var declared = ReadPortableMemberDeclarations98(rows, assets);
        if (declared.Count != entries.Count) throw new InvalidDataException("Archive contains undeclared members.");
        var result = new Dictionary<string, PortableMember98>(StringComparer.Ordinal);
        foreach (var (name, member) in declared)
        {
            if (!entries.TryGetValue(name, out var entry) || entry.FullName != name || entry.Length != member.Size)
                throw new InvalidDataException($"Invalid archive extent for {name}.");
            result.Add(name, new(entry, member.Sha256));
        }
        return result;
    }

    private static Dictionary<string, (long Size, string Sha256)> ReadPortableMemberDeclarations98(
        JsonElement rows, PortableKuid98[] assets)
    {
        var result = new Dictionary<string, (long, string)>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        bool stockDonor = assets is [{ Kind: "stockdonor" }];
        bool ordinary = assets.Any(asset => asset.Kind != "traincar");
        var owned = new Dictionary<string, PortableKuid98>(StringComparer.Ordinal);
        foreach (var asset in assets)
        {
            owned.Add(asset.Original, asset);
            if (asset.Converted != asset.Original) owned.Add(asset.Converted, asset);
        }
        foreach (var row in rows.EnumerateObject())
        {
            string name = row.Name;
            long size = row.Value.GetProperty("size").GetInt64();
            if (result.Count >= 8192 || !PortableMemberPath98(name) ||
                size is < 0 or > 64 * KuidMiB98 || (total += size) > 256 * KuidMiB98)
                throw new InvalidDataException($"Invalid package member extent or name for {name}.");
            string hash = row.Value.GetProperty("sha256").GetString() ?? "";
            if (hash.Length != 64 || hash.AsSpan().IndexOfAnyExcept("0123456789abcdef".AsSpan()) >= 0)
                throw new InvalidDataException($"Invalid archive checksum for {name}.");
            string folder = PortableMemberOwner98(name);
            bool allowed = false;
            if (stockDonor)
                allowed = PortableStockDonorMember98(name, hash, size);
            else if (owned.TryGetValue(folder, out var owner))
            {
                string member = name[(folder.Length + 1)..];
                allowed = owner.Kind == "traincar" ? PortableTraincarMember98(name, owner.Original, hash) :
                    folder == owner.Original || (owner.Kind == "consist" ? member == "consist.json" :
                        owner.Kind == ClassicSourceGroundTextures98.DriverCharacter.Kind
                            ? member is "asset.json" or ClassicSourceGroundTextures98.DriverCharacter.PortraitMember
                            : member == "asset.json" || owner.Kind is not (ClassicSourceGroundTextures98.DriverMesh.Kind or
                                ClassicSourceGroundTextures98.ModelLibrary98.Kind or ClassicSourceGroundTextures98.CarzPortable98.Kind) && member == "meshes.bin" ||
                                owner.Kind == "trackside" && member == "bump_tangents.bin" && size > 0 && size % 12 == 0);
            }
            else if (ordinary)
                allowed = LocalSceneryTexturePath98("addons/" + name, out _) &&
                    name.EndsWith("/" + hash + ".png", StringComparison.Ordinal);
            if (!allowed || !result.TryAdd(name, (size, hash)))
                throw new InvalidDataException($"Unexpected or repeated package member {name}.");
        }
        var exactNames = result.Keys.ToHashSet(StringComparer.Ordinal);
        if (stockDonor)
        {
            CheckPortableStockDonorMembers98(exactNames);
            return result;
        }
        foreach (var asset in assets)
        {
            if (asset.Kind == "traincar")
            {
                CheckPortableTraincarMembers98(exactNames, asset.Original);
                continue;
            }
            bool consist = asset.Kind == "consist";
            if (!exactNames.Contains(asset.Converted + (consist ? "/consist.json" : "/asset.json")) ||
                !consist && asset.Kind is not ("groundtexture" or ClassicSourceGroundTextures98.HtmlAsset.Kind or
                    ClassicSourceGroundTextures98.DriverCharacter.Kind or ClassicSourceGroundTextures98.DriverMesh.Kind or
                    ClassicSourceGroundTextures98.ModelLibrary98.Kind or ClassicSourceGroundTextures98.CarzPortable98.Kind) &&
                    !exactNames.Contains(asset.Converted + "/meshes.bin") ||
                asset.Kind == ClassicSourceGroundTextures98.DriverCharacter.Kind &&
                    !exactNames.Contains(asset.Converted + "/" + ClassicSourceGroundTextures98.DriverCharacter.PortraitMember) ||
                !result.Keys.Any(name => name.StartsWith(asset.Original + "/", StringComparison.Ordinal) &&
                    (name[(asset.Original.Length + 1)..].Equals("config.chump", StringComparison.OrdinalIgnoreCase) ||
                     name[(asset.Original.Length + 1)..].Equals("config.txt", StringComparison.OrdinalIgnoreCase))))
                throw new InvalidDataException($"Missing original config or converted payload for {asset.Key}.");
        }
        return result;
    }

    private static SurveyorNativeKuid PortableKey98(int user, uint content, uint version)
    {
        var key = new SurveyorNativeKuid(content, (unchecked((uint)user) & 0x1ffffffu) | (version << 25));
        if (user is < -16777216 or > 16777215 || version > 127 || key.IsNullResource97f11)
            throw new InvalidDataException("KUID is outside native bounds.");
        return key;
    }

    private static SurveyorNativeKuid PortableKey98(string? text)
    {
        string[]? parts = text?.Split(':');
        if (parts?.Length != 3 || !int.TryParse(parts[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int user) ||
            !uint.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out uint content) ||
            !uint.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out uint version))
            throw new InvalidDataException("Invalid dependency KUID.");
        return PortableKey98(user, content, version);
    }

    private static string PortableOriginalFolder98(SurveyorNativeKuid key)
    {
        uint identity = unchecked((uint)key.User) ^ key.Content;
        identity ^= identity >> 16;
        uint bucket = (identity ^ (identity >> 8)) & 0xff;
        return key.Version == 0 || key.User < 0 && key.Version == 127
            ? FormattableString.Invariant($"hash-{bucket:X2}/kuid {key.User} {key.Content}")
            : FormattableString.Invariant($"hash-{bucket:X2}/kuid2 {key.User} {key.Content} {key.Version}");
    }

    private static JsonObject ReadPortableIndex98(string path)
    {
        UserSessionRegistry93.NoLinks(path);
        if (!File.Exists(path)) return new JsonObject { ["schema"] = KuidStoreSchema98, ["assets"] = new JsonArray() };
        if (new FileInfo(path).Length > 16 * KuidMiB98) throw new InvalidDataException("Local asset index exceeds 16 MiB.");
        var index = JsonNode.Parse(File.ReadAllBytes(path))?.AsObject();
        return index?["schema"]?.GetValue<string>() == KuidStoreSchema98 && index["assets"] is JsonArray
            ? index : throw new InvalidDataException("Invalid local add-on index. Its contents were kept.");
    }

    private static IEnumerable<SurveyorNativeKuid> PortableIndexKeys98(JsonObject index)
    {
        foreach (var row in index["assets"]!.AsArray())
            if (row is JsonObject item && item["user"] is JsonValue user && user.TryGetValue<int>(out int author) &&
                item["content"] is JsonValue content && content.TryGetValue<uint>(out uint id) &&
                item["version"] is JsonValue version && version.TryGetValue<uint>(out uint revision))
                yield return PortableKey98(author, id, revision);
    }

    private static HashSet<SurveyorNativeKuid> PortableBuiltIns98(string assets)
    {
        if (Directory.GetParent(Path.TrimEndingDirectorySeparator(assets)) is
            { Name: "surveyor-contexts", Parent: { } installation })
            assets = installation.FullName;
        string path = Path.Combine(assets, "prebuilt", "assets-index.json");
        UserSessionRegistry93.NoLinks(path);
        if (new FileInfo(path).Length > 16 * KuidMiB98) throw new InvalidDataException("Installed KUID index exceeds 16 MiB.");
        using var index = JsonDocument.Parse(File.ReadAllBytes(path));
        if (index.RootElement.GetProperty("schema").GetString() != "trainzlab-prebuilt-kuid-index/1")
            throw new InvalidDataException("Unsupported installed KUID index.");
        var known = new HashSet<SurveyorNativeKuid>();
        foreach (var row in index.RootElement.GetProperty("assets").EnumerateArray())
            known.Add(PortableKey98(row[0].GetInt32(), row[1].GetUInt32(), row[2].GetUInt32()));
        return known;
    }

    private static bool PortableMemberPath98(string name)
    {
        if (name.Length is < 1 or > 450) return false;
        foreach (string part in name.Split('/'))
        {
            if (part.Length is < 1 or > 255 || part.EndsWith('.') || part.EndsWith(' ') ||
                part.Any(c => char.IsControl(c) || "\\:<>|?*\"".Contains(c)) ||
                part.EndsWith(".tzarc", StringComparison.OrdinalIgnoreCase)) return false;
            string stem = part.Split('.')[0].TrimEnd().ToUpperInvariant();
            if (stem is "CON" or "PRN" or "AUX" or "NUL" || stem.Length == 4 &&
                (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)) &&
                "123456789¹²³".Contains(stem[3])) return false;
        }
        return true;
    }

    private static string PortablePath98(string root, string relative) =>
        Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));

    private static string ReadPortableMember98(Stream source, Stream output, long expected,
        CancellationToken cancellation = default)
    {
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] bytes = new byte[64 * 1024];
        long remaining = expected;
        while (remaining > 0)
        {
            cancellation.ThrowIfCancellationRequested();
            int count = source.Read(bytes, 0, (int)Math.Min(remaining, bytes.Length));
            if (count == 0) throw new InvalidDataException("Truncated archive member.");
            output.Write(bytes, 0, count);
            digest.AppendData(bytes.AsSpan(0, count));
            remaining -= count;
        }
        if (source.ReadByte() != -1) throw new InvalidDataException("Archive member exceeded its declared extent.");
        return Convert.ToHexString(digest.GetHashAndReset()).ToLowerInvariant();
    }

    private static long CheckPortablePng98(string path)
    {
        using var stream = File.OpenRead(path);
        Span<byte> header = stackalloc byte[24];
        stream.ReadExactly(header);
        uint width = BinaryPrimitives.ReadUInt32BigEndian(header[16..20]);
        uint height = BinaryPrimitives.ReadUInt32BigEndian(header[20..24]);
        if (!header[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ||
            !header[12..16].SequenceEqual("IHDR"u8) ||
            width is < 1 or > 4096 || height is < 1 or > 4096)
            throw new InvalidDataException("Prepared PNG is outside the supported dimensions.");
        return (long)width * height * 4;
    }

    private static void CheckPortableDestination98(string stage, string local, string name)
    {
        string target = PortablePath98(local, name);
        UserSessionRegistry93.NoLinks(target);
        string source = PortablePath98(stage, name);
        if (File.Exists(target) && File.Exists(source) && EqualPortableFiles98(target, source)) return;
        if (Directory.Exists(target) && Directory.Exists(source))
        {
            var sourceMembers = Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(source, file)).ToHashSet(StringComparer.Ordinal);
            var targetMembers = new Stack<string>();
            targetMembers.Push(target);
            while (targetMembers.TryPop(out string? folder))
                foreach (string child in Directory.EnumerateFileSystemEntries(folder))
                {
                    UserSessionRegistry93.NoLinks(child);
                    if (Directory.Exists(child)) targetMembers.Push(child);
                    else if (!sourceMembers.Remove(Path.GetRelativePath(target, child)) ||
                             !EqualPortableFiles98(child, Path.Combine(source, Path.GetRelativePath(target, child))))
                        throw new InvalidDataException($"Existing local member differs for {name}.");
                }
            if (sourceMembers.Count == 0) return;
        }
        if (File.Exists(target) || Directory.Exists(target))
            throw new InvalidDataException($"Existing local path differs for {name}.");
    }

    private static bool EqualPortableFiles98(string a, string b)
    {
        using var left = File.OpenRead(a);
        using var right = File.OpenRead(b);
        return left.Length == right.Length && SHA256.HashData(left).AsSpan().SequenceEqual(SHA256.HashData(right));
    }

    private static void PublishPortableMember98(string stage, string local, string name)
    {
        string target = PortablePath98(local, name);
        if (File.Exists(target) || Directory.Exists(target)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        string source = PortablePath98(stage, name);
        if (Directory.Exists(source))
            global::TrainzLab.Engine.Surveyor.SaveIntegration.SurveyorSaveArtifactFileSystem.MoveNewDirectory98(source, target);
        else File.Move(source, target);
    }
}
