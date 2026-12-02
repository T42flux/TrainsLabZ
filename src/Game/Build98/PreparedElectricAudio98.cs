using System.Globalization;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal sealed record PreparedElectricAudio98(string Key, string? HornKuid,
    IReadOnlyDictionary<string, byte[]> Samples)
{
    internal string HornId => "local_horn_" + Key.Replace(':', '_');
    internal string EngineTag => "local_electric_" + Key.Replace(':', '_');
    internal string Voice(string name) => name switch
    {
        "horn" => HornId,
        "idle" => HornId + "_idle",
        _ => "eng_" + EngineTag + "_" + name,
    };

    internal static PreparedElectricAudio98 Read(string directory, JsonElement row, SurveyorNativeConfig body)
    {
        var description = row.GetProperty("audio");
        bool legacyHorn = description.TryGetProperty("horn", out var horn);
        if (legacyHorn == row.TryGetProperty("hornSound", out _))
            throw new InvalidDataException("Prepared electric requires one original horn source recipe.");
        var engine = description.GetProperty("engine");
        string? hornKuid = legacyHorn ? Check(horn, "hornsound").ToString() : null;
        _ = Check(engine, "enginesound");
        var samples = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        if (legacyHorn)
            foreach (string role in new[] { "horn", "idle" })
                Add(samples, horn.GetProperty("samples").GetProperty(role), "hornsound", role + ".wav", role);
        for (int notch = 1; notch <= 8; notch++)
        {
            string level = notch.ToString(CultureInfo.InvariantCulture);
            Add(samples, engine.GetProperty("idle").GetProperty(level), "enginesound", $"idle {level}.wav", $"idle_{level}");
            if (notch < 8)
                Add(samples, engine.GetProperty("up").GetProperty(level), "enginesound",
                    FormattableString.Invariant($"up {notch} - {notch + 1}.wav"), FormattableString.Invariant($"up_{notch}_{notch + 1}"));
            if (notch > 1)
                Add(samples, engine.GetProperty("down").GetProperty(level), "enginesound",
                    FormattableString.Invariant($"down {notch} - {notch - 1}.wav"), FormattableString.Invariant($"down_{notch}_{notch - 1}"));
        }
        var traincar = body.ReadKuid("kuid");
        return new(FormattableString.Invariant($"{traincar.User}:{traincar.Content}"), hornKuid, samples);

        SurveyorNativeKuid Check(JsonElement descriptor, string kind)
        {
            var requested = body.ReadKuid(kind);
            var original = Assets.PreparedElectricVehicle98.ReadConfig(directory, row, kind);
            var actual = original.ReadKuid("kuid");
            if (requested != Assets.PreparedLocalVehicleStore98.Kuid(descriptor.GetProperty("requested")) ||
                actual != Assets.PreparedLocalVehicleStore98.Kuid(descriptor.GetProperty("kuid")) ||
                actual.User != requested.User || actual.Content != requested.Content || actual.Version < requested.Version ||
                original.ReadText("kind") != kind)
                throw new InvalidDataException("Prepared audio differs from the traincar's original " + kind + " dependency.");
            return actual;
        }

        void Add(Dictionary<string, byte[]> destination, JsonElement sample, string root, string member, string role)
        {
            destination.Add(role, ReadSample98(directory, row, sample, root, member, 16 * 1024 * 1024));
        }
    }

    internal static byte[] ReadSample98(string directory, JsonElement row, JsonElement sample, string root, string member,
        int maxBytes, bool pcm16 = false)
    {
        string path = Assets.PreparedLocalVehicleStore98.Text(sample, "file");
        if (path != $"original/{root}/{member}")
            throw new InvalidDataException("Prepared audio has an unexpected original filename.");
        byte[] bytes = Assets.PreparedElectricVehicle98.ReadMember(directory, row, root, member, maxBytes);
        int frames = sample.GetProperty("frames").GetInt32();
        int channels = sample.GetProperty("channels").GetInt32();
        int rate = sample.GetProperty("sampleRate").GetInt32();
        if (Assets.PreparedLocalVehicleStore98.Hash(bytes) != Assets.PreparedLocalVehicleStore98.Text(sample, "sha256") ||
            !AudioEngine.MatchesPreparedPcmData98(bytes, frames, channels, rate, pcm16))
            throw new InvalidDataException("Prepared audio bytes or PCM extent differ from the source.");
        return bytes;
    }
}

public sealed partial class AudioEngine
{
    private readonly Dictionary<string, byte[]> _preparedWaves98 = new(StringComparer.Ordinal);

    internal bool HasPreparedEngineTransitions98(string traincar) =>
        ResolveEngineTagForTraincar(traincar) is { } tag &&
        _preparedWaves98.ContainsKey($"eng_{tag}_idle_1");

    internal static bool MatchesPreparedPcm98(byte[] bytes, int frames, int channels, int sampleRate) =>
        MatchesPreparedPcmData98(bytes, frames, channels, sampleRate, pcm16: false);

