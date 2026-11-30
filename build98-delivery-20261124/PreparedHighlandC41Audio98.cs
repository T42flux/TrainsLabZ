using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed record PreparedHighlandC41Audio98(IReadOnlyDictionary<string, byte[]> Steam, byte[] Start, byte[] Loop)
{
    internal const string Traincar = "43955:10150";
    internal const string Tag = "highland_c41";
    internal const string Horn = "local_horn_43955_10150";

    internal static PreparedHighlandC41Audio98 Read(string root, JsonElement row)
    {
        var steam = row.GetProperty("enginesound").EnumerateObject().ToDictionary(sample => sample.Name,
            sample => Sample(sample.Value), StringComparer.Ordinal);
        var whistle = row.GetProperty("hornsound");
        return new(steam, Sample(whistle.GetProperty("horn_start.wav")), Sample(whistle.GetProperty("horn_loop.wav")));

        byte[] Sample(JsonElement source)
        {
            var data = PreparedLocalVehicleStore98.Read(Path.Combine(root, PreparedLocalVehicleStore98.Text(source, "file")),
                1024 * 1024, PreparedLocalVehicleStore98.Text(source, "sha256"));
            if (!AudioEngine.MatchesPreparedPcm98(data, source.GetProperty("frames").GetInt32(), source.GetProperty("channels").GetInt32(),
                source.GetProperty("sampleRate").GetInt32()))
                throw new InvalidDataException("The original C-41 PCM waveform extent differs.");
            return data;
        }
    }

    internal static string SteamId(string name) => "eng_" + Tag + "_" + Path.GetFileNameWithoutExtension(name);
}

public sealed partial class AudioEngine
{
    private void BindPreparedHighlandC41Audio98(PreparedHighlandC41Audio98 audio)
    {
        const string horn = PreparedHighlandC41Audio98.Horn;
        if (_horns.ContainsKey(horn)) return;
        const string start = horn + "_start", loop = horn + "_loop";
        foreach (var (name, data) in audio.Steam) Register(PreparedHighlandC41Audio98.SteamId(name), data);
        Register(horn, audio.Start);
        Register(start, audio.Start);
        Register(loop, audio.Loop);
        _horns.Add(horn, new(horn, start, loop, null, 1, "start-loop", false, null,
            "43955:54003", "horn_start.wav", NativeHornReleaseSeconds, "two-part"));
        _hornClipToMain.Add(start, horn);
        _hornClipToMain.Add(loop, horn);
        _hornClipToMain.Add(horn, horn);
        _traincarHorn.Add(PreparedHighlandC41Audio98.Traincar, horn);
        _traincarEngine.Add(PreparedHighlandC41Audio98.Traincar, PreparedHighlandC41Audio98.Tag);
        Prewarm(audio.Steam.Keys.Select(PreparedHighlandC41Audio98.SteamId).Concat([start, loop]));

        void Register(string key, byte[] data)
        {
            _preparedWaves98.Add(key, data);
            _files.Add(key, key + ".wav");
            _gains.Add(key, 1);
            _logical.Add(key, key);
        }
    }
}
