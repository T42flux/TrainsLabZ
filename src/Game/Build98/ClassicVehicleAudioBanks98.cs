using System.Buffers.Binary;
using System.Globalization;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal enum ClassicHornMode98 { OneShot, TwoPart, ThreePart }

internal static class ClassicVehicleAudioBanks98
{
    internal const string Engine = "enginesound";
    internal const string Horn = "hornsound";
    internal const int MaximumSampleBytes = 16 * 1024 * 1024;
    internal const int MaximumEngineBytes = 128 * 1024 * 1024;
    private static readonly Guid PcmSubtype = new("00000001-0000-0010-8000-00aa00389b71");
    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".wav", ".ogg", ".mp3", ".flac", ".aac", ".aiff", ".aif", ".wma" };
    private static readonly Dictionary<string, string> EngineMembers = RampingMembers();
    private static readonly Dictionary<string, string> HornMembers = new(StringComparer.Ordinal)
    {
        ["main"] = "horn.wav", ["start"] = "horn_start.wav", ["loop"] = "horn_loop.wav",
        ["end"] = "horn_end.wav", ["bell"] = "idle 1.wav",
    };

    private static readonly Dictionary<string, string> ThreePartHornMembers = new(StringComparer.Ordinal)
    {
        ["start"] = "horn/start.wav", ["loop"] = "horn/idle 1.wav", ["end"] = "horn/stop.wav",
        ["bell"] = "idle 1.wav",
    };

    internal static bool IsRole(string kind) => kind is Engine or Horn;

    internal static bool IsAudioMember(string name) => AudioExtensions.Contains(Path.GetExtension(name));

    private static Dictionary<string, string> RampingMembers()
    {
        var members = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int notch = 1; notch <= 8; notch++)
        {
            string n = notch.ToString(CultureInfo.InvariantCulture);
            members.Add("idle_" + n, "idle " + n + ".wav");
            if (notch < 8)
                members.Add(FormattableString.Invariant($"up_{notch}_{notch + 1}"),
                    FormattableString.Invariant($"up {notch} - {notch + 1}.wav"));
            if (notch > 1)
                members.Add(FormattableString.Invariant($"down_{notch}_{notch - 1}"),
                    FormattableString.Invariant($"down {notch} - {notch - 1}.wav"));
        }
        return members;
    }

    internal static (bool Fading, float Speedup) ReadEnginePolicy(SurveyorNativeConfig config)
    {
        float build = PreparedElectricVehicle98.Number(config, "trainz-build", 1f);
        float style = PreparedElectricVehicle98.Number(config, "style", 0f);
        float ramping = PreparedElectricVehicle98.Number(config, "isramping", 1f);
        float fading = PreparedElectricVehicle98.Number(config, "isfading", 0f);
        float speedup = PreparedElectricVehicle98.Number(config, "speedup", 1f);
        if (build <= 0 || build > 3.8f || style != 0 || ramping != 1 || fading is not (0 or 1) || speedup <= 0 ||
            HasExternalSound(config))
            throw new InvalidDataException("The supported diesel EngineSoundSpec must use Classic ramping style 0 without external sound routes.");
        return (fading == 1, speedup);
    }

    internal static ClassicHornMode98 ReadHornPolicy(SurveyorNativeConfig config)
    {
        float build = PreparedElectricVehicle98.Number(config, "trainz-build", 1f);
        float twoPart = PreparedElectricVehicle98.Number(config, "two-part", 0f);
        float threePart = PreparedElectricVehicle98.Number(config, "three-part", 0f);
        if (build <= 0 || build > 3.8f)
            throw new InvalidDataException("HornSoundSpec exceeds the supported build through Trainz 12.");
        if (twoPart is not (0 or 1) || threePart is not (0 or 1) || twoPart == 1 && threePart == 1)
            throw new InvalidDataException("Supported HornSoundSpec families are one-shot and authored two-part horns or separately authored three-part horns.");
        if (HasExternalSound(config))
            throw new InvalidDataException("HornSoundSpec declares additional scripted or KUID-owned sound data.");
        return threePart == 1 ? ClassicHornMode98.ThreePart : twoPart == 1 ? ClassicHornMode98.TwoPart : ClassicHornMode98.OneShot;
    }

    private static bool HasExternalSound(SurveyorNativeConfig config) => config.Fields.Any(field =>
        field.Name is "class" or "script" or "soundscript" ||
        field.Name == "kuid-table" && (field.Kind != 0 || PreparedElectricVehicle98.Children(field).Fields.Count != 0));

    internal static Dictionary<string, string> ReadEngineMembers(IEnumerable<string> names)
    {
        var authored = names.Where(IsAudioMember).ToHashSet(StringComparer.Ordinal);
        var expected = new Dictionary<string, string>(EngineMembers, StringComparer.Ordinal);
        foreach (string optional in new[] { "start", "stop" })
            if (authored.Contains(optional + ".wav")) expected.Add(optional, optional + ".wav");
        RequireExactMembers(authored, expected.Values, "EngineSoundSpec");
        return expected;
    }

    internal static Dictionary<string, string> ReadHornMembers(IEnumerable<string> names, ClassicHornMode98 mode)
    {
        var authored = names.Where(IsAudioMember).ToHashSet(StringComparer.Ordinal);
        var supported = mode == ClassicHornMode98.ThreePart ? ThreePartHornMembers : HornMembers;
        if (mode == ClassicHornMode98.ThreePart)
            authored.RemoveWhere(name => name.StartsWith("sound/", StringComparison.Ordinal));
        var expected = supported.Where(member => authored.Contains(member.Value))
            .ToDictionary(member => member.Key, member => member.Value, StringComparer.Ordinal);
        string[] required = mode switch
        {
            ClassicHornMode98.ThreePart => ["start", "loop", "end"],
            ClassicHornMode98.TwoPart => ["start", "loop"],
            _ => ["main"],
        };
        RequireExactMembers(authored, expected.Values.Concat(required.Select(role => supported[role])), "HornSoundSpec");
        return expected;
    }

    private static void RequireExactMembers(HashSet<string> authored, IEnumerable<string> expected, string kind)
    {
        var names = expected.ToHashSet(StringComparer.Ordinal);
        if (authored.SetEquals(names)) return;
        var differences = names.Except(authored).Order(StringComparer.Ordinal).Select(name => "missing " + name)
            .Concat(authored.Except(names).Order(StringComparer.Ordinal).Select(name => "unsupported " + name));
        throw new InvalidDataException($"{kind} has missing, unsupported or renamed authored members: " + string.Join(", ", differences));
    }

    internal static (int Frames, int Channels, int Rate) ReadSourcePcm(byte[] original, string member, bool pcm16)
    {
        // Inspect the original bit depth as the playback decoder converts 24-bit source samples to 16 bits.
        ReadOnlySpan<byte> bytes = original;
        var failure = new InvalidDataException("Invalid or unsupported authored WAV sample: " + member);
        if (bytes.Length is < 44 or > MaximumSampleBytes || !bytes[..4].SequenceEqual("RIFF"u8) ||
            !bytes.Slice(8, 4).SequenceEqual("WAVE"u8) || BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..]) != bytes.Length - 8)
            throw failure;

        int channels = 0, rate = 0, bits = 0, dataBytes = 0;
        bool hasFormat = false, hasData = false;
        for (int offset = 12; offset < bytes.Length;)
        {
            if (bytes.Length - offset < 8) throw failure;
            var tag = bytes.Slice(offset, 4);
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(bytes[(offset + 4)..]);
            offset += 8;
            if (size > bytes.Length - offset) throw failure;
            var chunk = bytes.Slice(offset, (int)size);
            if (tag.SequenceEqual("fmt "u8))
            {
                if (hasFormat || size < 16) throw failure;
                hasFormat = true;
                int format = BinaryPrimitives.ReadUInt16LittleEndian(chunk);
                channels = BinaryPrimitives.ReadUInt16LittleEndian(chunk[2..]);
                rate = BinaryPrimitives.ReadInt32LittleEndian(chunk[4..]);
                bits = BinaryPrimitives.ReadUInt16LittleEndian(chunk[14..]);
                if (format != 1 && !(format == 0xfffe && size >= 40 &&
                    BinaryPrimitives.ReadUInt16LittleEndian(chunk[16..]) >= 22 && new Guid(chunk.Slice(24, 16)) == PcmSubtype))
                    throw failure;
                if (channels is not (1 or 2) || rate is < 1 or > 192000 || bits is not (8 or 16 or 24) || pcm16 && bits != 16)
                    throw failure;
            }
            else if (tag.SequenceEqual("data"u8))
            {
                if (!hasFormat || hasData) throw failure;
                hasData = true;
                dataBytes = (int)size;
            }
            offset += (int)size;
            if ((size & 1) != 0 && offset < bytes.Length) offset++;
        }
        int frameBytes = channels * (bits / 8);
        if (dataBytes == 0 || dataBytes % frameBytes != 0) throw failure;
        return (dataBytes / frameBytes, channels, rate);
    }
}
