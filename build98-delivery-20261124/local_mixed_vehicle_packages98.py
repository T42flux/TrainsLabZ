"""Admit and register all prepared traincars and everyday assets in one portable package."""

edit('LocalKuidPackages98.cs', r'''        var traincar = rows is [{ Kind: "traincar" }] ? rows[0] : null;
        if (traincar is not null && known.Any(key => key.User == traincar.Key.User && key.Content == traincar.Key.Content))
            throw new InvalidDataException("The prepared traincar conflicts with an indexed installed KUID.");
        var incoming = rows.Where(row => !known.Contains(row.Key)).ToArray();''', r'''        var traincars = rows.Where(row => row.Kind == "traincar").ToDictionary(row => row.Original, StringComparer.Ordinal);
        var indexedTraincars = IndexedPortableTraincars98(index).ToHashSet();
        foreach (var row in traincars.Values)
            if (known.Concat(preparedVehicles).Any(key => SamePortableFamily98(key, row.Key) &&
                (key != row.Key || known.Contains(key) && !indexedTraincars.Contains(key))))
                throw new InvalidDataException($"The prepared traincar {row.Key} conflicts with an installed KUID.");
        var incoming = rows.Where(row => row.Kind != "traincar" && !known.Contains(row.Key)).ToArray();
        foreach (var row in incoming.Where(row => row.Kind != "stockdonor"))
            if (preparedVehicles.Concat(indexedTraincars).Any(key => SamePortableFamily98(key, row.Key)))
                throw new InvalidDataException($"The prepared asset {row.Key} conflicts with an installed traincar.");''')

edit('LocalKuidPackages98.cs', r'''        available.UnionWith(preparedVehicles);
        available.UnionWith(known.Concat(preparedVehicles).Select(key => new SurveyorNativeKuid(key.Content, key.PackedUser & 0x01ffffffu)));''', r'''        available.UnionWith(preparedVehicles);
        available.UnionWith(traincars.Values.Select(row => row.Key));
        available.UnionWith(available.ToArray().Select(key => new SurveyorNativeKuid(key.Content, key.PackedUser & 0x01ffffffu)));''')

edit('LocalKuidPackages98.cs', r'''                     traincar is not null && PortableTraincarTexture98(name, traincar.Original)) &&''', r'''                     traincars.TryGetValue(PortableMemberOwner98(name), out var traincar) &&
                     PortableTraincarTexture98(name, traincar.Original)) &&''')

edit('LocalKuidPackages98.cs', r'''            if (traincar is not null)
            {
                PublishPortableTraincar98(scratch, local, assets, traincar, startup);
                preparedVehicles.Add(traincar.Key);
                return;
            }

            var preview''', r'''            if (traincars.Count > 0 && startup) TrainPhysicsCatalog.Load(assets);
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

            var preview''')

edit('LocalKuidPackages98.cs', r'''            if (incoming.Length == 0) return;''', r'''            if (registrations.Count == 0 && vehiclePaths.Count == 0) return;''')

edit('LocalKuidPackages98.cs', r'''                .Concat(textureMembers).ToArray();
            foreach (string name in paths) CheckPortableDestination98(scratch, local, name);
            foreach (string name in paths) PublishPortableMember98(scratch, local, name);

            var indexRows = index["assets"]!.AsArray();
            foreach (var row in incoming) indexRows.Add(row.IndexRow);''', r'''                .Concat(textureMembers).Concat(vehiclePaths).ToArray();
            foreach (string name in paths) CheckPortableDestination98(scratch, local, name);
            foreach (string name in paths) PublishPortableMember98(scratch, local, name);
            preparedVehicles.UnionWith(traincars.Values.Where(row => indexedTraincars.Contains(row.Key)).Select(row => row.Key));
            if (registrations.Count == 0) return;

            var indexRows = index["assets"]!.AsArray();
            foreach (var row in registrations) indexRows.Add(row);''')

