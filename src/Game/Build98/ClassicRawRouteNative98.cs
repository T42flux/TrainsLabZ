using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

/// <summary>The original, working editor and renderer inputs are distinct package members.</summary>
internal static partial class ClassicRawRouteNative98
{
    internal sealed record Owner(SurveyorNativeKuid Key, string Title, string Description,
        SurveyorNativeKuid? LinkedMap, IReadOnlyDictionary<string, byte[]> Files, SurveyorNativeKuid? Water = null,
        IReadOnlyList<string>? Dependencies = null, SurveyorNativeKuid? Region = null);

    internal sealed record Graph(byte[] Data, SurveyorNativeTrack Track, int LegacyStretches,
        int LegacyBridges, int BridgeChildren);

    internal sealed record Profile(Owner Source, string Session, uint Version, byte[] Clock,
        SurveyorNativeRecords Objects, SurveyorNativeTrack Track);

    internal sealed record NativePair(Owner Route, string Map, Graph MapGraph, byte[] HeightStream,
        double Latitude, uint[][] LightingWords, SurveyorNativeGround Ground, SurveyorNativeRecords RouteObjects,
        IReadOnlyList<Profile> Profiles);

    private static readonly string[] MapMembers =
        ["config.chump", "mapfile.gnd", "mapfile.obs", "mapfile.trk", "mapfile.bmk"];
    private static readonly string[] ProfileMembers = ["config.chump", "profile.dat"];
    private static readonly HashSet<string> KnownMapBanks = new(
        ["mapfile.gnd", "mapfile.obs", "mapfile.trk", "mapfile.bmk", "mapfile.lyr", "mapfile.rlr", "mapfile.trc"],
        StringComparer.Ordinal);
    private static readonly HashSet<string> KnownProfileBanks =
        new(["profile.dat", "profile.obs", "profile.trk", "profile.lyr", "profile.rlr"], StringComparer.OrdinalIgnoreCase);
    private static readonly byte[] Gnd13Trail =
        Convert.FromHexString("050000000d000000ffffffff10000000ebceedfe050000000d000000ffffffff");

    internal static Owner ReadOwner(string kind, IReadOnlyDictionary<string, byte[]> raw, SurveyorNativeKuid? container)
    {
        if (kind is not ("map" or "profile"))
            throw new ArgumentException("Expected a Classic map or profile.", nameof(kind));
        var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var (name, bytes) in raw)
        {
            string canonical = name.ToLowerInvariant();
            if (!files.TryAdd(canonical, bytes))
                throw new InvalidDataException("Repeated Classic route member: " + name);
        }
        var missing = (kind == "map" ? MapMembers : ProfileMembers).Except(files.Keys, StringComparer.Ordinal).ToArray();
        if (missing.Length != 0)
            throw new InvalidDataException($"Classic {kind} is missing its original members: {string.Join(", ", missing)}");
        if (files.ContainsKey("config.txt"))
            throw new InvalidDataException("Classic map and profile intake requires one original binary config.chump.");
        if (kind == "profile" && files.Keys.Any(name => (name.StartsWith("profile.", StringComparison.Ordinal) ||
                name.StartsWith("profile_", StringComparison.Ordinal)) && !KnownProfileBanks.Contains(name)))
            throw new NotSupportedException("Classic profile contains a native bank without a runtime binding.");
        if (kind == "map" && files.Keys.Any(name => (name.StartsWith("mapfile.", StringComparison.Ordinal) ||
                name.StartsWith("mapfile_", StringComparison.Ordinal)) && !KnownMapBanks.Contains(name)))
            throw new NotSupportedException("Classic map contains a native bank without a runtime binding.");

