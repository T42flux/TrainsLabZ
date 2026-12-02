using System.Text.Json;
using System.Security.Cryptography;

namespace TrainzLab.Engine;

/// <summary>
/// Recovered per-vehicle physics data. Source: original traincar/engine configs
/// extracted from the shipped archives (record73 sources) and decoded session
/// vehicle identities; see ja-lab/out/record76/work/physics/findings.md.
///
/// Units (source facts / documented enginespec reading, not all proven by
/// disassembly; the labels travel with each value):
///  - mass_kg: traincar config "mass" (kg).
///  - maxspeed: m/s.
///  - max-accel / max-decel: engine config values, treated as pounds-force and
///    converted to newtons with the shipped 4.448 constant. The DCC physics function in
///    libtrainz_ang1gs.so loads exactly 4.448 next to its acceleration-limit
///    math (disassembly inference), but the config unit itself remains an
///    inference, not a proven fact.
///  - throttle-power / dynamic-brake: notch -> (speed m/s, force kN).
///    Native EngineControls update 0x899f38 applies tableValue * 1000;
///    table evaluation at 0x5bf0ec interpolates between authored notch keys.
///  - pressure: original absolute units; gauge psi = (P-.00103341)/.0000703.
///    volume/flowsize retain authored units and the original transfer formula.
/// </summary>
public sealed class EngineData
{
    public required string Kuid { get; init; }
    /// <summary>Original config kind; steam-engine is never reclassified as diesel.</summary>
    public string Kind {get;init;}="engine";
    /// <summary>Source steam scalar/array values. Their presence does not claim
    /// the complete native SteamEngineControls thermodynamic owner is bound.</summary>
    public IReadOnlyDictionary<string,float[]> SteamParameters {get;init;}=new Dictionary<string,float[]>();
    public string? Rem { get; init; }
    public string? Source { get; init; }
    public string? Sha256 { get; init; }
    public float MaxSpeedMps { get; init; }
    public float MaxAccelLbf { get; init; }
    public float MaxDecelLbf { get; init; }
    public float RawMaxAccelLbf { get; init; }
    public float RawMaxDecelLbf { get; init; }
    public float? TrainzBuild { get; init; }
    public float Adhesion { get; init; }
    /// <summary>The engine's authored fuel mass (config mass.fuel x scale). The native
    /// engine specification exposes it at +0x168 and the channel publisher seeds its effort
    /// admission double from it (verified 81/81 on the captured original).</summary>
    public float FuelMassKg { get; init; }
    /// <summary>Original motor.resistance at EngineSpec+16c, default zero.
    /// The realistic force callback899f38 returns immediately when nonpositive.</summary>
    public float MotorResistance {get;init;}
    /// <summary>Original motor.maxvoltage at EngineSpec+170, default zero;
    /// used by899f38's effort/load publication, not a fitted traction limit.</summary>
    public float MaximumVoltage {get;init;}
    /// <summary>Original motor.throttle-notches, binary32 default8, stored
    /// at EngineSpec+188 by native5db8d0..5db8f4. Separate from force-table size.</summary>
    public float ThrottleNotches {get;init;}=8;
    public float BrakeRatio { get; init; }
    public float MovingFrictionCoefficient { get; init; }
    public float AirDragCoefficient { get; init; }
    public float SurfaceArea { get; init; }
    public int AxleCount { get; init; }
    /// <summary>Original generic spec+0x1e0, source motor tag with native default1.
    /// Steam wheel initialization copies it to the driving-weight multiplier.</summary>
    public float DrivingWheelWeightRatio {get;init;}=1;
    public float ThrottleAdjustmentRate { get; init; } = .01f;
    public List<(float Speed, float Value)>[] ThrottlePower { get; init; } =
        Array.Empty<List<(float, float)>>();
    public List<(float Speed, float Value)>[] DynamicBrake { get; init; } =
        Array.Empty<List<(float, float)>>();
    public Dictionary<string, float> Pressures { get; init; } = new();
    public Dictionary<string, float> Volumes { get; init; } = new();
    public Dictionary<string, float> Flowsizes { get; init; } = new();