edit('LocalKuidPackages98.cs', r'''            File.Move(nextIndex, localIndex, overwrite: true);''', r'''            File.Move(nextIndex, localIndex, overwrite: true);
            preparedVehicles.UnionWith(traincars.Values.Select(row => row.Key));''')

edit('LocalKuidPackages98.cs', r'''                (traincar || stockDonor) && rows.GetArrayLength() != 1)''', r'''                stockDonor && rows.GetArrayLength() != 1)''')

edit('LocalKuidPackages98.cs', r'''        return result.ToArray();
    }

    private static Dictionary<string, PortableMember98> ReadPortableMembers98''', r'''        foreach (var row in result.Where(row => row.Kind == "traincar"))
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

    private static Dictionary<string, PortableMember98> ReadPortableMembers98''')

edit('LocalKuidPackages98.cs', r'''        var traincar = assets is [{ Kind: "traincar" }] ? assets[0] : null;
        bool stockDonor = assets is [{ Kind: "stockdonor" }];
        var owned = assets.SelectMany(row => new[] { row.Original, row.Converted }).ToHashSet(StringComparer.Ordinal);
        var consists = assets.Where(row => row.Kind == "consist").Select(row => row.Converted).ToHashSet(StringComparer.Ordinal);''', r'''        bool stockDonor = assets is [{ Kind: "stockdonor" }];
        bool ordinary = assets.Any(asset => asset.Kind != "traincar");
        var owned = new Dictionary<string, PortableKuid98>(StringComparer.Ordinal);
        foreach (var asset in assets)
        {
            owned.Add(asset.Original, asset);
            if (asset.Converted != asset.Original) owned.Add(asset.Converted, asset);
        }''')

edit('LocalKuidPackages98.cs', r'''            int slash = name.IndexOf('/');
            int folder = slash < 0 ? -1 : name.IndexOf('/', slash + 1);
            bool allowed;
            if (traincar is not null)
                allowed = PortableTraincarMember98(name, traincar.Original, hash);
            else if (stockDonor)
                allowed = PortableStockDonorMember98(name, hash, size);
            else
                allowed = name.StartsWith("textures/", StringComparison.Ordinal)
                    ? name == "textures/" + hash + ".png"
                    : folder >= 0 && owned.Contains(name[..folder]) &&
                        (!name.StartsWith("converted/", StringComparison.Ordinal) ||
                         (consists.Contains(name[..folder]) ? name[(folder + 1)..] == "consist.json" :
                            name[(folder + 1)..] is "asset.json" or "meshes.bin"));''', r'''            string folder = PortableMemberOwner98(name);
            bool allowed = false;
            if (stockDonor)
                allowed = PortableStockDonorMember98(name, hash, size);
            else if (owned.TryGetValue(folder, out var owner))
            {
                string member = name[(folder.Length + 1)..];
                allowed = owner.Kind == "traincar" ? PortableTraincarMember98(name, owner.Original, hash) :
                    folder == owner.Original || (owner.Kind == "consist" ? member == "consist.json" :
                        member is "asset.json" or "meshes.bin");
            }
            else if (ordinary)
                allowed = name == "textures/" + hash + ".png";''')

edit('LocalKuidPackages98.cs', r'''        if (traincar is not null)
        {
            CheckPortableTraincarMembers98(exactNames, traincar.Original);
            return result;
        }
        if (stockDonor)''', r'''        if (stockDonor)''')

edit('LocalKuidPackages98.cs', r'''        foreach (var asset in assets)
        {
            bool consist = asset.Kind == "consist";''', r'''        foreach (var asset in assets)
        {
            if (asset.Kind == "traincar")
            {
                CheckPortableTraincarMembers98(exactNames, asset.Original);
                continue;
            }
            bool consist = asset.Kind == "consist";''')

edit('PortablePreparedTraincar98.cs', r'''using TrainzLab.Engine;''', r'''using System.Text.Json.Nodes;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;''')

