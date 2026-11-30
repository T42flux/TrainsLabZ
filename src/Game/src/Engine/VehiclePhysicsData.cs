using System.Text.Json;

namespace TrainzLab;

/// <summary>
/// P01 report 76: single loading module for the per-vehicle physical data
/// ledger produced from the original Trainz archives
/// (ja-lab/out/record76/work/data/physics_parameters.json).
///
/// The ledger is optional data: when it is absent or unreadable this module
/// reports an explicit fallback status instead of inventing values, and
/// never classifies an unresolved vehicle as powered.  P03 consumes this
/// class; no other module should parse the ledger.
/// </summary>
public sealed class VehiclePhysicsLibrary
{
    public const string LedgerRelativePath = "backend/physics_parameters.json";

    /// <summary>One traincar lease of physical data.</summary>
    public sealed class VehicleEntry
    {
        public required string Kuid { get; init; }
        public string? Name { get; init; }
        public bool? Powered { get; init; }
        public float? MassKg { get; init; }
        public string? EngineSpecRef { get; init; }
        public string? EngineSpecKuid { get; init; }
        public string? EngineSpecKind { get; init; }
        public double? EngineMaxSpeedMps { get; init; }
        public int? AxleCount { get; init; }
        public double QueueLoadMassKg { get; init; }
        public long QueueUnits { get; init; }
        public string[] Warnings { get; init; } = Array.Empty<string>();
    }

    public sealed class EngineEntry
    {
        public required string Kuid { get; init; }
        public string? Kind { get; init; }
        public string? Rem { get; init; }
        /// <summary>Notch -> [[speed_mps, value], ...] sorted by speed.</summary>
        public Dictionary<string, double[][]> ThrottlePower { get; init; } = new();
        public Dictionary<string, double[][]> DynamicBrake { get; init; } = new();
        public Dictionary<string, double> Motor { get; init; } = new();
    }

    public bool Loaded { get; private init; }
    public string Status { get; private init; } = "not loaded";
    public string? LedgerPath { get; private init; }
    public string? LedgerSchema { get; private init; }
    public string[] Fallbacks { get; private set; } = Array.Empty<string>();
    public Dictionary<string, VehicleEntry> VehiclesByKuid { get; } = new();
    public Dictionary<string, EngineEntry> EnginesByKuid { get; } = new();

