using System.Buffers.Binary;
using System.Collections.ObjectModel;
using System.Text;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed record NorthbayFirstSaveActor98(uint Id, string Tag, string RouteWireKuid,
    string RouteBodySha256, ReadOnlyMemory<byte> State);
internal sealed record NorthbayFirstSavePoint98(uint ActorId, uint LegacyKnotId, uint ModernVertexId, sbyte Branch);
internal sealed record NorthbayFirstSaveRule98(int Id, string Kuid, int SourceOffset, JsonElement Properties);
internal sealed record NorthbayFirstSaveLibrary98(int Id, string Kuid, ReadOnlyMemory<byte> State);
internal sealed record NorthbayFirstSaveCommand98(int Ordinal, string Kuid, string Name);
internal sealed record NorthbayFirstSaveSetup98(int Rule, string Kuid, int Stage, bool AutomaticDrivers,
    bool ConfigureCamera);

internal sealed class NorthbayFirstSaveState98
{
    internal const string Route = "44700:829045:1";
    internal const string Identity = "962128:100007:0";
    internal const string CaptureSha = "ddb4174be105995b502b6ce08adcc01ee146f88a300e9230078e7307b2881f12";
    internal const string ProfileSha = "2398f68c64737a2bd6c0e1884821c8129561126aedf8e9bc18d68e52ef190384";
    internal const string StateSha = "3e50703c0d44c9b43b5fdc3709ac30e08c35b533aefcd004139d924e595935e1";

    internal IReadOnlyDictionary<uint, NorthbayFirstSaveActor98> Actors { get; }
    internal IReadOnlyDictionary<uint, NorthbayFirstSavePoint98> Points { get; }
    internal NorthbayFirstSaveVertices98 Vertices { get; }
    internal IReadOnlyList<NorthbayFirstSaveRule98> Rules { get; }
    internal IReadOnlyList<NorthbayFirstSaveLibrary98> Libraries { get; }
    internal IReadOnlyList<NorthbayFirstSaveCommand98> Commands { get; }
    internal NorthbayFirstSaveSetup98 Setup { get; }

    private NorthbayFirstSaveState98(Dictionary<uint, NorthbayFirstSaveActor98> actors,
        Dictionary<uint, NorthbayFirstSavePoint98> points, NorthbayFirstSaveRule98[] rules,
        NorthbayFirstSaveLibrary98[] libraries, NorthbayFirstSaveCommand98[] commands, NorthbayFirstSaveSetup98 setup,
        NorthbayFirstSaveVertices98 vertices)
    {
        Actors = new ReadOnlyDictionary<uint, NorthbayFirstSaveActor98>(actors);
        Points = new ReadOnlyDictionary<uint, NorthbayFirstSavePoint98>(points);
        Rules = Array.AsReadOnly(rules);
        Libraries = Array.AsReadOnly(libraries);
        Commands = Array.AsReadOnly(commands);
        Setup = setup;
        Vertices = vertices;
    }

    internal static bool Matches(PartitionedNativeProfileImports98.Profile profile) =>
        profile.Route == Route && profile.Identity == Identity && profile.Digest == CaptureSha;

    internal static NorthbayFirstSaveState98 Read(PartitionedNativeProfileImports98.Profile profile,
        ReadOnlyMemory<byte> verifiedLedger)
    {
        if (!Matches(profile) || PreparedLocalVehicleStore98.Hash(verifiedLedger.Span) != StateSha)
            throw new InvalidDataException("The original Northbay first-save identity or state ledger differs.");
        using var document = JsonDocument.Parse(verifiedLedger);
        JsonElement source = document.RootElement;
        if (Text(source, "schema") != "trainzlab-northbay-original-first-save-state/1" ||
            Text(source, "routeKuid") != Route || Text(source, "profileKuid") != Identity ||
            Text(source, "captureReceiptSha256") != CaptureSha || Text(source, "profileDatSha256") != ProfileSha ||
            !source.GetProperty("vertexIdsReconciled").GetBoolean() || Number(source, "trackEdits") != 0)
            throw new InvalidDataException("The exact Northbay state scope differs.");

        var members = source.GetProperty("sourceMembers");
        byte[] original = ReadMember(profile, members, "profile.dat");
        if (original.Length != 27054 || ReadWord(original) != 4 ||
            PreparedLocalVehicleStore98.Hash(original) != ProfileSha)
            throw new InvalidDataException("The original Northbay DAT4 bytes differ.");

        var actors = ReadActors(profile, members, source.GetProperty("actors"));
        var points = ReadPoints(actors, source.GetProperty("junctionState").GetProperty("owners"));
        var dat = source.GetProperty("profileDat");
        var rules = dat.GetProperty("rules").EnumerateArray().Select(row => new NorthbayFirstSaveRule98(
            Number(row, "id"), Text(row, "kuid"), Number(row, "offset"), row.GetProperty("properties").Clone())).ToArray();
        var libraries = ReadLibraries(original, dat.GetProperty("scriptLibraries"));
        var commands = dat.GetProperty("driverCommands").EnumerateArray().Select(row => new NorthbayFirstSaveCommand98(
            Number(row, "ordinal"), Text(row, "kuid"), Text(row, "name"))).ToArray();
        var config = dat.GetProperty("driverSetup");
        var setup = new NorthbayFirstSaveSetup98(Number(config, "rule"), Text(config, "kuid"),
            Number(config, "stage"), config.GetProperty("automaticDrivers").GetBoolean(),
            config.GetProperty("configureCamera").GetBoolean());
        if (rules.Length != 4 || commands.Length != 12 || commands.Where((row, ordinal) => row.Ordinal != ordinal).Any() ||
            setup.Rule != 0 || setup.Kuid != rules[0].Kuid || setup.Stage != 3 || !setup.AutomaticDrivers ||
            !setup.ConfigureCamera || config.GetProperty("assignments").GetArrayLength() != 0)
            throw new InvalidDataException("The original Northbay rule and command census differs.");
        var vertices = NorthbayFirstSaveVertices98.Read(profile, source.GetProperty("vertexState"), points);
        return new(actors, points, rules, libraries, commands, setup, vertices);
    }

