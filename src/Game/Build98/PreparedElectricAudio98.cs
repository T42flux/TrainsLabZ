using System.Globalization;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal sealed record PreparedElectricAudio98(string Key, string HornKuid,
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
        var horn = description.GetProperty("horn");
        var engine = description.GetProperty("engine");
        var hornKuid = Check(horn, "hornsound");
        _ = Check(engine, "enginesound");
        var samples = new Dictionary<string, byte[]>(StringComparer.Ordinal);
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
        return new(FormattableString.Invariant($"{traincar.User}:{traincar.Content}"), hornKuid.ToString(), samples);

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
            string path = Assets.PreparedLocalVehicleStore98.Text(sample, "file");
            if (path != $"original/{root}/{member}")
                throw new InvalidDataException("Prepared audio has an unexpected original filename.");
            byte[] bytes = Assets.PreparedElectricVehicle98.ReadMember(directory, row, root, member, 16 * 1024 * 1024);
            if (Assets.PreparedLocalVehicleStore98.Hash(bytes) != Assets.PreparedLocalVehicleStore98.Text(sample, "sha256") ||
                !AudioEngine.MatchesPreparedPcm98(bytes, sample.GetProperty("frames").GetInt32(),
                    sample.GetProperty("channels").GetInt32(), sample.GetProperty("sampleRate").GetInt32()))
                throw new InvalidDataException("Prepared audio bytes or PCM extent differ from the source.");
            destination.Add(role, bytes);
        }
    }
}

public sealed partial class AudioEngine
{
    private readonly Dictionary<string, byte[]> _preparedWaves98 = new(StringComparer.Ordinal);

    internal bool HasPreparedEngineTransitions98(string traincar) =>
        ResolveEngineTagForTraincar(traincar) is { } tag &&
        _preparedWaves98.ContainsKey($"eng_{tag}_idle_1");

    internal static bool MatchesPreparedPcm98(byte[] bytes, int frames, int channels, int sampleRate)
    {
        var wav = DecodeWav(bytes);
        return wav.HasValue && frames > 0 && wav.Value.channels == channels && wav.Value.rate == sampleRate &&
            wav.Value.data.Length == (long)frames * channels * (wav.Value.bits / 8);
    }

    internal void BindPreparedVehicleAudio98(IEnumerable<Assets.PreparedLocalVehicle98> vehicles)
    {
        foreach (var vehicle in vehicles)
        {
            if (vehicle.GarrattAudio is { } garratt) BindPreparedGarrattAudio98(garratt);
            if (vehicle.HighlandC41Audio98 is { } c41) BindPreparedHighlandC41Audio98(c41);
            if (vehicle.ElectricAudio is not { } audio || _horns.ContainsKey(audio.HornId)) continue;
            foreach (var (role, bytes) in audio.Samples)
            {
                string voice = audio.Voice(role);
                _preparedWaves98.Add(voice, bytes);
                _files.Add(voice, voice + ".wav");
                _gains.Add(voice, 1);
                _logical.Add(voice, voice);
            }
            string start = audio.Voice("horn");
            string idle = audio.Voice("idle");
            _horns.Add(audio.HornId, new(audio.HornId, start, idle, null, 1, "start-loop", false,
                null, audio.HornKuid, "horn.wav", NativePlayback: "two-part"));
            _hornClipToMain.Add(start, audio.HornId);
            _traincarHorn.Add(audio.Key, audio.HornId);
            _traincarEngine.Add(audio.Key, audio.EngineTag);
            Prewarm(audio.Samples.Keys.Select(audio.Voice));
        }
    }
}