        return ClassicSourceGroundTextures98.ReadRawRouteConfig98(kind, files, container);
    }

    internal static NativePair Read(Owner route, IEnumerable<Owner> sourceProfiles, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (route.LinkedMap is not null) throw new InvalidDataException("Classic route owner is a profile.");
        var profiles = sourceProfiles.OrderBy(profile => profile.Key.User).ThenBy(profile => profile.Key.Content)
            .ThenBy(profile => profile.Key.Version).ToArray();
        if (profiles.Length == 0 || profiles.Any(profile => profile.LinkedMap != route.Key || profile.Key == route.Key))
            throw new InvalidDataException("Every authored Classic profile must link to its exact selected map revision.");
        if (profiles.Select(profile => (profile.Key.User, profile.Key.Content)).Distinct().Count() != profiles.Length)
            throw new InvalidDataException("Select one revision of each authored Classic profile family.");

        byte[] originalGround = route.Files["mapfile.gnd"];
        var ground = new SurveyorNativeGround(originalGround);
        var graph = NormalizeRail(route.Files["mapfile.trk"]);
        if (graph.Track.RawLinks.Count == 0)
            throw new InvalidDataException("A playable authored Classic profile needs connected route track.");
        string map = "classic-kuid-" + route.Key.ToString().Replace(':', '-');
        var readProfiles = new List<Profile>(profiles.Length);
        foreach (var source in profiles)
        {
            cancellation.ThrowIfCancellationRequested();
            var (version, clock) = ReadClock(source.Files["profile.dat"]);
            byte[] objects = source.Files.TryGetValue("profile.obs", out var existingObjects) ? existingObjects :
                VersionedEmpty(9, 9, 1);
            byte[] track = source.Files.TryGetValue("profile.trk", out var existingTrack) ? existingTrack :
                VersionedEmpty(2, 2, 2);
            readProfiles.Add(new(source,
                FormattableString.Invariant($"{source.Key.User}-{source.Key.Content}"), version, clock,
                ReadObjects(objects), new SurveyorNativeTrack(track)));
        }
        return new(route, map, graph, BuildHeightStream(originalGround, ground, graph.Data, cancellation),
            ReadLatitude(route.Files["config.chump"]), ReadLighting(originalGround), ground,
            ReadObjects(route.Files["mapfile.obs"]), readProfiles);
    }

    internal static SurveyorNativeRecords ReadObjects(byte[] data)
    {
        var objects = new SurveyorNativeRecords(data, 0, 9);
        if (objects.EndOffset != data.Length)
            throw new InvalidDataException("Unconsumed Classic OBS bytes.");
        return objects;
    }

    internal static byte[] VersionedEmpty(uint prefix, uint member, int containers)
    {
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output);
        writer.Write(prefix);
        for (int index = 0; index < containers; index++)
            foreach (uint word in new[] { 5u, member, uint.MaxValue, 16u, 0xfeedceebu, 5u, member, uint.MaxValue })
                writer.Write(word);
        return output.ToArray();
    }

    internal static (uint Version, byte[] Clock) ReadClock(byte[] dat)
    {
        uint version = NativeBytes.U32(dat, 0);
        if (version is not (3u or 4u))
            throw new NotSupportedException("Unsupported Classic profile DAT version: " + version);
        _ = NativeProfileDat98.EditablePrefix(dat, 3);
        int offset = 4;
        byte[]? clock = null;
        for (int index = 0; index < (version == 3 ? 6 : 7); index++)
        {
            int count = NativeBytes.Size(NativeBytes.U32(dat, offset));
            offset += 4;
            NativeBytes.Bounds(dat, offset, count);
            if (index == 5)
            {
                if (count != 20) throw new InvalidDataException("Invalid original profile clock packet length.");
                clock = dat.AsSpan(offset, count).ToArray();
            }
            offset += count;
        }
        if (clock is null || !dat.AsSpan(offset).SequenceEqual(clock) ||
            !float.IsFinite(NativeBytes.F32(clock, 12)) || !float.IsFinite(NativeBytes.F32(clock, 16)))
            throw new InvalidDataException("Original profile clock packet differs from its finite trailing clock.");
        return (version, clock);
    }

    internal static byte[] BuildHeightStream(byte[] raw, SurveyorNativeGround native, byte[] track, CancellationToken cancellation)
    {
        var boards = native.Sections;
        if (boards.Count == 0) throw new InvalidDataException("Classic terrain has no original boards.");
        using var output = new MemoryStream(checked(76 + boards.Count * (4 + 76 * 76 * 4)));
        using var writer = new BinaryWriter(output);
        writer.Write("NTH1"u8);
        writer.Write(1u);
        writer.Write(SHA256.HashData(raw));
        writer.Write(SHA256.HashData(track));
        writer.Write(boards.Count);
        foreach (var board in boards)
        {
            cancellation.ThrowIfCancellationRequested();
            writer.Write(checked((short)board.X));
            writer.Write(checked((short)board.Y));
            var heights = native.BoardHeights08(board.X, board.Y);
            foreach (float height in heights)
            {
                if (!float.IsFinite(height)) throw new InvalidDataException("Nonfinite original terrain height.");
                writer.Write(height);
            }
        }
        return output.ToArray();
    }

    internal static uint[][] ReadLighting(byte[] raw)
    {
        if (!raw.AsSpan().StartsWith("GND"u8) || raw.Length < 8 || raw[3] is not (13 or 14))
            throw new InvalidDataException("Automatic Classic route lighting requires GND13 or GND14.");
        int boards = NativeBytes.Size(NativeBytes.U32(raw, 4), 4096);
        int header = 8 + 20 * boards;
        NativeBytes.Bounds(raw, 0, header);
        int firstBoard = int.MaxValue;
        for (int index = 0; index < boards; index++)
            firstBoard = Math.Min(firstBoard, NativeBytes.Size(NativeBytes.U32(raw, 20 + 20 * index)));
        if (firstBoard < header + 20 || firstBoard >= raw.Length)
            throw new InvalidDataException("Classic ground has no complete authored diurnal table.");
        uint lead = NativeBytes.U32(raw, header), tableVersion = NativeBytes.U32(raw, header + 4),
            countWord = NativeBytes.U32(raw, header + 8);
        int start, end, count;
        if (lead == uint.MaxValue && tableVersion == 1 && NativeBytes.U32(raw, header + 16) == uint.MaxValue)
        {
            start = header + 28;
            end = firstBoard - (raw[3] == 13 ? 72 : 40);
            count = NativeBytes.Size(countWord, 32);
        }
        else if (raw[3] == 13 && countWord == uint.MaxValue)
        {
            start = header + 20;
            end = firstBoard - 56;
            count = NativeBytes.Size(lead, 32);
        }
        else throw new InvalidDataException("Unsupported authored Classic diurnal header.");
        if (count == 0 || end != start + count * 104 ||
            (raw[3] == 13 && !raw.AsSpan(firstBoard - 32, 32).SequenceEqual(Gnd13Trail)))
            throw new InvalidDataException("Invalid Classic diurnal table extent or trailer.");

        var light = new uint[count][];
        var phases = new float[count];
        for (int index = 0; index < count; index++)
        {
            light[index] = new uint[26];
            for (int word = 0; word < 26; word++)
            {
                uint bits = NativeBytes.U32(raw, start + index * 104 + word * 4);
                if (!float.IsFinite(BitConverter.UInt32BitsToSingle(bits)))
                    throw new InvalidDataException("Nonfinite authored Classic diurnal value.");
                light[index][word] = bits;
            }
            phases[index] = BitConverter.UInt32BitsToSingle(light[index][0]);
        }
        if (phases.Any(phase => phase is < 0f or >= 1f) || phases.Distinct().Count() != count ||
            Enumerable.Range(0, count).Count(index => phases[index] > phases[(index + 1) % count]) > 1)
            throw new InvalidDataException("Classic diurnal phases must be distinct and ordered around one cycle.");
        return light;
    }

    internal static double ReadLatitude(byte[] bytes)
    {
        var config = new SurveyorNativeConfig(bytes);
        var soup = config.Fields.SingleOrDefault(field => field.Name == "world-origin" && field.Kind == 0) ??
            throw new InvalidDataException("Classic map has no authored world-origin latitude.");
        var nested = new byte[16 + soup.Value.Length];
        bytes.AsSpan(0, 12).CopyTo(nested);
        NativeBytes.U32(nested, 12, (uint)soup.Value.Length);
        soup.Value.CopyTo(nested, 16);
        var latitude = new SurveyorNativeConfig(nested).Fields.SingleOrDefault(field => field.Name == "latitude");
        if (latitude is not { Kind: 1 or 2, Value.Length: 12 })
            throw new InvalidDataException("The authored Classic latitude needs three native words.");
        double Number(int offset) => latitude.Kind == 1
            ? (double)NativeBytes.I32(latitude.Value, offset) : NativeBytes.F32(latitude.Value, offset);
        double degrees = Number(0), minutes = Number(4), hemisphere = Number(8);
        if (!double.IsFinite(degrees) || !double.IsFinite(minutes) || degrees is < 0 or > 90 ||
            minutes is < 0 or >= 60 || hemisphere is not (-1d or 1d) || degrees + minutes / 60 > 90)
            throw new InvalidDataException("Invalid authored Classic latitude.");
        return (degrees + minutes / 60) * hemisphere;
    }
}

