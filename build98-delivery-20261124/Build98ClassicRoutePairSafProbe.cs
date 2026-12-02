internal static partial class Build98AndroidClassicSafProbe
{
    private static string AndroidRouteStartup(string stock, string state)
    {
        string view = TrainzLab.Engine.PreparedRuntimeScenes98.Resolve(stock, state);
        BakedStartup("Android", view, state);
        return view;
    }

    private static void RoutePairChecks(string fixture, string stateRoot, bool baseline, string output,
        Action<string, Action> check)
    {
        string stock = Environment.GetEnvironmentVariable("B98_ANDROID_CLASSIC_SAF_STOCK")!;
        var plan = JsonNode.Parse(File.ReadAllBytes(Path.Combine(fixture, "fixture.json")))!;
        string stockRegistry = FileHash(Path.Combine(stock, "manifest.json"));
        string stockSessions = FileHash(Path.Combine(stock, "catalog", "authored_sessions.json"));
        var queueRemoval = typeof(TrainzLab.Engine.PreparedRuntimeScenes98).GetMethod("QueueLibraryRemoval98",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        foreach (var row in plan["cases"]!.AsArray())
        {
            string map = row!["map"]!.GetValue<string>();
            bool startDocument = !baseline && map != "miniature-import-yard";
            string transport = startDocument ? "ZIP" : "folder";
            bool verifyCache = Environment.GetEnvironmentVariable("B98_CLASSIC_ROUTE_CACHE_REFUSALS") == "1";
            string lifecycle = verifyCache
                ? $"Android {transport} picker installs, removes, refuses a changed cached receipt, and reimports "
                : "Android picker admits, removes and recovers authored route and session ";
            check(lifecycle + map, () =>
            {
                string root = Path.Combine(stateRoot, map);
                string state = Path.Combine(root, "UserData");
                Directory.CreateDirectory(root);
                var picker = new PickerActivity(root);
                string folder = row["folder"]!.GetValue<string>();
                string document = row["document"]!.GetValue<string>();
                string digest = row["sceneSha256"]!.GetValue<string>();
                Require(FileHash(Path.Combine(folder, "scene.json")) == digest &&
                    FileHash(document) == row["documentSha256"]!.GetValue<string>(), "The sealed route transports changed.");
                string[] original = BakedSnapshot(folder);
                if (startDocument) picker.Document(document); else picker.Folder(folder);
                Require(!new TrainzLab.Engine.ShellMenuModel(stock).Routes.Any(route => route.Id == map),
                    "The picker changed the shipped Routes manifest.");
                string view = AndroidRouteStartup(stock, state);
                VerifyAuthoredPair(view, row, true);

                string source = row["sourceState"]!.GetValue<string>();
                var saved = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (string relative in new[] { "saves", "local/sessions", "local/routes/surveyor" })
                {
                    string target = Path.Combine(state, relative);
                    string retained = Path.Combine(source, relative);
                    CopyTree(retained, target);
                    foreach (string path in Directory.EnumerateFiles(target, "*", SearchOption.AllDirectories))
                    {
                        string member = Path.GetRelativePath(state, path).Replace('\\', '/');
                        Require(FileHash(path) == FileHash(Path.Combine(source, member)), "A retained real save changed while copying.");
                        saved.Add(member, FileHash(path));
                    }
                }
                VerifyAuthoredSave(state, row, saved);
                string removal = (string)queueRemoval.Invoke(null, [view, state, map, digest])!;
                Require(removal.StartsWith("Route removal queued.", StringComparison.Ordinal), removal);
                VerifyAuthoredPair(view, row, true);
                RouteColdPhase(output, stock, state, row, saved, "after-removal", present: false);
                if (verifyCache)
                {
                    VerifyWithdrawnPickerCache(picker, startDocument, folder, document, view, stock,
                        state, row, saved, output);
                }
                else if (baseline)
                {
                    Refuses(() => picker.Document(document), "package");
                    Require(!Directory.EnumerateFiles(Path.Combine(state, "editing", "kuid-inbox"), "*.copying").Any(),
                        "A refused scene document left temporary picker files.");
                    picker.Folder(folder);
                }
                else if (startDocument) picker.Folder(folder);
                else picker.Document(document);
                RouteColdPhase(output, stock, state, row, saved, "after-reimport", present: true);
                Require(FileHash(Path.Combine(stock, "manifest.json")) == stockRegistry &&
                    FileHash(Path.Combine(stock, "catalog", "authored_sessions.json")) == stockSessions &&
                    BakedSnapshot(folder).SequenceEqual(original) && FileHash(document) == row["documentSha256"]!.GetValue<string>(),
                    "An authored input or installed stock registry changed during the route lifecycle.");
            });
        }

        if (baseline) return;
        foreach (var control in plan["archiveRefusals"]!.AsObject())
        {
            check("Android picker atomically refuses prepared scene ZIP " + control.Key, () =>
            {
                string root = Path.Combine(stateRoot, "refused-" + control.Key);
                Directory.CreateDirectory(root);
                var picker = new PickerActivity(root);
                string file = control.Value!["path"]!.GetValue<string>();
                string sha = control.Value["sha256"]!.GetValue<string>();
                string error = control.Key switch
                {
                    "case-collision" => "Duplicate prepared scene ZIP member:",
                    "missing" => "differs from its declared member set",
                    _ => "differs from its receipt:",
                };
                Refuses(() => picker.Document(file), error);
                string state = Path.Combine(root, "UserData");
                string inbox = Path.Combine(state, "editing", "kuid-inbox");
                Require(!Directory.EnumerateFiles(inbox, "*", SearchOption.AllDirectories).Any() &&
                    AndroidRouteStartup(stock, state) == stock && FileHash(file) == sha,
                    "A rejected scene archive changed its source or left a selectable package.");
            });
        }
    }

    private static void VerifyWithdrawnPickerCache(PickerActivity picker, bool useDocument, string folder,
        string document, string cachedView, string stock, string state, JsonNode row,
        Dictionary<string, string> saved, string output)
    {
        string map = row["map"]!.GetValue<string>();
        string digest = row["sceneSha256"]!.GetValue<string>();
        string inbox = Path.Combine(state, "editing", "kuid-inbox", "prepared-scenes");
        string queued = Path.Combine(inbox, ".queued", digest);
        string installed = Path.Combine(state, "local", "routes", "prepared-runtime98", "packages", digest);
        string cachedMap = Path.Combine(cachedView, "maps", map);
        string selector = Path.Combine(inbox, ".active", map);
        Require(FileHash(Path.Combine(queued, "scene.json")) == digest &&
            FileHash(Path.Combine(installed, "scene.json")) == digest && !File.Exists(selector),
            "The withdrawn exact package and cache are required for this regression.");
        string[] queuedBefore = BakedSnapshot(queued);
        string[] installedBefore = BakedSnapshot(installed);
        string[] viewBefore = BakedSnapshot(cachedMap);
        string viewRegistry = Path.Combine(cachedView, "manifest.json");
        string registryBefore = FileHash(viewRegistry);
        string[] InboxNames() => Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(inbox)!, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal).ToArray();
        string[] inboxBefore = InboxNames();
        string changedFolder = Path.Combine(output, map + "-changed");
        CopyTree(folder, changedFolder);
        string relative = "maps/" + map + "/manifest.json";
        string member = Path.Combine(changedFolder, relative);
        byte[] body = File.ReadAllBytes(member);
        body[0] ^= 1;
        File.WriteAllBytes(member, body);
        string memberHash = FileHash(member);
        Require(memberHash != FileHash(Path.Combine(folder, relative)) &&
            FileHash(Path.Combine(changedFolder, "scene.json")) == digest,
            "The changed fixture must retain its exact original receipt and change one member.");
        string changedSource = changedFolder;
        if (useDocument)
        {
            changedSource = changedFolder + ".zip";
            ZipFile.CreateFromDirectory(changedFolder, changedSource);
        }
        string[] rejectedInput = BakedSnapshot(changedSource);
        string diagnostic = "Prepared scene file differs from its receipt: " + relative;
        if (useDocument) Refuses(() => picker.Document(changedSource), diagnostic);
        else Refuses(() => picker.Folder(changedSource), diagnostic);
        Require(!File.Exists(selector) && InboxNames().SequenceEqual(inboxBefore) &&
            BakedSnapshot(changedSource).SequenceEqual(rejectedInput) &&
            BakedSnapshot(queued).SequenceEqual(queuedBefore) &&
            BakedSnapshot(installed).SequenceEqual(installedBefore) &&
            BakedSnapshot(cachedMap).SequenceEqual(viewBefore) && FileHash(viewRegistry) == registryBefore,
            "Refusing a changed selection altered the input, inbox, cache, or its active selection.");
        VerifyAuthoredSave(state, row, saved);
        RouteColdPhase(output, stock, state, row, saved, "after-cache-refusal", present: false);
        if (useDocument) picker.Document(document);
        else picker.Folder(folder);
        File.WriteAllText(Path.Combine(output, map + "-cache-verification.json"), JsonSerializer.Serialize(new
        {
            map, receiptSha256 = digest, transport = useDocument ? "ZIP" : "folder", changedMember = relative,
            changedMemberSha256 = memberHash, refusedSource = changedSource,
            unchangedSelectedInput = true, unchangedInbox = true, savedFiles = saved.Count,
            queuedCacheFiles = queuedBefore.Length, installedCacheFiles = installedBefore.Length,
            cachedMapFiles = viewBefore.Length, cachedRegistrySha256 = registryBefore, diagnostic,
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void VerifyAuthoredPair(string view, JsonNode row, bool present)
    {
        string map = row["map"]!.GetValue<string>();
        var menu = new TrainzLab.Engine.ShellMenuModel(view);
        var route = menu.Routes.SingleOrDefault(item => item.Id == map);
        if (!present)
        {
            Require(route is null, "The removed route remained in Routes after restart.");
            return;
        }
        Require(route is not null && route.SourceIdentity == row["routeKuid"]!.GetValue<string>(),
            "The prepared map did not retain its source identity.");
        var session = menu.Sessions(map).Single(item => item.AuthoredProfileId == row["session"]!.GetValue<string>());
        Require(session.SourceIdentity == row["profileKuid"]!.GetValue<string>() &&
            session.Name == row["profileTitle"]!.GetValue<string>() && session.Kind == "authored-profile" && session.State == "playable",
            "The paired playable session has a different authored identity or name.");
        string routeRoot = Path.Combine(view, "maps", map);
        Require(File.ReadAllText(Path.Combine(routeRoot, "prepared-runtime-origin98.json")) == row["sceneSha256"]!.GetValue<string>(),
            "The effective map lost its prepared scene link.");
        string bundle = Path.Combine(routeRoot, "surveyor", "bundles", row["session"]!.GetValue<string>());
        var wire = TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorEditorContent.LoadBundle(bundle).Bundle;
        var members = wire.EncodeFiles();
        Require(members.Count == 14 && wire.RouteId.ToString() == row["routeKuid"]!.GetValue<string>() &&
            wire.SessionId.ToString() == row["profileKuid"]!.GetValue<string>() &&
            Convert.ToHexString(SHA256.HashData(members["session/profile.dat"])).ToLowerInvariant() == row["datSha256"]!.GetValue<string>(),
            "The shared native reader did not retain the route/profile identity and DAT.");
    }

    private static void VerifyAuthoredSave(string state, JsonNode row, Dictionary<string, string> saved)
    {
        Require(saved.Count > 14, "The lifecycle test needs the real saved editor and Driver state.");
        foreach (var pair in saved)
            Require(FileHash(Path.Combine(state, pair.Key)) == pair.Value, "Route removal or restart changed save file " + pair.Key);
        string path = Path.Combine(state, row["checkpoint"]!.GetValue<string>());
        var checkpoint = TrainzLab.Engine.SnapshotStore.Load(path, out string error);
        Require(checkpoint is not null && FileHash(path) == row["checkpointSha256"]!.GetValue<string>(), error);
        Require(checkpoint.Identity?.PreparedRuntimeSceneSha256 == row["sceneSha256"]!.GetValue<string>() &&
            checkpoint.UserSession93?.Base.NativeProfileKuid == row["profileKuid"]!.GetValue<string>(),
            "The preserved Driver checkpoint lost its exact scene or authored profile.");
    }

    private static void RouteColdPhase(string output, string stock, string state, JsonNode row,
        Dictionary<string, string> saved, string phase, bool present)
    {
        string request = Path.Combine(output, row["map"]!.GetValue<string>() + "-" + phase + ".json");
        File.WriteAllText(request, JsonSerializer.Serialize(new { stock, state, row, saved, present }));
        var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add(typeof(Build98AndroidClassicSafProbe).Assembly.Location);
        start.ArgumentList.Add("--cold-route-pair");
        start.ArgumentList.Add(request);
        using var child = Process.Start(start)!;
        if (!child.WaitForExit(120_000))
        {
            child.Kill();
            throw new TimeoutException("Cold Android route startup exceeded 120 seconds.");
        }
        Require(child.ExitCode == 0, "Cold Android route startup did not verify " + phase + ".");
    }

    private static int ColdRoutePair(string request)
    {
        var item = JsonNode.Parse(File.ReadAllBytes(request))!;
        string state = item["state"]!.GetValue<string>();
        string view = AndroidRouteStartup(item["stock"]!.GetValue<string>(), state);
        VerifyAuthoredPair(view, item["row"]!, item["present"]!.GetValue<bool>());
        VerifyAuthoredSave(state, item["row"]!, item["saved"]!.Deserialize<Dictionary<string, string>>()!);
        Console.WriteLine("Cold Android route and profile lifecycle verified by process " + Environment.ProcessId);
        return 0;
    }
}
