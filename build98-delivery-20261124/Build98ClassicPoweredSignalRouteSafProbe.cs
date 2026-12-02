internal static partial class Build98AndroidClassicSafProbe
{
    private sealed record ColdPoweredSignalRouteBatch(string Stock, JsonNode Plan, string[] Cases);

    private static JsonNode ReadProbeJson(string path) => JsonNode.Parse(File.ReadAllBytes(path))!;
    private static string ProbeText(JsonNode node, string key) => node[key]!.GetValue<string>();

    private static void PoweredSignalRouteChecks(string planPath, string output, Action<string, Action> check)
    {
        string stock = Environment.GetEnvironmentVariable("B98_ANDROID_CLASSIC_SAF_STOCK")!;
        var plan = ReadProbeJson(planPath);
        var cases = new List<string>();
        string[] names = plan.AsObject().Select(row => row.Key).Where(name => name != "state").ToArray();
        Require(names.Length > 0, "The Android provider plan needs at least one case.");
        foreach (string name in names)
        {
            check("Generated Android provider stages " + name, () =>
            {
                var row = plan[name]!;
                string source = ProbeText(row, "path");
                string root = Path.Combine(ProbeText(plan, "state"), name);
                Directory.CreateDirectory(root);
                var picker = new PickerActivity(root);
                string[] before = BakedSnapshot(source);
                Require(before.SequenceEqual(row["selection"]!.AsArray().Select(value => value!.GetValue<string>())),
                    "The source bytes differ from the pinned authored inputs.");
                if (Directory.Exists(source)) picker.Folder(source);
                else picker.Document(source);
                string state = Path.Combine(root, "UserData");
                string inbox = Path.Combine(state, "editing", "kuid-inbox");
                Require(Directory.EnumerateFiles(inbox, "*", SearchOption.AllDirectories).Any(),
                    "The Android provider staged no input.");
                Require(TrainzLab.Assets.ImportedContentInventory98.Read(stock, state).Rows.Count == 0 &&
                    BakedSnapshot(source).SequenceEqual(before), "The picker bypassed restart or changed the selection.");
                cases.Add(name);
            });
        }
        check("Fresh Android startup verifies every staged picker input", () =>
        {
            Require(cases.Count == names.Length, "A skipped transport cannot count as a cold restart pass.");
            string request = Path.Combine(output, "cold-powered-signal-route.json");
            File.WriteAllText(request, JsonSerializer.Serialize(new ColdPoweredSignalRouteBatch(stock, plan, cases.ToArray())));
            var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
            start.ArgumentList.Add(typeof(Build98AndroidClassicSafProbe).Assembly.Location);
            start.ArgumentList.Add("--cold-powered-signal-route");
            start.ArgumentList.Add(request);
            using var child = Process.Start(start)!;
            if (!child.WaitForExit(120_000))
            {
                child.Kill();
                throw new TimeoutException("Cold Android provider replay exceeded 120 seconds.");
            }
            Require(child.ExitCode == 0, "A cold Android provider case failed.");
        });
    }

    private static int ColdPoweredSignalRoute(string request)
    {
        var batch = JsonSerializer.Deserialize<ColdPoweredSignalRouteBatch>(File.ReadAllBytes(request))!;
        var checks = new List<object>();
        var failures = new List<string>();
        foreach (string name in batch.Cases)
        {
            string state = Path.Combine(ProbeText(batch.Plan, "state"), name, "UserData");
            try
            {
                var row = batch.Plan[name]!;
                string source = ProbeText(row, "path");
                object? observed = null;
                if (name == "route-zip")
                    VerifyPopulatedRoute(batch.Stock, state, row);
                else
                {
                    for (int restart = 0; restart < 2; restart++)
                    {
                        BakedStartup("Android", batch.Stock, state);
                        switch (name.Split('-')[0])
                        {
                            case "diesel": VerifyDiesel(batch.Stock, state, row); break;
                            case "signal": VerifySignal(batch.Stock, state, row); break;
                            case "audio": observed = VerifyDieselAudio(batch.Stock, state, row); break;
                            case "bogie": observed = VerifyAnimatedBogie(batch.Stock, state, row); break;
                            case "electric": observed = VerifyElectricVehicle(batch.Stock, state, row); break;
                            default: throw new InvalidDataException("Unrecognized picker case " + name);
                        }
                    }
                }
                Require(BakedSnapshot(source).SequenceEqual(row["selection"]!.AsArray().Select(value => value!.GetValue<string>())),
                    "Cold startup changed the selected source.");
                checks.Add(new { name, state, passed = true, observed });
            }
            catch (Exception error)
            {
                failures.Add(name + ": " + error);
                checks.Add(new { name, state, passed = false, failure = error.Message });
                Console.Error.WriteLine(error);
            }
        }
        File.WriteAllText(Path.ChangeExtension(request, ".result.json"), JsonSerializer.Serialize(new
        {
            passed = failures.Count == 0, processId = Environment.ProcessId, checks,
            failure = failures.Count == 0 ? null : string.Join("\n", failures),
            diagnostics = TrainzLab.Engine.DebugLog.Snapshot().Where(row => row.Source == "prepared-runtime-scene" ||
                    row.Source.EndsWith(".tlkuid", StringComparison.OrdinalIgnoreCase))
                .Select(row => row.Message).ToArray(),
        }, new JsonSerializerOptions { WriteIndented = true }));
        return failures.Count == 0 ? 0 : 1;
    }

    private static string ExactVehicle(string stock, string state, string kuid, int expectedRows)
    {
        var rows = TrainzLab.Assets.ImportedContentInventory98.Read(stock, state).Rows;
        Require(rows.Count == expectedRows && rows.Count(row => row.Kuid == kuid && row.Kind == "traincar" &&
            row.RailyardManifestSha256?.Length == 64) == 1, "Wrong exact vehicle or a provider registered as a separate asset.");
        return Directory.EnumerateFiles(Path.Combine(state, "local", "vehicles"), "vehicle.json", SearchOption.AllDirectories)
            .Select(path => Path.GetDirectoryName(path)!).Single(path => Path.GetFileName(path) == kuid.Replace(':', '-'));
    }

    private static void VerifyDiesel(string stock, string state, JsonNode row)
    {
        string root = ExactVehicle(stock, state, ProbeText(row, "kuid"), 1);
        string host = ProbeText(row, "host");
        var actual = ReadProbeJson(Path.Combine(root, "vehicle.json"));
        var expected = ReadProbeJson(Path.Combine(host, "vehicle.json"));
        foreach (string field in new[] { "kuid", "powered", "enginespec", "engineConfigSha256", "nativePlacement", "massKg" })
            Require(SplineFieldEquals(actual[field], expected[field]), "Powered diesel field differs from the authored host: " + field);
        Require(actual["powered"]!.GetValue<bool>() &&
            FileHash(Path.Combine(root, "meshes.bin")) == FileHash(Path.Combine(host, "meshes.bin")) &&
            BakedSnapshot(Path.Combine(root, "original")).SequenceEqual(BakedSnapshot(Path.Combine(host, "original"))),
            "The exact original body, engine, static bogey or compiled mesh differs from the authored host.");
        for (int i = 0; i < 2; i++)
        {
            var truck = actual["bogeys"]![i]!;
            var reference = expected["bogeys"]![i]!;
            foreach (string field in new[] { "requested", "source" })
                Require(WagonManifestKey(truck[field]) == WagonManifestKey(reference[field]),
                    "The exact static truck KUID differs: " + field);
            foreach (string field in new[] { "attachmentGl", "orientationTrainz", "groundTrainz" })
                Require(SignalWords(truck[field]!).SequenceEqual(SignalWords(reference[field]!)),
                    "The authored static truck binding differs: " + field);
        }
    }

    private static void VerifySignal(string stock, string state, JsonNode row)
    {
        string kuid = ProbeText(row, "kuid");
        var installed = TrainzLab.Assets.ImportedContentInventory98.Read(stock, state).Rows.Single();
        Require(installed.Kuid == kuid && installed.Kind == "trackside", "Android startup registered the wrong anchored signal.");
        string local = Path.Combine(state, "local");
        var oracle = ReadProbeJson(ProbeText(row, "oracle"))["worldName"]!;
        string original = Path.Combine(local, OriginalPrefix(kuid));
        foreach (var member in oracle["originals"]!.AsObject())
            Require(FileHash(Path.Combine(original, member.Key)) == member.Value!.GetValue<string>(),
                "The signal lost an exact original member: " + member.Key);
        var asset = ReadProbeJson(Path.Combine(local, "converted", kuid.Replace(':', '-'), "asset.json"));
        var signal = asset["trackside"]!["signal"]!;
        var actual = signal["nameEffect"]!;
        Require(ProbeText(actual, "binding") == ProbeText(oracle, "binding") && ProbeText(actual, "font") == ProbeText(oracle, "font") &&
            actual["size"]!.GetValue<float>() == oracle["size"]!.GetValue<float>() &&
            SignalWords(actual["color"]!).SequenceEqual(SignalWords(oracle["color"]!)) &&
            signal["aspects"]!["0"]!.AsArray().Select(value => value!.GetValue<int>()).SequenceEqual(new[] { 9, 2 }),
            "The actor-name effect or authored signal aspect order changed.");
        var runtime = typeof(TrainzLab.Assets.AssetLoader).Assembly.GetType("TrainzLab.Assets.TracksideWorldName98", true)!;
        var read = runtime.GetMethod("Read", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        using var native = JsonDocument.Parse(actual.ToJsonString());
        Require(read.Invoke(null, [native.RootElement]) is not null, "The compiled name effect reader refused the installed frames.");
        var anchors = actual["anchors"]!.AsArray();
        Require(anchors.Count == 2 && anchors.Zip(oracle["anchors"]!.AsArray()).All(pair =>
            ProbeText(pair.First!, "name") == ProbeText(pair.Second!, "name") &&
            SignalWords(pair.First!["position"]!).SequenceEqual(SignalWords(pair.Second!["position"]!)) &&
            SignalWords(pair.First["orientation"]!).SequenceEqual(SignalWords(pair.Second["orientation"]!))),
            "The exact authored signal anchor frames or their order changed.");
    }

    private static IEnumerable<uint> SignalWords(JsonNode row) => row is JsonArray values
        ? values.SelectMany(value => SignalWords(value!))
        : [BitConverter.SingleToUInt32Bits(row.GetValue<float>())];

    private static void VerifyPopulatedRoute(string stock, string state, JsonNode row)
    {
        string view = AndroidRouteStartup(stock, state);
        VerifyAuthoredPair(view, row, present: true);
        if (row["companionPath"] is not null)
        {
            string package = Path.Combine(state, "local", "routes", "prepared-runtime98", "packages",
                ProbeText(row, "sceneSha256"), ProbeText(row, "companionPath"));
            Require(FileHash(package) == ProbeText(row, "companionSha256"), "Android startup changed the sealed companion package.");
            Require(FileHash(ProbeText(row, "sourceArchive")) == ProbeText(row, "sourceArchiveSha256"),
                "The original combined Classic CDP2 changed.");
        }
        string map = ProbeText(row, "map"), session = ProbeText(row, "session");
        var selected = TrainzLab.Assets.AuthoredSessionPopulation.Apply(TrainzLab.Assets.AssetLoader.Load(view, map, false, state), session);
        string wagon = ExactVehicle(view, state, ProbeText(row, "wagon"), 2);
        if (row["companionFiles"] is not null)
            Require(BakedSnapshot(Path.Combine(wagon, "original")).SequenceEqual(
                    row["companionFiles"]!.AsArray().Select(value => value!.GetValue<string>())),
                "The mounted wagon lost its exact companion source files.");
        Require(selected.AuthoredSession?.SourceSha256 == ProbeText(row, "datSha256") && selected.Consists.Count == 2 &&
            selected.Consists.All(train => train.Vehicles.Count == 1 && train.Vehicles[0].AuthoredSeed is not null),
            "The installed native authored profile did not populate its exact two trains.");
        selected.NativeVehicleInitialInputs!.ValidateScene(selected);
        string authored = Path.Combine(view, "maps", map, "authored");
        var rule = ReadProbeJson(Path.Combine(authored, "session.json"))["semantics"]!["rules"]!.AsArray().Single()!;
        var program = ReadProbeJson(Path.Combine(authored, "programs.json"))["programs"]!.AsArray().Single()!;
        Require(ProbeText(rule, "resolvedScriptAsset") == ProbeText(row, "ruleKuid") &&
            ProbeText(program, "contentSha256") == ProbeText(row, "ruleProgramSha256") &&
            rule["instance"]!["timeraterule.hour"]![0]!.GetValue<int>() == 5 &&
            rule["instance"]!["timeraterule.mins"]![0]!.GetValue<int>() == 37,
            "The installed rule lost its physical program or original clock values.");
        Require(AndroidRouteStartup(stock, state) == view, "Android restart did not retain the same verified route view.");
        VerifyAuthoredPair(view, row, present: true);
    }
}