    private static Dictionary<uint, NorthbayFirstSaveActor98> ReadActors(
        PartitionedNativeProfileImports98.Profile profile, JsonElement members, JsonElement index)
    {
        var partitions = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var actors = new Dictionary<uint, NorthbayFirstSaveActor98>();
        foreach (var row in index.EnumerateArray())
        {
            string name = Text(row, "partition"), tag = Text(row, "tag");
            if (!partitions.TryGetValue(name, out byte[]? bytes))
            {
                bytes = ReadMember(profile, members, name);
                partitions.Add(name, bytes);
            }
            uint id = row.GetProperty("actorId").GetUInt32();
            int offset = Number(row, "recordOffset"), bodyAt = Number(row, "bodyOffset"), size = Number(row, "bodyBytes");
            if (offset < 12 || bodyAt != offset + 16 || size < 10 || bodyAt > bytes.Length - size - 16)
                throw new InvalidDataException("An original Northbay actor state extends beyond its partition.");
            var header = bytes.AsSpan(offset, 16);
            var body = bytes.AsMemory(bodyAt, size);
            if (ReadWord(header) != id || !header.Slice(4, 4).SequenceEqual(Encoding.ASCII.GetBytes(tag)) ||
                ReadWord(header[8..]) != (uint)size || ReadWord(header[12..]) != 0 ||
                ReadWord(body.Span) != 102 || ReadWord(body.Span[4..]) != 1 ||
                PreparedLocalVehicleStore98.Hash(body.Span) != Text(row, "bodySha256") ||
                !actors.TryAdd(id, new(id, tag, Text(row, "routeWireKuid"), Text(row, "routeBodySha256"), body)))
                throw new InvalidDataException("An exact original Northbay actor state or its route binding differs.");
        }
        if (actors.Count != 426 || actors.Values.Count(row => row.Tag == "DNIm") != 38)
            throw new InvalidDataException("The original Northbay actor-state census differs.");
        return actors;
    }

    private static Dictionary<uint, NorthbayFirstSavePoint98> ReadPoints(
        Dictionary<uint, NorthbayFirstSaveActor98> actors, JsonElement index)
    {
        var result = new Dictionary<uint, NorthbayFirstSavePoint98>();
        var knots = new HashSet<uint>();
        foreach (var row in index.EnumerateArray())
        {
            uint actor = row.GetProperty("actorId").GetUInt32(), legacy = row.GetProperty("legacyKnotId").GetUInt32();
            uint vertex = row.GetProperty("modernVertexId").GetUInt32();
            int branch = Number(row, "branch");
            if (branch is < 0 or > 1 || !actors.TryGetValue(actor, out var owner) || owner.Tag != "bOnj" ||
                !knots.Add(legacy) || !result.TryAdd(actor, new(actor, legacy, vertex, (sbyte)branch)))
                throw new InvalidDataException("An original Northbay junction state lost its exact route owner.");
        }
        if (result.Count != 109)
            throw new InvalidDataException("The original Northbay junction-state census differs.");
        return result;
    }

    private static NorthbayFirstSaveLibrary98[] ReadLibraries(byte[] original, JsonElement index)
    {
        var result = new List<NorthbayFirstSaveLibrary98>();
        foreach (var row in index.EnumerateArray())
        {
            int id = Number(row, "id"), offset = Number(row, "offset"), size = Number(row, "bodyBytes");
            int bodyAt = Number(row, "bodyOffset");
            if (offset < 1558 || bodyAt != offset + 20 || size < 0 || bodyAt > 1756 - size)
                throw new InvalidDataException("An original Northbay script-library state exceeds its bank.");
            var header = original.AsSpan(offset, 20);
            var body = original.AsMemory(bodyAt, size);
            if (ReadWord(header) != (uint)id || !header.Slice(4, 4).SequenceEqual("blsg"u8) ||
                ReadWord(header[16..]) != (uint)size ||
                PreparedLocalVehicleStore98.Hash(body.Span) != Text(row, "bodySha256"))
                throw new InvalidDataException("An exact original Northbay library state differs.");
            result.Add(new(id, Text(row, "kuid"), body));
        }
        if (!result.Select(row => row.Id).SequenceEqual(new[] { 6, 8, 10, 12 }))
            throw new InvalidDataException("The original Northbay script-library census differs.");
        return result.ToArray();
    }

    private static byte[] ReadMember(PartitionedNativeProfileImports98.Profile profile, JsonElement members, string name)
    {
        var pin = members.GetProperty(name);
        byte[] bytes = profile.ReadMember(name);
        if (bytes.Length != Number(pin, "bytes") || PreparedLocalVehicleStore98.Hash(bytes) != Text(pin, "sha256"))
            throw new InvalidDataException("The original Northbay state member differs: " + name);
        return bytes;
    }

    private static uint ReadWord(ReadOnlySpan<byte> data) => BinaryPrimitives.ReadUInt32LittleEndian(data);
    private static int Number(JsonElement row, string name) => row.GetProperty(name).GetInt32();
    private static string Text(JsonElement row, string name) =>
        row.GetProperty(name).GetString() ?? throw new InvalidDataException("Missing original Northbay field: " + name);
}
