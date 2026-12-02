using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Assets;
using TrainzLab.Engine;

const string Key = "605579:100116:2";
const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
bool explicitArguments = args.Length == 5;
string folder = Path.GetFullPath(explicitArguments ? args[0] : RequiredEnvironment("B98_CLASSIC_HTML_FOLDER"));
string cdp = Path.GetFullPath(explicitArguments ? args[1] : RequiredEnvironment("B98_CLASSIC_HTML_CDP"));
string output = Path.GetFullPath(explicitArguments ? args[2] : args[1]);
string assets = Path.GetFullPath(explicitArguments ? args[3] : Path.Combine(RequiredEnvironment("BUILD93_PAYLOAD"), "TrainzResources"));
string receiptPath = Path.GetFullPath(explicitArguments ? args[4] : RequiredEnvironment("B98_CLASSIC_HTML_RECEIPT"));
Directory.CreateDirectory(output);
using var receipt = JsonDocument.Parse(File.ReadAllBytes(receiptPath));
var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", Static)!;
var hostType = typeof(GslHost);
var windowType = typeof(TrainzLabWindow);
var htmlType = typeof(ClassicSourceGroundTextures98).GetNestedType("HtmlAsset", BindingFlags.NonPublic)!;
string fixedCdpSha = Hash(cdp);
Require(fixedCdpSha == receipt.RootElement.GetProperty("cdpSha256").GetString(), "Expected original retained CDP.");
var results = new List<object>();