    public float MaxAccelN => MaxAccelLbf * LbfToN;
    public float MaxDecelN => MaxDecelLbf * LbfToN;
    // Preserve the native game's rounded constant, not a substituted modern
    // lbf conversion (0x89bdf8, consumed at 0x89ba68).
    public const float LbfToN = 4.448f;
}

/// <summary>One vehicle identity resolved against the recovered catalog.</summary>
public sealed class VehiclePhysicsSpec
{
    public required string Name { get; init; }
    public string Traincar { get; init; } = "";
    public string EngineKuid { get; init; } = "";
    public float MassKg { get; init; }
    public bool Powered { get; init; }
    /// <summary>Source-derived TrainCarSpec +0x2cc. Null means no original
    /// config metadata was installed; Powered then supplies an explicit
    /// application fallback, not a proved original input producer.</summary>
    public byte? OriginalDccDisabledByte { get; init; }
    /// <summary>Original TrainCarSpec+0x2cd, loaded from "real-engine" with
    /// default one. The frontmost controllable Vehicle also accepts byte zero;
    /// it is separate from the config "engine" flag.</summary>
    public byte? OriginalRealEngineByte { get; init; }
    public byte DccDisabledByte => OriginalDccDisabledByte ?? (Powered ? (byte)0 : (byte)1);
    public bool DisableExtraTrackSounds { get; init; }
    internal OpenTK.Mathematics.Vector3 TunnelCameraOffset98 { get; init; } = NativeDriverTunnelCamera98.DefaultOffset;
    public EngineData? Engine { get; init; }
    internal PreparedGarrattSteam98? PreparedSteam98 { get; init; }
    internal PreparedSteamRpmAudio98? NumberedSteamAudio98 { get; init; }
    internal bool VerifiedNoEngineSoundSpec98 { get; init; }
    internal IReadOnlyDictionary<string, OpenTK.Mathematics.Vector3>? PreparedBodyAttachments98 { get; set; }
    /// <summary>"recovered" (config chain), "base" (matched by type name) or
    /// "fallback" (no catalog entry).</summary>
    public required string Source { get; init; }
    public float? AuthoredMaxTractiveEffortN { get; init; }
    public float MaxCompressionStressN { get; init; }
    public float MaxExpansionStressN { get; init; } = 2500000;
    public float MaxCoupleSpeedMps { get; init; } = 8;
    public float MaxCouplerGap { get; init; } = .08f;
    // TrainCarInfo 0x5cb440/0x5cb44c: stationary notch-8 table *800.
    public float MaxTractiveEffortN => AuthoredMaxTractiveEffortN ??
        (Engine is { } e ? Math.Max(0, TrainPhysics.SampleForceTable(e.ThrottlePower, 0, 8)) * 800 : 0);
}

/// <summary>
/// Single parameter-loading module. Loads
/// &lt;assets&gt;/physics/physics_catalog.json (the recovered ledger this item
/// produces for the integrator to merge; P01's physics_parameters.json is the
/// same data in a different layout and can be mapped here). Without the file
/// every vehicle gets an explicit fallback spec and the old uniform constants,
/// so a missing ledger is visible instead of silently uniform.
/// </summary>
public static class TrainPhysicsCatalog
{
    public const string RelativePath = "physics/physics_catalog.json";
    private static Dictionary<string, VehiclePhysicsSpec> _byName =
        new(StringComparer.OrdinalIgnoreCase);
    private static Dictionary<string, VehiclePhysicsSpec> _byBase =
        new(StringComparer.OrdinalIgnoreCase);
    private static Dictionary<string, EngineData> _engines =
        new(StringComparer.Ordinal);
    private static bool _loaded;
    private static Dictionary<string, byte> _dccDisabled = new(StringComparer.Ordinal);
    private static Dictionary<string, byte> _realEngine = new(StringComparer.Ordinal);
    private static string _source = "fallback (catalog not loaded)";

    public static string SourceDescription => _source;
    public static int VehicleCount => _byName.Count;

    /// <summary>Lazy fallback init for selftests/tools that build sims without
    /// the asset load path. Behaviour is the documented fallback until Load is
    /// called with the real assets directory.</summary>
    public static void EnsureLoaded()
    {
        if (_loaded)
            return;
        _loaded = true;
        _source = "fallback (catalog not installed)";
    }

