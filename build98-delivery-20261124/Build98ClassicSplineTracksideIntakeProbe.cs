internal static partial class Build98AndroidClassicSafProbe
{
    private sealed record CrossIntakeCase(string Name, string Source, string? Failure = null, bool Remove = false);

    private static void CrossIntakeChecks(string fixture, string output, Action<string, Action> check)
    {
        string stock = Environment.GetEnvironmentVariable("B98_ANDROID_CLASSIC_SAF_STOCK")!;
        bool baseline = Environment.GetEnvironmentVariable("B98_CLASSIC_CROSS_INTAKE_BASELINE") == "1";
        var oracle = JsonNode.Parse(File.ReadAllBytes(Path.Combine(fixture, "fixture.json")))!;
        var assets = oracle["assets"]!.AsArray().ToDictionary(row => row!["key"]!.GetValue<string>(), row => row!);
        var keys = assets.ToDictionary(row => row.Key, row => row.Value["kind"]!.GetValue<string>());
        string[] remove = oracle["remove"]!.AsArray().Select(row => row!.GetValue<string>()).ToArray();
        var states = new List<ColdBakedState>();
        CrossIntakeCase[] cases =
        [
            new("mixed-folder", "mixed-owners"),
            new("mixed-CDP2", "mixed.cdp2", Remove: true),
            new("invalid-spline-folder", "mixed-invalid", "script"),
            new("invalid-spline-CDP2", "mixed-invalid.cdp2", "script"),
            new("invalid-signal-folder", "mixed-invalid-trackside", "steady authored corona"),
            new("invalid-signal-CDP2", "mixed-invalid-trackside.cdp2", "steady authored corona"),
        ];
        foreach (string platform in new[] { "Windows", "Android" })
        foreach (var test in cases)
        {
            check($"{platform} spline and Track Objects {test.Name}", () =>
            {
                string root = Path.Combine(output, "cross-" + platform + "-" + test.Name);
                string user = Path.Combine(root, "UserData");
                string inbox = Path.Combine(user, "editing", "kuid-inbox");
                string source = Path.Combine(fixture, test.Source);
                string[] snapshot = BakedSnapshot(source);
                bool document = test.Source.EndsWith(".cdp2", StringComparison.Ordinal);
                string? failure = baseline ? "Classic" : test.Failure;
                if (document)
                    Require(snapshot.Single() == oracle["archiveSha256"]![test.Source]!.GetValue<string>(), "Authored source archive hash differs.");
                if (platform == "Windows")
                {
                    Directory.CreateDirectory(inbox);
                    string drop = Path.Combine(inbox, test.Source);
                    if (document) File.Copy(source, drop);
                    else CopyTree(source, drop);
                    long before = TrainzLab.Engine.DebugLog.Snapshot().LastOrDefault()?.Id ?? 0;
                    BakedStartup(platform, stock, user);
                    string archived = Path.Combine(user, "editing", "classic-source-imports");
                    string[] kept = Directory.Exists(archived)
                        ? Directory.EnumerateDirectories(archived).SelectMany(path => Directory.EnumerateFileSystemEntries(path)).ToArray()
                        : [];
                    if (failure is null)
                        Require(kept.Length == 1 && BakedSnapshot(kept[0]).SequenceEqual(snapshot) &&
                            !Directory.EnumerateFileSystemEntries(inbox).Any(), "Windows did not retire the exact source and complete publication.");
                    else
                        Require(kept.Length == 0 && BakedSnapshot(drop).SequenceEqual(snapshot) &&
                            Directory.EnumerateFileSystemEntries(inbox).SequenceEqual([drop]) &&
                            TrainzLab.Engine.DebugLog.Snapshot().Any(row => row.Id > before &&
                                row.Message.Contains(failure, StringComparison.OrdinalIgnoreCase)),
                            "Windows did not retain the refused mixed input with its exact diagnostic.");
                }
                else
                {
                    var activity = new PickerActivity(root);
                    void Select()
                    {
                        if (document) activity.Document(source);
                        else activity.Folder(source);
                    }
                    if (failure is null)
                    {
                        Select();
                        string stage = Directory.EnumerateFileSystemEntries(inbox).Single();
                        Require(stage.EndsWith(".tlkuid", StringComparison.Ordinal), "The picker did not stage a complete mixed package.");
                        using (var package = ZipFile.OpenRead(stage))
                        {
                            var rows = ReadJson(package, "package.json")["assets"]!.AsArray();
                            var staged = rows.ToDictionary(row => $"{row!["user"]}:{row["content"]}:{row["version"]}",
                                row => row!["kind"]!.GetValue<string>());
                            Require(keys.Count == staged.Count && keys.All(row => staged.GetValueOrDefault(row.Key) == row.Value),
                                "Android staged different mixed keys.");
                        }
                        Require(TrainzLab.Assets.ImportedContentInventory98.Read(stock, user).Rows.Count == 0,
                            "The picker published before Android startup.");
                        BakedStartup(platform, stock, user);
                    }
                    else
                    {
                        Refuses(Select, failure);
                        Require(!Directory.Exists(inbox) || !Directory.EnumerateFileSystemEntries(inbox).Any(),
                            "Android refused the mixed source with a partial Stage or temporary file left behind.");
                    }
                }

                Require(BakedSnapshot(source).SequenceEqual(snapshot), "Mixed source changed on disk.");
                if (failure is not null)
                {
                    Require(TrainzLab.Assets.ImportedContentInventory98.Read(stock, user).Rows.Count == 0,
                        "A malformed mixed input partially published another owner's data.");
                    return;
                }

                var originals = oracle["originals"]!.AsObject().ToDictionary(row => row.Key,
                    row => row.Value!.GetValue<string>(), StringComparer.Ordinal);
                var files = VerifyCrossIntakeContent(stock, user, assets, keys, originals);
                if (!test.Remove)
                    states.Add(new ColdBakedState(platform, new ColdSceneryState(user, keys, files)));
                else
                {
                    var removal = typeof(TrainzLab.Assets.AssetLoader).GetMethod("QueueAndroidLocalRemovalFromAssets98",
                        System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
                    foreach (string key in remove)
                    {
                        string result = (string)removal.Invoke(null, [stock, user, key])!;
                        Require(result.StartsWith("Removal queued.", StringComparison.Ordinal), result);
                    }
                    Require(TrainzLab.Assets.ImportedContentInventory98.Read(stock, user).Rows.Count == keys.Count,
                        "The removal bypassed the restart boundary.");
                    var remaining = keys.Where(row => !remove.Contains(row.Key)).ToDictionary(row => row.Key, row => row.Value);
                    var remainingAssets = assets.Where(row => remaining.ContainsKey(row.Key)).ToDictionary(row => row.Key, row => row.Value);
                    var originalMembers = originals.Where(row => !remove.Any(key =>
                        row.Key.StartsWith(OriginalPrefix(key), StringComparison.Ordinal))).ToDictionary(row => row.Key, row => row.Value);
                    BakedStartup(platform, stock, user);
                    var retainedFiles = VerifyCrossIntakeContent(stock, user, remainingAssets, remaining, originalMembers);
                    Require(retainedFiles.All(row => files.GetValueOrDefault(row.Key) == row.Value),
                        "Removing unused assets changed another owner's files.");
                    states.Add(new ColdBakedState(platform, new ColdSceneryState(user, remaining, retainedFiles)));
                }
            });
        }

        if (!baseline) check("Cold Windows and Android preserve exact mixed installs and removals", () =>
        {
            Require(states.Count == 4, "Some expected mixed states did not publish or remove.");
            string request = Path.Combine(output, "cold-cross-intake.json");
            File.WriteAllText(request, JsonSerializer.Serialize(new ColdBakedBatch(stock, states.ToArray())));
            var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
            start.ArgumentList.Add(typeof(Build98AndroidClassicSafProbe).Assembly.Location);
            start.ArgumentList.Add("--cold-baked");
            start.ArgumentList.Add(request);
            using var child = Process.Start(start)!;
            if (!child.WaitForExit(45_000))
            {
                child.Kill();
                throw new TimeoutException("Cold mixed startup exceeded 45 seconds.");
            }
            Require(child.ExitCode == 0, "Cold mixed startup did not retain the published state.");
        });
    }

    private static Dictionary<string, string> VerifyCrossIntakeContent(string stock, string state,
        Dictionary<string, JsonNode> assets, Dictionary<string, string> keys, Dictionary<string, string> originals)
    {
        var actual = TrainzLab.Assets.ImportedContentInventory98.Read(stock, state).Rows;
        Require(actual.Count == keys.Count && keys.All(row => actual.Any(item => item.Kuid == row.Key && item.Kind == row.Value)),
            "Published mixed KUIDs or categories differ.");
        string local = Path.Combine(state, "local");
        foreach (var member in originals)
            Require(FileHash(Path.Combine(local, member.Key)) == member.Value, "Original mixed member differs: " + member.Key);
        var files = new Dictionary<string, string>(originals, StringComparer.Ordinal);
        foreach (var item in assets)
        {
            var expected = item.Value;
            if (expected["name"] is { } name)
                Require(actual.Single(row => row.Kuid == item.Key).Name == name.GetValue<string>(), "The authored name changed.");
            string root = "converted/" + item.Key.Replace(':', '-');
            string descriptor = root + "/asset.json";
            string mesh = root + "/meshes.bin";
            files[descriptor] = FileHash(Path.Combine(local, descriptor));
            files[mesh] = FileHash(Path.Combine(local, mesh));
            var asset = JsonNode.Parse(File.ReadAllBytes(Path.Combine(local, descriptor)))!;
            if (expected["spline"] is { } spline)
                VerifyCrossSpline(asset["spline"]!, spline);
            if (expected["subtype"] is { } subtype)
            {
                var data = asset["trackside"]!;
                string actualSubtype = data["signal"] is not null ? "signal" : data["speedMps"] is not null ? "speedboard" : "passive";
                Require(actualSubtype == subtype.GetValue<string>() && float.IsFinite(data["offset"]!.GetValue<float>()) &&
                    data["meshFiles"]!.AsArray().Count > 0, "Wrong Track Objects subtype, offset or mesh ownership.");
                VerifyCrossTrackside(data, expected["trackside"]!);
            }
            var references = asset["materials"]!.AsArray().Select(row => row!["texture"]!.GetValue<string>()).ToList();
            if (asset["trackside"]?["signal"]?["lights"] is JsonArray lights)
                references.AddRange(lights.Select(row => row!["texture"]!.GetValue<string>()));
            foreach (string texture in references)
            {
                Require(texture.StartsWith("addons/textures/", StringComparison.Ordinal), "Unexpected mixed texture reference.");
                string relative = texture["addons/".Length..];
                string hash = FileHash(Path.Combine(local, relative));
                Require(relative == $"textures/{hash}.png", "Published mixed image hash differs.");
                files[relative] = hash;
            }
        }
        return files;
    }

    private static string OriginalPrefix(string key)
    {
        string[] fields = key.Split(':');
        uint mix = uint.Parse(fields[0]) ^ uint.Parse(fields[1]);
        mix ^= mix >> 16;
        string owner = fields[2] == "0" ? $"kuid {fields[0]} {fields[1]}" : $"kuid2 {string.Join(' ', fields)}";
        return $"hash-{((mix ^ (mix >> 8)) & 255):X2}/{owner}/";
    }

    private static void VerifyCrossSpline(JsonNode actual, JsonNode expected)
    {
        foreach (string key in new[] { "class", "type", "length", "upright", "silent", "grounded" })
            Require(SplineFieldEquals(actual[key], expected[key]), "Authored spline field differs: " + key);
        var roles = actual["roles"]!.AsObject();
        var oracle = expected["roles"]!.AsObject();
        Require(roles.Count == oracle.Count, "Spline role count changed.");
        foreach (var role in oracle)
        {
            var built = roles[role.Key]!.AsArray();
            var source = role.Value!.AsArray();
            Require(built.Count == source.Count, "Spline role part count changed: " + role.Key);
            for (int i = 0; i < built.Count; i++)
                foreach (string key in new[] { "id", "file", "length" })
                    Require(SplineFieldEquals(built[i]![key], source[i]![key]), "Authored spline part differs: " + role.Key + "/" + key);
        }
    }

    private static void VerifyCrossTrackside(JsonNode actual, JsonNode expected)
    {
        Require(actual["offset"]!.GetValue<float>() == expected["offset"]!.GetValue<float>() &&
            actual["speedMps"]?.GetValue<float>() == expected["speedMps"]?.GetValue<float>() &&
            JsonNode.DeepEquals(actual["meshFiles"], expected["meshFiles"]), "Authored Track Objects offset, speed or mesh references changed.");
        if (expected["signal"] is not JsonNode source) return;
        var signal = actual["signal"]!;
        Require(JsonNode.DeepEquals(signal["aspects"], source["aspects"]), "Signal authored aspect order changed.");
        var options = signal["options"]!.AsObject();
        Require(options.Count == source["options"]!.AsObject().Count &&
            options.All(row => row.Value!.GetValue<float>() == source["options"]![row.Key]!.GetValue<float>()),
            "Signal authored rules or overlap changed.");
        var lights = signal["lights"]!.AsArray();
        var wantedLights = source["lights"]!.AsArray();
        Require(lights.Count == wantedLights.Count, "Signal emitter count changed.");
        for (int i = 0; i < lights.Count; i++)
        {
            var measured = lights[i]!;
            var wanted = wantedLights[i]!;
            Require(measured["index"]!.GetValue<int>() == wanted["index"]!.GetValue<int>(), "Signal emitter order changed.");
            foreach (string key in new[] { "position", "orientation" })
                Require(measured[key]!.AsArray().Select(row => row!.GetValue<float>()).SequenceEqual(
                    wanted[key]!.AsArray().Select(row => row!.GetValue<float>())), "Signal authored emitter " + key + " changed.");
        }
    }


    private static void IntegerOwnerChecks(string fixture, string output, Action<string, Action> check)
    {
        string stock = Environment.GetEnvironmentVariable("B98_ANDROID_CLASSIC_SAF_STOCK")!;
        string[] expectedHashes = JsonSerializer.Deserialize<string[]>(File.ReadAllBytes(Path.Combine(fixture, "config-hashes.json")))!
            .Select(hash => hash.ToLowerInvariant()).Order(StringComparer.Ordinal).ToArray();
        var expected = new Dictionary<string, string> { ["8123456:196445:2"] = "scenery", ["8123456:196446:2"] = "groundtexture" };
        check("Android stages integer owner identity and installs exact configs on restart", () =>
        {
            string root = Path.Combine(output, "integer-owner-android");
            string user = Path.Combine(root, "UserData");
            string inbox = Path.Combine(user, "editing", "kuid-inbox");
            var picker = new PickerActivity(root);
            picker.Document(Path.Combine(fixture, "integer.cdp2"));
            string pending = Directory.EnumerateFileSystemEntries(inbox).Single();
            Require(pending.EndsWith(".tlkuid", StringComparison.Ordinal), "Integer owner did not queue one complete package.");
            var originals = new Dictionary<string, string>();
            using (var package = ZipFile.OpenRead(pending))
            {
                foreach (var entry in package.Entries.Where(row => row.FullName.EndsWith("/config.chump", StringComparison.Ordinal)))
                {
                    using var stream = entry.Open();
                    originals.Add(entry.FullName, Hash(stream));
                }
            }
            Require(originals.Count == expectedHashes.Length && originals.Values.Order(StringComparer.Ordinal).SequenceEqual(expectedHashes),
                "Integer owner package changed the two original config payloads.");
            Require(TrainzLab.Assets.ImportedContentInventory98.Read(stock, user).Rows.Count == 0,
                "The picker installed the integer owner before Android restart.");
            VerifySceneryStartup(stock, new ColdSceneryState(user, expected, originals));
        });

        check("Android refuses conflicting integer owner identity atomically", () =>
        {
            string root = Path.Combine(output, "integer-owner-conflict-android");
            string user = Path.Combine(root, "UserData");
            string inbox = Path.Combine(user, "editing", "kuid-inbox");
            var picker = new PickerActivity(root);
            string input = Path.Combine(fixture, "conflict.cdp2");
            try
            {
                picker.Document(input);
                throw new InvalidOperationException("A mismatched integer owner was accepted.");
            }
            catch (InvalidDataException error) when (error.Message.Contains("KUID", StringComparison.OrdinalIgnoreCase) ||
                error.Message.Contains("identity", StringComparison.OrdinalIgnoreCase))
            {
                Require(!Directory.EnumerateFileSystemEntries(inbox).Any() &&
                    TrainzLab.Assets.ImportedContentInventory98.Read(stock, user).Rows.Count == 0,
                    "The conflicting integer owner left a temporary file or installed its valid peer.");
            }
        });
    }

    private static void TracksideCompatibilityChecks(string fixture, string output, Action<string, Action> check)
    {
        string stock = Environment.GetEnvironmentVariable("B98_ANDROID_CLASSIC_SAF_STOCK")!;
        const string speed = "8123456:197172:0";
        const string mismatch = "Classic bare asset identity requires its exact containing KUID.";
        var keys = new Dictionary<string, string>
        {
            ["8123456:197171:2"] = "trackside",
            [speed] = "trackside",
            ["8123456:197173:2"] = "trackside"
        };
        string exactConfig = Directory.EnumerateFiles(Path.Combine(fixture, "exact"), "config.chump", SearchOption.AllDirectories)
            .Single(file => Path.GetFileName(Path.GetDirectoryName(file)) == "kuid2 8123456 197172 0");
        string original = OriginalPrefix(speed) + "config.chump";
        string originalHash = FileHash(exactConfig);
        foreach (var mode in new[] { "folder", "document" })
        foreach (var variant in new[] { "exact", "author-conflict", "revision-conflict" })
        {
            check($"Android picker Track Objects bare-owner {variant} {mode}", () =>
            {
                string root = Path.Combine(output, $"compat-trackside-{variant}-{mode}");
                string user = Path.Combine(root, "UserData");
                string inbox = Path.Combine(user, "editing", "kuid-inbox");
                var picker = new PickerActivity(root);
                string source = Path.Combine(fixture, mode == "folder" ? variant : variant + ".cdp2");
                string[] sourceBefore = BakedSnapshot(source);
                void Pick()
                {
                    if (mode == "folder") picker.Folder(source);
                    else picker.Document(source);
                }
                if (variant != "exact")
                {
                    Refuses(Pick, mismatch);
                    Require((!Directory.Exists(inbox) || !Directory.EnumerateFileSystemEntries(inbox).Any()) &&
                        TrainzLab.Assets.ImportedContentInventory98.Read(stock, user).Rows.Count == 0,
                        "An owner mismatch retained staged content or published a valid sibling.");
                }
                else
                {
                    Pick();
                    string packagePath = Directory.EnumerateFileSystemEntries(inbox).Single();
                    using (var zip = ZipFile.OpenRead(packagePath))
                    {
                        var entry = zip.GetEntry(original) ?? throw new InvalidDataException("The queued bare config is missing.");
                        using var stagedConfig = entry.Open();
                        Require(Hash(stagedConfig) == originalHash, "The queued bare config changed its source bytes.");
                    }
                    Require(TrainzLab.Assets.ImportedContentInventory98.Read(stock, user).Rows.Count == 0,
                        "The picker bypassed the restart boundary.");
                    BakedStartup("Android", stock, user);
                    var rows = TrainzLab.Assets.ImportedContentInventory98.Read(stock, user).Rows;
                    Require(rows.Count == keys.Count && keys.All(expected => rows.Any(row =>
                        row.Kuid == expected.Key && row.Kind == expected.Value)),
                        "The exact revision-zero bare owner and its two siblings did not publish.");
                    string local = Path.Combine(user, "local");
                    Require(FileHash(Path.Combine(local, original)) == originalHash,
                        "The installed bare config changed its source bytes.");
                    string asset = Path.Combine(local, "converted", speed.Replace(':', '-'), "asset.json");
                    var data = JsonNode.Parse(File.ReadAllBytes(asset))!["trackside"]!;
                    Require(BitConverter.SingleToInt32Bits(data["offset"]!.GetValue<float>()) == 0x3ed00001 &&
                        BitConverter.SingleToInt32Bits(data["speedMps"]!.GetValue<float>()) == 0x40f00003 &&
                        data["meshFiles"]!.AsArray().Count > 0 && data["signal"] is null,
                        "The scenery did not retain its authored speed restriction, offset and mesh.");
                }
                Require(BakedSnapshot(source).SequenceEqual(sourceBefore), "The picker changed the selected source.");
            });
        }
    }

    private static void TextConsistFolderCheck(string fixture, string providers, string output, Action<string, Action> check)
    {
        check("Android generated folder picker installs exact six-car text consist and authored preview", () =>
        {
            string stock = Environment.GetEnvironmentVariable("B98_ANDROID_CLASSIC_SAF_STOCK")!;
            const string consist = "8123456:410091:4";
            const string configHash = "ba9a5ad27da29167e9376af9b2f6120160e1551abfbd816325cc3ebc9ac12520";
            const string first = "8123456:403171:2", second = "8123456:403174:2";
            string[] order = [first, second, second, first, second, first];
            bool[] facing = [false, true, false, true, true, false];
            string root = Path.Combine(output, "text-consist-folder");
            string user = Path.Combine(root, "UserData");
            string inbox = Path.Combine(user, "editing", "kuid-inbox");
            var picker = new PickerActivity(root);
            picker.Document(Path.Combine(providers, "8123456-403171-2.tlkuid"));
            picker.Document(Path.Combine(providers, "8123456-403174-2.tlkuid"));
            BakedStartup("Android", stock, user);
            string source = Path.Combine(fixture, "formation");
            string[] sourceBefore = BakedSnapshot(source);
            picker.Folder(source);
            string original = OriginalPrefix(consist) + "config.txt";
            string manifest = Path.Combine("converted", consist.Replace(':', '-'), "consist.json");
            var before = TrainzLab.Assets.ImportedContentInventory98.Read(stock, user).Rows;
            Require(before.Count == 2 && before.All(row => row.Kuid == first || row.Kuid == second),
                "The picker bypassed restart or the exact vehicle providers were missing.");
            string pending = Directory.EnumerateFiles(inbox, "*.tlkuid").Single();
            using (var zip = ZipFile.OpenRead(pending))
            using (var stagedConfig = zip.GetEntry(original)!.Open())
                Require(Hash(stagedConfig) == configHash && zip.GetEntry(OriginalPrefix(consist) + "config.chump") is null,
                    "The queued folder changed the authored config or introduced a binary source.");
            BakedStartup("Android", stock, user);
            var rows = TrainzLab.Assets.ImportedContentInventory98.Read(stock, user).Rows;
            var portable = rows.Single(row => row.Kuid == consist);
            Require(rows.Count == 3 && portable.Kind == "consist" && portable.Name == "Copper Loop Transfer" &&
                portable.Dependencies.Select(dependency => dependency.Kuid).SequenceEqual(new[] { first, second }) &&
                portable.ThumbnailPath is { } image && FileHash(image) == FileHash(Path.Combine(source, "art", "plate.png")),
                "The installed text consist differs in identity, dependencies or preview.");
            string local = Path.Combine(user, "local");
            var vehicles = JsonNode.Parse(File.ReadAllBytes(Path.Combine(local, manifest)))!["vehicles"]!.AsArray();
            Require(vehicles.Select(car => car!["kuid"]!.GetValue<string>()).SequenceEqual(order) &&
                vehicles.Select(car => car!["facing"]!.GetValue<bool>()).SequenceEqual(facing) &&
                FileHash(Path.Combine(local, original)) == configHash && BakedSnapshot(source).SequenceEqual(sourceBefore),
                "The installed text consist changed its source, car order or headings.");
        });
    }

    private static bool SplineFieldEquals(JsonNode? actual, JsonNode? expected) =>
        actual is JsonValue a && expected is JsonValue e && a.TryGetValue<double>(out double measured) &&
        e.TryGetValue<double>(out double original) ? measured == original : JsonNode.DeepEquals(actual, expected);
}