foreach (string transport in new[] { "folder", "cdp" })
{
    string state = Path.Combine(output, transport, "UserData");
    var expected = receipt.RootElement.GetProperty(transport == "folder" ? "folder" : "cdpMembers");
    if (transport == "folder")
    {
        string label = Path.GetFileName(folder);
        var members = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Select(path => (Name: Path.GetRelativePath(folder, path), Open: (Func<Stream>)(() => File.OpenRead(path)))).ToArray();
        string refusedState = Path.Combine(output, "rejected-label", "UserData");
        Reject(() => ClassicSourceImports98.QueueFolder(refusedState, "kuid2 605579 100116 1 Wrong revision", members));
        Reject(() => ClassicSourceImports98.QueueFolder(refusedState, "hash-2D", members.Select(member => (label + "/" + member.Name, member.Open))));
        Require(!Directory.Exists(refusedState) || Directory.GetFiles(refusedState, "*.tlkuid", SearchOption.AllDirectories).Length == 0,
            "A rejected owner label left a package in the inbox.");
        ClassicSourceImports98.QueueFolder(state, label, members);
    }
    else
    {
        using var source = File.OpenRead(cdp);
        Require(ClassicSourceImports98.TryQueue(state, source), "The original CDP transport was not recognized.");
    }
    Require(Directory.GetFiles(state, "*.tlkuid", SearchOption.AllDirectories).Length == 1, "Expected one queued prepared HTML package.");
    for (int restart = 0; restart < 2; restart++)
    {
        startup.Invoke(null, [assets, state]);
        var installed = ImportedContentInventory98.Read(assets, state).Rows.Single(row => row.Kuid == Key);
        Require(installed.Name == "AlcopulseRailroadHTML" && installed.Kind == "html-asset", "The exact original must appear in Installed Content.");
    }
    string original = Path.Combine(state, "local", "hash-2D", "kuid2 605579 100116 2");
    var files = Directory.EnumerateFiles(original, "*", SearchOption.AllDirectories).ToArray();
    Require(files.Length == expected.EnumerateObject().Count(), "The published file count differs from the original.");
    foreach (var file in files)
    {
        string relative = Path.GetRelativePath(original, file).Replace('\\', '/');
        Require(expected.TryGetProperty(relative, out var row) && Hash(file) == row.GetProperty("sha256").GetString(),
            "The published member differs from the original: " + relative);
    }

    var window = (TrainzLabWindow)RuntimeHelpers.GetUninitializedObject(windowType);
    windowType.GetField("_options", Instance)!.SetValue(window, new EngineOptions { AssetsDir = assets, StateDir = state });
    var choices = ((IEnumerable)windowType.GetMethod("ReadSurveyorRuleHtmlAssets98", Instance)!.Invoke(window, null)!).Cast<object>().ToArray();
    Require(choices.Length == 6, "Expected the five stock HTML choices and the imported choice.");
    var choice = choices.Single(row => (string)Get(row, "Name") == "AlcopulseRailroadHTML");
    var identity = (JsonObject)Get(choice, "Identity");
    Require(identity["kuid"]!.GetValue<string>() == "605579:100116" && identity["version"]!.GetValue<int>() == 2 &&
        ((string[])Get(choice, "OrderedPages")).Length == 0, "The picker must retain the exact revision and empty authored page list.");

    using var browser = (GslHost)Activator.CreateInstance(hostType, nonPublic: true)!;
    hostType.GetProperty("ClassicHtmlStateDirectory98", Instance)!.SetValue(browser, state);
    hostType.GetMethod("ConfigureDirectSessionBrowser83", Instance)!.Invoke(browser, [Path.Combine(assets, "local")]);
    foreach (string name in new[] { "schedule.html", "old data/schedule.html", "old data/key icons.html" })
    {
        string decoded = browser.ResolveDirectAuthoredHtml83(Key, name);
        Require(decoded == File.ReadAllText(Path.Combine(original, name)), "The Browser changed decoded page content: " + name);
    }
    Reject(() => browser.ResolveDirectAuthoredHtml83("605579:100116:1", "schedule.html"));
    Reject(() => browser.ResolveDirectAuthoredHtml83(Key, "../schedule.html"));
    Reject(() => browser.ResolveDirectAuthoredHtml83(Key, "https://example.test/schedule.html"));
    var images = (Dictionary<string, string>)hostType.GetMethod("DirectBrowserImagesForPage98", Instance)!
        .Invoke(browser, [Key, "old data/key icons.html"])!;
    string path = (string)htmlType.GetMethod("ImagePath", Static)!.Invoke(null, [state, images["photos/back.jpg"]])!;
    Require(Hash(path) == expected.GetProperty("old data/photos/back.jpg").GetProperty("sha256").GetString(),
        "Relative nested page art failed original image readback.");

    using var audio = new AudioEngine(assets);
    Require(audio.Enabled, "OpenAL must be active for the Play Sound asset check.");
    using var sounds = new WorldRawSoundSystem(assets, audio, (_, _) => throw new InvalidDataException("Play Sound must be non-positional."));
    windowType.GetField("_worldRawSounds", Instance)!.SetValue(window, sounds);
    var playWave = windowType.GetMethod("ApplyPlayWave98", Instance)!;
    foreach (string name in new[] { "alarm", "all_aboard", "old data/all aboard", "old data/radio transmission" })
    {
        JsonElement rule = WaveRule(name, 2);
        object playback = playWave.Invoke(window, [rule])!;
        var observation = sounds.Observations.Last();
        Require((double)Get(playback, "WaitSeconds") == 2 && observation.Request.AssetKuid == Key &&
            observation.SampleSha256 == expected.GetProperty(name + ".wav").GetProperty("sha256").GetString(),
            "Play Sound did not admit the exact original PCM and continuation: " + name);
    }
    Require((double)Get(playWave.Invoke(window, [WaveRule("alarm", 1)])!, "WaitSeconds") == 0 && sounds.Observations.Count == 4,
        "Play Sound admitted another revision when the exact authored revision was missing.");

    Require(Hash(cdp) == fixedCdpSha, "Original CDP bytes changed during intake.");
    if (transport == "folder")
        foreach (var row in expected.EnumerateObject())
            Require(Hash(Path.Combine(folder, row.Name)) == row.Value.GetProperty("sha256").GetString(), "Editing source changed: " + row.Name);
    results.Add(new { transport, originalMembers = files.Length, surveyorChoices = choices.Length, pageCount = 3, image = path,
        playedWavs = sounds.Observations.Select(row => new { row.Request.Filename, row.SampleSha256 }) });
    Console.WriteLine($"PASS {transport}: {files.Length} originals, normal startup, Surveyor picker, nested Browser resources and Play Sound");
}
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));

static object Get(object target, string name) => target.GetType().GetProperty(name, Instance)!.GetValue(target)!;
static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
static string RequiredEnvironment(string name) => Environment.GetEnvironmentVariable(name) ??
    throw new InvalidDataException("Missing probe input: " + name);
static JsonElement WaveRule(string name, int version) => JsonSerializer.SerializeToElement(new Dictionary<string, object>
{
    ["playwaverule.htmlassetkuid"] = new { kuid = "605579:100116", version },
    ["playwaverule.wavename"] = name,
    ["playwaverule.sleepmode"] = new[] { 0 },
});
static void Require(bool condition, string detail) { if (!condition) throw new InvalidDataException(detail); }
static void Reject(Action action)
{
    try { action(); }
    catch (InvalidDataException) { return; }
    throw new InvalidDataException("A wrong revision or unsafe Classic HTML page was admitted.");
}
