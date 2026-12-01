using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal sealed class HighlandFreightCallbacks98
{
    internal const string ReceiptSha = "079628b5fdee3d7e1d35c35fda9fc8759ad5b9c840e87d72174ce977fdabcdc7";
    private static readonly (string Kuid, string Script, string Class)[] Sources =
    [
        ("-25:30:127", "gondola", "Gondola"),
        ("-25:64:127", "gondola", "Gondola"),
        ("44179:60006:1", "hopper", "Hopper"),
    ];

    internal sealed record Sample(string Filename, string Sha256, byte[] Bytes);
    internal sealed record Callback(string Class, Sample[] Samples);
    private readonly Dictionary<string, Callback> callbacks = new(StringComparer.Ordinal);
    internal IReadOnlyDictionary<string, Callback> Callbacks => callbacks;

    internal static bool Owns(TrainVehicle vehicle) =>
        vehicle.Spec.Source == "prepared-highland-profile4" &&
        vehicle.Spec.Traincar is "-25:30" or "-25:64" or "44179:60006" &&
        vehicle.AuthoredSeed is { SessionSha256: HighlandProfile4Session98.InputFingerprint,
            ProfileSha256: HighlandProfile4Placement98.ProfileSha };

    internal static HighlandFreightCallbacks98 Read(string mapDirectory)
    {
        if (Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDirectory)) != HighlandProfile4Placement98.Map)
            throw new InvalidDataException("Highland freight callbacks require the exact original route.");
        string directory = Path.Combine(mapDirectory, HighlandProfile4Session98.Bank, "roster-extension");
        using var proof = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(
            Path.Combine(directory, "receipt.json"), 64 * 1024, ReceiptSha));
        var root = proof.RootElement;
        if (Text(root, "schema") != "trainzlab-highland-roster-extension/1" ||
            Text(root, "profileKuid") != HighlandProfile4Placement98.ProfileKuid ||
            Text(root, "entrySha256") != HighlandProfile4Session98.InputFingerprint)
            throw new InvalidDataException("Highland freight callbacks require the exact Steaming Chips source bank.");
        var result = new HighlandFreightCallbacks98();
        foreach (var (kuid, script, @class) in Sources)
        {
            string folder = Path.Combine(directory, kuid.Replace(':', '_'));
            var declared = root.GetProperty("bodies").GetProperty(kuid);
            using var geometry = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(folder, "geometry.json"),
                512 * 1024, Text(declared, "geometrySha256")));
            var body = geometry.RootElement;
            var config = new SurveyorNativeConfig(PreparedLocalVehicleStore98.Read(Path.Combine(folder, "config.chump"),
                64 * 1024, Text(body, "configSha256")));
            var resource = config.ReadKuid("kuid");
            if (Text(body, "kuid") != kuid || FormattableString.Invariant($"{resource.User}:{resource.Content}:{resource.Version}") != kuid ||
                config.ReadText("kind") != "traincar" ||
                !config.ReadText("class").Equals(@class, StringComparison.OrdinalIgnoreCase) ||
                !config.ReadText("script").Equals(script, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Unexpected original Highland wagon callback owner: " + kuid);
            var bank = declared.GetProperty("scriptAndAudio");
            var sourceMembers = body.GetProperty("source").GetProperty("members");
            _ = Member(script + ".gs", 8 * 1024);
            var samples = new[] { "coal_load1.wav", "coal_dump1.wav" }
                .Select(filename => new Sample(filename, Text(bank, filename), Member(filename, 256 * 1024))).ToArray();
            if (samples.Any(sample => !AudioEngine.IsPreparedWorldPcm98(sample.Bytes)))
                throw new InvalidDataException("The original Highland loading sound is not the retained mono PCM source: " + kuid);
            result.callbacks.Add(kuid[..kuid.LastIndexOf(':')], new(@class, samples));

            byte[] Member(string name, int limit)
            {
                string digest = Text(bank, name);
                if (Text(sourceMembers.GetProperty(name), "sha256") != digest)
                    throw new InvalidDataException("A Highland loading callback member disagrees with its original source: " + name);
                return PreparedLocalVehicleStore98.Read(Path.Combine(folder, name), limit, digest);
            }
        }
        return result;
    }

    private static string Text(JsonElement row, string property) => PreparedLocalVehicleStore98.Text(row, property);
}
