using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal sealed record PreparedGarrattAudio98(byte[] Start, byte[] Loop)
{
    internal const string EngineKuid = "-3:10105";
    internal const string EngineConfigSha256 = "4abfdfa6d59d54a6caed337462f600432464684b4b75ab4de97da6df0af37937";
    internal const string WhistleKuid = "44700:54411";
    internal const string HornId = "local_horn_44700_8442";

    internal static PreparedGarrattAudio98 Read(string directory, JsonElement row, SurveyorNativeConfig body)
    {
        var description = row.GetProperty("audio");
        var config = PreparedElectricVehicle98.ReadConfig(directory, row, "hornsound");
        var resource = config.ReadKuid("kuid");
        if (body.ReadKuid("enginesound") != new SurveyorNativeKuid(10105, 0xfffffffdu) ||
            resource != body.ReadKuid("hornsound") || resource != PreparedLocalVehicleStore98.Kuid(description.GetProperty("kuid")) ||
            config.ReadText("kind") != "hornsound" || PreparedElectricVehicle98.Number(config, "two-part") != 1 ||
            PreparedElectricVehicle98.Number(config, "three-part", 0) != 0)
            throw new InvalidDataException("Garratt audio differs from its authored PB15 and two-part whistle dependencies.");
        return new(Sample("start"), Sample("loop"));

        byte[] Sample(string role)
        {
            var sample = description.GetProperty("samples").GetProperty(role);
            string member = "horn_" + role + ".wav";
            byte[] bytes = PreparedElectricVehicle98.ReadMember(directory, row, "hornsound", member, 4 * 1024 * 1024);
            if (PreparedLocalVehicleStore98.Hash(bytes) != PreparedLocalVehicleStore98.Text(sample, "sha256") ||
                !AudioEngine.MatchesPreparedPcm98(bytes, sample.GetProperty("frames").GetInt32(),
                    sample.GetProperty("channels").GetInt32(), sample.GetProperty("sampleRate").GetInt32()))
                throw new InvalidDataException("Garratt whistle waveform or sample extent differs from the source.");
            return bytes;
        }
    }
}

public sealed partial class AudioEngine
{
    private void BindPreparedGarrattAudio98(PreparedGarrattAudio98 audio)
    {
        const string id = PreparedGarrattAudio98.HornId;
        const string start = id + "_start";
        const string loop = id + "_loop";
        if (_horns.ContainsKey(id)) return;
        if (ResolveEngineTagForTraincar("523:10070") != "pb15" || !HasSound("eng_pb15_steam_loop"))
            throw new InvalidDataException("The exact PB15 steam sound bank is absent.");
        Register(start, audio.Start);
        Register(loop, audio.Loop);
        _horns.Add(id, new(id, start, loop, null, 1, "start-loop", false, null,
            PreparedGarrattAudio98.WhistleKuid, "horn_start.wav", NativeHornReleaseSeconds, "two-part"));
        _hornClipToMain.Add(start, id);
        _hornClipToMain.Add(loop, id);
        _traincarHorn.Add(PreparedGarrattSteam98.Traincar, id);
        _traincarEngine.Add(PreparedGarrattSteam98.Traincar, "pb15");
        Prewarm([start, loop]);

        void Register(string key, byte[] bytes)
        {
            _preparedWaves98.Add(key, bytes);
            _files.Add(key, key + ".wav");
            _gains.Add(key, 1);
            _logical.Add(key, key);
        }
    }
}
