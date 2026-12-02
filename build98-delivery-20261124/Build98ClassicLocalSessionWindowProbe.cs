using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.EditorIntegration;

internal static class Build98ClassicLocalSessionWindowProbe
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Name = "Classic session cold review";
    private const string Revised = "Classic session F2 review";
    private const string SiblingName = "Independent Classic session review";
    private const string Layer = "Local session layer review\0";
    private const string Locomotive = "-1:100861";
    private const string SessionTrainMember = "port/classic-session-train-controls";
    private const string RuleTitle = "Message Popup";
    private const string RuleAsset = "-18:1263:0";
    private const string RuleMessage = "The yard inspection is complete.";
    private const string WaitAsset = "122381:10016:1";
    private const string OrderedAsset = "-16:2033:0";
    private const string SimultaneousAsset = "-18:1201:0";
    private const int WaitSeconds = 2;
    private static readonly string[] AdditionalListTitles = ["Progressive List", "Random List", "Reset List"];
    private static readonly string[] AdditionalListClasses = ["ProgressiveListRule", "RandomListRule", "ResetListRule"];
    private static readonly string[] AdditionalListAssets = ["-18:1202:0", "-18:1203:0", "-18:1204:0"];
    private const string ProgressModeKey = "progressive-list-rule.progress-mode";
    private const int AdditionalWait = 8;
    private sealed record PlacedTrain(uint Id, byte Layer, string Name, string RecordSha256,
        string BankSha256, int Edge, float Distance, bool Flipped);
    private sealed record SiblingSession(string Id, string Folder, string Manifest);
    private sealed record PlacedRule(string SourceKey, string RuntimeSession, string PropertiesSha256, string Text,
        string? HierarchySha256 = null);
    private sealed record RuleSleep(int RuleIndex, uint Actor, long Sequence, float Duration);
    private sealed record ListCheckpoint(string[] RuleIds, int Progressive, int Random, RuleSleep[] Sleeps,
        int Browser, string RandomState);
    private sealed record DriverReceipt(int Process, string Assembly, string Save, string SaveSha, string Map,
        string RuntimeSession, string LocalId, string Manifest, ListCheckpoint Lists);
    private sealed record Receipt(int Process, string Map, string Assembly, string Descriptor,
        string Id, string Folder, string Manifest, Dictionary<string, string> Sources,
        PlacedTrain? Train = null, SiblingSession? Sibling = null, PlacedRule? Rule = null);

    public static int Main(string[] args)
    {
        string assets = Environment.GetEnvironmentVariable("B98_CLASSIC_LOCAL_SESSION_ASSETS")!;
        string state = Environment.GetEnvironmentVariable("B98_CLASSIC_LOCAL_SESSION_STATE")!;
        string map = Environment.GetEnvironmentVariable("B98_CLASSIC_LOCAL_SESSION_MAP")!;
        string phase = Environment.GetEnvironmentVariable("B98_CLASSIC_LOCAL_SESSION_PHASE") ?? "write";
        bool stockTest = Environment.GetEnvironmentVariable("B98_CLASSIC_LOCAL_SESSION_STOCK") == "1";
        bool ruleTest = Environment.GetEnvironmentVariable("B98_CLASSIC_LOCAL_SESSION_RULE") == "1";
        string hierarchy = Environment.GetEnvironmentVariable("B98_CLASSIC_LOCAL_SESSION_HIERARCHY") ?? "";
        bool additional = hierarchy == "additional";
        string? listTitle = hierarchy == "ordered" ? "Ordered List" : hierarchy == "simultaneous" ? "Simultaneous List" : null;
        string? listAsset = hierarchy == "ordered" ? OrderedAsset : hierarchy == "simultaneous" ? SimultaneousAsset : null;
        string stage = Environment.GetEnvironmentVariable("BUILD93_PAYLOAD")!;
        string output = args[1], step = "Initialize the owned visible window";
        string mapRoot = Path.Combine(assets, "maps", map);
        string descriptor = Path.Combine(mapRoot, "surveyor", "route-only.json");
        string stateEvidence = Path.Combine(state, "classic-local-session-check.json");
        string driverEvidence = Path.Combine(state, "classic-local-driver-rule-check.json");
        string saves = Path.Combine(state, "UserData", "local", "routes", "surveyor");
        string locators = Path.Combine(saves, "classic-sessions", map);
        string assemblyHash = Hash(typeof(TrainzLabWindow).Assembly.Location);
        var checks = new List<string>();
        PlacedTrain? authoredTrain = null;
        PlacedRule? authoredRule = null;
        int? deliveredBrowser = null;
        double? observedWait = null;
        ListCheckpoint? listCheckpoint = null;
        NativeTrackCoordinate? drivenFrom = null, drivenTo = null;
        TrainzLabWindow? window = null;
        string? error = null;
        try
        {
            Require(phase is "write" or "reopen" || (additional && phase == "resume-driver"), "Use write, reopen or additional-list resume-driver.");
            Require(hierarchy.Length == 0 || (ruleTest && (additional || listTitle is not null)), "Use ordered, simultaneous or additional as a local rule hierarchy.");
            Require(File.Exists(stateEvidence) == (phase != "write"), "Use fresh state for the writer or its exact reader state.");
            string descriptorHash = Hash(descriptor);
            using var source = JsonDocument.Parse(File.ReadAllBytes(descriptor));
            var sourceBundle = Path.Combine(assets, source.RootElement.GetProperty("profiles")[0].GetProperty("bundle").GetString()!);
            var hashes = Directory.GetFiles(Path.Combine(sourceBundle, "route"))
                .ToDictionary(path => Path.GetFileName(path), Hash, StringComparer.Ordinal);
            Dictionary<string, string> MapCheckpointHashes() => Directory.Exists(saves)
                ? Directory.EnumerateFiles(saves, "*-editor98*").ToDictionary(path => Path.GetFileName(path), Hash)
                : new();
            var beforeCheckpoints = MapCheckpointHashes();
            AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", stage + Path.DirectorySeparatorChar);
            _ = NativeLibrary.Load(Path.Combine(stage, "runtimes", "win-x64", "native", "glfw3.dll"));
            window = new TrainzLabWindow(new EngineOptions
            {
                AssetsDir = assets, StateDir = state, LogDir = Path.Combine(output, "logs"), ShellMode = true,
                ShellWidth = 1380, ShellHeight = 720, Vm = true, Hidden = true
            });
            Show(window);
            window.Context.MakeCurrent();
            Call(window, "OnLoad");
            Call(window, "ShellFocusChanged", true, false);
            var preferences = Get(window, "_shellSettings")!;
            preferences.GetType().GetProperty("AutoPauseOnFocusLoss", Members)!.SetValue(preferences, false);
            var timer = Stopwatch.StartNew();
            var frame = new FrameEventArgs(1d / 30d);
            string State() => Get(window, "_shellState")!.ToString()!;
            string Message() => (string?)Get(window, "_shellMessage") ?? "";
            void Pump()
            {
                if (timer.Elapsed > TimeSpan.FromSeconds(260))
                    throw new TimeoutException($"{step} timed out in {State()}. {Message()}");
                GLFW.PollEvents();
                Call(window, "OnUpdateFrame", frame);
                Call(window, "OnRenderFrame", frame);
                if (State() == "Error" || Message().Contains("refused:", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"{step} refused. {Message()}");
                if (State() == "Loading") System.Threading.Thread.Sleep(1);
            }
            void Until(string label, Func<bool> ready)
            {
                step = label;
                timer.Restart();
                while (!ready()) Pump();
            }
            object? Control(string id)
            {
                Call(window, "LayoutShellControls");
                return ((IEnumerable)Get(window, "_shellControls")!).Cast<object>()
                    .SingleOrDefault(item => Equals(Get(item, "Id"), id));
            }
            void Click(string id)
            {
                Require(Control(id) is { } item && Equals(Get(item, "Enabled"), true), $"Missing enabled {id}. {Message()}");
                Call(window, "ShellSyntheticClick", id);
            }
            object Dialog() => Get(window, "_svDialog96") ?? throw new InvalidDataException("The Surveyor dialog did not open.");
            object[] DialogRows(string member) => ((IEnumerable)Get(Dialog(), member)!).Cast<object>().ToArray();
            int Element(string member, string value)
            {
                var definition = Get(Dialog(), "Def")!;
                int index = Array.FindIndex(((IEnumerable)Get(definition, "Elements")!).Cast<object>().ToArray(),
                    row => Equals(Get(row, member), value));
                Require(index >= 0, $"The {Get(definition, "Name")} dialog lacks {value}.");
                return index;
            }
            void DialogClick(string key) => Click("editor-host:sv96dlg:" + key);
            void DialogButton(string command) => DialogClick("b" + Element("Com", command));
            void DialogRow(string key, int row)
            {
                string id = "editor-host:sv96dlg:l" + Element("Key", key) + ":" + row;
                if (Control(id) is null)
                {
                    object dialog = Dialog();
                    dialog.GetType().GetField("ListScroll", Members)!.SetValue(dialog, row);
                }
                Click(id);
            }
            string[] RuleTitles() => DialogRows("RuleRows98").Select(row => (string)Get(row, "Title")!).ToArray();
            void AddRule(string title)
            {
                DialogButton("BADD");
                var names = (string[])((IDictionary)Get(Dialog(), "Options")!)["EDIT"]!;
                string[] supported = ["Ordered List", "Simultaneous List", RuleTitle, "Wait"];
                string[] expected = additional ? supported.Concat(AdditionalListTitles).ToArray()
                    : listTitle is null ? [RuleTitle] : supported;
                Require(names.ToHashSet(StringComparer.Ordinal).SetEquals(expected) && names.Length == expected.Length,
                    "The Classic rule picker offered unsupported or unavailable rules: " + string.Join(", ", names));
                DialogRow("EDIT", Array.IndexOf(names, title));
                DialogClick("ok");
            }
            void EditWait(int seconds)
            {
                DialogButton("BEDT");
                DialogClick("property:time");
                Require(Equals(Get(Get(Dialog(), "Def")!, "Name"), "PropEditValue"), "Wait did not open the native duration editor.");
                for (int i = 0; i < seconds; i++) DialogButton("INCV");
                DialogClick("ok");
                DialogClick("ok");
            }
            string[] ExpectedRuleTitles() => additional
                ? [AdditionalListTitles[0], "Wait", "Wait", AdditionalListTitles[1], "Wait", "Wait", AdditionalListTitles[2], "Wait", RuleTitle]
                : listTitle is null ? [RuleTitle] : [listTitle, "Wait", RuleTitle];
            void AuthorAdditionalLists()
            {
                for (int i = 0; i < AdditionalListTitles.Length; i++)
                {
                    int root = i * 3;
                    if (i > 0) DialogRow("LIST", root - 3);
                    AddRule(AdditionalListTitles[i]);
                    DialogRow("LIST", root);
                    if (i == 0)
                    {
                        DialogButton("BEDT");
                        DialogClick("property:" + ProgressModeKey);
                        DialogClick("ok");
                    }
                    AddRule("Wait");
                    DialogRow("LIST", root + 1);
                    DialogButton("BMRT");
                    EditWait(AdditionalWait);
                    if (i == 2) continue;
                    AddRule("Wait");
                    DialogRow("LIST", root + 2);
                    EditWait(AdditionalWait + 1);
                }
            }
            void Pass(string label)
            {
                checks.Add(label);
                Console.WriteLine("PASS " + label);
            }
            void Routes()
            {
                Until("Open the main menu", () => State() == "MainMenu" && Control("main-routes") is not null);
                Click("main-routes");
                Until("Find the admitted Classic route", () => State() == "Routes" && Control("route-" + map) is not null);
                Click("route-" + map);
            }
            void Sessions()
            {
                Routes();
                Click("routes-sessions");
                Until("Open Sessions", () => State() == "Sessions");
            }
            ShellSession Select(string id)
            {
                string row = "session-classic-local-session:" + id;
                Until("Find the saved local session", () => Control(row) is not null);
                Click(row);
                return (ShellSession)Get(window, "_browserSession")!;
            }
            Receipt Read(string id)
            {
                using var locator = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(locators, id + ".json")));
                string folder = locator.RootElement.GetProperty("folder").GetString()!;
                string manifest = locator.RootElement.GetProperty("manifestSha256").GetString()!;
                string envelope = Path.Combine(saves, folder);
                Require(Hash(Path.Combine(envelope, "surveyor93.json")) == manifest, "The locator does not pin the actual save.");
                Require(!File.Exists(Path.Combine(envelope, "native", "session", "profile.dat")), "Local Session introduced a native DAT.");
                Require(hashes.Where(row => row.Key != "mapfile.bmk").All(row =>
                    Hash(Path.Combine(envelope, "native", "route", row.Key)) == row.Value), "Local Session changed a native map input.");
                return new(Environment.ProcessId, map, assemblyHash, descriptorHash, id, folder, manifest, hashes);
            }
            void Save()
            {
                Click("editor-host:sv93-menu");
                Click("editor-host:sv93-menu:save");
                Until("Publish the local session through ordinary Save", () => Message().Contains("Local session saved.", StringComparison.Ordinal));
            }
            PlacedTrain ReadTrain(SurveyorEditorSession editor, uint id)
            {
                var train = editor.NativeTrains93.Single(row => row.Key.Session && row.Key.Id == id);
                var car = train.Vehicles.Single();
                var preview = (NativeVehicleSceneProjection93)Get(editor, "SurveyorTrainProjection98")!;
                var rendered = preview.Members.Single(row => row.Source.Member == SessionTrainMember);
                var authority = editor.Authoring93.Snapshot().TrainAuthoring93!;
                var bank = (byte[]?)Get(authority, "LocalSessionTrainBank98");
                Require(bank is { Length: > 0 } && HashBytes(bank) == authority.ProfileSha256 &&
                    rendered.Source.TrainId == id && rendered.Source.Coordinate == car.Coordinate && rendered.Source.Name == car.Name &&
                    $"{car.Resource.User}:{car.Resource.Content}" == Locomotive && car.Layer >= 128,
                    "The local train bank and Surveyor preview did not bind the same admitted vehicle.");
                return new(id, car.Layer, car.Name, train.Sha256, authority.ProfileSha256,
                    car.Coordinate.Edge, car.Coordinate.Distance, car.Coordinate.Flipped);
            }
            PlacedRule ReadRule(SurveyorAuthoringDocument93 document)
            {
                var rule = document.Rules.Single(row => row.Kuid == "-18:1263");
                var graph = document.RuleGraph ?? throw new InvalidDataException("The local rule graph is absent.");
                var node = graph.Nodes.Single(row => row.SourceKey == rule.SourceKey);
                string id = "classic-local-rules-" + document.ClassicLocalSessionId98;
                Require(graph.RuntimeSessionId == id && graph.RuntimeRouteId == map &&
                    graph.OriginalEntry.GetProperty("rules").GetArrayLength() == 0 &&
                    node.UserAdded && node.TemplateIndex == -1 && node.GlobalRule98 == RuleAsset &&
                    node.Children.Length == 0 &&
                    rule.SourceKey == node.SourceKey && rule.SourceKey.StartsWith("user-rules/", StringComparison.Ordinal) &&
                    rule.Kuid == "-18:1263" && rule.SourceOffset == -1 && rule.SourceRecordId is null &&
                    rule.Instance.GetProperty("mode")[0].GetInt32() == 0 &&
                    document.MessagePopupText98 == RuleMessage,
                    "The custom text or the local rule identity differs from the authored graph.");
                string? hierarchyHash = null;
                if (additional)
                {
                    int[] roots = [0, 3, 6];
                    Require(document.Rules.Length == 9 && graph.Nodes.Length == 9 &&
                        graph.RootOrder!.SequenceEqual(roots) && graph.Nodes.All(row => row.UserAdded && row.TemplateIndex == -1) &&
                        document.Rules.All(row => row.SourceOffset == -1 && row.SourceRecordId is null) &&
                        document.Rules[0].Instance.GetProperty(ProgressModeKey)[0].GetInt32() == 1 &&
                        document.Rules[3].Instance.GetProperty("random-list-rule.random-child")[0].GetInt32() == 0,
                        "The authored additional-list graph or its stock property defaults changed.");
                    for (int i = 0; i < roots.Length; i++)
                    {
                        int index = roots[i];
                        var root = graph.Nodes[index];
                        var first = graph.Nodes[index + 1];
                        var second = graph.Nodes[index + 2];
                        Require(root.GlobalRule98 == AdditionalListAssets[i] && root.Parent is null &&
                            root.Children.SequenceEqual(new[] { index + 1, index + 2 }) &&
                            first.GlobalRule98 == WaitAsset && first.Parent == index && first.Children.Length == 0 &&
                            second.GlobalRule98 == (i == 2 ? RuleAsset : WaitAsset) && second.Parent == index &&
                            second.Children.Length == 0 &&
                            document.Rules[index + 1].Instance.GetProperty("time")[0].GetInt32() == AdditionalWait &&
                            (i == 2 || document.Rules[index + 2].Instance.GetProperty("time")[0].GetInt32() == AdditionalWait + 1),
                            "The saved list children, parent, mode or Wait duration changed.");
                    }
                    hierarchyHash = HashBytes(JsonSerializer.SerializeToUtf8Bytes(new { graph.Nodes, graph.RootOrder, document.Rules }));
                }
                else if (listTitle is null)
                    Require(graph.Nodes.Length == 1 && node.RuntimeIndex == 0 && node.Parent is null, "The message rule was not the only root.");
                else
                {
                    var root = graph.Nodes[0];
                    var wait = graph.Nodes[1];
                    Require(document.Rules.Length == 3 && graph.Nodes.Length == 3 && graph.RootOrder!.SequenceEqual(new[] { 0 }) &&
                        root.GlobalRule98 == listAsset && root.Parent is null && root.Children.SequenceEqual(new[] { 1, 2 }) &&
                        wait.GlobalRule98 == WaitAsset && wait.Parent == 0 && wait.Children.Length == 0 &&
                        node.RuntimeIndex == 2 && node.Parent == 0 &&
                        graph.Nodes.All(row => row.UserAdded && row.TemplateIndex == -1) &&
                        document.Rules.All(row => row.SourceOffset == -1 && row.SourceRecordId is null) &&
                        document.Rules[1].Instance.GetProperty("time")[0].GetInt32() == WaitSeconds &&
                        document.Rules[1].Instance.GetProperty("variation")[0].GetInt32() == 0,
                        "The saved rule tree, child order or Wait properties changed.");
                    hierarchyHash = HashBytes(JsonSerializer.SerializeToUtf8Bytes(new
                        { graph.Nodes, graph.RootOrder, document.Rules }));
                }
                return new(rule.SourceKey, id, HashBytes(Encoding.UTF8.GetBytes(rule.Instance.GetRawText())),
                    RuleMessage, hierarchyHash);
            }
            SourceSessionBrowser83[] VisibleLocalPopups(GslHost host) => host.SessionBrowsers83
                .Where(item => item.Visible && item.Owner == "MessagePopupRule").ToArray();
            RuleSleep[] NativeSleeps(GslHost host, string session) => ((IDictionary)Get(host, "directWaitSleeps89")!).Values
                .Cast<object>().Where(row => Equals(Get(row, "SessionId"), session))
                .Select(row => new RuleSleep((int)Get(row, "RuleIndex")!, (uint)Get(row, "Actor")!,
                    (long)Get(row, "Sequence")!, (float)Get(row, "Duration")!))
                .OrderBy(row => row.RuleIndex).ToArray();
            ListCheckpoint ReadLiveLists(GslHost host, string session, string manifest)
            {
                var local = host.DirectSessionRuntime83!.Sessions[session];
                var defaults = host.DirectSessionRuntime83!.Sessions[host.RouteQuickDrive115!.RuntimeId];
                var roots = local.Entry.Roots.ToArray();
                Require(local.Entry.DataSha256 == manifest && roots.SequenceEqual(new[] { 0, 3, 6 }) &&
                    roots.Select(index => local.Entry.Rule(index)!.ScriptClass).SequenceEqual(AdditionalListClasses) &&
                    local.Entry.Rules.All(rule => rule.RecordId is null) && defaults.Entry.RuleCount == 5 &&
                    local.Rules.Values.All(rule => rule.State is not (CompiledSessionRuleState83.Refused or CompiledSessionRuleState83.Faulted)),
                    "Driver did not bind the same saved list roots and route defaults.");
                var rules = local.Rules.Values.OrderBy(row => row.RuleIndex).ToArray();
                int progression = (int)rules[0].Locals[11].FloatValue!.Value;
                int random = (int)rules[3].Locals[11].FloatValue!.Value;
                var owners = NativeSleeps(host, session);
                var popup = VisibleLocalPopups(host).Single();
                var browser = ((IDictionary)Get(host, "directBrowsers83")!)[popup.Id]!;
                var native = Get(window, "_nativeSession")!;
                var randomOwner = (NativeSessionRandom)Get(native, "_random")!;
                var nativeRng = randomOwner.CaptureOriginal() ?? throw new InvalidDataException("The native RNG stream is absent.");
                Require(rules.Length == 9 && progression == 0 && random is 0 or 1 &&
                    Get(host, "CompiledSessionRandomInteger98") is Delegate producer &&
                    ReferenceEquals(producer.Target, native) &&
                    owners.Select(row => row.RuleIndex).SequenceEqual(new[] { 1, 4 + random, 7 }) &&
                    owners.All(row => row.Actor is > 0 and < uint.MaxValue && row.Sequence > 0 &&
                        row.Duration == (row.RuleIndex == 5 ? AdditionalWait + 1 : AdditionalWait) &&
                        host.DirectSessionActorKey83(row.Actor) == rules[row.RuleIndex].Id) &&
                    owners.Select(row => row.Actor).Distinct().Count() == owners.Length &&
                    rules[2].State == CompiledSessionRuleState83.Dormant &&
                    rules[5 - random].State == CompiledSessionRuleState83.Dormant &&
                    popup.Html.Contains(RuleMessage, StringComparison.Ordinal) &&
                    Equals(Get(browser, "Checkpoint"), "authored-browser:" + session + ":8"),
                    "The progressive, random or reset children did not remain independently owned.");
                return new(rules.Select(row => row.Id).ToArray(), progression, random, owners, popup.Id,
                    HashBytes(JsonSerializer.SerializeToUtf8Bytes(nativeRng)));
            }

            if (phase == "resume-driver")
            {
                var saved = JsonSerializer.Deserialize<DriverReceipt>(File.ReadAllBytes(driverEvidence))!;
                string checkpointAssembly = Environment.GetEnvironmentVariable("B98_CLASSIC_LOCAL_CHECKPOINT_ASSEMBLY") ?? assemblyHash;
                Require(saved.Process != Environment.ProcessId && saved.Assembly == checkpointAssembly &&
                    saved.Map == map && saved.SaveSha == Hash(saved.Save), "Cold Driver requires the exact save and a new process.");
                var driverDocument = SnapshotStore.Load(saved.Save, out string refusal)
                    ?? throw new InvalidDataException(refusal);
                bool unverifiedRefused = false;
                try { _ = NormalSavedIdentities.Validate(driverDocument); }
                catch (InvalidDataException rejected) when (rejected.Message == "Saved identity ceiling without saved identities")
                { unverifiedRefused = true; }
                Require(unverifiedRefused, "The edited empty fleet identity floor was admitted without its reconstructed source.");
                Pass("The same saved empty-fleet ceiling is refused without its reconstructed source");
                Until("Open the ordinary main menu", () => State() == "MainMenu" && Control("main-saved") is not null);
                Click("main-saved");
                Until("Saved Sessions lists the authored Driver checkpoint", () => Control("saved-row-0") is not null);
                Click("saved-row-0");
                Click("saved-resume");
                Until("Ordinary Resume restores the local session in a fresh Driver process",
                    () => State() == "Paused" && Get(window, "_lastShellRestoreSucceeded83") is true);
                var resumed = (GslHost)Get(window, "_gslHost")!;
                listCheckpoint = ReadLiveLists(resumed, saved.RuntimeSession, saved.Manifest);
                var driver = ((Scene)Get(window, "_scene")!).Assets;
                var native = (NativeNormalSession)Get(window, "_nativeSession")!;
                Require(driver.RouteQuickDrive115 is not null && driver.AuthoredSession is null &&
                    Equals(Get(Get(driver, "RoutePlaytest98")!, "LocalSessionId98"), saved.LocalId) &&
                    saved.Lists.RuleIds.SequenceEqual(listCheckpoint.RuleIds) &&
                    saved.Lists.Random == listCheckpoint.Random && saved.Lists.Progressive == listCheckpoint.Progressive &&
                    saved.Lists.Sleeps.SequenceEqual(listCheckpoint.Sleeps) && saved.Lists.Browser == listCheckpoint.Browser &&
                    saved.Lists.RandomState == listCheckpoint.RandomState &&
                    native.ObjectIdentities.Identities.OrderBy(row => row.Key, StringComparer.Ordinal)
                        .SequenceEqual(driverDocument.Native!.World.ObjectIdentities.OrderBy(row => row.Key, StringComparer.Ordinal)) &&
                    Hash(saved.Save) == saved.SaveSha,
                    "Cold Driver changed a native actor, scheduler selection, browser identity or checkpoint bytes.");
                Pass(step);
                Pass("Cold Driver preserves all rule IDs, three native Wait actors and the same single active browser");
                Click($"session-browser83-{listCheckpoint.Browser}-close");
                Call(window, "ResumeShell", "Continue the restored list lifecycles");
                Until("Reset List restarts the acknowledged child through a new stock browser", () =>
                    VisibleLocalPopups(resumed).Any(browser => browser.Id != listCheckpoint.Browser));
                var repeated = VisibleLocalPopups(resumed).Single();
                Require(repeated.Id > listCheckpoint.Browser && repeated.Html.Contains(RuleMessage, StringComparison.Ordinal),
                    "Reset List did not restart its original message child.");
                Pass(step);
            }
            else if (phase == "write")
            {
                Sessions();
                Click("browser-create");
                Until("Create Session opens Surveyor", () => State() == "Surveyor");
                Pump();
                var editor = (SurveyorEditorSession)Get(window, "_surveyorEditor90")!;
                var original = editor.Authoring93.Snapshot();
                string id = (string)Get(original, "ClassicLocalSessionId98")!;
                Require(Guid.TryParseExact(id, "N", out _) && !editor.AllowsRouteEditing && editor.AllowsSessionEditing &&
                    original.SessionProperties.Name == "New Session" && original.RuleGraph is null &&
                    Get(Get(window, "_surveyorCurrentContent90")!, "AuthoringEnvelope93") is null,
                    "Fresh local authoring did not start with its own session identity and empty rules.");
                Pass(step);
                var recovery = new SurveyorRecoveryContext93(original.RouteId, original.SessionId, original.SourceSha256, id);
                var routeRecovery = new SurveyorRecoveryContext93(original.RouteId, original.SessionId, original.SourceSha256);
                var otherSession = recovery with { ClassicLocalSessionId98 = Guid.NewGuid().ToString("N") };
                recovery.Require(original);
                Require(recovery.Key != routeRecovery.Key && recovery.Key != otherSession.Key,
                    "Two Classic editor drafts share a recovery directory.");
                Pass("Local session and route drafts have independent recovery keys");
                if (ruleTest)
                {
                    step = "Open the normal Edit Session rule editor for a new local session";
                    Click("editor-host:sv93-session");
                    Require(Equals(Get(Get(Dialog(), "Def")!, "Name"), "ProfileEdit") && DialogRows("RuleRows98").Length == 0 &&
                        editor.Authoring93.Snapshot().RuleGraph is null, "The new local session did not open an empty, uncommitted rule draft.");
                    Pass(step);
                    if (additional)
                    {
                        step = "Add and edit all three additional lists and their distinct Wait children";
                        AuthorAdditionalLists();
                        Pass(step);
                    }
                    else if (listTitle is not null)
                    {
                        step = "Author the list and its native Wait child through normal Add, Indent and Properties";
                        AddRule(listTitle);
                        DialogRow("LIST", 0);
                        AddRule("Wait");
                        DialogRow("LIST", 1);
                        DialogButton("BMRT");
                        EditWait(WaitSeconds);
                        Require(RuleTitles().SequenceEqual(new[] { listTitle, "Wait" }), "The authored list lost its Wait child.");
                        Pass(step);
                    }
                    step = "Add the installed Message Popup and enter the local session message through its Properties dialog";
                    string[] expectedRows = ExpectedRuleTitles();
                    AddRule(RuleTitle);
                    Require(RuleTitles().SequenceEqual(expectedRows),
                        "The ordinary Add dialog did not add Message Popup.");
                    DialogRow("LIST", expectedRows.Length - 1);
                    DialogButton("BEDT");
                    Require(Equals(Get(Get(Dialog(), "Def")!, "Name"), "Properties"), "Message Popup did not open its native properties.");
                    DialogClick("property:message-popup/mode/0");
                    DialogClick("property:message-popup/custom-text");
                    Require(Equals(Get(Dialog(), "Focus"), "message-popup/custom-text"), "Message Popup text field did not get focus.");
                    Call(window, "HandleSurveyorDialogText96", RuleMessage);
                    DialogClick("ok");
                    DialogClick("ok");
                    authoredRule = ReadRule(editor.Authoring93.Snapshot());
                    Pass(step);
                }
                editor.Authoring93.SetProperties(SurveyorScope93.Session, new(Name, "Locally authored Classic session."));
                editor.RenameLayer(editor.SnapshotBundle().SessionLayers.Layers.First().Slot, Encoding.UTF8.GetBytes(Layer));
                if (stockTest)
                {
                    step = "Place independently admitted stock on the active session layer";
                    var stock = editor.NativeStockPalette93.First(row =>
                        $"{row.Vehicle.Resource.User}:{row.Vehicle.Resource.Content}" == Locomotive);
                    var slot = editor.SnapshotBundle().SessionLayers.Layers.First().Slot;
                    var placed = editor.PlaceNativeStock93(stock.Key, PlacementFront(map, mapRoot), slot);
                    Require(placed.Session, "The placed train entered the route bank.");
                    editor.RenameNativeTrainVehicle93(placed, 0, "Session locomotive review");
                    authoredTrain = ReadTrain(editor, placed.Id);
                    Require(authoredTrain.Layer == slot, "The placed train lost its selected session layer.");
                    Pass(step);
                }
                Save();
                var receipt = Read(id);
                Pass("Save writes the local layer envelope and its separate manifest locator");
                if (stockTest || ruleTest)
                {
                    var saved = SurveyorAuthoringStore93.Open(Path.Combine(saves, receipt.Folder));
                    if (stockTest)
                        Require(Get(saved.TrainAuthoring93!, "LocalSessionTrainBank98") is byte[] savedBank &&
                            HashBytes(savedBank) == authoredTrain!.BankSha256, "Save did not publish the exact local train bank.");
                    if (ruleTest)
                    {
                        Require(ReadRule(saved) == authoredRule, "Save did not pin the exact player-owned rule and text.");
                        Pass("Save retains the exact local rule identity, properties and session text without a native profile");
                    }
                    Call(window, "ReturnToMenu");
                    Sessions();
                    Click("browser-create");
                    Until("Create an independent sibling session", () => State() == "Surveyor");
                    var sibling = (SurveyorEditorSession)Get(window, "_surveyorEditor90")!;
                    var siblingDocument = sibling.Authoring93.Snapshot();
                    Require(siblingDocument.ClassicLocalSessionId98 is not null && siblingDocument.ClassicLocalSessionId98 != id &&
                        sibling.NativeTrains93.All(train => !train.Key.Session) &&
                        siblingDocument.Rules.Length == 0 && siblingDocument.RuleGraph is null &&
                        siblingDocument.MessagePopupText98 is null, "A different local session inherited local stock or rules.");
                    sibling.Authoring93.SetProperties(SurveyorScope93.Session, new(SiblingName, "Independent local authoring."));
                    Save();
                    var savedSibling = Read(siblingDocument.ClassicLocalSessionId98!);
                    receipt = receipt with { Train = authoredTrain, Rule = authoredRule,
                        Sibling = new(savedSibling.Id, savedSibling.Folder, savedSibling.Manifest) };
                    Pass("A second local session saves with its own identity and no inherited edits");
                }
                File.WriteAllBytes(stateEvidence, JsonSerializer.SerializeToUtf8Bytes(receipt));
            }
            else
            {
                Sessions();
                var prior = JsonSerializer.Deserialize<Receipt>(File.ReadAllBytes(stateEvidence))!;
                Require(stockTest == (prior.Train is not null) && ruleTest == (prior.Rule is not null) &&
                    (stockTest || ruleTest) == (prior.Sibling is not null), "Use the writer's exact fixture mode.");
                var before = Read(prior.Id);
                Require(prior.Process != before.Process && prior.Map == before.Map && prior.Assembly == before.Assembly &&
                    prior.Descriptor == before.Descriptor && prior.Folder == before.Folder && prior.Manifest == before.Manifest &&
                    prior.Sources.OrderBy(item => item.Key).SequenceEqual(before.Sources.OrderBy(item => item.Key)),
                    "The cold load differs from the writer's exact stage or source checkpoint.");
                Require(Select(prior.Id).Name == Name, "The named local session is missing from the ordinary Sessions list.");
                Pass("A separate process lists the local session under its exact route");
                Click("browser-edit");
                Until("The ordinary Edit Session opens the published envelope", () => State() == "Surveyor");
                Pump();
                var editor = (SurveyorEditorSession)Get(window, "_surveyorEditor90")!;
                var authoring = editor.Authoring93.Snapshot();
                Require(authoring.SessionProperties.Name == Name && Equals(Get(authoring, "ClassicLocalSessionId98"), prior.Id) &&
                    editor.SnapshotBundle().SessionLayers.Layers.First().NameBytes.AsSpan().SequenceEqual(Encoding.UTF8.GetBytes(Layer)),
                    "The reopened editor lost the saved local settings or working layer.");
                Pass(step);
                if (stockTest)
                {
                    authoredTrain = ReadTrain(editor, prior.Train!.Id);
                    Require(authoredTrain == prior.Train, "Cold Edit Session changed the exact train, source coordinate, layer or bank bytes.");
                    Pass("Cold Edit Session replays, displays and preserves the exact saved TrainControls record");
                }
                if (ruleTest)
                {
                    step = "Cold Edit Session restores the same Message Popup and displays its saved text";
                    authoredRule = ReadRule(authoring);
                    Require(authoredRule == prior.Rule, "Cold Edit Session changed the saved local rule.");
                    Click("editor-host:sv93-session");
                    string[] expectedRows = ExpectedRuleTitles();
                    Require(RuleTitles().SequenceEqual(expectedRows),
                        "The saved local rule is missing from the normal rule list.");
                    DialogRow("LIST", expectedRows.Length - 1);
                    DialogButton("BEDT");
                    var field = ((IDictionary)Get(Dialog(), "Edit")!)["message-popup/custom-text"]!;
                    Require(Equals(Get(field, "Text"), RuleMessage), "The reopened rule does not display the saved text.");
                    DialogClick("footer-cancel");
                    DialogClick("footer-cancel");
                    Pass(step);
                }
                editor.Authoring93.SetProperties(SurveyorScope93.Session, new(Revised, authoring.SessionProperties.Description));
                Click("editor-host:sv93-driver");
                Until("Ordinary F2 saves the local edit and opens Driver", () => State() is "Driver" or "Paused");
                Pump();
                var current = Read(prior.Id);
                var scene = (Scene)Get(window, "_scene")!;
                var driverSave = Get(scene.Assets, "RoutePlaytest98")!;
                Require(current.Folder != before.Folder &&
                    scene.Assets.MapId == map && scene.Assets.AuthoredSession is null &&
                    Equals(Get(driverSave, "LocalSessionId98"), prior.Id) && Equals(Get(driverSave, "ManifestSha256"), current.Manifest) &&
                    Equals(Get(Get(window, "_shellSession")!, "Name"), Revised),
                    "F2 did not bind the new exact local publication to Driver.");
                Pass(step);
                if (additional)
                {
                    var host = (GslHost)Get(window, "_gslHost")!;
                    Until("F2 schedules three different native Wait actors and the reset list's popup",
                        () => NativeSleeps(host, authoredRule!.RuntimeSession).Length == 3 && VisibleLocalPopups(host).Length == 1);
                    listCheckpoint = ReadLiveLists(host, authoredRule!.RuntimeSession, current.Manifest);
                    Pass(step);
                    step = "Save the live lists with their exact graph, current choice and native actors";
                    string path = (string)Get(window, "ShellSavePath")!;
                    Require(Call(window, "SaveShellSession") is true, Message());
                    var saved = SnapshotStore.Load(path, out string saveError);
                    Require(saved?.RoutePlaytest98 is { } stamp && stamp.ManifestSha256 == current.Manifest &&
                        stamp.LocalSessionId98 == prior.Id && saved.UserSession93 is null &&
                        saved.Native?.World.OriginalRandom is { } rng &&
                        HashBytes(JsonSerializer.SerializeToUtf8Bytes(rng)) == listCheckpoint.RandomState, saveError);
                    var written = new DriverReceipt(Environment.ProcessId, assemblyHash, path, Hash(path), map,
                        authoredRule.RuntimeSession, prior.Id, current.Manifest, listCheckpoint);
                    File.WriteAllBytes(driverEvidence, JsonSerializer.SerializeToUtf8Bytes(written));
                    Pass(step);
                }
                else if (ruleTest)
                {
                    var host = (GslHost)Get(window, "_gslHost")!;
                    var runtime = host.DirectSessionRuntime83!;
                    var local = runtime.Sessions[authoredRule!.RuntimeSession];
                    var defaults = runtime.Sessions[host.RouteQuickDrive115!.RuntimeId];
                    var run = local.Rules.Values.Single(row => row.ClassName == "MessagePopupRule");
                    var descriptorRule = local.Entry.Rules.Single(row => row.ScriptClass == "MessagePopupRule");
                    Require(local.Entry.DataSha256 == current.Manifest && local.Entry.MessagePopupText98 == RuleMessage &&
                        descriptorRule.RecordId is null && descriptorRule.ScriptClass == "MessagePopupRule" &&
                        defaults.Entry.RuleCount == 5 && defaults.Entry.Rule(3)?.ScriptClass == "QuickDrive" &&
                        defaults.Entry.MessagePopupText98 is null, "Driver did not preserve separate default and local rule owners.");
                    SourceSessionBrowser83[] Popups() => host.SessionBrowsers83
                        .Where(item => item.Visible && item.Owner == "MessagePopupRule").ToArray();
                    var wait = local.Rules.Values.SingleOrDefault(row => row.ClassName == "Wait");
                    var list = listTitle is null ? null : local.Rules.Values.Single(row => row.RuleIndex == 0);
                    if (list is not null)
                    {
                        Require(wait is not null && run.ParentId == list.Id && wait.ParentId == list.Id &&
                            local.Entry.Roots.SequenceEqual(new[] { 0 }) && local.Entry.Rule(0)!.Children.SequenceEqual(new[] { 1, 2 }),
                            "Driver lost the exact native rule hierarchy or child order.");
                        var sleepers = (IDictionary)Get(host, "directWaitSleeps89")!;
                        Until("The local Wait enters the native frame scheduler", () => sleepers.Count > 0);
                        var sleeper = sleepers.Values.Cast<object>().Single(row => Equals(Get(row, "SessionId"), authoredRule.RuntimeSession));
                        observedWait = Convert.ToDouble(Get(sleeper, "Duration"));
                        Require(observedWait == WaitSeconds && wait.State == CompiledSessionRuleState83.Waiting,
                            "The native Wait did not own the authored positive duration.");
                        if (hierarchy == "ordered")
                            Require(run.State == CompiledSessionRuleState83.Dormant && Popups().Length == 0,
                                "Ordered List started the message before Wait finished.");
                        else
                            Until("Simultaneous List displays the message while its Wait is active",
                                () => Popups().Length == 1 && wait.State == CompiledSessionRuleState83.Waiting);
                        Pass(step);
                    }
                    Until("Exactly one real Driver browser presents the local rule's message", () => Popups().Length > 0);
                    var popup = Popups().Single();
                    string checkpoint = $"authored-browser:{authoredRule.RuntimeSession}:{run.RuleIndex}";
                    if (hierarchy == "ordered")
                        Require(wait!.State == CompiledSessionRuleState83.Ended, "The message appeared before native Wait retired.");
                    var browser = ((IDictionary)Get(host, "directBrowsers83")!)[popup.Id]!;
                    Require(Equals(Get(browser, "Checkpoint"), checkpoint) && popup.Asset == "-18:1263" &&
                        popup.File == "msgbox.html" && popup.Html.Contains(RuleMessage, StringComparison.Ordinal) &&
                        run.State == CompiledSessionRuleState83.Waiting, "The native browser did not receive the local text or wait owner.");
                    string button = $"session-browser83-{popup.Id}-close";
                    Until("Driver draws the Message Popup acknowledgement button", () => Control(button) is not null);
                    deliveredBrowser = popup.Id;
                    Pass("F2 displays the exact local message once through the stock Driver browser");
                    Click(button);
                    if (State() == "Paused") Call(window, "ResumeShell", "Classic local rule acknowledgement review");
                    Until("Acknowledgement ends the saved local rule", () => run.State == CompiledSessionRuleState83.Ended);
                    if (list is not null)
                    {
                        Until("Both authored children and their list finish through their owners",
                            () => wait!.State == CompiledSessionRuleState83.Ended && list.State == CompiledSessionRuleState83.Ended);
                        Pass(step);
                    }
                    for (int i = 0; i < 75; i++)
                    {
                        Pump();
                        Require(Popups().Length == 0, "Driver delivered the acknowledged local message again.");
                    }
                    Require(host.SessionBrowsers83.Where(item => item.Owner == "MessagePopupRule")
                        .Select(item => item.Id).SequenceEqual(new[] { popup.Id }),
                        "The stock browser has more than one delivery identity for this local message.");
                    Pass("Ordinary Driver acknowledgement retires the local rule without redelivery");
                }
                if (stockTest)
                {
                    step = "Resolve the same native session consist in F2 Driver";
                    var world = (TrainSim)Get(window, "_sim")!;
                    var domains = (NativeRemainingScenePlan93)Get(scene.Assets, "NativeRemainingPlan93")!;
                    var projected = domains.Vehicles.Members.Single(member => member.Source.Member == SessionTrainMember);
                    var sourceTrain = domains.Source.Vehicles.Trains.Single(train => train.Key.Member == SessionTrainMember);
                    var runtime = world.Trains.SelectMany(train => train.Vehicles)
                        .Single(car => car.AuthoredSeed == projected.Seed);
                    Require(projected.Source.TrainId == authoredTrain!.Id && projected.Source.Layer == authoredTrain.Layer &&
                        projected.Source.Name == authoredTrain.Name && runtime.Spec.Traincar == Locomotive && runtime.Spec.Powered &&
                        sourceTrain.RecordSha256 == authoredTrain.RecordSha256 &&
                        HashBytes(domains.Source.Member("route/mapfile.trc")) == hashes["mapfile.trc"],
                        "Driver lost the local vehicle's native identity or changed the retained original train bank.");
                    Pass(step);
                    if (State() == "Paused") Call(window, "ResumeShell", "Classic local session F2 movement review");
                    Pump();
                    if (Control("quick-ok") is not null)
                    {
                        Click("quick-tab-0");
                        Click("quick-dcc");
                        Click("quick-ok");
                    }
                    Pump();
                    for (int page = 0; page < 2 && Control("quick-tip-accept") is not null; page++)
                    {
                        Click("quick-tip-accept");
                        Pump();
                    }
                    step = "Select and move the same session locomotive using ordinary Driver DCC";
                    timer.Restart();
                    bool DccReady() => Get(window, "PlayerDrivingInputAllowed93") is true &&
                        Control("hud-dcc") is { } dcc && Equals(Get(dcc, "Enabled"), true);
                    while (!DccReady() && timer.Elapsed < TimeSpan.FromSeconds(15)) Pump();
                    var active = (IReadOnlyList<TrainVehicle>)Call(window, "ActiveUiMembers")!;
                    Require(DccReady() && active.Contains(runtime) && Call(window, "ActiveUiDriver") is not null,
                        "Ordinary Driver did not select the powered local session vehicle.");
                    var start = runtime.SourceGeometry!.Coordinate;
                    drivenFrom = start;
                    Call(window, "SetDriverDcc", .4f);
                    bool Moved() => runtime.SourceGeometry?.Coordinate is { } after &&
                        (after.Edge != start.Edge || MathF.Abs(after.Distance - start.Distance) >= .25f);
                    for (int i = 0; i < 270 && !Moved(); i++) Pump();
                    Require(Moved(), "Driver DCC did not advance the same local session locomotive along native rail.");
                    Call(window, "SetDriverDcc", 0f);
                    drivenTo = runtime.SourceGeometry!.Coordinate;
                    Pass(step);
                }
                if (!additional)
                {
                Call(window, "ReturnToMenu");
                Sessions();
                Require(Select(prior.Id).Name == Revised, "The revised title did not reach Sessions.");
                Click("browser-delete");
                Click("saved-delete-confirm");
                Until("The ordinary Delete Session retires only its local row",
                    () => Control("session-classic-local-session:" + prior.Id) is null &&
                        !File.Exists(Path.Combine(locators, prior.Id + ".json")));
                Require(Directory.Exists(Path.Combine(saves, current.Folder)) &&
                    Directory.GetFiles(locators, "deleted-" + prior.Id + "-*.retired").Length == 1,
                    "Deleting the session did not retain the editor envelope and retired locator.");
                Pass(step);
                if (stockTest || ruleTest)
                {
                    var other = prior.Sibling!;
                    Require(Select(other.Id).Name == SiblingName, "Deleting the authored session removed the sibling row.");
                    var preserved = Read(other.Id);
                    Require(preserved.Folder == other.Folder && preserved.Manifest == other.Manifest,
                        "Deleting the authored session changed the sibling session save.");
                    Pass("Delete Session preserves the exact independent sibling session locator and envelope");
                    Call(window, "ReturnToMenu");
                    Routes();
                    Click("browser-edit");
                    Until("Edit Route opens independently with its original native train bank", () => State() == "Surveyor");
                    Pump();
                    var routeEditor = (SurveyorEditorSession)Get(window, "_surveyorEditor90")!;
                    var routePreview = (NativeVehicleSceneProjection93)Get(routeEditor, "SurveyorTrainProjection98")!;
                    var retained = ((IEnumerable)Get(routePreview, "UnavailableOriginalConsists98")!).Cast<object>().Count();
                    int expectedRetained = map == "highland-valley-industries-legacy" ? 1 : 0;
                    Require(routeEditor.AllowsRouteEditing && !routeEditor.AllowsSessionEditing && retained == expectedRetained &&
                        routeEditor.NativeTrains93.All(train => !train.Key.Session) &&
                        routeEditor.Authoring93.Snapshot().Rules.Length == 0 &&
                        HashBytes(routeEditor.SnapshotBundle().EncodeFiles()["route/mapfile.trc"]) == hashes["mapfile.trc"],
                        "Route-only editing admitted session stock or changed the original retained consist.");
                    Pass(step);
                }
                }
            }
            Require(hashes.All(row => Hash(Path.Combine(sourceBundle, "route", row.Key)) == row.Value) &&
                Hash(descriptor) == descriptorHash &&
                beforeCheckpoints.OrderBy(item => item.Key).SequenceEqual(MapCheckpointHashes().OrderBy(item => item.Key)),
                "The local session changed a packaged route bank, descriptor or Edit Route checkpoint.");
            Pass("Packaged route banks and Edit Route locator are unchanged");
        }
        catch (Exception failure)
        {
            error = failure.ToString();
            Console.Error.WriteLine(failure);
            if (window is not null)
            {
                try
                {
                    GL.ReadBuffer(ReadBufferMode.Front);
                    Call(window, "SaveScreenshot", Path.Combine(output, "classic-local-session-failure.png"));
                }
                catch (Exception capture) { Console.Error.WriteLine(capture.Message); }
            }
        }
        finally
        {
            window?.Close();
            window?.Dispose();
        }
        File.WriteAllBytes(Path.Combine(output, "result.json"), JsonSerializer.SerializeToUtf8Bytes(new
            { passed = error is null, phase, map, hierarchy, step, assets, assemblyHash, checks, authoredTrain, authoredRule,
                drivenFrom, drivenTo, deliveredBrowser, observedWait, listCheckpoint, error },
            new JsonSerializerOptions { WriteIndented = true }));
        return error is null ? 0 : 1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rectangle { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint FindWindowW(string? windowClass, string title);
    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfoW(uint action, uint parameter, out Rectangle rect, uint options);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    private static void Show(TrainzLabWindow window)
    {
        window.Title += " - Classic local session " + Environment.ProcessId;
        nint handle = FindWindowW(null, window.Title);
        Require(handle != 0, "Cannot locate the owned window.");
        Require(SystemParametersInfoW(48, 0, out var work, 0), "Cannot read the display work area.");
        int width = (work.Right - work.Left) / 2 - 24;
        int left = Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") == "left"
            ? work.Left + 12 : work.Right - width - 12;
        Require(SetWindowPos(handle, 0, left, work.Top + 36, width,
            Math.Min(740, work.Bottom - work.Top - 80), 0x40 | 0x10 | 0x04), "Cannot show the owned test window.");
    }
    private static object? Get(object owner, string name) => owner.GetType().GetField(name, Members)?.GetValue(owner)
        ?? owner.GetType().GetProperty(name, Members)?.GetValue(owner);
    private static object? Call(object owner, string name, params object?[] args)
    {
        try { return owner.GetType().GetMethods(Members).Single(method => method.Name == name &&
            method.GetParameters().Length == args.Length).Invoke(owner, args); }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
    }
    private static string Hash(string path)
        => HashBytes(File.ReadAllBytes(path));
    private static string HashBytes(byte[] bytes)
        => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static NativeTrackCoordinate PlacementFront(string map, string mapRoot)
    {
        if (map == "highland-valley-industries-legacy") return new(121, 254.91211f, false);
        Require(map == "northbay-county-ts10", "No source rail fixture is available for the selected map.");
        using var bootstrap = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(mapRoot, "northbay-free-drive.json")));
        var spawn = bootstrap.RootElement.GetProperty("spawn");
        return new(spawn.GetProperty("span").GetInt32(), spawn.GetProperty("distance").GetSingle(),
            spawn.GetProperty("flipped").GetBoolean());
    }
    private static void Require(bool condition, string detail)
    {
        if (!condition) throw new InvalidDataException(detail);
    }
}
