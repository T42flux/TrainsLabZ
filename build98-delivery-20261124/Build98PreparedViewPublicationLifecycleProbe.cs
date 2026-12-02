using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using TrainzLab.Engine;

static class PreparedViewPublicationLifecycleProbe
{
    private static T Owner<T>(string name) where T : Delegate =>
        typeof(PreparedRuntimeScenes98).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!.CreateDelegate<T>();

    private static void Require(bool valid, string reason)
    {
        if (!valid) throw new InvalidOperationException(reason);
    }

    public static int Main(string[] args)
    {
        string output = args[1];
        string work = Environment.GetEnvironmentVariable("B98_STOCK_PUBLICATION_SAMPLE")!;
        string package = Environment.GetEnvironmentVariable("B98_RUNTIME_SCENE_PACKAGE")!;
        string stock = Path.Combine(work, "stock");
        string state = Path.Combine(work, "state");
        string store = Path.Combine(work, "worker-store");
        var checks = new List<string>();
        Directory.CreateDirectory(stock);
        const string registry = "{\"version\":2,\"defaultMap\":\"\",\"catalog\":\"catalog/manifest.json\",\"maps\":[]}";
        File.WriteAllText(Path.Combine(stock, "manifest.json"), registry);
        string[] entries = Enumerable.Range(0, 384).Select(index => $"catalog/group{index / 24}/file{index}.dat").ToArray();
        foreach (string name in entries)
        {
            string path = Path.Combine(stock, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, name);
        }

        byte[] receipt = File.ReadAllBytes(Path.Combine(package, PreparedRuntimeScenes98.ReceiptName));
        using var document = JsonDocument.Parse(receipt);
        string map = document.RootElement.GetProperty("map").GetString()!;
        using (var metadata = new MemoryStream(receipt))
            Require(PreparedRuntimeScenes98.TryQueueFolder(state, metadata, name => File.OpenRead(Path.Combine(package, name)), default),
                "Could not stage a portable package for publication.");
        using var start = new ManualResetEventSlim();
        var first = Task.Run(() => { start.Wait(); return PreparedRuntimeScenes98.Resolve(stock, state); });
        var second = Task.Run(() => { start.Wait(); return PreparedRuntimeScenes98.Resolve(stock, state); });
        start.Set();
        Task.WaitAll(first, second);
        string view = first.Result;
        Require(view != stock && view == second.Result && File.ReadAllText(Path.Combine(stock, "manifest.json")) == registry &&
            File.Exists(Path.Combine(view, "maps", map, "manifest.json")) &&
            !Directory.EnumerateDirectories(Path.GetDirectoryName(view)!, ".pending-*").Any() &&
            entries.All(name => File.ReadAllText(Path.Combine(view, name)) == name),
            "Concurrent startup did not publish one complete view and preserve stock.");
        checks.Add("Two concurrent resolvers publish and read one complete same-drive stock view");

        var publish = Owner<Action<string, Action<string>>>("Publish");
        var link = Owner<Action<string, string, string>>("LinkOrCopy");
        var stockLinks = Owner<Action<IEnumerable<(string Source, string Target)>, string, int>>("LinkStockMembers");
        string missing = Path.Combine(stock, "missing-original.dat");
        string expectedTarget = Path.Combine(work, "serial-error.dat");
        int errorCode;
        try
        {
            link(missing, expectedTarget, store);
            throw new InvalidOperationException("The serial missing-source control was accepted.");
        }
        catch (IOException failure) when (failure.InnerException is Win32Exception native) { errorCode = native.NativeErrorCode; }

        string failed = Path.Combine(work, "failed-view");
        string? brokenTarget = null;
        try
        {
            publish(failed, pending =>
            {
                try
                {
                    stockLinks(entries.Select((name, index) =>
                    {
                        string target = Path.Combine(pending, name);
                        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                        if (index == 144) brokenTarget = target;
                        return (index == 144 || index == 265 ? missing : Path.Combine(stock, name), target);
                    }), store, 4);
                }
                catch (IOException)
                {
                    Require(File.Exists(Path.Combine(pending, entries[0])), "The test did not exercise partial publication.");
                    throw;
                }
            });
            throw new InvalidOperationException("A partial view was published.");
        }
        catch (IOException failure) when (failure.InnerException is Win32Exception native)
        {
            Require(brokenTarget is not null && native.NativeErrorCode == errorCode &&
                failure.Message == "Failed to link prepared runtime asset: " + brokenTarget &&
                !Directory.Exists(failed) && !Directory.EnumerateDirectories(work, ".pending-*").Any(),
                "The first stock error or atomic cleanup differs from the serial path.");
        }
        checks.Add("Parallel link failure reports the first stock error and removes the partially built view");

        Require(Path.GetPathRoot(work) != Path.GetPathRoot(output), "The forced cross-volume sample must use distinct volumes.");
        string donor = Path.Combine(output, "cross-volume-stock.dat");
        File.WriteAllText(donor, "shared cross-volume file");
        string one = Path.Combine(work, "cross-volume-one.dat");
        string two = Path.Combine(work, "cross-volume-two.dat");
        stockLinks([(donor, one), (donor, two)], store, 4);
        Require(Directory.EnumerateFiles(Path.Combine(store, "shared-copy")).Count() == 1 &&
            File.ReadAllText(one) == File.ReadAllText(donor) && File.ReadAllText(two) == File.ReadAllText(donor),
            "EXDEV retry did not verify and reuse one shared copy.");
        checks.Add("Worker EXDEV results reuse one verified blob through ordered serial copy fallback");

        string cancelled = Path.Combine(work, "cancelled-state");
        using var cancellation = new CancellationTokenSource();
        try
        {
            using var metadata = new MemoryStream(receipt);
            PreparedRuntimeScenes98.TryQueueFolder(cancelled, metadata, name =>
            {
                cancellation.Cancel();
                return File.OpenRead(Path.Combine(package, name));
            }, cancellation.Token);
            throw new InvalidOperationException("Cancelled document intake completed.");
        }
        catch (OperationCanceledException error) when (error.CancellationToken == cancellation.Token)
        {
            string queued = Path.Combine(cancelled, "UserData", "editing", "kuid-inbox", "prepared-scenes", ".queued");
            Require(!Directory.EnumerateDirectories(queued).Any() && PreparedRuntimeScenes98.Resolve(stock, cancelled) == stock,
                "Cancelled document intake left a partial tree or selected route.");
        }
        checks.Add("Cancelled document intake keeps its original token and leaves no partial package");

        File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new { passed = true, view, checks }));
        foreach (var check in checks) Console.WriteLine("PASS " + check);
        return 0;
    }
}
