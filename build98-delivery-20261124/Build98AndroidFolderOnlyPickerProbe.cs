using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;

string phase = args[0], stock = args[1], fixture = args[2], prepared = args[3], output = args[4], states = args[5];
string routeState = Path.Combine(states, "route"), rawState = Path.Combine(states, "raw"), packageState = Path.Combine(states, "prepared");
string? junctionFolder = args.Length > 6 ? args[6] : null;
string junctionState = Path.Combine(states, "junction");
const string junctionKuid = "67906:24166:0";
const string junctionConfigSha256 = "d32d3a4ac1ac679c6ec3a812d584b2afb4e8f153df497ecbca51ebf239604d83";
string archive = Path.Combine(fixture, "stone-run.cdp2");
string wrapper = Path.Combine(fixture, "positive-buckets");
string direct = Path.Combine(wrapper, "hash-B4", "kuid2 914973 273020 2");
string map = "classic-kuid-914973-273011-3";
var checks = new List<string>();
AppContext.SetData("TrainzLab.ClassicRouteImport.Stock98", stock);

if (phase == "picker")
{
    string absArchive = Hash(archive);
    var picker = new FolderOnlySaf.PickerActivity(routeState);
    picker.Launch();
    picker.Launch();
    Check("Import launches one read-only ACTION_OPEN_DOCUMENT_TREE", picker.Launches is [{ Action: "android.intent.action.OPEN_DOCUMENT_TREE",
        Request: 0x4983, Flags: ActivityFlags.GrantReadUriPermission }] && picker.Pending);
    picker.ResultFrom(0x4982, Result.Ok, new Intent() { Data = new(archive, tree: false) });
    Check("A retired document request cannot queue an archive or consume the pending folder result",
        picker.Pending && picker.Error is null && !Directory.Exists(UserData(routeState)) && !picker.Copying);
    picker.ResultFrom(0x4983, Result.Ok, new Intent() { Data = new(archive, tree: false) });
    Check("A document URI on the folder request is rejected before copying", !picker.Pending && !picker.Copying &&
        picker.Error == "Choose a KUID folder or a Trainz hash folder." && !Directory.Exists(UserData(routeState)));
    picker.Launch();
    picker.ResultFrom(0x4983, Result.Ok, new Intent() { Data = new(wrapper, scheme: "file") });
    Check("A non-content folder URI is rejected", !picker.Pending && !picker.Copying &&
        picker.Error == "Choose a KUID folder or a Trainz hash folder." && !Directory.Exists(UserData(routeState)));
    picker.Launch();
    picker.ResultFrom(0x4983, Result.Canceled, null);
    Check("Cancel clears the folder request without a write", !picker.Pending && !picker.Copying &&
        picker.Error is null && !Directory.Exists(UserData(routeState)));
    string unsupported = Path.Combine(states, "unrelated");
    Directory.CreateDirectory(unsupported);
    File.Copy(archive, Path.Combine(unsupported, "hash-4F"));
    picker.FolderResult(unsupported);
    Check("An archive renamed to a hash-looking file does not qualify as a folder", picker.Error?.Contains(
        "no supported asset, hash bucket or prepared package", StringComparison.Ordinal) == true && !Directory.Exists(UserData(routeState)));
    picker.FolderResult(wrapper);
    Check("The expected Classic hash wrapper queues the exact route and linked profile", picker.Error is null &&
        File.Exists(Path.Combine(Inbox(routeState), "prepared-scenes", ".active", map)) && Hash(archive) == absArchive);
    var raw = new FolderOnlySaf.PickerActivity(rawState);
    raw.FolderResult(direct);
    Check("The direct KUID folder still queues a prepared ground asset", raw.Error is null && Pending(rawState).Length == 1);
    var package = new FolderOnlySaf.PickerActivity(packageState);
    package.FolderResult(prepared);
    Check("A valid prepared KUID folder still queues before restart", package.Error is null && Pending(packageState).Length == 1);
    if (junctionFolder is not null)
    {
        var junction = new FolderOnlySaf.PickerActivity(junctionState);
        junction.FolderResult(junctionFolder);
        Check("The exact Trainz 12 junction KUID folder queues before restart", junction.Error is null &&
            Pending(junctionState).Length == 1 && Hash(Path.Combine(junctionFolder, "config.chump")) == junctionConfigSha256);
    }
}
else
{
    var picker = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(output, "picker.json")));
    Check("Restart runs in a separate process", picker.RootElement.GetProperty("process").GetInt32() != Environment.ProcessId);
    foreach (string state in new[] { routeState, rawState, packageState })
        AssetLoader.ApplyAndroidLocalContentAtStartup98(stock, UserData(state));
    string assets = PreparedRuntimeScenes98.Resolve(stock, UserData(routeState));
    var shell = new ShellMenuModel(assets);
    Check("Restart exposes the raw hash route and exact authored profile", assets != stock &&
        shell.Routes.Any(row => row.Id == map) && shell.Sessions(map).Any(row => row.Name == "Stone Run Inspection"));
    Check("The direct authored ground KUID installs after restart", Pending(rawState).Length == 0 &&
        ImportedContentInventory98.Read(stock, UserData(rawState)).Rows.Any(row => row.Kuid == "914973:273020:2"));
    var kuids = ImportedContentInventory98.Read(stock, UserData(packageState)).Rows.Select(row => row.Kuid).ToHashSet();
    Check("Restart installs all five prepared KUID revisions", Pending(packageState).Length == 0 &&
        new[] { "8123456:403171:2", "8123456:403174:2", "8123456:193001:2", "8123456:193002:2", "8123456:193003:2" }.All(kuids.Contains));
    if (junctionFolder is not null)
    {
        AssetLoader.ApplyAndroidLocalContentAtStartup98(stock, UserData(junctionState));
        Check("Cold startup exposes the exact Trainz 12 junction", Pending(junctionState).Length == 0 &&
            ImportedContentInventory98.Read(stock, UserData(junctionState)).Rows.Count(row => row.Kuid == junctionKuid) == 1 &&
            Hash(Path.Combine(junctionFolder, "config.chump")) == junctionConfigSha256);
    }
}