edit('PortablePreparedTraincar98.cs', r'''    private static void PublishPortableTraincar98(string scratch, string local, string assets, PortableKuid98 row, bool startup)
    {
        string store = Path.Combine(local, "vehicles");
        string directory = PortablePath98(scratch, row.Original);
        string leaf = Path.GetFileName(directory);''', r'''    private static void CheckPortableTraincarFamily98(string local, PortableKuid98 row)
    {
        string store = Path.Combine(local, "vehicles");
        string leaf = Path.GetFileName(row.Original);''')

edit('PortablePreparedTraincar98.cs', r'''        CheckPortableDestination98(scratch, local, row.Original);

        if (startup) TrainPhysicsCatalog.Load(assets);
        var vehicle = LoadPreparedVehicles98(null, assets, [], [], new(StringComparer.Ordinal),
            preparedDirectory: directory).Single();
        if (vehicle.Resource != row.Key)
            throw new InvalidDataException("Prepared traincar differs from its exact portable KUID.");

        // The directory itself registers the vehicle. One same-volume move publishes the complete car.
        PublishPortableMember98(scratch, local, row.Original);
    }''', r'''    }

    private static void PublishPortableTraincar98(string scratch, string local, string assets, PortableKuid98 row)
    {
        CheckPortableTraincarFamily98(local, row);
        CheckPortableDestination98(scratch, local, row.Original);
        ValidatePortableTraincar98(scratch, assets, row);
        PublishPortableMember98(scratch, local, row.Original);
    }

    private static void ValidatePortableTraincar98(string scratch, string assets, PortableKuid98 row)
    {
        var vehicle = LoadPreparedVehicles98(null, assets, [], [], new(StringComparer.Ordinal),
            preparedDirectory: PortablePath98(scratch, row.Original)).Single();
        if (vehicle.Resource != row.Key)
            throw new InvalidDataException("Prepared traincar differs from its exact portable KUID.");
    }

    internal static string IndexedPortableTraincarFolder98(SurveyorNativeKuid key) =>
        FormattableString.Invariant($"vehicles/{PreparedLocalVehicleStore98.PortableDirectory98}/{key.User}-{key.Content}-{key.Version}");

    private static IEnumerable<SurveyorNativeKuid> IndexedPortableTraincars98(JsonObject index)
    {
        foreach (var row in index["assets"]!.AsArray().OfType<JsonObject>())
        {
            if (row["kind"] is not JsonValue kind || !kind.TryGetValue<string>(out string? value) || value != "traincar") continue;
            var key = IndexedKuid98(row);
            string folder = IndexedPortableTraincarFolder98(key);
            if (row["folder"]?.GetValue<string>() != folder || row["converted"]?.GetValue<string>() != folder ||
                row["dependencies"] is not JsonArray { Count: 0 })
                throw new InvalidDataException($"Invalid indexed traincar paths or dependencies for {key}.");
            yield return key;
        }
    }

    internal static string[] IndexedPortableTraincarDirectories98(string state)
    {
        try
        {
            string local = Path.Combine(PlayerDataLayout98.UserData(state), "local");
            return IndexedPortableTraincars98(ReadPortableIndex98(PlayerDataLayout98.LocalIndex(state)))
                .Distinct().Select(key => PortablePath98(local, IndexedPortableTraincarFolder98(key))).ToArray();
        }
        catch (Exception error) when (LocalAddonDataError98(error))
        {
            Console.Error.WriteLine($"Prepared traincar index: {error.Message}");
            return [];
        }
    }''')

edit('PreparedLocalVehicles98.cs', r'''    private const string Store = "UserData/local/vehicles";''', r'''    private const string Store = "UserData/local/vehicles";
    internal const string PortableDirectory98 = ".portable";

    internal static bool IsIndexedPortableDirectory98(string directory) =>
        Path.GetFileName(Path.GetDirectoryName(directory)) == PortableDirectory98;''')