public static partial class ClassicSourceGroundTextures98
{
    internal static ClassicRawRouteNative98.Owner ReadRawRouteConfig98(string kind,
        IReadOnlyDictionary<string, byte[]> files, SurveyorNativeKuid? container)
    {
        var config = BinaryConfig(files["config.chump"]);
        if (Text(config, "kind") != kind || Text(config, "username") is not { Length: > 0 } title ||
            string.IsNullOrWhiteSpace(title))
            throw new InvalidDataException("Classic route intake requires a named original " + kind + ".");
        foreach (var (name, value) in config) CheckUnrestrictedField("Classic " + kind, name, value);
        if (Text(config, "script") is { Length: > 0 } || Text(config, "class") is { Length: > 0 })
            throw new InvalidDataException("Classic route and profile script bindings require a reviewed runtime owner.");
        var key = OwnerKuid(config.GetValueOrDefault("kuid"), container);
        if (container.HasValue && container.Value != key)
            throw new InvalidDataException("Classic route config and containing owner disagree.");
        if (config.TryGetValue("trainz-build", out var declared))
        {
            float build = declared switch
            {
                int integer => integer,
                float real => real,
                string text when float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) => parsed,
                _ => float.NaN,
            };
            if (!float.IsFinite(build) || build <= 0 || build > 3.8f)
                throw new NotSupportedException("Classic route intake supports source builds through Trainz 12.");
        }
        return new(key, title, Text(config, "description") ?? "",
            kind == "profile" ? Kuid(config.GetValueOrDefault("map-kuid")) : null, files,
            kind == "map" && config.TryGetValue("water", out var water) ? Kuid(water) : null,
            Dependencies(config, "kuid-table"),
            kind == "map" && config.TryGetValue("region", out var region) ? Kuid(region) : null);
    }

    internal static SurveyorNativeKuid ReadRawRouteOwnerKey98(string kind, string configName, byte[] config,
        SurveyorNativeKuid? expected)
    {
        if (!configName.Equals("config.chump", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Classic map and profile intake requires the original binary config.chump.");
        return ReadRawRouteConfig98(kind, new Dictionary<string, byte[]> { ["config.chump"] = config }, expected).Key;
    }
}
