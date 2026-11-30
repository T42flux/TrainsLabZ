using System.Runtime.InteropServices;

namespace TrainzLab.Engine;

/// <summary>build96 lag fix: hybrid CPUs (phones' big.LITTLE, Intel P/E cores) let the world-step worker land on a slow
/// core, where the step ran about twice as long as on the main thread and the frame waited for it (the self-check then
/// fell back to inline steps). The worker asks the OS for the fastest core class only: Windows CPU sets with the highest
/// efficiency class; Linux/Android CPUs with the highest maximum frequency. Same work, same order, same results; on a
/// machine without core classes nothing changes. Any failure leaves the thread as it was.</summary>
internal static class CoreSelection96
{
    internal static string Status { get; private set; } = "not applied";

    internal static void PreferPerformanceCores()
    {
        try
        {
            if (OperatingSystem.IsWindows()) Status = Windows();
            else if (OperatingSystem.IsLinux() || OperatingSystem.IsAndroid()) Status = Unix();
            else Status = "unsupported platform";
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or IOException or UnauthorizedAccessException or InvalidOperationException or FormatException or ArgumentException)
        { Status = "failed: " + error.GetType().Name; }
    }

    // ---- Windows: CPU sets ----------------------------------------------------------------------------------------
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemCpuSetInformation(IntPtr information, uint bufferLength, out uint returnedLength, IntPtr process, uint flags);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetThreadSelectedCpuSets(IntPtr thread, uint[] cpuSetIds, uint cpuSetIdCount);
    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentThread();
    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    private static string Windows()
    {
        GetSystemCpuSetInformation(IntPtr.Zero, 0, out uint length, GetCurrentProcess(), 0);
        if (length == 0 || length > 1 << 20) return "no CPU set information";
        IntPtr buffer = Marshal.AllocHGlobal((int)length);
        try
        {
            if (!GetSystemCpuSetInformation(buffer, length, out length, GetCurrentProcess(), 0)) return "CPU set query failed";
            var sets = new List<(uint Id, byte Class)>();
            int offset = 0;
            while (offset + 24 <= length)
            {
                int size = Marshal.ReadInt32(buffer, offset); if (size <= 0) break;
                int type = Marshal.ReadInt32(buffer, offset + 4);
                if (type == 0 && size >= 24)
                    sets.Add(((uint)Marshal.ReadInt32(buffer, offset + 8), Marshal.ReadByte(buffer, offset + 18)));
                offset += size;
            }
            if (sets.Count == 0) return "no CPU sets";
            byte best = sets.Max(s => s.Class), worst = sets.Min(s => s.Class);
            if (best == worst) return "single core class";
            var ids = sets.Where(s => s.Class == best).Select(s => s.Id).ToArray();
            return SetThreadSelectedCpuSets(GetCurrentThread(), ids, (uint)ids.Length)
                ? $"Windows: {ids.Length} of {sets.Count} CPU sets (efficiency class {best})" : "SetThreadSelectedCpuSets failed";
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    // ---- Linux / Android: fastest cluster by maximum frequency --------------------------------------------------------
    [DllImport("libc", SetLastError = true)]
    private static extern int sched_setaffinity(int pid, IntPtr cpusetsize, ulong[] mask);

    private static string Unix()
    {
        var frequencies = new SortedDictionary<int, long>();
        foreach (var directory in Directory.GetDirectories("/sys/devices/system/cpu", "cpu*"))
        {
            string name = Path.GetFileName(directory);
            if (!int.TryParse(name.AsSpan(3), out int cpu) || cpu < 0 || cpu >= 1024) continue;
            string file = Path.Combine(directory, "cpufreq", "cpuinfo_max_freq");
            if (!File.Exists(file)) continue;
            if (long.TryParse(File.ReadAllText(file).Trim(), out long khz) && khz > 0) frequencies[cpu] = khz;
        }
        if (frequencies.Count < 2) return "no frequency classes";
        long top = frequencies.Values.Max(), low = frequencies.Values.Min();
        if (top == low) return "single core class";
        var mask = new ulong[16];
        int chosen = 0;
        // build97-fix5: every core faster than the slowest (little) cluster. Pinning to the cores at the single highest
        // frequency left ONE core on most phones (the "prime" core), which the render thread also wants, so the world
        // step and the drawing that were meant to overlap took turns on one core.
        foreach (var (cpu, khz) in frequencies)
            if (khz > low) { mask[cpu / 64] |= 1UL << (cpu % 64); chosen++; }
        // pid 0 = the calling thread.
        return sched_setaffinity(0, (IntPtr)(mask.Length * sizeof(ulong)), mask) == 0
            ? $"Unix: {chosen} of {frequencies.Count} CPUs above {low} kHz (top {top} kHz)" : "sched_setaffinity failed";
    }
}