edit('PreparedLocalVehicles98.cs', r'''        foreach (string directory in Directory.EnumerateDirectories(root).Order(StringComparer.Ordinal))
            if (!Path.GetFileName(directory).StartsWith('.') && File.Exists(Path.Combine(directory, "vehicle.json")))
                yield return directory;''', r'''        var direct = Directory.EnumerateDirectories(root).Where(directory => !Path.GetFileName(directory).StartsWith('.'));
        foreach (string directory in direct.Concat(AssetLoader.IndexedPortableTraincarDirectories98(state)).Order(StringComparer.Ordinal))
            if (File.Exists(Path.Combine(directory, "vehicle.json")))
                yield return directory;''')

edit('PreparedLocalVehicles98.cs', r'''        NativeTrainStockSource93 source;
        bool authoredQueues = false;''', r'''        NativeTrainStockSource93 source;
        string owner = IsIndexedPortableDirectory98(directory) ? Store + "/" + PortableDirectory98 : Store;
        bool authoredQueues = false;''')

edit('PreparedLocalVehicles98.cs', r'''PreparedElectricNativeStock98.Create(directory, row, resource, Store)''', r'''PreparedElectricNativeStock98.Create(directory, row, resource, owner)''')

edit('PreparedLocalVehicles98.cs', r'''PreparedFreshNativeStock98.Create(directory, row, resource, Store)''', r'''PreparedFreshNativeStock98.Create(directory, row, resource, owner)''')

edit('PreparedLocalVehicles98.cs', r'''new NativeTrainStockSource93(Store + "/" + Path.GetFileName(directory) + "/donor.trc", false, bank)''', r'''new NativeTrainStockSource93(owner + "/" + Path.GetFileName(directory) + "/donor.trc", false, bank)''')

edit('LocalKuidAddons98.cs', r'''                    if (row.TryGetProperty("kind", out var kind) && kind.GetString() == "consist")''', r'''                    string? kind = row.TryGetProperty("kind", out var kindValue) ? kindValue.GetString() : null;
                    if (kind == "traincar") continue;
                    if (kind == "consist")''')

edit('AndroidLocalContentRestart98.cs', r'''using TrainzLab.Engine.Surveyor.Native;''', r'''using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;''')

edit('AndroidLocalContentRestart98.cs', r'''        if (kind is not ("scenery" or "track" or "trackside" or "groundtexture" or "consist"))
            throw new InvalidDataException("This asset kind does not use the portable add-on store.");
        CheckAndroidRetainedWorlds98''', r'''        if (kind is not ("scenery" or "track" or "trackside" or "groundtexture" or "consist" or "traincar"))
            throw new InvalidDataException("This asset kind does not use the portable add-on store.");
        if (kind == "traincar" && !IndexedPortableTraincars98(index).Contains(key))
            throw new InvalidDataException("This traincar does not use the portable add-on store.");
        CheckAndroidRetainedWorlds98''')

edit('AndroidLocalContentRestart98.cs', r'''                used = name == "config.chump" ? ConfigUses(member) : (kind, extension) switch
                {
                    ("groundtexture", ".gnd") => GroundUses(member),''', r'''                used = name == "config.chump" ? ConfigUses(member) : (kind, extension) switch
                {
                    ("traincar", _) when name == "mapfile.trc" => TrainsUse(member, session: false),
                    ("traincar", _) when name == "profile.dat" => TrainsUse(member, session: true),
                    ("traincar", _) when name == Path.GetFileName(NativeVehiclePopulation93.LocalSessionMember98) =>
                        TrainsUse(member, session: true, localSession: true),
                    ("groundtexture", ".gnd") => GroundUses(member),''')

