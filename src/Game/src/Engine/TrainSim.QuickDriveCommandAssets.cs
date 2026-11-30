using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>The world's available DriverCommand assets. This is independent of
/// every DriverCharacter's scheduled orders: QuickDrive.gs442/578/591 reads and
/// mutates World.GetDriverCommandList, not DriverCommands queue instances.</summary>
public sealed class DriverCommandAssetAvailability
{
    private readonly HashSet<string> _installed = new(StringComparer.Ordinal);
    private readonly List<string> _used = new();
    public bool Initialized { get; private set; }
    public long Revision { get; private set; }
    public IReadOnlyList<string> Used => _used.AsReadOnly();
    public IReadOnlyCollection<string> Installed => _installed.ToArray();
    // DriverCommandRule.FillDefaults order, resolved against the original
    // Base.ja hash-6c/kuid _3 10057/config.chump KUID table (CRC1300ab75).
    public static IReadOnlyList<string> OriginalDefaults { get; } = Array.AsReadOnly(new[] {
        "-3:10058", "-3:10149", "-3:10209", "-3:10186", "-3:10076", "-3:10077",
        "-3:10081", "-3:10082", "-3:10083", "-3:10090", "-3:10078"
    });

    public bool IsUsed(string kuid) => _used.Contains(kuid, StringComparer.Ordinal);
    public bool IsInstalled(string kuid) => _installed.Contains(kuid);

    /// <summary>Run the authored DriverCommandRule's initial world-list reset.
    /// No rule means no producer and an empty list. Each rule's later reset
    /// supersedes the preceding one in source order. Unknown assets are skipped
    /// just as World.FindAsset does; no driver's queue supplies defaults.</summary>
    public void InitializeScene115(TrainzLab.Assets.SceneAssets assets)
    {
        string catalogPath=Path.Combine(assets.AssetsDir,"ui","command_catalog.json");
        if(assets.RouteQuickDrive115 is not{}route){Initialize(assets.SourceSessionPath,catalogPath);return;}
        route.Validate(assets);
        if(Initialized)throw new InvalidOperationException("Retain the live world command-asset owner.");
        using var catalog=JsonDocument.Parse(File.ReadAllBytes(catalogPath));
        _installed.UnionWith(catalog.RootElement.EnumerateObject().Select(p=>p.Name));
        // The real generated DriverCommandRule resets Used when activated.
        Initialized=true;Revision=1;
    }

    public void Initialize(string sourceSessionPath, string catalogPath)
    {
        if (Initialized) throw new InvalidOperationException("Retain the live world command-asset owner.");
        using var catalog = JsonDocument.Parse(File.ReadAllBytes(catalogPath));
        var installed = catalog.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        using var source = JsonDocument.Parse(File.ReadAllBytes(sourceSessionPath));
        var used = new List<string>();
        if (source.RootElement.TryGetProperty("semantics", out var sem) && sem.TryGetProperty("rules", out var rules))
            foreach (var rule in rules.EnumerateArray())
            {
                string script = rule.TryGetProperty("script", out var sc) ? sc.GetString() ?? "" : "";
                string asset = rule.TryGetProperty("kuid", out var ku) ? DriverAssignment.Scalar(ku) : "";
                if (script is not ("DriverCommandRule" or "drivercommandrule.gs") && asset != "-3:10057") continue;
                if (!rule.TryGetProperty("instance", out var instance)) throw new InvalidDataException("DriverCommandRule has no authored instance.");
                var selected = new List<string>();
                if (instance.TryGetProperty("commands", out var commands))
                    foreach (var entry in commands.EnumerateObject().Where(p => int.TryParse(p.Name, out _)).OrderBy(p => int.Parse(p.Name)))
                        if (entry.Value.TryGetProperty("kuid", out var key)) selected.Add(DriverAssignment.Scalar(key));
                bool modified = instance.EnumerateObject().Any(p => p.Name.Equals("drivercommandrule.modified", StringComparison.OrdinalIgnoreCase) && DriverAssignment.Number(p.Value) != 0);
                if (selected.Count == 0 && !modified) selected.AddRange(OriginalDefaults);
                used.Clear();
                foreach (string key in selected)
                    if (installed.Contains(key) && !used.Contains(key, StringComparer.Ordinal)) used.Add(key);
            }
        _installed.UnionWith(installed);
        _used.AddRange(used);
        Initialized = true;
        Revision = 1;
    }

    /// <summary>Add/remove a globally usable asset. Existing per-driver command
    /// objects, properties, cursor, running state and timers are untouched.</summary>
    public bool SetUsed(string kuid, bool used)
    {
        if (!Initialized) throw new InvalidOperationException("World command assets have not been initialized.");
        if (!_installed.Contains(kuid)) throw new InvalidDataException("No installed DriverCommand asset: " + kuid);
        if (IsUsed(kuid) == used) return false;
        if (used) _used.Add(kuid); else _used.Remove(kuid);
        Revision = checked(Revision + 1);
        return true;
    }

    /// <summary>Additive local snapshot state. Null is handled by the caller as
    /// an older save; an explicitly empty collection must remain empty.</summary>
    public void Restore(IReadOnlyList<string> kuids)
    {
        if (!Initialized) throw new InvalidOperationException("Initialize installed/source assets before restoring availability.");
        if (kuids.Count > 4096 || kuids.Distinct(StringComparer.Ordinal).Count() != kuids.Count || kuids.Any(k => !_installed.Contains(k)))
            throw new InvalidDataException("Invalid saved world DriverCommand asset list.");
        _used.Clear(); _used.AddRange(kuids); Revision = checked(Revision + 1);
    }
}

public sealed partial class TrainSim
{
    public DriverCommandAssetAvailability DriverCommandAssets { get; } = new();
}
