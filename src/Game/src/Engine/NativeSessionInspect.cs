using System.Diagnostics;
using System.Text;

namespace TrainzLab.Engine;

/// <summary>Read the original save's typed configs through the VM's native
/// archive decoder. This is an inspection command, not a partial game resume.</summary>
public static class NativeSessionInspect
{
    public static int Run(string assetsDir, string input, string output)
    {
        string script = Path.Combine(RuntimePaths.VmDirectory(assetsDir), "native_save.py");
        if (!File.Exists(script)) throw new FileNotFoundException("Native save decoder not found", script);
        input = Path.GetFullPath(input);
        output = Path.GetFullPath(output);
        if (!File.Exists(input)) throw new FileNotFoundException("Native session.save not found", input);
        if (string.Equals(input, output, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The decoded report must have a different path from the original save.");
        var interpreters = new List<(string File, string[] Prefix)>();
        string? configured = Environment.GetEnvironmentVariable("TRAINZLAB_PYTHON");
        if (!string.IsNullOrWhiteSpace(configured)) interpreters.Add((configured, []));
        interpreters.AddRange([("python", []), ("py", ["-3"]), ("python3", [])]);
        foreach (var (file, prefix) in interpreters)
        {
            var info = new ProcessStartInfo(file)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            };
            foreach (string arg in prefix) info.ArgumentList.Add(arg);
            foreach (string arg in new[] { "-X", "utf8", script, input, "--json", output })
                info.ArgumentList.Add(arg);
            Process? process;
            try { process = Process.Start(info); }
            catch (System.ComponentModel.Win32Exception) { continue; }
            using (process)
            {
                if (process is null) continue;
                Task<string> stdout = process.StandardOutput.ReadToEndAsync();
                Task<string> stderr = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(60000))
                {
                    process.Kill(entireProcessTree: true);
                    throw new TimeoutException("Native save decoder exceeded 60 seconds.");
                }
                Console.Write(stdout.GetAwaiter().GetResult());
                Console.Error.Write(stderr.GetAwaiter().GetResult());
                return process.ExitCode;
            }
        }
        throw new InvalidOperationException("Python not found; configure TRAINZLAB_PYTHON.");
    }
}
