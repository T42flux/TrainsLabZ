using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine;

internal sealed record PreparedSteamRpmAudio98(string Provider, NativeSoundSpecification.Profile Profile,
    int Strokes, int Variants, int[] Loops, IReadOnlyDictionary<string, byte[]> Samples)
{
    private const string Role = "enginesound";
    private static readonly int[] ReferenceRpm =
        [30, 35, 40, 50, 60, 75, 90, 100, 125, 150, 175, 200, 250, 300, 350, 400,
         500, 600, 700, 800, 1000, 1200, 1400, 1600, 2000];

    internal static string LoopName(int rpm) => FormattableString.Invariant($"steam_loop_{rpm}rpm.wav");
    internal static string PistonName(int variant) => FormattableString.Invariant($"piston_stroke{variant}.wav");
    internal string Voice(string name) => "eng_local_steam_" + Provider.Replace(':', '_') + "_" + name[..^4];

    internal static PreparedSteamRpmAudio98? Read(string directory, JsonElement row,
        SurveyorNativeConfig body, bool steamEngine)
    {
        if (!row.TryGetProperty("steamRpmAudio", out var descriptor)) return null;
        if (!steamEngine) throw new InvalidDataException("A numbered steam bank requires an authored steam engine.");

        var source = row.GetProperty("sources").GetProperty(Role);
        var requested = body.ReadKuid(Role);
        var provider = PreparedLocalVehicleStore98.Kuid(source.GetProperty("kuid"));
        var config = PreparedElectricVehicle98.ReadConfig(directory, row, Role);
        if (requested != PreparedLocalVehicleStore98.Kuid(descriptor.GetProperty("requested")) ||
            provider.User != requested.User || provider.Content != requested.Content ||
            provider.Version < requested.Version || !PreparedFreshNativeStock98.OwnKuid(config, provider) ||
            config.ReadText("kind") != Role)
            throw new InvalidDataException("Numbered steam sound differs from the traincar's authored provider.");

        float build = PreparedElectricVehicle98.Number(config, "trainz-build", 1f);
        int cylinders = Integer("number-cylinders", 2, 32);
        int strokes = Integer("number-power-strokes", build < 2.8f ? 1 : 2, 32);
        int variants = Integer("number-slow-sounds", 4, 128);
        int style = Integer("style", 1, 1, allowZero: true);
        bool ramping = Integer("isramping", 1, 1, allowZero: true) != 0;
        bool fading = Integer("isfading", 0, 1, allowZero: true) != 0;
        float speedup = PreparedElectricVehicle98.Number(config, "speedup", 1f);
        if (build <= 0 || build > 3.8f || speedup <= 0)
            throw new InvalidDataException("Unsupported numbered steam sound build or speedup.");

        var members = new HashSet<string>(StringComparer.Ordinal);
        foreach (var member in source.GetProperty("members").EnumerateObject())
            if (member.Name != member.Name.ToLowerInvariant() || !members.Add(member.Name))
                throw new InvalidDataException("Duplicate or noncanonical numbered steam source member.");
        int[] loops = ReferenceRpm.Where(rpm => members.Contains(LoopName(rpm))).ToArray();
        if (loops.Length == 0) throw new InvalidDataException("The declared steam sound has no supported numbered loops.");

        var samples = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        int total = 0;
        foreach (string name in loops.Select(LoopName).Concat(Enumerable.Range(1, variants).Select(PistonName)))
        {
            if (!members.Contains(name)) continue;
            byte[] bytes = PreparedElectricVehicle98.ReadMember(directory, row, Role, name,
                Math.Min(ClassicVehicleAudioBanks98.MaximumSampleBytes, ClassicVehicleAudioBanks98.MaximumEngineBytes - total));
            var (frames, channels, rate) = ClassicVehicleAudioBanks98.ReadSourcePcm(bytes, name, pcm16: true);
            if (channels != 1 || rate != NativeMemberSteamSound.SampleRate ||
                !AudioEngine.MatchesPreparedPcmData98(bytes, frames, channels, rate, pcm16: true))
                throw new InvalidDataException("Numbered steam sample must retain mono 22050 Hz PCM: " + name);
            samples.Add(name, bytes);
            total += bytes.Length;
        }

        string identity = FormattableString.Invariant($"{provider.User}:{provider.Content}:{provider.Version}");
        return new(identity, new(identity, style, ramping, fading, speedup, false),
            cylinders * strokes, variants, loops, samples);

        int Integer(string key, int fallback, int maximum, bool allowZero = false)
        {
            float value = PreparedElectricVehicle98.Number(config, key, fallback);
            if (value < (allowZero ? 0 : 1) || value > maximum || value != (int)value)
                throw new InvalidDataException("Invalid numbered steam sound field: " + key);
            return (int)value;
        }
    }
}
