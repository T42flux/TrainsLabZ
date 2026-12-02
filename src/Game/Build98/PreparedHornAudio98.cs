using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine;

internal sealed record PreparedHornAudio98(string Traincar, string SourceKey, string ConfigSha256,
    ClassicHornMode98 Mode, IReadOnlyDictionary<string, byte[]> Samples)
{
    private const string Role = ClassicVehicleAudioBanks98.Horn;

    internal bool TwoPart => Mode == ClassicHornMode98.TwoPart;
    internal string HornId => "local_horn_source_" + SourceKey.Replace(':', '_');
    internal string Voice(string role) => role == "main" ? HornId : HornId + "_" + role;

    internal static PreparedHornAudio98? Read(string directory, JsonElement row, SurveyorNativeConfig body, string traincar)
    {
        var field = body.Fields.SingleOrDefault(value => value.Name == Role);
        bool authored = field is not null;
        bool declared = row.TryGetProperty("hornSound", out var descriptor);
        bool pinned = row.GetProperty("sources").TryGetProperty(Role, out var source);
        if (authored != declared || authored != pinned || field is not null && (field.Kind != 13 || field.Value.Length != 8))
            throw new InvalidDataException("Prepared HornSoundSpec must match its exact original traincar dependency.");
        if (field is null) return null;

        var requested = body.ReadKuid(Role);
        var config = PreparedElectricVehicle98.ReadConfig(directory, row, Role);
        if (requested != PreparedLocalVehicleStore98.Kuid(descriptor.GetProperty("kuid")) ||
            requested != PreparedLocalVehicleStore98.Kuid(source.GetProperty("kuid")) ||
            !PreparedFreshNativeStock98.OwnKuid(config, requested) || config.ReadText("kind") != Role)
            throw new InvalidDataException("Prepared HornSoundSpec differs from its exact authored source.");

        var mode = ClassicVehicleAudioBanks98.ReadHornPolicy(config);
        var expected = ClassicVehicleAudioBanks98.ReadHornMembers(source.GetProperty("members").EnumerateObject()
            .Select(item => item.Name), mode);
        var descriptions = descriptor.GetProperty("samples").EnumerateObject()
            .ToDictionary(item => item.Name, item => item.Value, StringComparer.Ordinal);
        if (!expected.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(descriptions.Keys))
            throw new InvalidDataException("Prepared HornSoundSpec has missing, unsupported or renamed authored members.");

        var samples = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var (role, member) in expected)
        {
            var sample = descriptions[role];
            if (sample.GetProperty("sampleRate").GetInt32() is < 1 or > 192000)
                throw new InvalidDataException("Prepared HornSoundSpec has an unsupported PCM sample rate.");
            samples.Add(role, PreparedElectricAudio98.ReadSample98(directory, row, sample, Role, member,
                ClassicVehicleAudioBanks98.MaximumSampleBytes));
        }
        if (mode == ClassicHornMode98.TwoPart && !AudioEngine.MatchesPreparedHornQueue98(samples["start"], samples["loop"]))
            throw new InvalidDataException("Authored two-part horn attack and sustain PCM formats differ.");
        var configPin = source.GetProperty("members").GetProperty("config.chump");
        return new(traincar, FormattableString.Invariant($"{requested.User}:{requested.Content}:{requested.Version}"),
            PreparedLocalVehicleStore98.Text(configPin, "sha256"), mode, samples);
    }

    internal bool SameSource(PreparedHornAudio98 other) =>
        ConfigSha256 == other.ConfigSha256 && Mode == other.Mode && Samples.Count == other.Samples.Count &&
        Samples.All(item => other.Samples.TryGetValue(item.Key, out var bytes) && item.Value.AsSpan().SequenceEqual(bytes));
}

public sealed partial class AudioEngine
{
    private readonly Dictionary<string, PreparedHornAudio98> _preparedHornBanks98 = new(StringComparer.Ordinal);

    internal static bool MatchesPreparedHornQueue98(byte[] start, byte[] loop) =>
        DecodeWav(start) is { } attack && DecodeWav(loop) is { } sustain && attack.format == sustain.format &&
        attack.rate == sustain.rate;

    private void BindPreparedHorn98(PreparedHornAudio98 audio)
    {
        string id = audio.HornId;
        if (_traincarHorn.TryGetValue(audio.Traincar, out var existing) && existing != id)
            throw new InvalidDataException("Prepared horn conflicts with the traincar's existing audio owner.");
        if (_preparedHornBanks98.TryGetValue(id, out var bank))
        {
            if (!bank.SameSource(audio))
                throw new InvalidDataException("Conflicting prepared data for the same authored HornSoundSpec revision.");
        }
        else
        {
            bool threePart = audio.Mode == ClassicHornMode98.ThreePart;
            string[] hornRoles = threePart ? ["start", "loop", "end"] : audio.TwoPart ? ["start", "loop"] : ["main"];
            var roles = audio.Samples.ContainsKey("bell") ? hornRoles.Append("bell") : hornRoles;
            var voices = roles.Select(audio.Voice).ToArray();
            if (_horns.ContainsKey(id) || _nativeBells83.ContainsKey(audio.SourceKey) || voices.Any(voice =>
                _files.ContainsKey(voice) || _preparedWaves98.ContainsKey(voice) || _gains.ContainsKey(voice) ||
                _logical.ContainsKey(voice) || _hornClipToMain.ContainsKey(voice)))
                throw new InvalidDataException("Prepared horn conflicts with a registered audio resource.");
            foreach (string role in roles)
                BindPreparedSample98(audio.Voice(role), audio.Samples[role]);
            string? start = audio.Mode != ClassicHornMode98.OneShot ? audio.Voice("start") : null;
            string? loop = audio.Mode != ClassicHornMode98.OneShot ? audio.Voice("loop") : null;
            string? end = threePart ? audio.Voice("end") : null;
            _horns.Add(id, new(id, start, loop, end, 1, threePart ? "start-loop-stop" : audio.TwoPart ? "start-loop" : "one-shot",
                false, null, audio.SourceKey, threePart ? "horn/start.wav" : audio.TwoPart ? "horn_start.wav" : "horn.wav",
                audio.TwoPart ? NativeHornReleaseSeconds : 0, threePart ? "three-part" : audio.TwoPart ? "two-part" : "one-shot"));
            foreach (string role in hornRoles)
                _hornClipToMain.Add(audio.Voice(role), id);
            if (audio.Samples.ContainsKey("bell"))
                _nativeBells83.Add(audio.SourceKey, audio.Voice("bell"));
            _preparedHornBanks98.Add(id, audio);
            Prewarm(voices);
        }
        _traincarHorn.TryAdd(audio.Traincar, id);
    }
}