File.WriteAllText(Path.Combine(output, phase + ".json"), JsonSerializer.Serialize(new
    { phase, checks, process = Environment.ProcessId, runtimeSha256 = Hash(typeof(AssetLoader).Assembly.Location) },
    new JsonSerializerOptions { WriteIndented = true }));

static string UserData(string state) => Path.Combine(state, "UserData");
static string Inbox(string state) => Path.Combine(UserData(state), "editing", "kuid-inbox");
static string[] Pending(string state) => Directory.GetFiles(Inbox(state), "*.tlkuid");
static string Hash(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant();
void Check(string name, bool passed)
{
    if (!passed) throw new InvalidDataException(name);
    checks.Add(name);
    Console.WriteLine(name);
}

internal static partial class FolderOnlySaf
{
    internal sealed partial class PickerActivity
    {
        private readonly CancellationTokenSource _destroy = new();
        private readonly bool _destroyed = false;
        private readonly object _view = new();
        internal List<(string? Action, int Request, ActivityFlags Flags)> Launches { get; } = [];
        internal string? Error { get; private set; }
        internal bool Pending => _localKuidFolderPending98;
        internal bool Copying => _localKuidCopying98;

        internal void Launch()
        {
            Error = null;
            OpenLocalKuidPicker98();
        }

        internal void ResultFrom(int request, Result result, Intent? data) => OnActivityResult(request, result, data);
        internal void FolderResult(string source)
        {
            Launch();
            ResultFrom(0x4983, Result.Ok, new Intent { Data = new(source) });
            if (!SpinWait.SpinUntil(() => !Copying, TimeSpan.FromSeconds(45)))
                throw new TimeoutException("The managed folder callback did not finish.");
            if (Error is not null) Console.WriteLine(Error);
        }

        private void StartActivityForResult(Intent picker, int request) => Launches.Add((picker.Action, request, picker.Flags));
        private void ShowLocalKuidPickerFailure98(Exception error) => Error = error.Message;
    }
}

internal class ActivityStub
{
    protected virtual void OnActivityResult(int requestCode, Result resultCode, Intent? data) { }
}

internal enum Result { Ok, Canceled }
internal enum ActivityFlags { GrantReadUriPermission = 1 }
internal enum ToastLength { Long }
internal sealed class ActivityNotFoundException : Exception;
internal sealed class Intent(string? action = null) : IDisposable
{
    internal const string ActionOpenDocumentTree = "android.intent.action.OPEN_DOCUMENT_TREE";
    internal string? Action { get; } = action;
    internal ActivityFlags Flags { get; private set; }
    internal Android.Net.Uri? Data { get; init; }
    internal void AddFlags(ActivityFlags flags) => Flags |= flags;
    public void Dispose() { }
}

internal sealed class Toast
{
    internal static Toast MakeText(object context, string message, ToastLength length) => new();
    internal void Show() { }
}

namespace Java.IO { internal sealed class IOException : Exception; }
namespace Java.Lang
{
    internal sealed class SecurityException : Exception;
    internal sealed class IllegalArgumentException : Exception;
}
