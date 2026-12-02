using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private sealed record AndroidKuidRemoval98(string Kuid, string RowSha256);

    // The Android Activity calls this once before creating a fresh game host. Route loads on
    // that host only read the published index, even if the document picker has queued more work.
    public static void ApplyAndroidLocalContentAtStartup98(string assets, string state)
        => ApplyLocalContentAtStartup98(assets, state, windowsDrops: false);

    internal static void ApplyDesktopLocalContentAtStartup98(string assets, string? state)
        => ApplyLocalContentAtStartup98(assets, UserSessionSourceCoordinator93.StateRoot(state), windowsDrops: true);

    internal static void PrepareDesktopLocalContentInputs98(string stock, string state)
    {
        try { PartitionedNativeProfileImports98.QueueWindowsDropInputs(state, stock); }
        catch (Exception error) when (LocalAddonDataError98(error))
        { DebugLog.Add(DebugSeverity.Warning, "local-content-startup", error.Message); }
    }

    internal static void ApplyDesktopPublishedLocalContentAtStartup98(string assets, string state)
        => ApplyLocalContentAtStartup98(assets, state, windowsDrops: false);

    private static void ApplyLocalContentAtStartup98(string assets, string state, bool windowsDrops)
    {
        var result = new LocalKuidAddons98();
        try
        {
            string userData = PlayerDataLayout98.UserData(state);
            string removals = AndroidRemovalsDirectory98(userData);
            if (!Directory.Exists(Path.Combine(userData, "editing", "kuid-inbox")) && !Directory.Exists(removals)) return;
            if (windowsDrops)
                PartitionedNativeProfileImports98.QueueWindowsDropInputs(state);
            string legacy = Path.Combine(PlayerDataLayout98.LocalAddons(state), "index.json");
            string index = PlayerDataLayout98.LocalIndex(state);
            AdmitLocalKuidInbox98(assets, userData, legacy, index, result, new(StringComparer.Ordinal), null, startup: true);
            if (Directory.Exists(removals))
                ApplyAndroidLocalRemovals98(assets, state, userData, removals, legacy, index, result);
        }
        catch (Exception error) when (LocalAddonDataError98(error))
        {
            AddPackageFailure98(result, "local-content-startup", error);
        }
        foreach (var failure in result.Failures)
            DebugLog.Add(DebugSeverity.Error, failure.Source, failure.Detail);
    }

    internal static string QueueAndroidLocalRemoval98(string? state, string kuid)
        => QueueAndroidLocalRemovalCore98(null, state, kuid);

    internal static string QueueAndroidLocalRemovalFromAssets98(string assets, string? state, string kuid)
        => QueueAndroidLocalRemovalCore98(assets, state, kuid);

    private static string QueueAndroidLocalRemovalCore98(string? assets, string? state, string kuid)
    {
        try
        {
            var key = PortableKey98(kuid);
            lock (KuidInboxGate98)
            {
                string userData = PlayerDataLayout98.UserData(state);
                string legacy = Path.Combine(PlayerDataLayout98.LocalAddons(state), "index.json");
                string indexPath = PlayerDataLayout98.LocalIndex(state);
                var index = ReadPortableIndex98(indexPath);
                var row = AndroidRemovalTarget98(state, index, legacy, key,
                    assets is null ? null : new(() => AndroidRemovalStock98(assets, userData)));
                if (row is null) return "This asset is outside the portable removal store.";
                string pending = AndroidRemovalsDirectory98(userData);
                UserSessionRegistry93.NoLinks(pending);
                Directory.CreateDirectory(pending);
                string destination = Path.Combine(pending,
                    FormattableString.Invariant($"{key.User}-{key.Content}-{key.Version}.json"));
                UserSessionRegistry93.NoLinks(destination);
                WriteAndroidLocalIndexMember98(pending, destination,
                    JsonSerializer.Serialize(new AndroidKuidRemoval98(key.ToString(), AndroidKuidRowHash98(row))));
                return "Removal queued. Restart TrainzLab to apply it.";
            }
        }
        catch (Exception error) when (LocalAddonDataError98(error))
        {
            DebugLog.Add(DebugSeverity.Warning, "local-content-removal", error.Message);
            return "Could not queue removal. " + error.Message;
        }
    }

    private static void ApplyAndroidLocalRemovals98(string assets, string state, string userData, string pending, string legacy,
        string indexPath, LocalKuidAddons98 result)
    {
        lock (KuidInboxGate98)
        {
            UserSessionRegistry93.NoLinks(pending);
            string local = Path.Combine(userData, "local");
            UserSessionRegistry93.NoLinks(local);
            Directory.CreateDirectory(local);
            string lockPath = Path.Combine(local, "import.lock");
            UserSessionRegistry93.NoLinks(lockPath);
            using var importLock = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            var stock = new Lazy<HashSet<SurveyorNativeKuid>>(() => AndroidRemovalStock98(assets, userData));
            foreach (string marker in Directory.EnumerateFiles(pending, "*.json").Order(StringComparer.Ordinal))
            {
                try
                {
                    var request = JsonSerializer.Deserialize<AndroidKuidRemoval98>(PreparedLocalVehicleStore98.Read(marker, 1024))
                        ?? throw new InvalidDataException("The local content removal request is empty.");
                    var key = PortableKey98(request.Kuid);
                    var index = ReadPortableIndex98(indexPath);
                    var row = AndroidRemovalTarget98(state, index, legacy, key, stock);
                    // A previous startup can have published this index before consuming its request.
                    if (row is not null)
                    {
                        if (AndroidKuidRowHash98(row) != request.RowSha256)
                            throw new InvalidDataException($"{key} changed since its removal was requested.");
                        index["assets"]!.AsArray().Remove(row);
                        string updated = index.ToJsonString();
                        // The normal index recovery must not resurrect a removed registration.
                        WriteAndroidLocalIndexMember98(pending, Path.Combine(userData, "assets-index.bku"), updated);
                        WriteAndroidLocalIndexMember98(pending, indexPath, updated);
                    }
                    File.Delete(marker);
                }
                catch (Exception error) when (LocalAddonDataError98(error))
                {
                    AddPackageFailure98(result, Path.GetFileName(marker), error);
                    if (error is InvalidDataException) File.Delete(marker);
                }
            }
        }
    }

    private static HashSet<SurveyorNativeKuid> AndroidRemovalStock98(string assets, string userData)
    {
        var known = PortableBuiltIns98(assets);
        known.UnionWith(PortablePreparedVehicleKeys98(userData));
        return known;
    }

    private static JsonObject? AndroidRemovalTarget98(string? state, JsonObject index, string legacy,
        SurveyorNativeKuid key, Lazy<HashSet<SurveyorNativeKuid>>? stock)
    {
        var current = CheckedRows(index);
        var row = current.SingleOrDefault(item => IndexedKuid98(item) == key);
        if (row is null) return null;
        var old = ReadPortableIndex98(legacy);
        if (PortableIndexKeys98(old).Contains(key))
            throw new InvalidDataException($"{key} also belongs to the legacy add-on store.");
        var retained = current.Concat(CheckedRows(old)).Where(item => !ReferenceEquals(item, row)).ToArray();
        bool SameFamily(SurveyorNativeKuid other) => other.User == key.User && other.Content == key.Content;
        bool? baseStillAvailable = null;
        bool RemovalLosesReference98(SurveyorNativeKuid requested)
        {
            if (requested.Version != 0) return requested == key;
            if (!SameFamily(requested)) return false;
            baseStillAvailable ??= retained.Any(item => SameFamily(IndexedKuid98(item))) ||
                stock?.Value.Any(candidate => candidate != key && SameFamily(candidate)) == true;
            return baseStillAvailable == false;
        }

        foreach (var dependent in retained)
        {
            var dependencies = dependent["dependencies"] as JsonArray
                ?? throw new InvalidDataException("Could not verify the dependencies in the installed asset index.");
            foreach (var reference in dependencies)
            {
                var requested = PortableKey98(reference?.GetValue<string>());
                if (RemovalLosesReference98(requested))
                    throw new InvalidDataException($"Installed asset {IndexedKuid98(dependent)} requires {requested}; removing {key} leaves no match.");
            }
        }
        string kind = row["kind"]?.GetValue<string>() ?? "";
        if (kind is not ("scenery" or "track" or "trackside" or "groundtexture" or "consist" or "traincar" or "fixedtrack"))
            throw new InvalidDataException("This asset kind does not use the portable add-on store.");
        if (kind == "traincar" && !IndexedPortableTraincars98(index).Contains(key))
            throw new InvalidDataException("This traincar does not use the portable add-on store.");
        CheckAndroidRetainedWorlds98(state, key, kind, RemovalLosesReference98);
        return row;

        static IEnumerable<JsonObject> CheckedRows(JsonObject packageIndex) => packageIndex["assets"]!.AsArray()
            .Select(item => item as JsonObject ?? throw new InvalidDataException("Invalid asset index row."));
    }

    private static SurveyorNativeKuid IndexedKuid98(JsonObject row)
    {
        if (row["user"] is not JsonValue user || !user.TryGetValue<int>(out int author) ||
            row["content"] is not JsonValue content || !content.TryGetValue<uint>(out uint id) ||
            row["version"] is not JsonValue version || !version.TryGetValue<uint>(out uint revision))
            throw new InvalidDataException("Invalid asset-index identity.");
        return PortableKey98(author, id, revision);
    }

    private static void CheckAndroidRetainedWorlds98(string? state, SurveyorNativeKuid key, string kind,
        Func<SurveyorNativeKuid, bool> losesDeclaredReference)
    {
        string sessionStore = PlayerDataLayout98.UserSessions(state);
        string owner = Path.TrimEndingDirectorySeparator(Path.GetFullPath(PlayerDataLayout98.UserData(state)));
        string[] roots = [PlayerDataLayout98.LocalRoutes(state), Path.Combine(sessionStore, "user-sessions"),
            Path.Combine(sessionStore, "deleted-user-sessions"), PlayerDataLayout98.LegacyNativeBundles(state),
            PlayerDataLayout98.RouteInbox(state), Path.Combine(PlayerDataLayout98.Editing(state), "autosaves"),
            PlayerDataLayout98.UnmigratedAutosaves(state) ?? Path.Combine(PlayerDataLayout98.Editing(state), "autosaves")];
        var visited = new HashSet<string>(StringComparer.Ordinal);
        foreach (string root in roots.Distinct(StringComparer.Ordinal))
            Inspect(root);

        void Inspect(string root)
        {
            var folders = new Stack<string>();
            folders.Push(root);
            while (folders.TryPop(out string? folder))
            {
                UserSessionRegistry93.NoLinks(folder);
                if (!visited.Add(Path.GetFullPath(folder)) || !Directory.Exists(folder)) continue;
                foreach (string entry in Directory.EnumerateFileSystemEntries(folder))
                {
                    UserSessionRegistry93.NoLinks(entry);
                    if (Directory.Exists(entry)) folders.Push(entry);
                    else CheckMember(entry, folders);
                }
            }
        }

        void CheckMember(string member, Stack<string> folders)
        {
            string name = Path.GetFileName(member);
            bool used;
            try
            {
                if (name == "editor-context.json")
                {
                    using var context = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(member, 1024 * 1024));
                    if (!context.RootElement.TryGetProperty("Path", out var field) || field.GetString() is not { Length: > 0 } original)
                        throw new InvalidDataException("Missing registered native route envelope path.");
                    string envelope = Path.GetFullPath(PlayerDataLayout98.Relocate(state, AppLinkPolicy95.FromOwnerRoot(original)));
                    string native = Path.Combine(envelope, "native");
                    if (!UserSessionRegistry93.Within(owner, envelope) || !Directory.Exists(native))
                        throw new InvalidDataException("The registered native route envelope is absent from app data.");
                    folders.Push(native);
                    return;
                }
                string extension = Path.GetExtension(member);
                used = name == "config.chump" ? ConfigUses(member) : (kind, extension) switch
                {
                    ("traincar", _) when name == "mapfile.trc" => TrainsUse(member, session: false),
                    ("traincar", _) when name == "profile.dat" => TrainsUse(member, session: true),
                    ("traincar", _) when name == Path.GetFileName(NativeVehiclePopulation93.LocalSessionMember98) =>
                        TrainsUse(member, session: true, localSession: true),
                    ("groundtexture", ".gnd") => GroundUses(member),
                    ("scenery" or "trackside" or "fixedtrack", ".obs") => ObjectsUse(member),
                    ("track", ".trk") => TrackUses(member),
                    _ => false
                };
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or
                InvalidDataException or NotSupportedException or JsonException or ArgumentException)
            {
                throw new InvalidDataException($"Could not verify {name} in {Path.GetFileName(Path.GetDirectoryName(member))}. {error.Message}", error);
            }
            if (used) throw new InvalidDataException($"Saved content {name} uses {key}.");
        }

        bool ConfigUses(string member)
        {
            var config = new SurveyorNativeConfig(PreparedLocalVehicleStore98.Read(member, 1024 * 1024));
            return ImportedContentInventory98.ConfigReferences(config, default).Keys.Any(losesDeclaredReference);
        }

        bool GroundUses(string member)
        {
            var ground = new SurveyorNativeGround(PreparedLocalVehicleStore98.Read(member, 128 * 1024 * 1024));
            return ground.Sections.Any(section => ground.PaletteAt(section.X, section.Y).Contains(key));
        }

        bool ObjectsUse(string member)
        {
            byte[] bytes = PreparedLocalVehicleStore98.Read(member, 128 * 1024 * 1024);
            var records = new SurveyorNativeRecords(bytes, 0, 9);
            if (records.EndOffset != bytes.Length) throw new InvalidDataException("Unsupported trailing OBS container.");
            return records.Records.Any(row => row.Asset == key);
        }

        bool TrainsUse(string member, bool session, bool localSession = false)
        {
            if (localSession && new FileInfo(member).Length == 0) return false;
            byte[] bytes = PreparedLocalVehicleStore98.Read(member, 128 * KuidMiB98);
            return new NativeTrainAuthoringBank93(bytes, session, absentProfile98: false, localSessionTrains98: localSession)
                .Read().Any(train => train.Vehicles.Any(vehicle => vehicle.Resource == key));
        }

        bool TrackUses(string member)
        {
            var track = new SurveyorNativeTrack(PreparedLocalVehicleStore98.Read(member, 128 * 1024 * 1024));
            return track.RawLinks.Concat(track.RawKnots).Any(row => row.Asset == key);
        }
    }

    private static string AndroidRemovalsDirectory98(string userData) => Path.Combine(userData, "editing", "kuid-removals");

    private static string AndroidKuidRowHash98(JsonObject row) => Convert.ToHexString(
        SHA256.HashData(Encoding.UTF8.GetBytes(row.ToJsonString())));

    private static void WriteAndroidLocalIndexMember98(string staging, string target, string contents)
    {
        UserSessionRegistry93.NoLinks(target);
        string temp = Path.Combine(staging, ".write-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(Encoding.UTF8.GetBytes(contents));
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, target, overwrite: true);
        }
        finally { File.Delete(temp); }
    }
}
