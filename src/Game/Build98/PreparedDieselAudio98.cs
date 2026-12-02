using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine;

internal sealed record PreparedDieselAudio98(string Key, NativeSoundSpecification.Profile Profile,
    IReadOnlyDictionary<string, byte[]> Samples)
{
    private const string Role = ClassicVehicleAudioBanks98.Engine;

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
        var (fading, speedup) = ClassicVehicleAudioBanks98.ReadEnginePolicy(config);
        var expected = ClassicVehicleAudioBanks98.ReadEngineMembers(source.GetProperty("members").EnumerateObject().Select(item => item.Name));
        var declared = descriptor.GetProperty("samples").EnumerateObject()
            .ToDictionary(item => item.Name, item => item.Value, StringComparer.Ordinal);
        if (!expected.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(declared.Keys))
            throw new InvalidDataException("Prepared diesel EngineSoundSpec has missing, unsupported or renamed authored members.");

        int total = 0;
        var samples = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var (clip, member) in expected)
        {
            byte[] bytes = PreparedElectricAudio98.ReadSample98(directory, row, declared[clip], Role, member,
                ClassicVehicleAudioBanks98.MaximumSampleBytes, pcm16: true);
            total += bytes.Length;
            if (total > ClassicVehicleAudioBanks98.MaximumEngineBytes)
                throw new InvalidDataException("Prepared diesel EngineSoundSpec exceeds its PCM bank size limit.");
            samples.Add(clip, bytes);
        }
        var profile = new NativeSoundSpecification.Profile(
            FormattableString.Invariant($"{requested.User}:{requested.Content}:{requested.Version}"),
            0, true, fading, speedup, false);
        return new(key, profile, samples);
    }
}
