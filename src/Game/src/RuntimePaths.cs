using System.Text.Json;

namespace TrainzLab;

/// <summary>Runtime paths for development trees and self-contained VM packages.
/// Configuration paths are relative to their configuration file, never the cwd.
/// Existing TrainzLab user data and save schemas remain unchanged.</summary>
internal static class RuntimePaths
{
    internal static Platform.IContentStorage ContentStorage(string assets) =>
        new Platform.FileContentStorage(assets);

    // Preserve the existing user-data root and every settings/save schema.
    internal static Platform.IUserStorage UserStorage(string? stateDir) =>
        new Platform.FileUserStorage(stateDir ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TrainzLab"));

    private static IEnumerable<string> Roots(string? hint = null)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string start in new[] { AppContext.BaseDirectory, hint ?? AppContext.BaseDirectory,
                     Directory.GetCurrentDirectory() })
            for (DirectoryInfo? dir = new(Path.GetFullPath(start)); dir is not null; dir = dir.Parent)
                if (seen.Add(dir.FullName)) yield return dir.FullName;
    }

    private static string? Configured(string key, string? hint = null)
    {
        string? value = Environment.GetEnvironmentVariable("TRAINZLAB_" + key.ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(value)) return Path.GetFullPath(value);
        foreach (string root in Roots(hint))
        {
            string path = Path.Combine(root, "config", "paths.local.json");
            if (!File.Exists(path)) continue;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.TryGetProperty(key, out var entry) && entry.GetString() is string relative)
                return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, relative));
        }
        return null;
    }

    /// <summary>The same explicit interpreter selection used by RunGame.cmd.
    /// Direct EXE launches must not silently select a Windows Store alias.</summary>
    internal static string? PythonExecutable(string? hint = null)
    {
#if TRAINZLAB_PLAYER
        throw new NotSupportedException("The standalone player does not launch Python. Use the separate research build for interpreter tooling.");
#else
        string? selected=Configured("python",hint);
        if(selected is null)
            foreach(string root in Roots(hint))
            {
                string config=Path.Combine(root,"config","python-runtime.txt");
                if(!File.Exists(config))continue;
                string value=File.ReadAllText(config).Trim();
                if(value.Length==0)continue;
                selected=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(config)!,value));
                break;
            }
        if(selected is not null&&!File.Exists(selected))
            throw new FileNotFoundException("Configured Python executable not found",selected);
        return selected;
#endif
    }

    internal static string Assets(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            string full = Path.GetFullPath(explicitPath);
            if (!File.Exists(Path.Combine(full, "manifest.json")))
                throw new FileNotFoundException("Explicit asset directory has no manifest.json", full);
            return full;
        }
        string? configured = Configured("assets");
        if (configured is not null)
        {
            if (!File.Exists(Path.Combine(configured, "manifest.json")))
                throw new FileNotFoundException("Configured asset directory has no manifest.json", configured);
            return configured;
        }
        foreach (string root in Roots())
            foreach (string relative in new[] { "TrainzResources", "assets", "trainzlab/assets" })
            {
                string path = Path.Combine(root, relative);
                if (File.Exists(Path.Combine(path, "manifest.json"))) return path;
            }
        throw new FileNotFoundException("TrainzResources/manifest.json and assets/manifest.json not found; pass --assets <dir>");
    }

    internal static string VmDirectory(string? assets = null)
    {
#if TRAINZLAB_PLAYER
        throw new NotSupportedException("A script VM is not a player runtime dependency. Research execution is separate.");
#else
        string? configured = Configured("vm", assets);
        if (configured is not null)
        {
            if (!File.Exists(Path.Combine(configured, "gsl_host.py")))
                throw new FileNotFoundException("Configured VM has no gsl_host.py", configured);
            return configured;
        }
        foreach (string root in Roots(assets))
            foreach (string relative in new[] { "vm", "src/ScriptVm", "ja-lab/vm" })
            {
                string path = Path.Combine(root, relative);
                if (File.Exists(Path.Combine(path, "gsl_host.py"))) return path;
            }
        throw new FileNotFoundException("Script VM not found; configure TRAINZLAB_VM or config/paths.local.json");
#endif
    }

    /// <summary>Pure source metadata for direct C# owners, not an interpreter path.</summary>
    internal static string CompiledBridge83(string assets)
    {
#if TRAINZLAB_PLAYER
        return Runtime.Content.GameplayContentPaths.ResolveBridge(assets,AppContext.BaseDirectory,
            Environment.GetEnvironmentVariable("TRAINZLAB_PLAYER_BRIDGE"));
#else
        string? configured=Configured("compiled_bridge",assets);
        if(configured is not null)
        {
            if(!File.Exists(Path.Combine(configured,"signal_configs.json")))
                throw new FileNotFoundException("Configured compiled content metadata is missing",configured);
            return configured;
        }
        foreach(string root in Roots(assets))
            foreach(string relative in new[]{"gameplay/bridge","assets/backend/compiled-gameplay/bridge","src/ScriptVm/engine_bridge","vm/engine_bridge"})
            {
                string candidate=Path.Combine(root,relative);
                if(File.Exists(Path.Combine(candidate,"signal_configs.json")))return candidate;
            }
        throw new FileNotFoundException("Compiled gameplay source metadata is missing; configure TRAINZLAB_COMPILED_BRIDGE.");
#endif
    }

    internal static string Sidecar(string? assets = null) => Path.Combine(VmDirectory(assets), "gsl_host.py");
    internal static string Bridge(string sidecar) => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(sidecar))!, "engine_bridge");
}