    public static void Load(string assetsDir)
    {
        // Route/catalog changes must not keep specs from a previous asset tree.
        _byName.Clear();
        _byBase.Clear();
        _engines.Clear();
        _dccDisabled.Clear();
        _realEngine.Clear();
        _source = "fallback (catalog not installed)";
        _loaded = true;
        string path = Path.Combine(assetsDir, RelativePath);
        if (!File.Exists(path))
        {
            Console.WriteLine(
                $"physics: {path} not found; using documented fallback constants " +
                "(uniform acceleration/braking until the parameter ledger is installed)");
            return;
        }
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement root = doc.RootElement;
        // Version metadata is extracted separately so the original config
        // values and historical catalog remain intact. Match provenance hashes
        // before applying the original loader's compatibility rule.
        string metadataPath=Path.Combine(assetsDir,"physics","engine_runtime_metadata.json");
        using JsonDocument? metadata=File.Exists(metadataPath)?JsonDocument.Parse(File.ReadAllText(metadataPath)):null;
        string realisticPath=Path.Combine(assetsDir,"physics","engine_realistic_fields.json");
        using JsonDocument? realistic=File.Exists(realisticPath)?JsonDocument.Parse(File.ReadAllBytes(realisticPath)):null;
        if(realistic is not null&&(realistic.RootElement.GetProperty("schema").GetString()!="source-realistic-engine-fields74/1"||
            realistic.RootElement.GetProperty("catalogSha256").GetString()!=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant()))
            throw new InvalidDataException("Original realistic engine fields do not match the physics catalogue.");
        JsonElement engines = root.GetProperty("engines");
        foreach (JsonProperty kv in engines.EnumerateObject())
        {
            JsonElement e = kv.Value;
            float? build=null;
            if(metadata is not null && metadata.RootElement.GetProperty("engines").TryGetProperty(kv.Name,out var version) &&
                version.GetProperty("sha256").GetString()==Str(e,"sha256"))
                build=version.GetProperty("trainzBuild").ValueKind==JsonValueKind.Null?
                    NativeEngineLimits.MissingBuild:version.GetProperty("trainzBuild").GetSingle();
            var throttle = new List<(float, float)>[9];
            var dynamic = new List<(float, float)>[9];
            ParseTables(e, "throttle_power", throttle);
            ParseTables(e, "dynamic_brake", dynamic);
            var pressures = ReadFloatMap(e, "pressures");
            var volumes = ReadFloatMap(e, "volumes");
            var flows = ReadFloatMap(e, "flowsizes");
            float motorResistance=F(e,"resistance"),maximumVoltage=F(e,"maxvoltage");
            float throttleNotches=e.TryGetProperty("throttle_notches",out var authoredNotches)&&authoredNotches.ValueKind==JsonValueKind.Number?authoredNotches.GetSingle():8;
            if(realistic is not null)
            {
                if(!realistic.RootElement.GetProperty("engines").TryGetProperty(kv.Name,out var fields)||
                    fields.GetProperty("sourceSha256").GetString()!=Str(e,"sha256"))
                    throw new InvalidDataException("Missing or mismatched original realistic engine fields for "+kv.Name);
                motorResistance=fields.GetProperty("motorResistance").GetSingle();
                maximumVoltage=fields.GetProperty("maximumVoltage").GetSingle();
                if(fields.TryGetProperty("throttleNotches",out var sourceNotches))throttleNotches=sourceNotches.GetSingle();
            }
            _engines[kv.Name] = new EngineData
            {
                Kuid = kv.Name,
                Kind=Str(e,"kind")??"engine",
                SteamParameters=ReadSteamParameters(e),
                Rem = Str(e, "rem"),
                Source = Str(e, "source"),
                Sha256 = Str(e, "sha256"),
                MaxSpeedMps = F(e, "maxspeed"),
                RawMaxAccelLbf = F(e, "max_accel"),
                RawMaxDecelLbf = F(e, "max_decel"),
                TrainzBuild = build,
                MaxAccelLbf = build is float aBuild?NativeEngineLimits.Acceleration(F(e,"max_accel"),aBuild):F(e,"max_accel"),
                MaxDecelLbf = build is float dBuild?NativeEngineLimits.Deceleration(F(e,"max_decel"),dBuild):F(e,"max_decel"),
                Adhesion = F(e, "adhesion"),
                FuelMassKg = FuelMass(e),
                MotorResistance=motorResistance,MaximumVoltage=maximumVoltage,ThrottleNotches=throttleNotches,
                BrakeRatio = F(e, "brakeratio"),
                MovingFrictionCoefficient = F(e, "moving_friction_coefficient"),
                AirDragCoefficient = F(e, "air_drag_coefficient"),
                SurfaceArea = F(e, "surface_area"),
                AxleCount = (int)F(e, "axle_count"),
                DrivingWheelWeightRatio=e.TryGetProperty("driving_wheel_weight_ratio",out var drivingRatio)?drivingRatio.GetSingle():1,
                ThrottleAdjustmentRate = e.TryGetProperty("throttle_adjustment_rate", out var rate)
                    ? Math.Clamp(rate.GetSingle(), 0f, 1f) : .01f,
                ThrottlePower = throttle,
                DynamicBrake = dynamic,
                Pressures = pressures,
                Volumes = volumes,
                Flowsizes = flows,
            };
        }
        JsonElement traincars = root.GetProperty("traincars");
        string traincarMetadataPath=Path.Combine(assetsDir,"physics","traincar_runtime_metadata.json");
        if(File.Exists(traincarMetadataPath))
        {
            using var traincarMetadata=JsonDocument.Parse(File.ReadAllText(traincarMetadataPath));
            var metadataRoot=traincarMetadata.RootElement;
            string catalogHash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
            if(metadataRoot.GetProperty("schema").GetString()!="traincar-runtime-metadata/1" ||
                metadataRoot.GetProperty("catalogSha256").GetString()!=catalogHash)
                throw new InvalidDataException("Traincar runtime metadata does not match the physics catalog.");
            foreach(var entry in traincars.EnumerateObject())
            {
                if(!metadataRoot.GetProperty("traincars").TryGetProperty(entry.Name,out var config) ||
                    config.GetProperty("sourceSha256").GetString()!=Str(entry.Value,"sha256"))
                    throw new InvalidDataException($"Missing or mismatched original traincar config: {entry.Name}");
                int engineTag=config.GetProperty("engineTag").GetInt32();
                byte disabled=config.GetProperty("disabledByte").GetByte();
                if(disabled!=NativeDccVehicleSpecification.DisabledFromEngineTag(engineTag) ||
                    B(entry.Value,"powered")!=(engineTag==1))
                    throw new InvalidDataException($"Invalid original traincar engine flag: {entry.Name}");
                _dccDisabled.Add(entry.Name,disabled);
                if(config.TryGetProperty("realEngineTag",out var realTag) &&
                    config.TryGetProperty("realEngineByte",out var realByte))
                {
                    byte originalByte=realByte.GetByte();
                    if(originalByte!=(realTag.GetInt32()==1?(byte)1:(byte)0))
                        throw new InvalidDataException($"Invalid original real-engine flag: {entry.Name}");
                    _realEngine.Add(entry.Name,originalByte);
                }
            }
        }
        var tcmass = new Dictionary<string, (float Mass, bool Powered, string Engine)>();
        var tcParameters = traincars.EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value);
        foreach (JsonProperty kv in traincars.EnumerateObject())
        {
            JsonElement t = kv.Value;
            tcmass[kv.Name] = (F(t, "mass_kg"), B(t, "powered"), Str(t, "enginespec") ?? "");
        }
        if (root.TryGetProperty("vehicles_by_name", out JsonElement byName))
            foreach (JsonProperty kv in byName.EnumerateObject())
                _byName[kv.Name] = MakeSpec(kv.Name, kv.Value, tcmass, tcParameters);
        if (root.TryGetProperty("vehicles_by_base", out JsonElement byBase))
            foreach (JsonProperty kv in byBase.EnumerateObject())
            {
                JsonElement v = kv.Value;
                string k = Str(v, "traincar") ?? "";
                if (tcmass.TryGetValue(k, out var tc))
                    _byBase[kv.Name] = MakeSpec(kv.Name,v,tcmass,tcParameters,"base");
            }
        _source = $"recovered catalog: {_byName.Count} named vehicles, " +
                  $"{_byBase.Count} type bases, {_engines.Count} engines";
        Console.WriteLine($"physics: {path}: {_source}");
    }

    private static VehiclePhysicsSpec MakeSpec(string name, JsonElement v,
        Dictionary<string, (float Mass, bool Powered, string Engine)> tcmass,
        Dictionary<string,JsonElement> parameters, string source="recovered")
    {
        string k = Str(v, "traincar") ?? "";
        tcmass.TryGetValue(k, out var tc);
        string engine = Str(v, "engine") ?? tc.Engine ?? "";
        parameters.TryGetValue(k,out var raw);
        float Param(string key,float fallback) => raw.ValueKind==JsonValueKind.Object && raw.TryGetProperty(key,out var p) ? p.GetSingle() : fallback;
        return new VehiclePhysicsSpec
        {
            Name = name,
            Traincar = k,
            EngineKuid = engine,
            MassKg = v.TryGetProperty("mass_kg", out JsonElement m) ? m.GetSingle() : tc.Mass,
            Powered = v.TryGetProperty("powered", out JsonElement p) ? p.GetBoolean() : tc.Powered,
            OriginalDccDisabledByte = _dccDisabled.TryGetValue(k,out byte disabled) ? disabled : null,
            OriginalRealEngineByte = _realEngine.TryGetValue(k,out byte realEngine) ? realEngine : null,
            Engine = engine.Length > 0 && _engines.TryGetValue(engine, out EngineData? ed) ? ed : null,
            Source = source,
            DisableExtraTrackSounds = raw.ValueKind==JsonValueKind.Object && B(raw,"disable_extra_track_sounds"),
            AuthoredMaxTractiveEffortN = raw.ValueKind==JsonValueKind.Object && raw.TryGetProperty("max_tractive_effort",out var limit) ? limit.GetSingle() : null,
            MaxCompressionStressN=Param("max_coupler_compression_stress",0),
            MaxExpansionStressN=Param("max_coupler_expansion_stress",2500000),
            MaxCoupleSpeedMps=Param("max_couple_velocity",8),
            MaxCouplerGap=Param("max_coupler_gap",.08f),
        };
    }

    /// <summary>Resolve one runtime vehicle name. Exact name, then the type
    /// base (trailing " 12" stripped), then the explicit fallback. The fallback
    /// reproduces the documented pre-ledger constants (0.4 m/s^2 traction /
    /// 0.8 m/s^2 brake / 100 km/h for a 100 t vehicle) so synthetic tool trains
    /// and a not-yet-installed ledger behave predictably instead of silently
    /// getting identical-but-unknown performance.</summary>
    public static VehiclePhysicsSpec Resolve(string name)
    {
        EnsureLoaded();
        if (_byName.TryGetValue(name, out VehiclePhysicsSpec? spec))
            return spec;
        // A type's own number is part of its identity (e.g. HST Class 43).
        // Only strip a trailing instance number after trying the full type.
        if (_byBase.TryGetValue(name, out VehiclePhysicsSpec? exactBase))
            return exactBase;
        string baseName = StripNumber(name);
        if (_byBase.TryGetValue(baseName, out VehiclePhysicsSpec? baseSpec))
            return baseSpec;
        return Fallback(name);
    }

    /// <summary>Authored instance names are not model names. Resolve a supplied
    /// original identity exactly; a foreign identity must not acquire generic physics.</summary>
    public static VehiclePhysicsSpec ResolveTraincar(string? kuid,string name)
    {
        if(string.IsNullOrEmpty(kuid))return Resolve(name);
        EnsureLoaded();
        return _byName.Values.Concat(_byBase.Values).FirstOrDefault(v=>v.Traincar==kuid&&v.Source!="fallback")
            ??throw new InvalidDataException("No installed original physics for traincar "+kuid+" ("+name+")");
    }

    public static VehiclePhysicsSpec Fallback(string name) => new()
    {
        Name = name,
        Source = "fallback",
        MassKg = 100000f,
        Powered = true,
        Engine = new EngineData
        {
            Kuid = "fallback",
            Rem = "documented fallback constants",
            MaxSpeedMps = 100f / 3.6f,
            MaxAccelLbf = 0.4f * 100000f / EngineData.LbfToN,
            MaxDecelLbf = 0.8f * 100000f / EngineData.LbfToN,
            MovingFrictionCoefficient = 0f,
            AirDragCoefficient = 0f,
        },
    };

    public static EngineData? Engine(string kuid) =>
        _engines.TryGetValue(kuid, out EngineData? e) ? e : null;

    private static string StripNumber(string name)
    {
        int i = name.Length;
        while (i > 0 && char.IsDigit(name[i - 1]))
            i--;
        if (i < name.Length && i > 0 && name[i - 1] == ' ')
            return name[..(i - 1)];
        return name;
    }

    private static void ParseTables(JsonElement e, string key,
        List<(float, float)>[] target)
    {
        if (!e.TryGetProperty(key, out JsonElement tables) ||
            tables.ValueKind != JsonValueKind.Object)
            return;
        foreach (JsonProperty kv in tables.EnumerateObject())
        {
            if (!int.TryParse(kv.Name, out int notch) || notch < 0 || notch >= target.Length)
                continue;
            // The JSON writer emits object keys; the array pairs arrive as
            // [[speed,value],...] under the notch name.
            var points = new List<(float, float)>();
            foreach (JsonElement pair in kv.Value.EnumerateArray())
                points.Add((pair[0].GetSingle(), pair[1].GetSingle()));
            points.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            target[notch] = points;
        }
    }

    private static Dictionary<string, float> ReadFloatMap(JsonElement e, string key)
    {
        var map = new Dictionary<string, float>(StringComparer.Ordinal);
        if (e.TryGetProperty(key, out JsonElement obj) && obj.ValueKind == JsonValueKind.Object)
            foreach (JsonProperty kv in obj.EnumerateObject())
                if (kv.Value.ValueKind == JsonValueKind.Number)
                    map[kv.Name] = kv.Value.GetSingle();
        return map;
    }

    private static IReadOnlyDictionary<string,float[]> ReadSteamParameters(JsonElement engine)
    {
        var result=new Dictionary<string,float[]>(StringComparer.Ordinal);
        if(!engine.TryGetProperty("raw_steam",out var steam)||steam.ValueKind!=JsonValueKind.Object)
            return result;
        foreach(var property in steam.EnumerateObject())
        {
            var value=property.Value;
            float[] values=value.ValueKind==JsonValueKind.Array
                ?value.EnumerateArray().Select(NumberOf).ToArray():new[]{NumberOf(value)};
            if(values.Length==0||values.Any(x=>!float.IsFinite(x)))
                throw new InvalidDataException("Invalid authored steam parameter "+property.Name);
            result.Add(property.Name,values);
        }
        return result;
    }

    /// <summary>The authored fuel mass: config mass.fuel times mass.scale when present.
    /// The catalog stores these as either numbers, numeric strings or one-element arrays.</summary>
    private static float FuelMass(JsonElement engine)
    {
        if (!engine.TryGetProperty("raw_mass", out var mass) ||
            !mass.TryGetProperty("fuel", out var fuel))
            return 0f;
        float value = NumberOf(fuel);
        if (mass.TryGetProperty("scale", out var scale))
            value *= NumberOf(scale);
        return value;
    }

    private static float NumberOf(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in value.EnumerateArray())
                return NumberOf(item);
            return 0f;
        }
        if (value.ValueKind == JsonValueKind.String)
            return float.Parse(value.GetString()!,
                System.Globalization.CultureInfo.InvariantCulture);
        return value.ValueKind == JsonValueKind.Number ? value.GetSingle() : 0f;
    }

    private static float F(JsonElement e, string key) =>
        e.TryGetProperty(key, out JsonElement v) && v.ValueKind == JsonValueKind.Number
            ? v.GetSingle()
            : 0f;

    private static string? Str(JsonElement e, string key) =>
        e.TryGetProperty(key, out JsonElement v) && v.ValueKind == JsonValueKind.String
            ? v.GetString()
            : null;

    private static bool B(JsonElement e, string key) =>
        e.TryGetProperty(key, out JsonElement v) && v.ValueKind == JsonValueKind.True;
}