    /// <summary>Load the ledger from &lt;assetsRoot&gt;/backend/physics_parameters.json.
    /// Missing or malformed data yields Loaded=false with an explicit status;
    /// this method never throws for data problems.</summary>
    public static VehiclePhysicsLibrary Load(string assetsRoot)
    {
        string path = Path.Combine(assetsRoot,
            LedgerRelativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
        {
            return new VehiclePhysicsLibrary
            {
                Loaded = false,
                LedgerPath = path,
                Status = $"missing {LedgerRelativePath}; explicit fallback: " +
                         "vehicles unresolved, powered never inferred",
            };
        }
        try
        {
            using JsonDocument doc = JsonDocument.Parse(
                File.ReadAllBytes(path));
            JsonElement root = doc.RootElement;
            var lib = new VehiclePhysicsLibrary
            {
                Loaded = true,
                LedgerPath = path,
                Status = "ledger loaded",
                LedgerSchema = root.TryGetProperty("schema", out var s)
                    ? s.GetString() : null,
            };
            if (root.TryGetProperty("fallbacks", out var fbs))
            {
                var list = new List<string>();
                foreach (JsonElement fb in fbs.EnumerateArray())
                    list.Add(fb.TryGetProperty("id", out var id)
                        ? id.GetString() ?? "?" : "?");
                lib.Fallbacks = list.ToArray();
            }
            if (root.TryGetProperty("vehicles", out var vehicles))
            {
                foreach (JsonElement v in vehicles.EnumerateArray())
                {
                    string? kuid = v.TryGetProperty("kuid", out var k)
                        ? k.GetString() : null;
                    if (string.IsNullOrEmpty(kuid))
                        continue;
                    string? specKind = null, specKuid = null, specRef = null;
                    double? maxSpeed = null;
                    int? axles = null;
                    if (v.TryGetProperty("deps", out var deps) &&
                        deps.TryGetProperty("enginespec", out var spec))
                    {
                        if (spec.TryGetProperty("ref", out var rf) &&
                            rf.ValueKind == JsonValueKind.String)
                            specRef = rf.GetString();
                        if (spec.TryGetProperty("resolved", out var res) &&
                            res.ValueKind == JsonValueKind.Object)
                        {
                            specKind = res.TryGetProperty("kind", out var kk)
                                ? kk.GetString() : null;
                            specKuid = res.TryGetProperty("kuid", out var sk)
                                ? sk.GetString() : null;
                            if (specKuid is not null &&
                                lib.EnginesByKuid.TryGetValue(specKuid,
                                    out var ee))
                            {
                                maxSpeed = ee.Motor.TryGetValue("maxspeed",
                                    out double ms) ? ms : null;
                                axles = ee.Motor.TryGetValue("axle-count",
                                    out double ax) ? (int)ax : null;
                            }
                        }
                    }
                    var warnings = new List<string>();
                    if (v.TryGetProperty("warnings", out var w))
                        foreach (JsonElement we in w.EnumerateArray())
                            warnings.Add(we.GetString() ?? "");
                    var entry = new VehicleEntry
                    {
                        Kuid = kuid,
                        Name = v.TryGetProperty("name", out var n)
                            ? n.GetString() : null,
                        Powered = v.TryGetProperty("powered", out var p) &&
                                  p.ValueKind is JsonValueKind.True
                                      or JsonValueKind.False
                            ? p.GetBoolean() : null,
                        MassKg = v.TryGetProperty("mass_kg", out var m) &&
                                 m.ValueKind == JsonValueKind.Number
                            ? m.GetSingle() : null,
                        EngineSpecRef = specRef,
                        EngineSpecKuid = specKuid,
                        EngineSpecKind = specKind,
                        EngineMaxSpeedMps = maxSpeed,
                        AxleCount = axles,
                        QueueLoadMassKg = v.TryGetProperty(
                            "queue_load_mass_kg", out var qm) &&
                            qm.ValueKind == JsonValueKind.Number
                                ? qm.GetDouble() : 0,
                        QueueUnits = v.TryGetProperty("queue_units",
                            out var qu) && qu.ValueKind == JsonValueKind.Number
                                ? qu.GetInt64() : 0,
                        Warnings = warnings.ToArray(),
                    };
                    lib.VehiclesByKuid[kuid] = entry;
                    int lastColon = kuid.LastIndexOf(':');
                    if (lastColon > 0)
                        lib.VehiclesByKuid.TryAdd(
                            kuid[..lastColon], entry);
                }
            }
            if (root.TryGetProperty("engines", out var engines))
            {
                foreach (JsonElement e in engines.EnumerateArray())
                {
                    string? kuid = e.TryGetProperty("kuid", out var k)
                        ? k.GetString() : null;
                    if (string.IsNullOrEmpty(kuid))
                        continue;
                    var eng = new EngineEntry
                    {
                        Kuid = kuid,
                        Kind = e.TryGetProperty("kind", out var kd)
                            ? kd.GetString() : null,
                        Rem = e.TryGetProperty("rem", out var rem) &&
                              rem.ValueKind == JsonValueKind.String
                            ? rem.GetString() : null,
                    };
                    if (e.TryGetProperty("motor", out var motor))
                        foreach (JsonProperty p in motor.EnumerateObject())
                            if (p.Value.ValueKind == JsonValueKind.Number)
                                eng.Motor[p.Name] = p.Value.GetDouble();
                    foreach (string tname in new[] { "throttle-power",
                                                     "dynamic-brake" })
                    {
                        if (!e.TryGetProperty("tables", out var tables) ||
                            !tables.TryGetProperty(tname, out var tn))
                            continue;
                        var outTable = tname == "throttle-power"
                            ? eng.ThrottlePower : eng.DynamicBrake;
                        foreach (JsonProperty notch in tn.EnumerateObject())
                        {
                            var pts = new List<double[]>();
                            foreach (JsonElement pt in notch.Value
                                         .EnumerateArray())
                            {
                                if (pt.ValueKind != JsonValueKind.Array ||
                                    pt.GetArrayLength() < 2)
                                    continue;
                                pts.Add(new[]
                                {
                                    pt[0].GetDouble(), pt[1].GetDouble(),
                                });
                            }
                            pts.Sort((a, b) => a[0].CompareTo(b[0]));
                            outTable[notch.Name] = pts.ToArray();
                        }
                    }
                    lib.EnginesByKuid[kuid] = eng;
                }
            }
            // fill spec-derived fields and publish one entry per key
            var rebuilt = new Dictionary<string, VehicleEntry>();
            foreach (VehicleEntry ve in lib.VehiclesByKuid.Values.Distinct()
                         .ToArray())
            {
                VehicleEntry filled = ve;
                if (ve.EngineSpecKuid is not null &&
                    lib.EnginesByKuid.TryGetValue(ve.EngineSpecKuid,
                        out EngineEntry? eng))
                {
                    filled = new VehicleEntry
                    {
                        Kuid = ve.Kuid, Name = ve.Name, Powered = ve.Powered,
                        MassKg = ve.MassKg, EngineSpecRef = ve.EngineSpecRef,
                        EngineSpecKuid = ve.EngineSpecKuid,
                        EngineSpecKind = ve.EngineSpecKind,
                        EngineMaxSpeedMps = eng.Motor.TryGetValue("maxspeed",
                            out double ms) ? ms : ve.EngineMaxSpeedMps,
                        AxleCount = eng.Motor.TryGetValue("axle-count",
                            out double ax) ? (int)ax : ve.AxleCount,
                        QueueLoadMassKg = ve.QueueLoadMassKg,
                        QueueUnits = ve.QueueUnits,
                        Warnings = ve.Warnings,
                    };
                }
                rebuilt[filled.Kuid] = filled;
                int lc = filled.Kuid.LastIndexOf(':');
                if (lc > 0)
                    rebuilt.TryAdd(filled.Kuid[..lc], filled);
            }
            lib.VehiclesByKuid.Clear();
            foreach (KeyValuePair<string, VehicleEntry> kv in rebuilt)
                lib.VehiclesByKuid[kv.Key] = kv.Value;
            return lib;
        }
        catch (Exception ex) when (ex is JsonException or IOException
                                       or UnauthorizedAccessException)
        {
            return new VehiclePhysicsLibrary
            {
                Loaded = false,
                LedgerPath = path,
                Status = $"unreadable {LedgerRelativePath} ({ex.GetType().Name}); " +
                         "explicit fallback: vehicles unresolved, powered " +
                         "never inferred",
            };
        }
    }

    /// <summary>Powered only when the ledger says so; unknown is never
    /// powered (report 76 P01 fallback rule).</summary>
    public bool IsPowered(string kuid)
        => VehiclesByKuid.TryGetValue(kuid, out VehicleEntry? v)
           && v.Powered == true;

    public VehicleEntry? Find(string kuid)
        => VehiclesByKuid.TryGetValue(kuid, out VehicleEntry? v) ? v : null;

    /// <summary>CLI --physics-check: prints and optionally writes a report.
    /// 0 = ledger loaded, 3 = explicit fallback (no data), 1 = bad args.</summary>
    public static int RunCheck(string assetsRoot, string? outDir)
    {
        VehiclePhysicsLibrary lib = Load(assetsRoot);
        Console.WriteLine($"physics-ledger: {lib.Status}");
        Console.WriteLine($"physics-ledger: path {lib.LedgerPath}");
        if (lib.Loaded)
        {
            int powered = lib.VehiclesByKuid.Values
                .Where(x => x.Powered == true).Select(x => x.Kuid)
                .Distinct().Count();
            int unpowered = lib.VehiclesByKuid.Values
                .Where(x => x.Powered == false).Select(x => x.Kuid)
                .Distinct().Count();
            Console.WriteLine($"physics-ledger: {lib.VehiclesByKuid.Count} " +
                              $"vehicle keys, {lib.EnginesByKuid.Count} " +
                              $"engines, {powered} powered, " +
                              $"{unpowered} unpowered, schema " +
                              $"{lib.LedgerSchema}");
        }
        if (outDir is not null)
        {
            Directory.CreateDirectory(outDir);
            string report = Path.Combine(outDir, "physics-check.json");
            var payload = new
            {
                loaded = lib.Loaded,
                status = lib.Status,
                ledgerPath = lib.LedgerPath,
                schema = lib.LedgerSchema,
                fallbacks = lib.Fallbacks,
                vehicles = lib.VehiclesByKuid.Count,
                engines = lib.EnginesByKuid.Count,
            };
            File.WriteAllText(report, JsonSerializer.Serialize(payload,
                new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"physics-ledger: wrote {report}");
        }
        return lib.Loaded ? 0 : 3;
    }
}
