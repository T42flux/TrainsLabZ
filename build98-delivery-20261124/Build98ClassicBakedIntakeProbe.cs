internal static partial class Build98AndroidClassicSafProbe
{
    private sealed record BakedOwner(string Source, int ContentId, string Kind, string Name);
    private sealed record BakedCase(string Label, string Source, BakedOwner[] Owners, string? Failure = null);
    private sealed record ColdBakedState(string Platform, ColdSceneryState Publication);
    private sealed record ColdBakedBatch(string Stock, ColdBakedState[] States);

    private static void BakedIntakeChecks(string fixture, string transport, string output, Action<string, Action> check)
    {
        string stock = Environment.GetEnvironmentVariable("B98_ANDROID_CLASSIC_SAF_STOCK")!;
        bool baseline = Environment.GetEnvironmentVariable("B98_CLASSIC_BAKED_BASELINE") == "1";
        string owners = Path.Combine(fixture, "owners");
        string damaged = Path.Combine(output, "baked-damaged-folder");
        CopyTree(owners, damaged);
        File.Copy(Path.Combine(fixture, "refusal", "missing-last-byte.texture"),
            Path.Combine(damaged, "scenery", "parts", "colors", "copper.texture"), overwrite: true);
        var oracle = JsonNode.Parse(File.ReadAllBytes(Path.Combine(fixture, "fixture.json")))!;
        var ground = new BakedOwner("ground", 196446, "groundtexture", "Authored Baked Sand");
        var scenery = new BakedOwner("scenery", 196445, "scenery", "Authored Baked Facets");
        BakedCase[] cases =
        [
            new("loose-ground", Path.Combine(owners, "ground"), [ground]),
            new("loose-scenery", Path.Combine(owners, "scenery"), [scenery]),
            new("mixed-folder", owners, [ground, scenery]),
            new("mixed-document", Path.Combine(transport, "mixed.cdp2"), [ground, scenery]),
            new("damaged-folder", damaged, [], "mip 3 extent"),
            new("damaged-document", Path.Combine(transport, "mixed-damaged.cdp2"), [], "mip 3 extent"),
        ];
        var cold = new List<ColdBakedState>();

        foreach (string platform in new[] { "Android", "Windows" })
        foreach (var test in cases)
        {
            check($"{platform} baked texture {test.Label}", () =>
            {
                bool windows = platform == "Windows";
                bool document = test.Source.EndsWith(".cdp2", StringComparison.Ordinal);
                string failure = baseline ? "Baked Classic .texture banks" : test.Failure ?? "";
                string state = Path.Combine(output, platform + "-baked-" + test.Label);
                string user = Path.Combine(state, "UserData");
                string inbox = Path.Combine(user, "editing", "kuid-inbox");
                string[] before = BakedSnapshot(test.Source);
                if (windows)
                {
                    Directory.CreateDirectory(inbox);
                    string drop = Path.Combine(inbox, Path.GetFileName(test.Source));
                    if (document) File.Copy(test.Source, drop);
                    else CopyTree(test.Source, drop);
                    string retained = Path.Combine(user, "editing", "classic-source-imports");
                    long previous = TrainzLab.Engine.DebugLog.Snapshot().LastOrDefault()?.Id ?? 0;
                    BakedStartup(platform, stock, user);
                    string[] published = Directory.Exists(retained)
                        ? Directory.EnumerateDirectories(retained).SelectMany(path => Directory.GetFileSystemEntries(path)).ToArray()
                        : [];
                    if (failure.Length != 0)
                    {
                        Require(published.Length == 0 && BakedSnapshot(drop).SequenceEqual(before), "Windows lost or retired a refused source.");
                        Require(Directory.GetFileSystemEntries(inbox).SequenceEqual([drop]), "Windows refused source left partial stage files.");
                        Require(TrainzLab.Engine.DebugLog.Snapshot().Any(row => row.Id > previous &&
                            row.Message.Contains(failure, StringComparison.OrdinalIgnoreCase)), "Windows missed the exact baked texture diagnostic.");
                    }
                    else
                    {
                        Require(BakedSnapshot(published.Single()).SequenceEqual(before), "Windows retained different source bytes.");
                        Require(!Directory.EnumerateFileSystemEntries(inbox).Any(), "Windows left the admitted source pending.");
                    }
                }
                else
                {
                    var activity = new PickerActivity(state);
                    void Select()
                    {
                        if (document) activity.Document(test.Source);
                        else activity.Folder(test.Source);
                    }
                    if (failure.Length != 0)
                    {
                        Refuses(Select, failure);
                        Require(!Directory.Exists(inbox) || !Directory.EnumerateFileSystemEntries(inbox).Any(),
                            "Android refused source left a package or temporary copy.");
                    }
                    else
                    {
                        Select();
                        string queued = Directory.EnumerateFileSystemEntries(inbox).Single();
                        Require(queued.EndsWith(".tlkuid", StringComparison.Ordinal), "Android did not stage one complete portable package.");
                        using (var package = ZipFile.OpenRead(queued))
                        {
                            var rows = ReadJson(package, "package.json")["assets"]!.AsArray();
                            Require(rows.Count == test.Owners.Length && test.Owners.All(owner => rows.Any(row =>
                                row!["user"]!.GetValue<int>() == 8123456 && row["version"]!.GetValue<int>() == 2 &&
                                row["content"]!.GetValue<int>() == owner.ContentId && row["kind"]!.GetValue<string>() == owner.Kind)),
                                "Android staged the wrong exact KUIDs.");
                        }
                        Require(TrainzLab.Assets.ImportedContentInventory98.Read(stock, user).Rows.Count == 0,
                            "Android picker published before restart.");
                        BakedStartup(platform, stock, user);
                    }
                }

                var actual = TrainzLab.Assets.ImportedContentInventory98.Read(stock, user).Rows;
                if (failure.Length != 0)
                    Require(actual.Count == 0, "A refused input partially installed a mixed owner.");
                else
                {
                    var keys = new Dictionary<string, string>(StringComparer.Ordinal);
                    var files = new Dictionary<string, string>(StringComparer.Ordinal);
                    Require(actual.Count == test.Owners.Length, "Installed baked texture owner count differs.");
                    foreach (var owner in test.Owners)
                    {
                        string key = $"8123456:{owner.ContentId}:2";
                        Require(actual.Any(row => row.Kuid == key && row.Kind == owner.Kind && row.Name == owner.Name),
                            "Missing exact baked owner " + key);
                        keys.Add(key, owner.Kind);
                        VerifyBakedFiles(user, owners, owner, document, oracle, files);
                    }
                    cold.Add(new ColdBakedState(platform, new ColdSceneryState(user, keys, files)));
                }
                Require(BakedSnapshot(test.Source).SequenceEqual(before), "The chosen baked source changed.");
            });
        }

        if (!baseline) check("Cold Android and Windows startups preserve eight baked texture installations", () =>
        {
            Require(cold.Count == 8, "Missing successful baked intake states.");
            string request = Path.Combine(output, "cold-baked-texture-intake.json");
            File.WriteAllText(request, JsonSerializer.Serialize(new ColdBakedBatch(stock, cold.ToArray())));
            var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
            start.ArgumentList.Add(typeof(Build98AndroidClassicSafProbe).Assembly.Location);
            start.ArgumentList.Add("--cold-baked");
            start.ArgumentList.Add(request);
            using var process = Process.Start(start)!;
            if (!process.WaitForExit(45_000))
            {
                process.Kill();
                throw new TimeoutException("Cold baked texture intake exceeded 45 seconds.");
            }
            Require(process.ExitCode == 0, "Cold startup lost an exact baked texture installation.");
        });
    }

    private static void VerifyBakedFiles(string user, string owners, BakedOwner owner, bool document,
        JsonNode oracle, Dictionary<string, string> files)
    {
        uint folded = 8123456U ^ (uint)owner.ContentId;
        folded ^= folded >> 16;
        string original = $"hash-{((folded ^ (folded >> 8)) & 255):X2}/kuid2 8123456 {owner.ContentId} 2";
        string originalFixture = Path.Combine(owners, owner.Source);
        string local = Path.Combine(user, "local");
        foreach (string file in Directory.EnumerateFiles(originalFixture, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(originalFixture, file).Replace('\\', '/');
            if (document && relative == "config.txt") continue;
            string installed = original + "/" + relative;
            string digest = FileHash(Path.Combine(local, installed));
            Require(digest == FileHash(file), "Lost original baked owner member " + installed);
            files[installed] = digest;
        }
        if (document) files[original + "/config.chump"] = FileHash(Path.Combine(local, original, "config.chump"));

        string converted = $"converted/8123456-{owner.ContentId}-2";
        string descriptor = converted + "/asset.json";
        var asset = JsonNode.Parse(File.ReadAllBytes(Path.Combine(local, descriptor)))!;
        files[descriptor] = FileHash(Path.Combine(local, descriptor));
        if (owner.Kind == "scenery")
        {
            string geometry = converted + "/meshes.bin";
            files[geometry] = FileHash(Path.Combine(local, geometry));
            Require(File.ReadAllBytes(Path.Combine(local, geometry)).AsSpan().StartsWith("TLCM"u8), "No prepared baked scenery mesh bank.");
        }
        var materials = asset["materials"]!.AsArray();
        var expected = oracle[owner.Source]!.AsArray();
        Require(materials.Count == expected.Count, "Wrong baked material count.");
        for (int i = 0; i < materials.Count; i++)
        {
            string texture = materials[i]!["texture"]!.GetValue<string>();
            Require(texture.StartsWith("addons/textures/", StringComparison.Ordinal), "Unexpected baked texture location.");
            string member = texture["addons/".Length..];
            byte[] png = File.ReadAllBytes(Path.Combine(local, member));
            string digest = Convert.ToHexString(SHA256.HashData(png)).ToLowerInvariant();
            Require(member == $"textures/{digest}.png", "Baked texture path did not pin PNG bytes.");
            files[member] = digest;
            var image = StbImageSharp.ImageResult.FromMemory(png, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
            var wanted = oracle["positive"]![expected[i]!.GetValue<string>()]!;
            Require(image.Width == wanted["width"]!.GetValue<int>() && image.Height == wanted["height"]!.GetValue<int>() &&
                Convert.ToHexString(SHA256.HashData(image.Data)).ToLowerInvariant() == wanted["rgbaSha256"]!.GetValue<string>(),
                "Decoded baked texture differs from independent RGBA and alpha oracle.");
        }
    }

    private static string[] BakedSnapshot(string source) => File.Exists(source) ? [FileHash(source)] :
        Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(source, file) + ":" + FileHash(file)).Order(StringComparer.Ordinal).ToArray();

    private static void BakedStartup(string platform, string stock, string user)
    {
        if (platform == "Android") TrainzLab.Assets.AssetLoader.ApplyAndroidLocalContentAtStartup98(stock, user);
        else
        {
            var method = typeof(TrainzLab.Assets.AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
            method.Invoke(null, [stock, user]);
        }
    }

    private static int ColdBakedIntake(string request)
    {
        var batch = JsonSerializer.Deserialize<ColdBakedBatch>(File.ReadAllBytes(request))!;
        foreach (var state in batch.States)
        {
            var publication = state.Publication;
            BakedStartup(state.Platform, batch.Stock, publication.State);
            string inbox = Path.Combine(publication.State, "editing", "kuid-inbox");
            Require(!Directory.EnumerateFileSystemEntries(inbox).Any(), "Cold baked startup left a file pending.");
            var actual = TrainzLab.Assets.ImportedContentInventory98.Read(batch.Stock, publication.State).Rows
                .ToDictionary(row => row.Kuid, row => row.Kind, StringComparer.Ordinal);
            Require(actual.Count == publication.Keys.Count && publication.Keys.All(row => actual.GetValueOrDefault(row.Key) == row.Value),
                "Cold baked startup changed exact KUIDs and kinds.");
            foreach (var file in publication.Files)
                Require(FileHash(Path.Combine(publication.State, "local", file.Key)) == file.Value, "Cold baked member changed: " + file.Key);
        }
        Console.WriteLine($"Cold process {Environment.ProcessId} verified {batch.States.Length} Android and Windows baked states.");
        return 0;
    }
}
