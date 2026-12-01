using System.Diagnostics;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.SaveIntegration;

static class Build98SurveyorSaveRenameProbe
{
    // A reader of a staged member can prevent an NTFS directory rename until
    // it closes the member. The test owns the file and the read handle.
    private static FileStream HoldStagedFile(string path) =>
        File.Open(Path.Combine(path, "route.txt"), FileMode.Open, FileAccess.Read, FileShare.Read);

    private static int Main(string[] args)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("This probe uses Windows sharing modes.");
        string output = args[1];
        Directory.CreateDirectory(output);
        var storage = new SurveyorSaveArtifactFileSystem();
        var checks = new List<(string Name, bool Passed, string? Detail)>();
        void Check(string name, bool passed, string? detail = null) => checks.Add((name, passed, detail));
        (string Source, string Destination) Prepare(string name)
        {
            string staged = Path.Combine(output, name, "staging");
            Directory.CreateDirectory(staged);
            File.WriteAllText(Path.Combine(staged, "route.txt"), name);
            return (staged, Path.Combine(output, name, "published"));
        }
        static uint Failure(Action action)
        {
            try { action(); return 0; }
            catch (IOException error) { return unchecked((uint)error.HResult); }
            catch (UnauthorizedAccessException error) { return unchecked((uint)error.HResult); }
        }
        static bool Transient(uint status) => status is 0x80070005 or 0x80070020 or 0x80070021;

        var once = Prepare("old-single-rename");
        uint oldFailure;
        using (HoldStagedFile(once.Source)) oldFailure = Failure(() => Directory.Move(once.Source, once.Destination));
        Check("The original single rename fails with a Windows sharing or access error",
            Transient(oldFailure) && Directory.Exists(once.Source) && !Directory.Exists(once.Destination), $"0x{oldFailure:x8}");

        var released = Prepare("transient-lock");
        using (var held = HoldStagedFile(released.Source))
        {
            var unblock = Task.Run(() => { Thread.Sleep(75); held.Dispose(); });
            uint status = Failure(() => storage.PublishNewDirectory(released.Source, released.Destination));
            unblock.GetAwaiter().GetResult();
            Check("The same atomic publish succeeds after the temporary reader releases its handle",
                status == 0 && !Directory.Exists(released.Source) &&
                File.ReadAllText(Path.Combine(released.Destination, "route.txt")) == "transient-lock", $"0x{status:x8}");
        }

        var conflict = Prepare("destination-conflict");
        using (var held = HoldStagedFile(conflict.Source))
        {
            var interrupt = Task.Run(() =>
            {
                Thread.Sleep(60);
                Directory.CreateDirectory(conflict.Destination);
                File.WriteAllText(Path.Combine(conflict.Destination, "route.txt"), "Existing export");
                held.Dispose();
            });
            uint status = Failure(() => storage.PublishNewDirectory(conflict.Source, conflict.Destination));
            interrupt.GetAwaiter().GetResult();
            Check("A destination appearing during a retry is retained alongside the staged save",
                status != 0 && File.ReadAllText(Path.Combine(conflict.Source, "route.txt")) == "destination-conflict" &&
                File.ReadAllText(Path.Combine(conflict.Destination, "route.txt")) == "Existing export");
        }

        var remains = Prepare("persistent-lock");
        using (HoldStagedFile(remains.Source))
        {
            var watch = Stopwatch.StartNew();
            uint status = Failure(() => storage.PublishNewDirectory(remains.Source, remains.Destination));
            Check("A persistent lock returns a real failure with the verified staging directory retained",
                Transient(status) && watch.Elapsed.TotalMilliseconds < 3000 && Directory.Exists(remains.Source) &&
                !Directory.Exists(remains.Destination), $"0x{status:x8}, {watch.Elapsed.TotalMilliseconds:F0} ms");
        }

        bool passed = checks.All(check => check.Passed);
        File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
        {
            passed, checks = checks.Select(check => new { name = check.Name, passed = check.Passed, detail = check.Detail })
        }, new JsonSerializerOptions { WriteIndented = true }));
        return passed ? 0 : 1;
    }
}
