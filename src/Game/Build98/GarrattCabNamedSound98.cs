using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed class GarrattCabNamedSound98
{
    internal static readonly string[] Names = ["firebox_open", "fire_roar", "coal_shovel_into_combined",
        "coal_shovel2", "coal_into_firebox1", "firebox_close"];
    internal sealed record Sample(byte[] Bytes, string Sha256);
    internal IReadOnlyDictionary<string, Sample> Samples { get; }
    private GarrattCabNamedSound98(IReadOnlyDictionary<string, Sample> samples) => Samples = samples;

    internal static GarrattCabNamedSound98 Read(string original, JsonElement pins)
    {
        var recordings = new Dictionary<string, Sample>(StringComparer.Ordinal);
        foreach (string name in Names)
        {
            string filename = Filename(name);
            var pin = pins.GetProperty(filename);
            string sha = PreparedLocalVehicleStore98.Text(pin, "sha256");
            byte[] bytes = PreparedLocalVehicleStore98.Read(Path.Combine(original, filename), 1024 * 1024, sha);
            if (bytes.Length != pin.GetProperty("bytes").GetInt32() || !AudioEngine.IsPreparedWorldPcm98(bytes))
                throw new InvalidDataException("Invalid authored Garratt sound recording: " + filename);
            recordings.Add(filename, new(bytes, sha));
        }
        return new(recordings);
    }

    internal static string Filename(string name) => "sound/" + name + ".wav";
}

public sealed partial class AudioEngine
{
    internal static bool IsPreparedWorldPcm98(byte[] bytes) => DecodeWav(bytes) is { } pcm &&
        pcm.channels == 1 && pcm.bits is 8 or 16 && pcm.rate == 22050 && pcm.data.Length > 0;

    internal bool RegisterPreparedWorldSample98(string id, byte[] bytes, string sha, bool classicHtml = false) =>
        RegisterPreparedSample98(id, bytes, sha, classicHtml ? static wav => DecodeWav(wav) is not null : IsPreparedWorldPcm98);

    internal bool RegisterPreparedPositionalSample98(string id, ReadOnlyMemory<byte> source, string sha) =>
        RegisterPreparedSample98(id, source.ToArray(), sha, static bytes => DecodeWav(bytes) is { channels: 1 });

    private bool RegisterPreparedSample98(string id, byte[] bytes, string sha, Func<byte[], bool> validPcm)
    {
        if (_preparedWaves98.TryGetValue(id, out var existing))
        {
            if (!existing.AsSpan().SequenceEqual(bytes))
                throw new InvalidDataException("Prepared world sound ID has different source bytes: " + id);
            return true;
        }
        if (PreparedLocalVehicleStore98.Hash(bytes) != sha || !validPcm(bytes) || _files.ContainsKey(id))
            throw new InvalidDataException("Prepared world sound identity or PCM differs: " + id);
        _preparedWaves98.Add(id, bytes);
        _files.Add(id, id);
        _gains.Add(id, 1);
        _logical.Add(id, id);
        return true;
    }
}

public sealed record GarrattCabSoundSnapshot98(int ShovelStage, float UntilCue, GarrattFireRoarSnapshot98[] Roars);
public sealed record GarrattFireRoarSnapshot98(int Remaining, float UntilCue);

internal sealed class GarrattCabSoundSequence98
{
    private GarrattCabSoundSnapshot98 state = new(0, 0, []);
    internal GarrattCabSoundSnapshot98? Capture() => state.ShovelStage == 0 && state.Roars.Length == 0 ? null : state;

    internal static void Validate(GarrattCabSoundSnapshot98 saved)
    {
        if (saved.ShovelStage is < 0 or > 4 || !float.IsFinite(saved.UntilCue) || saved.UntilCue is < 0 or > 4 ||
            saved.Roars is null || saved.Roars.Length > 3 || saved.Roars.Any(row => row is null || row.Remaining is < 1 or > 2 ||
                !float.IsFinite(row.UntilCue) || row.UntilCue is < 0 or > 10))
            throw new InvalidDataException("Saved Garratt cab sound sequence has invalid authored timing.");
    }

    internal void Restore(GarrattCabSoundSnapshot98? saved) => state = saved ?? new(0, 0, []);

    internal void Start(Func<string, float, float>? play)
    {
        play?.Invoke("firebox_open", 1000f);
        float? wait = play?.Invoke("fire_roar", 500f);
        var roars = wait is > 0 ? state.Roars.Append(new(2, wait.Value)).ToArray() : state.Roars;
        state = new(1, 2f, roars);
    }

    internal void Advance(float elapsed, bool boosted, Func<string, float, float>? play)
    {
        if (state.ShovelStage == 0 && state.Roars.Length == 0) return;
        var roars = new List<GarrattFireRoarSnapshot98>();
        foreach (var roar in state.Roars)
        {
            float until = roar.UntilCue - elapsed;
            if (until > 0) roars.Add(roar with { UntilCue = until });
            else
            {
                float wait = play?.Invoke("fire_roar", 500f) ?? 0;
                if (wait > 0 && roar.Remaining > 1)
                    roars.Add(new(roar.Remaining - 1, Math.Max(0, wait + until)));
            }
        }
        int stage = state.ShovelStage;
        float due = state.UntilCue - elapsed;
        while (stage != 0 && due <= 0)
        {
            switch (stage)
            {
                case 1: play?.Invoke("coal_shovel_into_combined", 1200f); stage = 2; due += 3.5f; break;
                case 2 when boosted: play?.Invoke("coal_shovel2", 1000f); stage = 3; due += 2f; break;
                case 2: play?.Invoke("coal_into_firebox1", 1000f); stage = 4; due += 4f; break;
                case 3: play?.Invoke("coal_into_firebox1", 1000f); stage = 4; due += 2f; break;
                case 4: play?.Invoke("firebox_close", 1500f); stage = 0; due = 0; break;
            }
        }
        state = new(stage, stage == 0 ? 0 : due, roars.ToArray());
    }
}