    internal static bool MatchesPreparedPcmData98(byte[] bytes, int frames, int channels, int sampleRate, bool pcm16)
    {
        var wav = DecodeWav(bytes);
        return wav.HasValue && frames > 0 && wav.Value.channels == channels && wav.Value.rate == sampleRate &&
            (!pcm16 || wav.Value.bits == 16 && channels is 1 or 2 && sampleRate is > 0 and <= 192000) &&
            wav.Value.data.Length == (long)frames * channels * (wav.Value.bits / 8);
    }

    internal void BindPreparedClassicCabAudio98(IReadOnlyDictionary<string, byte[]> waves)
    {
        foreach (var (voice, bytes) in waves)
        {
            if (_preparedWaves98.TryGetValue(voice, out var previous))
            {
                if (!bytes.AsSpan().SequenceEqual(previous))
                    throw new InvalidDataException("Conflicting Classic cab sample: " + voice);
            }
            else if (_files.ContainsKey(voice) || _gains.ContainsKey(voice) || _logical.ContainsKey(voice))
                throw new InvalidDataException("Classic cab sample conflicts with a registered clip: " + voice);
        }
        foreach (var (voice, bytes) in waves)
            if (!_preparedWaves98.ContainsKey(voice)) BindPreparedSample98(voice, bytes);
    }

    private void BindPreparedSample98(string voice, byte[] bytes)
    {
        _preparedWaves98.Add(voice, bytes);
        _files.Add(voice, voice + ".wav");
        _gains.Add(voice, 1);
        _logical.Add(voice, voice);
    }

    private void BindPreparedDiesel98(PreparedDieselAudio98 audio)
    {
        if (_traincarEngine.TryGetValue(audio.Key, out string? previous))
        {
            if (previous != audio.EngineTag || audio.Samples.Any(row =>
                !_preparedWaves98.TryGetValue(audio.Voice(row.Key), out var oldBytes) ||
                !row.Value.AsSpan().SequenceEqual(oldBytes)))
                throw new InvalidDataException("Prepared diesel sound conflicts with an existing traincar audio owner.");
            return;
        }
        if (audio.Samples.Keys.Select(audio.Voice).Any(voice => _files.ContainsKey(voice) ||
            _preparedWaves98.ContainsKey(voice) || _gains.ContainsKey(voice) || _logical.ContainsKey(voice)))
            throw new InvalidDataException("Prepared diesel sound conflicts with a registered clip.");
        foreach (var (clip, bytes) in audio.Samples)
            BindPreparedSample98(audio.Voice(clip), bytes);
        _traincarEngine.Add(audio.Key, audio.EngineTag);
        Prewarm(audio.Samples.Keys.Select(audio.Voice));
    }

    internal void BindPreparedSteamRpm98(PreparedSteamRpmAudio98 audio)
    {
        // Preflight the complete bank before registering any clips. Different traincars can share a provider.
        foreach (var (name, bytes) in audio.Samples)
        {
            string voice = audio.Voice(name);
            if (_preparedWaves98.TryGetValue(voice, out var existing))
            {
                if (!bytes.AsSpan().SequenceEqual(existing))
                    throw new InvalidDataException("Conflicting numbered steam sample from " + audio.Provider + ": " + name);
            }
            else if (_files.ContainsKey(voice) || _gains.ContainsKey(voice) || _logical.ContainsKey(voice))
                throw new InvalidDataException("Numbered steam sample conflicts with a registered clip: " + voice);
        }
        foreach (var (name, bytes) in audio.Samples)
        {
            string voice = audio.Voice(name);
            if (!_preparedWaves98.ContainsKey(voice)) BindPreparedSample98(voice, bytes);
        }
        Prewarm(audio.Samples.Keys.Select(audio.Voice));
    }

    internal void BindPreparedVehicleAudio98(IEnumerable<Assets.PreparedLocalVehicle98> vehicles)
    {
        foreach (var vehicle in vehicles)
        {
            if (vehicle.GarrattAudio is { } garratt) BindPreparedGarrattAudio98(garratt);
            if (vehicle.HighlandC41Audio98 is { } c41) BindPreparedHighlandC41Audio98(c41);
            if (vehicle.DieselAudio is { } diesel) BindPreparedDiesel98(diesel);
            if (vehicle.HornAudio is { } horn) BindPreparedHorn98(horn);
            if (vehicle.Template.Spec.NumberedSteamAudio98 is { } steam) BindPreparedSteamRpm98(steam);
            if (vehicle.ElectricAudio is not { } audio || _traincarEngine.GetValueOrDefault(audio.Key) == audio.EngineTag)
                continue;
            foreach (var (role, bytes) in audio.Samples)
                BindPreparedSample98(audio.Voice(role), bytes);
            if (audio.HornKuid is { } originalHorn)
            {
                string start = audio.Voice("horn");
                string idle = audio.Voice("idle");
                _horns.Add(audio.HornId, new(audio.HornId, start, idle, null, 1, "start-loop", false,
                    null, originalHorn, "horn.wav", NativePlayback: "two-part"));
                _hornClipToMain.Add(start, audio.HornId);
                _traincarHorn.Add(audio.Key, audio.HornId);
            }
            _traincarEngine.Add(audio.Key, audio.EngineTag);
            Prewarm(audio.Samples.Keys.Select(audio.Voice));
        }
    }
}
