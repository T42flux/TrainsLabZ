using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Original EngineSoundSpec authored policy, independently joined through
/// each traincar's enginesound KUID. IsRamping is member+b60's initialization
/// source (0x53cb54), not engine ignition or a fuel predicate.</summary>
public sealed class NativeSoundSpecification
{
    public const string RelativePath = "sounds/engine-policy-v1.json";
    public sealed record Profile(string Kuid, int Style, bool IsRamping,
        bool IsFading, float Speedup, bool EngineLoopPresent);
    public readonly record struct MemberFlags(byte IsRamping, byte IsFading, float Speedup);
    private readonly Dictionary<string, Profile> _profiles = new(StringComparer.Ordinal);
    private string? _pb15ConfigSha256;
    private readonly Dictionary<string, string?> _traincars = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Profile> _preparedDiesel98 = new(StringComparer.Ordinal);

    public NativeSoundSpecification(string assetRoot)
    {
        string path = Path.Combine(assetRoot, RelativePath);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;
        if (root.GetProperty("schema").GetString() != "trainzlab-native-engine-policy/1")
            throw new InvalidDataException("Unsupported original engine sound policy schema");
        foreach (var row in root.GetProperty("engines").EnumerateObject())
        {
            var p = row.Value;
            if (row.Name == PreparedGarrattAudio98.EngineKuid && p.TryGetProperty("source", out var source))
                _pb15ConfigSha256 = source.GetProperty("configSha256").GetString();
            float speedup = p.GetProperty("speedup").GetSingle();
            if (!float.IsFinite(speedup)) throw new InvalidDataException("Nonfinite original engine speedup");
            _profiles.Add(row.Name, new(row.Name, p.GetProperty("style").GetInt32(),
                p.GetProperty("isRamping").GetBoolean(), p.GetProperty("isFading").GetBoolean(),
                speedup, p.GetProperty("engineLoopPresent").GetBoolean()));
        }
        foreach (var row in root.GetProperty("traincars").EnumerateObject())
        {
            string? kuid = row.Value.ValueKind == JsonValueKind.Null ? null : row.Value.GetString();
            if (kuid is not null && !_profiles.ContainsKey(kuid))
                throw new InvalidDataException("Original engine sound profile missing: " + kuid);
            _traincars.Add(row.Name, kuid);
        }
    }

    internal void IncludePrepared98(IEnumerable<TrainzLab.Assets.PreparedLocalVehicle98> prepared)
    {
        foreach (var vehicle in prepared)
            if (vehicle.DieselAudio is { } diesel)
                _preparedDiesel98.Add(diesel.Key, diesel.Profile);
        foreach (var vehicle in prepared.Where(vehicle => vehicle.GarrattAudio is not null))
        {
            if (_pb15ConfigSha256 != PreparedGarrattAudio98.EngineConfigSha256 ||
                !_profiles.ContainsKey(PreparedGarrattAudio98.EngineKuid))
                throw new InvalidDataException("The authored PB15 EngineSoundSpec is absent.");
            _traincars.Add(vehicle.Template.Kuid, PreparedGarrattAudio98.EngineKuid);
        }
    }

    /// <summary>True with a null profile means the original traincar authors no
    /// enginesound. False means the traincar was not audited; do not infer one.</summary>
    internal bool TryGetPreparedDiesel98(string traincarKuid, out Profile? profile) =>
        _preparedDiesel98.TryGetValue(traincarKuid, out profile);

    public bool TryGetForTraincar(string traincarKuid, out Profile? profile)
    {
        if (TryGetPreparedDiesel98(traincarKuid, out profile)) return true;
        profile = null;
        if (!_traincars.TryGetValue(traincarKuid, out var kuid)) return false;
        if (kuid is not null) profile = _profiles[kuid];
        return true;
    }

    /// <summary>Fresh member stores from 0x53cb54. The independent Vehicle+18
    /// boolean bypasses this branch. No spec also leaves the constructor's zeros.</summary>
    public static MemberFlags Initialize(Profile? profile, byte vehicleFlag)
    {
        if (profile is null || vehicleFlag != 0) return default;
        return profile.IsRamping ? new(1, 0, 0f) :
            new(0, (byte)(profile.IsFading ? 1 : 0), profile.Speedup);
    }
}