edit('AndroidLocalContentRestart98.cs', r'''        bool TrackUses(string member)
        {''', r'''        bool TrainsUse(string member, bool session, bool localSession = false)
        {
            if (localSession && new FileInfo(member).Length == 0) return false;
            byte[] bytes = PreparedLocalVehicleStore98.Read(member, 128 * KuidMiB98);
            return new NativeTrainAuthoringBank93(bytes, session, absentProfile98: false, localSessionTrains98: localSession)
                .Read().Any(train => train.Vehicles.Any(vehicle => vehicle.Resource == key));
        }

        bool TrackUses(string member)
        {''')

edit('ImportedContentInventory98.cs', r'''    public string? RailyardManifestSha256 { get; init; }
    internal PreparedRuntimeScenes98.LibraryRoute?''', r'''    public string? RailyardManifestSha256 { get; init; }
    internal bool RemovablePreparedTraincar98 { get; init; }
    internal PreparedRuntimeScenes98.LibraryRoute?''')

edit('ImportedContentInventory98.cs', r'''        internal string? RailyardManifestSha256 { get; init; }
        internal PreparedRuntimeScenes98.LibraryRoute?''', r'''        internal string? RailyardManifestSha256 { get; init; }
        internal bool RemovablePreparedTraincar98 { get; init; }
        internal PreparedRuntimeScenes98.LibraryRoute?''')

edit('ImportedContentInventory98.cs', r'''        foreach (string directory in Directories(Path.Combine(local, "vehicles")))
            if (File.Exists(Path.Combine(directory, "vehicle.json"))) TryRead(() => AddVehicle(directory, items));''', r'''        TryRead(() =>
        {
            foreach (string directory in PreparedLocalVehicleStore98.Directories(userData))
                TryRead(() => AddVehicle(directory, items));
        });''')

edit('ImportedContentInventory98.cs', r'''                Description = item.Description, RailyardManifestSha256 = item.RailyardManifestSha256,''', r'''                Description = item.Description, RailyardManifestSha256 = item.RailyardManifestSha256,
                RemovablePreparedTraincar98 = item.RemovablePreparedTraincar98,''')

edit('ImportedContentInventory98.cs', r'''                RailyardManifestSha256 = manifestSha256, Author = Creator98(body),''', r'''                RailyardManifestSha256 = manifestSha256, Author = Creator98(body),
                RemovablePreparedTraincar98 = PreparedLocalVehicleStore98.IsIndexedPortableDirectory98(directory),''')

edit('TrainzLabWindow.ImportedContent98.cs', r'''        if (_importedSelected98 is { RailyardManifestSha256: not null } vehicle)
            Button("railyard", "Open in Railyard",
                new(footer.X + footer.W - 193 * d, footer.Y + (footer.H - 41 * d) / 2, 193 * d, 41 * d),
                () => OpenImportedRailyard98(vehicle));
        else if''', r'''        if (_importedSelected98 is { RailyardManifestSha256: not null } vehicle)
        {
            Button("railyard", "Open in Railyard",
                new(footer.X + footer.W - 193 * d, footer.Y + (footer.H - 41 * d) / 2, 193 * d, 41 * d),
                () => OpenImportedRailyard98(vehicle));
            if (_options.PickLocalKuidPackage98 is not null && vehicle.RemovablePreparedTraincar98)
                RemoveButton(() => AssetLoader.QueueAndroidLocalRemovalFromAssets98(_options.AssetsDir, _options.StateDir, vehicle.Kuid), preceding: 201);
        }
        else if''')

edit('TrainzLabWindow.ImportedContent98.cs', r'''        void RemoveButton(Func<string> queue) => Button("remove", "Remove on Restart",
            new(footer.X + footer.W - 193 * d, footer.Y + (footer.H - 41 * d) / 2, 193 * d, 41 * d),''', r'''        void RemoveButton(Func<string> queue, float preceding = 0) => Button("remove", "Remove on Restart",
            new(footer.X + footer.W - (193 + preceding) * d, footer.Y + (footer.H - 41 * d) / 2, 193 * d, 41 * d),''')
