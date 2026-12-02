using System.Globalization;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine;

internal sealed record PreparedDieselAudio98(string Key, NativeSoundSpecification.Profile Profile,
    IReadOnlyDictionary<string, byte[]> Samples)
{
    private const string Role = "enginesound";
    private const int MaxMemberBytes = 16 * 1024 * 1024;
    private const int MaxBankBytes = 128 * 1024 * 1024;
    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".wav", ".ogg", ".mp3", ".flac", ".aac", ".aiff", ".aif", ".wma" };

    internal string EngineTag => "local_diesel_" + Key.Replace(':', '_');
    internal string Voice(string clip) => "eng_" + EngineTag + "_" + clip;

    internal static bool VerifyDeclaration(JsonElement row, SurveyorNativeConfig body)
    {
        var field = body.Fields.SingleOrDefault(value => value.Name == Role);
        bool hasSound = field is not null;
        bool declared = row.TryGetProperty("engineSound", out var descriptor);
        var sources = row.GetProperty("sources");
        if (hasSound != declared || hasSound != sources.TryGetProperty(Role, out _) ||
            hasSound && (field!.Kind != 13 || field.Value.Length != 8 ||
                body.ReadKuid(Role) != PreparedLocalVehicleStore98.Kuid(descriptor.GetProperty("kuid"))))
            throw new InvalidDataException("Prepared diesel Enginesound must match its exact original traincar dependency.");
        return hasSound;
    }

    internal static PreparedDieselAudio98? Read(string directory, JsonElement row, SurveyorNativeConfig body, string key)
    {
        if (!VerifyDeclaration(row, body)) return null;
        var descriptor = row.GetProperty("engineSound");
        var source = row.GetProperty("sources").GetProperty(Role);
        var requested = body.ReadKuid(Role);
        var config = PreparedElectricVehicle98.ReadConfig(directory, row, Role);
        if (!PreparedFreshNativeStock98.OwnKuid(config, requested) ||
            requested != PreparedLocalVehicleStore98.Kuid(source.GetProperty("kuid")) || config.ReadText("kind") != Role)
            throw new InvalidDataException("Prepared diesel EngineSoundSpec differs from its exact authored source.");
        float build = PreparedElectricVehicle98.Number(config, "trainz-build", 1f);
        float style = PreparedElectricVehicle98.Number(config, "style", 0f);
        float ramping = PreparedElectricVehicle98.Number(config, "isramping", 1f);
        float fading = PreparedElectricVehicle98.Number(config, "isfading", 0f);
        float speedup = PreparedElectricVehicle98.Number(config, "speedup", 1f);
        if (build <= 0 || build > 3.8f || style != 0 || ramping != 1 || fading is not (0 or 1) || speedup <= 0 ||
            config.Fields.Any(field => field.Name is "class" or "script" or "soundscript" ||
                field.Name == "kuid-table" && (field.Kind != 0 || PreparedElectricVehicle98.Children(field).Fields.Count != 0)))
            throw new InvalidDataException("The supported diesel EngineSoundSpec must use Classic ramping style 0 without external sound routes.");

        var expected = new Dictionary<string, string>(StringComparer.Ordinal);
        var rawMembers = source.GetProperty("members");
        for (int notch = 1; notch <= 8; notch++)
        {
            string n = notch.ToString(CultureInfo.InvariantCulture);
            expected.Add("idle_" + n, "idle " + n + ".wav");
            if (notch < 8)
                expected.Add(FormattableString.Invariant($"up_{notch}_{notch + 1}"),
                    FormattableString.Invariant($"up {notch} - {notch + 1}.wav"));
            if (notch > 1)
                expected.Add(FormattableString.Invariant($"down_{notch}_{notch - 1}"),
                    FormattableString.Invariant($"down {notch} - {notch - 1}.wav"));
        }
        foreach (string optional in new[] { "start", "stop" })
            if (rawMembers.TryGetProperty(optional + ".wav", out _)) expected.Add(optional, optional + ".wav");
        var authored = rawMembers.EnumerateObject().Select(item => item.Name)
            .Where(name => AudioExtensions.Contains(Path.GetExtension(name))).ToHashSet(StringComparer.Ordinal);
        var declared = descriptor.GetProperty("samples").EnumerateObject()
            .ToDictionary(item => item.Name, item => item.Value, StringComparer.Ordinal);
        if (!authored.SetEquals(expected.Values) || !expected.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(declared.Keys))
            throw new InvalidDataException("Prepared diesel EngineSoundSpec has missing, unsupported or renamed authored members.");

        int total = 0;
        var samples = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var (clip, member) in expected)
        {
            byte[] bytes = PreparedElectricAudio98.ReadSample98(directory, row, declared[clip], Role, member, MaxMemberBytes, pcm16: true);
            total += bytes.Length;
            if (total > MaxBankBytes)
                throw new InvalidDataException("Prepared diesel EngineSoundSpec exceeds its PCM bank size limit.");
            samples.Add(clip, bytes);
        }
        var profile = new NativeSoundSpecification.Profile(
            FormattableString.Invariant($"{requested.User}:{requested.Content}:{requested.Version}"),
            0, true, fading == 1f, speedup, false);
        return new(key, profile, samples);
    }
}
