using System.Collections.ObjectModel;
using System.Globalization;
using System.Security.Cryptography;
using TrainzLab.Engine.Surveyor.Native;
using static TrainzLab.Engine.PartitionedFirstSaveWire98;

namespace TrainzLab.Engine;

internal sealed record OlderHighlandSetup98(int Stage, bool AutomaticDrivers, bool ConfigureCamera,
    SurveyorNativeKuid Driver, string Name, int Owner, uint VehicleActor, string VehicleName, IReadOnlyList<int> VehicleWords);
internal sealed record OlderHighlandCommand98(int Ordinal, SurveyorNativeKuid Asset, string Name);
internal sealed record OlderHighlandVehicle98(uint Actor, SurveyorNativeKuid Asset, int Offset);

/// <summary>The exact older-map first-save state. This reader has no Driver publication side effects.</summary>
internal sealed record OlderHighlandFirstSave98(IReadOnlyDictionary<uint, PartitionedSaveActor98> Actors,
    IReadOnlyDictionary<uint, PartitionedSaveVertex98> Vertices, IReadOnlyList<PartitionedSaveFrame98> Rules,
    IReadOnlyList<PartitionedSaveFrame98> Libraries, OlderHighlandSetup98 Setup, IReadOnlyList<OlderHighlandCommand98> Commands,
    float CleanupDelay, IReadOnlyList<OlderHighlandVehicle98> Roster, ReadOnlyMemory<byte> Dat, int OpaqueTailOffset)
{
    internal const string Route = "946830:100004:0";
    internal const string Identity = "962128:100002:0";
    internal const string CaptureSha = "03992eb35a08cc7d490aa8aa47f5d5bfe748f0dba88ce327a9d7958f16d763ba";
    internal const string DatSha = "dcd59627840e30c9ccc679f61c2d93ca8a3c8bc8875ec31322311ea538fa3f8f";
    private const string ObsSha = "68bac08a2ffefd256d4578838122b23c55aafcda0a75a32fd8119b19d2ccfd38";
    internal const string TrackSha = "2c81a7fbb73d006ba26aef959aff3d31da3e5a78cea70c364b88e44270db8ca8";
    private static readonly int[] VehicleOffsets = [13777, 14034, 14285, 14633, 14981, 15329, 15677, 16025];

    internal static OlderHighlandFirstSave98 OpenInstalled(string state, byte[] routeObs, byte[] routeTrack) =>
        Read(PartitionedNativeProfileImports98.OpenInstalled(state, CaptureSha, Route, Identity), routeObs, routeTrack);

    internal static OlderHighlandFirstSave98 Read(PartitionedNativeProfileImports98.Profile profile, byte[] routeObs, byte[] routeTrack)
    {
        if (profile.Route != Route || profile.Identity != Identity || profile.Digest != CaptureSha ||
            Hash(routeObs) != ObsSha || Hash(routeTrack) != TrackSha)
            throw new InvalidDataException("The original Highland first-save capture or exact route banks differ.");
        byte[] dat = profile.ReadMember("profile.dat");
        if (Hash(dat) != DatSha) throw new InvalidDataException("The original older Highland DAT4 bytes differ.");
        var route = new SurveyorNativeRecords(routeObs, prefix: 9);
        if (route.EndOffset != routeObs.Length || !HasEmptyTrackState(profile))
            throw new InvalidDataException("Unsupported older Highland source route or profile track state.");
        var actors = PartitionedFirstSaveWire98.Actors(profile, route);
        var vertices = PartitionedFirstSaveWire98.Vertices(profile, new SurveyorNativeTrack(routeTrack));
        if (actors.Count != 409 || actors.Values.Count(row => row.Tag == 0x6d494e44) != 3 || vertices.Count != 76 ||
            vertices.Values.Count(row => row.Branch == 1) != 27)
            throw new InvalidDataException("The original older Highland actor or vertex census differs.");

        var blocks = DatBlocks(dat, 7, out int tail);
        if (!blocks.Select(block => block.Length).SequenceEqual(new[] { 1827, 0, 0, 0, 158, 889, 0 }))
            throw new InvalidDataException("The older Highland DAT4 blocks differ.");
        var rules = DatBank(blocks[0], 8, "RVHB"u8);
        var libraries = DatBank(blocks[4], 1851, "blsg"u8);
        if (!rules.Select(rule => (rule.Id, rule.Asset.ToString())).SequenceEqual(new (uint, string)[]
            { (0, "-25:1580:127"), (1, "-25:1585:127"), (2, "60850:89003:1"), (3, "401543:3203:1") }) ||
            !libraries.Select(row => (row.Id, row.Asset.ToString(), row.Body.Length)).SequenceEqual(new (uint, string, int)[]
            { (6, "401543:3200:0", 0), (8, "103021:100525:22", 0), (10, "-16:10240:127", 46), (12, "447264:1103:0", 0) }))
            throw new InvalidDataException("The older Highland rule or library identity differs.");
        var configs = rules.Select(RuleProperties).ToArray();
        var roster = ReadRoster(dat);
        var setup = ReadSetup(configs[0], roster[0].Actor);
        var commands = ReadCommands(configs[1]);
        float cleanup = Real(configs[2], "cleanupderailedtrainsrule.delay");
        if (cleanup != 60) throw new InvalidDataException("The older Highland cleanup delay differs.");
        return new(new ReadOnlyDictionary<uint, PartitionedSaveActor98>(actors),
            new ReadOnlyDictionary<uint, PartitionedSaveVertex98>(vertices), Array.AsReadOnly(rules), Array.AsReadOnly(libraries),
            setup, Array.AsReadOnly(commands), cleanup, Array.AsReadOnly(roster), dat, tail);
    }

    private static OlderHighlandSetup98 ReadSetup(SurveyorNativeConfig config, uint actor)
    {
        var drivers = Nested(config, "drivers");
        if (drivers.Fields.Count != 1) throw new InvalidDataException("Expected the single explicit older Highland driver.");
        var row = Nested(drivers, "0");
        var vehicle = row.ReadText("vehicle-id").Split(',', 6);
        if (vehicle.Length != 6) throw new InvalidDataException("Invalid original Driver Setup vehicle selector.");
        var words = vehicle.Take(5).Select(word => int.Parse(word, NumberStyles.Integer, CultureInfo.InvariantCulture)).ToArray();
        int stage = Integer(config, "execution-stage"), owner = Integer(row, "owner");
        bool automatic = Integer(config, "automatic-drivers") == 1, camera = Integer(config, "should-configure-camera") == 1;
        var driver = row.ReadKuid("driver");
        string name = row.ReadText("vehicle-name");
        if (stage != 3 || !automatic || !camera || owner != -1 || driver.ToString() != "-25:1028:127" ||
            !words.SequenceEqual(new[] { 0, 3, checked((int)actor), 2, 0 }) || vehicle[5] != name)
            throw new InvalidDataException("The original Driver Setup stage or explicit vehicle owner differs.");
        return new(stage, automatic, camera, driver, row.ReadText("name"), owner, actor, name, Array.AsReadOnly(words));
    }

    private static OlderHighlandCommand98[] ReadCommands(SurveyorNativeConfig config)
    {
        var rows = Nested(config, "commands");
        if (rows.Fields.Count != 12) throw new InvalidDataException("The older Highland command count differs.");
        return Enumerable.Range(0, 12).Select(i =>
        {
            var row = Nested(rows, i.ToString(CultureInfo.InvariantCulture));
            return new OlderHighlandCommand98(i, row.ReadKuid("kuid"), row.ReadText("name"));
        }).ToArray();
    }

    private static OlderHighlandVehicle98[] ReadRoster(byte[] dat)
    {
        if (Word(dat, VehicleOffsets[0] - 4) != VehicleOffsets.Length)
            throw new InvalidDataException("The original older Highland roster count differs.");
        var result = VehicleOffsets.Select(offset => new OlderHighlandVehicle98(Word(dat, offset),
            new(Word(dat, offset + 5), Word(dat, offset + 9)), offset)).ToArray();
        if (VehicleOffsets.Any(offset => dat[offset + 4] != 1) ||
            !result.Select(row => row.Actor).SequenceEqual(Enumerable.Range(0, 8).Select(i => 46820u + 2u * (uint)i)) ||
            result[0].Asset.ToString() != "591356:100076:0")
            throw new InvalidDataException("The original older Highland roster identities differ.");
        return result;
    }

    private static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
}
