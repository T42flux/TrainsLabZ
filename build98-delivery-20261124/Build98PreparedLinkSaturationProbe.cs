using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;
using TrainzLab.Engine;

static class PreparedLinkSaturationProbe
{
    private const int TooManyLinks = 1142;

    public static int Main(string[] args)
    {
        string work = Environment.GetEnvironmentVariable("B98_LINK_LIMIT_WORK")!;
        string package = Environment.GetEnvironmentVariable("B98_RUNTIME_SCENE_PACKAGE")!;
        bool baseline = Environment.GetEnvironmentVariable("B98_LINK_LIMIT_PHASE") == "baseline";
        if (Directory.Exists(work)) throw new InvalidOperationException("Use fresh synthetic file state.");
        string stock = Path.Combine(work, "stock");
        string state = Path.Combine(work, "state");
        string store = Path.Combine(state, "UserData", "local", "routes", "prepared-runtime98");
        string bank = Path.Combine(store, "shared-copy");
        Directory.CreateDirectory(stock);
        Directory.CreateDirectory(bank);
        File.WriteAllText(Path.Combine(stock, "manifest.json"), "{\"version\":2,\"defaultMap\":\"\",\"catalog\":\"catalog/manifest.json\",\"maps\":[]}");
        for (int row = 0; row < 270; row++) File.WriteAllText(Path.Combine(stock, $"control-{row:000}.txt"), $"Independent stock control {row}");
        string first = Path.Combine(stock, "saturated-source-only.dat");
        string second = Path.Combine(stock, "saturated-source-and-bank-a.dat");
        string duplicate = Path.Combine(stock, "saturated-source-and-bank-b.dat");
        File.WriteAllText(first, "Independent sample with a saturated source and a fresh bank.");
        File.WriteAllText(second, "Independent sample with both source and bank saturated.");
        Require(NativeLink(duplicate, second, 0), "Could not create ordinary control alias.");
        string bankFirst = Path.Combine(bank, Hash(first));
        string bankSecond = Path.Combine(bank, Hash(second));
        File.Copy(second, bankSecond);
        var nativeLimits = new[] { Saturate(first, "first"), Saturate(second, "second"), Saturate(bankSecond, "bank") };
        var originals = new[] { Read(first), Read(second), Read(bankSecond) };
        Require(originals.All(row => row.Links > 1000) && nativeLimits.All(error => error == TooManyLinks),
            "The test did not reach the actual NTFS link limit.");

        using (var receipt = File.OpenRead(Path.Combine(package, PreparedRuntimeScenes98.ReceiptName)))
            Require(PreparedRuntimeScenes98.TryQueueFolder(state, receipt, member => File.OpenRead(Path.Combine(package, member)), default), "Fixture scene refused.");
        long logFloor = DebugLog.Snapshot().LastOrDefault()?.Id ?? 0;
        string view = PreparedRuntimeScenes98.Resolve(stock, state);
        string[] warnings = DebugLog.Snapshot().Where(row => row.Id > logFloor && row.Source == "prepared-runtime-scene")
            .Select(row => row.Message).ToArray();
        var checks = new List<string>();
        if (baseline)
        {
            Require(view == stock && warnings.Any(line => line.Contains("Failed to link prepared runtime asset")),
                "Uncorrected DLL did not reproduce the installed stock view refusal.");
            checks.Add("Three real 1142 failures cause the uncorrected Resolve to fall back to stock.");
        }
        else
        {
            Require(view != stock && !warnings.Any() && PreparedRuntimeScenes98.Resolve(stock, state) == view, "Resolve did not publish and retain a complete view.");
            var outputFirst = Read(Path.Combine(view, Path.GetFileName(first)));
            var outputSecond = Read(Path.Combine(view, Path.GetFileName(second)));
            var outputDuplicate = Read(Path.Combine(view, Path.GetFileName(duplicate)));
            Require(outputFirst.Sha == originals[0].Sha && outputFirst.Identity == Read(bankFirst).Identity &&
                outputFirst.Identity != originals[0].Identity, "A saturated source did not use the fresh shared bank object.");
            Require(outputSecond.Sha == originals[1].Sha && outputDuplicate.Sha == originals[1].Sha &&
                outputSecond.Identity != originals[2].Identity && outputDuplicate.Identity != originals[2].Identity &&
                outputSecond.Identity != outputDuplicate.Identity && outputSecond.Links == 1 && outputDuplicate.Links == 1,
                "A saturated bank did not produce independent byte-exact destinations.");
            Require(Read(Path.Combine(view, "control-269.txt")).Identity == Read(Path.Combine(stock, "control-269.txt")).Identity,
                "Normal same-volume files must still hardlink after a saturation response.");
            checks.Add("The parallel publisher reuses a healthy bank and copies both names when the bank itself is saturated.");
            checks.Add("Normal same-volume members still hardlink and warm Resolve retains the view.");
            Require(Read(first) == originals[0] && Read(second) == originals[1] && Read(bankSecond) == originals[2],
                "Publication changed a saturated original or bank.");
            checks.Add("Original bytes, object IDs, link counts and modification times stayed exact.");

            DateTime oldTime = File.GetLastWriteTimeUtc(bankSecond);
            using (var corrupted = File.OpenWrite(bankSecond)) corrupted.WriteByte(0);
            File.SetLastWriteTimeUtc(bankSecond, oldTime);
            File.SetLastWriteTimeUtc(Path.Combine(stock, "control-268.txt"), DateTime.UtcNow.AddMinutes(-1));
            Require(PreparedRuntimeScenes98.Resolve(stock, state) == stock &&
                Read(Path.Combine(view, Path.GetFileName(second))) == outputSecond &&
                !Directory.EnumerateDirectories(Path.Combine(store, "views"), ".pending-*").Any() &&
                !Directory.EnumerateFiles(work, ".link-overflow-*", SearchOption.AllDirectories).Any(),
                "A corrupt bank was trusted, the previous view changed, or a pending tree leaked.");
            checks.Add("A corrupt saturated bank fails verification and leaves the previous independent view intact.");
        }
        Require(Read(first) == originals[0] && Read(second) == originals[1], "A saturation check changed an original stock file.");
        File.WriteAllText(Path.Combine(args[1], "result.json"), JsonSerializer.Serialize(new { passed = true, baseline,
            candidate = Hash(typeof(PreparedRuntimeScenes98).Assembly.Location), nativeLimits, originals, stock, view, warnings, checks },
            new JsonSerializerOptions { WriteIndented = true }));
        return 0;

        int Saturate(string file, string group)
        {
            string aliases = Path.Combine(work, "aliases", group);
            Directory.CreateDirectory(aliases);
            for (int row = 0; row < 4096; row++)
            {
                string alias = Path.Combine(aliases, row.ToString("D4"));
                if (NativeLink(alias, file, 0)) continue;
                int error = Marshal.GetLastWin32Error();
                Require(!File.Exists(alias), "The failed native saturation call left a file behind.");
                return error;
            }
            throw new InvalidOperationException("This filesystem did not reach saturation within the test budget.");
        }
    }

    private static string Hash(string path)
    {
        using var handle = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(handle)).ToLowerInvariant();
    }

    private static Fingerprint Read(string path)
    {
        using var handle = File.OpenRead(path);
        Require(NativeInfo(handle.SafeFileHandle, out var info), "Could not read NTFS file identity.");
        return new(Hash(path), $"{info.Volume:x8}:{info.IdentityHigh:x8}{info.IdentityLow:x8}", info.Links, File.GetLastWriteTimeUtc(path).Ticks);
    }

    private static void Require(bool partial, string message)
    {
        if (!partial) throw new InvalidOperationException(message);
    }

    private sealed record Fingerprint(string Sha, string Identity, uint Links, long Modified);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileInfoNative
    {
        public uint Attributes, CreatedLow, CreatedHigh, AccessedLow, AccessedHigh, WrittenLow, WrittenHigh;
        public uint Volume, SizeHigh, SizeLow, Links, IdentityHigh, IdentityLow;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool NativeLink(string target, string source, nint attributes);

    [DllImport("kernel32.dll", EntryPoint = "GetFileInformationByHandle", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool NativeInfo(SafeFileHandle file, out FileInfoNative info);
}
