using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine;

internal sealed record PreparedHornAudio98(string Traincar, string SourceKey, string ConfigSha256,
    bool TwoPart, IReadOnlyDictionary<string, byte[]> Samples)
{
    private const string Role = "hornsound";
    private static readonly Dictionary<string, string> Members = new(StringComparer.Ordinal)
    {
        ["main"] = "horn.wav", ["start"] = "horn_start.wav", ["loop"] = "horn_loop.wav",
        ["end"] = "horn_end.wav", ["bell"] = "idle 1.wav",
    };
    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".wav", ".ogg", ".mp3", ".flac", ".aac", ".aiff", ".aif", ".wma" };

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

        float build = PreparedElectricVehicle98.Number(config, "trainz-build", 1f);
        float twoPart = PreparedElectricVehicle98.Number(config, "two-part", 0f);
        float threePart = PreparedElectricVehicle98.Number(config, "three-part", 0f);
        if (build <= 0 || build > 3.8f || twoPart is not (0 or 1) || threePart != 0)
            throw new InvalidDataException("Supported HornSoundSpec families are one-shot and authored two-part horns.");
        if (config.Fields.Any(field => field.Name is "class" or "script" or "soundscript" ||
            field.Name == "kuid-table" && (field.Kind != 0 || PreparedElectricVehicle98.Children(field).Fields.Count != 0)))
            throw new InvalidDataException("HornSoundSpec declares additional scripted or KUID-owned sound data.");

        var authoredMembers = source.GetProperty("members").EnumerateObject().Select(item => item.Name)
            .Where(name => AudioExtensions.Contains(Path.GetExtension(name))).ToHashSet(StringComparer.Ordinal);
        var expected = Members.Where(member => authoredMembers.Contains(member.Value))
            .ToDictionary(member => member.Key, member => member.Value, StringComparer.Ordinal);
        var descriptions = descriptor.GetProperty("samples").EnumerateObject()
            .ToDictionary(item => item.Name, item => item.Value, StringComparer.Ordinal);
        string[] required = twoPart == 1 ? ["start", "loop"] : ["main"];
        if (!authoredMembers.SetEquals(expected.Values) || !expected.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(descriptions.Keys) ||
            required.Any(role => !expected.ContainsKey(role)))
            throw new InvalidDataException("Prepared HornSoundSpec has missing, unsupported or renamed authored members.");

        var samples = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var (role, member) in expected)
        {
            var sample = descriptions[role];
            if (sample.GetProperty("sampleRate").GetInt32() is < 1 or > 192000)
                throw new InvalidDataException("Prepared HornSoundSpec has an unsupported PCM sample rate.");
            samples.Add(role, PreparedElectricAudio98.ReadSample98(directory, row, sample, Role, member, 16 * 1024 * 1024));
        }
        if (twoPart == 1 && !AudioEngine.MatchesPreparedHornQueue98(samples["start"], samples["loop"]))
            throw new InvalidDataException("Authored two-part horn attack and sustain PCM formats differ.");
        var configPin = source.GetProperty("members").GetProperty("config.chump");
        return new(traincar, FormattableString.Invariant($"{requested.User}:{requested.Content}:{requested.Version}"),
            PreparedLocalVehicleStore98.Text(configPin, "sha256"), twoPart == 1, samples);
    }

    internal bool SameSource(PreparedHornAudio98 other) =>
        ConfigSha256 == other.ConfigSha256 && TwoPart == other.TwoPart && Samples.Count == other.Samples.Count &&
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
            string[] hornRoles = audio.TwoPart ? ["start", "loop"] : ["main"];
            var roles = audio.Samples.ContainsKey("bell") ? hornRoles.Append("bell") : hornRoles;
            var voices = roles.Select(audio.Voice).ToArray();
            if (_horns.ContainsKey(id) || _nativeBells83.ContainsKey(audio.SourceKey) || voices.Any(voice =>
                _files.ContainsKey(voice) || _preparedWaves98.ContainsKey(voice) || _gains.ContainsKey(voice) ||
                _logical.ContainsKey(voice) || _hornClipToMain.ContainsKey(voice)))
                throw new InvalidDataException("Prepared horn conflicts with a registered audio resource.");
            foreach (string role in roles)
                BindPreparedSample98(audio.Voice(role), audio.Samples[role]);
            string? start = audio.TwoPart ? audio.Voice("start") : null;
            string? loop = audio.TwoPart ? audio.Voice("loop") : null;
            _horns.Add(id, new(id, start, loop, null, 1, audio.TwoPart ? "start-loop" : "one-shot", false, null,
                audio.SourceKey, audio.TwoPart ? "horn_start.wav" : "horn.wav",
                audio.TwoPart ? NativeHornReleaseSeconds : 0, audio.TwoPart ? "two-part" : "one-shot"));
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
