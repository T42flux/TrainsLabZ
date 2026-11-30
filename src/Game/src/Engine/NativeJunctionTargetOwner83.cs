using System.Text.Json;
using System.Security.Cryptography;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>The actual MOJunction which owns an embedded JunctionBase at +404.
/// Original 4cd350 reads receiver+4c back to that primary MapObject. These
/// source-backed scene objects keep map identities separate from script/permit
/// identities; no graph knot is substituted for a MapObject pointer or pose.</summary>
public sealed partial class NativeJunctionTargetOwner83
{
    private sealed record Source(NativeTrackGraphContext.Junction Junction,string Id,NativeSpatialPosition Pose);
    private readonly NativeTrackGraphContext graph;
    private readonly NativeTrackObjectIdentities identities;
    private readonly NativeMapObjectIdentityMap map;
    private readonly Dictionary<string,Source> sources=new(StringComparer.Ordinal);
    public NativeJunctionTargetOwner83(SceneAssets assets,NativeTrackGraphContext graph,
        NativeTrackObjectIdentities identities,NativeMapObjectIdentityMap map)
    {
        this.graph=graph;this.identities=identities;this.map=map;
        if(assets.NativeRemainingPlan93 is not null)
        {BuildEditedDomainPrimarySources93(NativeEffectiveMetadata93.Require(assets));return;}
        if(assets.NativeCompletion93 is{}current93)
        {NativeCompletionBindings93.Require(assets);BuildNativePrimarySources93(current93.Snapshot,current93.Junctions);return;}
        var hashes=graph.JunctionSourceHashes97f11??throw new InvalidDataException("Junction target graph has no original source identity.");
        var input = PreparedInputs97f11.TryGetValue(assets, out var prepared) ? prepared : ReadInputs97f11(assets);
        foreach (var sourceHash in input.Hashes)
            if (!hashes.TryGetValue(sourceHash.Key, out var expected) ||
                !expected.Equals(sourceHash.Value, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Junction target inputs differ from their canonical original graph source.");
        var records = input.Records;
        var attached = input.Attachments;
        foreach(var junction in graph.Junctions)
        {
            if(junction.Source.TopologyOnly922)continue; // No source MOJunction: GetMapObject stays absent.
            var source=junction.Source;var lever=source.Lever??throw new InvalidDataException("Junction target has no original primary MapObject source.");
            if (!source.CanonicalKey.StartsWith("route:", StringComparison.Ordinal) ||
                !lever.ActorKeys.Contains(source.CanonicalKey) || !records.TryGetValue(lever.RecordOffset, out var record) ||
                !attached.TryGetValue(lever.RecordOffset, out var row) || record.Id != lever.RecordId || record.Kuid != lever.Kuid ||
                row.Kuid != lever.Kuid || row.Handle != lever.Handle || row.Distance != lever.DistanceWord || row.Forward != lever.Forward)
                throw new InvalidDataException("Junction target primary object differs from its canonical original record.");
            // Keep the authored double coordinates until the sector origin
            // is removed. The original local pose is narrowed only afterward.
            double x = row.X, y = -row.Z, z = row.Y;
            if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z))
                throw new InvalidDataException("Original junction has a non-finite own MapObject position.");
            short sx = checked((short)Math.Floor(x / 720d)), sy = checked((short)Math.Floor(y / 720d));
            var pose = new NativeSpatialPosition(sx, sy, (float)(x - sx * 720d), (float)(y - sy * 720d), (float)z);
            string id=source.CanonicalKey[6..];
            if(!sources.TryAdd(id,new(junction,id,pose)))throw new InvalidDataException("Duplicate canonical Junction MapObject target.");
        }
        // An old save with no such produced map identities stays absent. A
        // saved actual target retains its exact existing ID on cold restore.
        foreach(var source in sources.Values)
            if(identities.TryFor(source.Id,out _))Bind(source);
    }
    private sealed record JunctionRecord97f11(uint Id, string? Kuid);
    private sealed record JunctionAttachment97f11(string? Kuid, uint Handle, uint Distance, bool Forward,
        double X, double Y, double Z);
    private sealed record JunctionInputs97f11(Dictionary<string, string> Hashes,
        Dictionary<int, JunctionRecord97f11> Records, Dictionary<int, JunctionAttachment97f11> Attachments);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SceneAssets, JunctionInputs97f11> PreparedInputs97f11 = new();

    internal static bool PrepareInputs97f11(SceneAssets assets)
    {
        if (assets.MapId != NativeRouteContent111.Rosworth || !PreparedGeometry97f11.IsImmutableDriver(assets) ||
            Environment.GetEnvironmentVariable("TRAINZLAB_PREPARE_SOURCE_ROWS97F11") == "0") return false;
        using var timing = new LoadTiming("prepared source junction records");
        _ = PreparedInputs97f11.GetValue(assets, source => TryReadPack97f11(source) ?? ReadInputs97f11(source));
        return true;
    }

    private const uint JunctionPackMagic97f11 = 0x314a5a54;
    private const int JunctionPackLimit97f11 = 128 * 1024;
    private static readonly string[] JunctionSourceFiles97f11 = ["source_scenery.json", "source_attachments.json"];

    private static JunctionInputs97f11? TryReadPack97f11(SceneAssets assets)
    {
        if (Environment.GetEnvironmentVariable("TRAINZLAB_PACKED_JUNCTIONS97F11") == "0") return null;
        string path = Path.Combine(assets.AssetsDir, "prepared-geometry", assets.MapId + "-junctions.bin");
        if (!File.Exists(path)) return null;
        try { return ReadPack97f11(assets, path); }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException)
        {
            Console.WriteLine("loading: packed source junction records refused: " + error.Message);
            return null;
        }
    }

    private static JunctionInputs97f11 ReadPack97f11(SceneAssets assets, string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream);
        if (stream.Length < 100 || stream.Length > JunctionPackLimit97f11 ||
            reader.ReadUInt32() != JunctionPackMagic97f11 ||
            !reader.ReadBytes(32).AsSpan().SequenceEqual(PreparedGeometry97f11.SourceDigest(assets)))
            throw new InvalidDataException("Junction pack source or extent differs");
        byte[] checksum = reader.ReadBytes(32);
        byte[] raw = reader.ReadBytes(checked((int)(stream.Length - stream.Position)));
        if (!SHA256.HashData(raw).AsSpan().SequenceEqual(checksum))
            throw new InvalidDataException("Junction pack payload changed");
        using var body = new BinaryReader(new MemoryStream(raw, writable: false));
        var hashes = JunctionSourceFiles97f11.ToDictionary(name => name, _ => Convert.ToHexString(body.ReadBytes(32)),
            StringComparer.Ordinal);
        var records = new Dictionary<int, JunctionRecord97f11>();
        var attachments = new Dictionary<int, JunctionAttachment97f11>();
        string? Kuid() => body.ReadBoolean() ? body.ReadString() : null;
        int count = DriverMetadataPack97f11.Count(body);
        for (int i = 0; i < count; i++) records.Add(body.ReadInt32(), new(body.ReadUInt32(), Kuid()));
        count = DriverMetadataPack97f11.Count(body);
        for (int i = 0; i < count; i++)
            attachments.Add(body.ReadInt32(), new(Kuid(), body.ReadUInt32(), body.ReadUInt32(),
                body.ReadBoolean(), body.ReadDouble(), body.ReadDouble(), body.ReadDouble()));
        if (body.BaseStream.Position != body.BaseStream.Length)
            throw new InvalidDataException("Junction pack trailing bytes");
        return new(hashes, records, attachments);
    }

    private static byte[] WriteJunctionBody97f11(JunctionInputs97f11 inputs)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        void Kuid(string? kuid)
        {
            writer.Write(kuid is not null);
            if (kuid is not null) writer.Write(kuid);
        }
        foreach (string name in JunctionSourceFiles97f11) writer.Write(Convert.FromHexString(inputs.Hashes[name]));
        writer.Write(inputs.Records.Count);
        foreach (var row in inputs.Records)
        {
            writer.Write(row.Key);
            writer.Write(row.Value.Id);
            Kuid(row.Value.Kuid);
        }
        writer.Write(inputs.Attachments.Count);
        foreach (var row in inputs.Attachments)
        {
            writer.Write(row.Key);
            Kuid(row.Value.Kuid);
            writer.Write(row.Value.Handle);
            writer.Write(row.Value.Distance);
            writer.Write(row.Value.Forward);
            writer.Write(row.Value.X);
            writer.Write(row.Value.Y);
            writer.Write(row.Value.Z);
        }
        writer.Flush();
        return stream.ToArray();
    }

    internal static bool BakeJunctionPack97f11(SceneAssets assets, string path)
    {
        var inputs = ReadInputs97f11(assets);
        byte[] raw = WriteJunctionBody97f11(inputs);
        using (var output = new BinaryWriter(new FileStream(path, FileMode.CreateNew)))
        {
            output.Write(JunctionPackMagic97f11);
            output.Write(PreparedGeometry97f11.SourceDigest(assets));
            output.Write(SHA256.HashData(raw));
            output.Write(raw);
        }
        if (!raw.AsSpan().SequenceEqual(WriteJunctionBody97f11(ReadPack97f11(assets, path))))
            throw new InvalidDataException("Packed source junction records changed");
        Console.WriteLine($"Junction pack exact round trip: {inputs.Records.Count} records, {inputs.Attachments.Count} attachment rows, SHA-256 {Convert.ToHexString(SHA256.HashData(raw))}");
        return true;
    }

    private static JunctionInputs97f11 ReadInputs97f11(SceneAssets assets)
    {
        string folder = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        JsonDocument Read(string name)
        {
            byte[] bytes = File.ReadAllBytes(Path.Combine(folder, name));
            hashes.Add(name, Convert.ToHexString(SHA256.HashData(bytes)));
            return JsonDocument.Parse(bytes);
        }
        var records = new Dictionary<int, JunctionRecord97f11>();
        var attached = new Dictionary<int, JunctionAttachment97f11>();
        var offsets = new HashSet<int>();
        using (var scenery = Read("source_scenery.json"))
            foreach (var row in scenery.RootElement.GetProperty("records").EnumerateArray())
            {
                int offset = row.GetProperty("recordOffset").GetInt32();
                if (!offsets.Add(offset)) throw new InvalidDataException("Duplicate original scenery record offset.");
                if (row.GetProperty("tag").GetString() == "bOnj")
                    records.Add(offset, new(row.GetProperty("recordId").GetUInt32(), row.GetProperty("kuid").GetString()));
            }
        offsets.Clear();
        using (var attachments = Read("source_attachments.json"))
            foreach (var row in attachments.RootElement.GetProperty("instances").EnumerateArray())
            {
                int offset = row.GetProperty("recordOffset").GetInt32();
                if (!offsets.Add(offset)) throw new InvalidDataException("Duplicate original attachment offset.");
                if (row.GetProperty("tag").GetString() != "bOnj" ||
                    !row.TryGetProperty("resolvedHandle", out var handle) || !row.TryGetProperty("resolvedDistance", out var distance) ||
                    !row.TryGetProperty("resolvedForward", out var forward)) continue;
                var position = row.GetProperty("position");
                if (position.GetArrayLength() != 3) throw new InvalidDataException("Original junction has no own MapObject position.");
                attached.Add(offset, new(row.GetProperty("kuid").GetString(), handle.GetUInt32(),
                    BitConverter.SingleToUInt32Bits(distance.GetSingle()), forward.GetBoolean(),
                    position[0].GetDouble(), position[1].GetDouble(), position[2].GetDouble()));
            }
        return new(hashes, records, attached);
    }

    private NativeMapObjectIdentityMap.Entry Bind(Source source)
    {
        identities.Bind([source.Id]);uint identity=identities.For(source.Id);
        if(identity==graph.WorldIdentity||graph.Junctions.Any(j=>j.Identity==identity||j.Record.Identity==identity)||
            graph.Lines.Any(line=>line.Identity==identity||line.Record.Identity==identity))
            throw new InvalidDataException("Junction primary MapObject identity aliases its script/permission graph owner.");
        if(map.TryEntry(source.Id,out var current))
        {
            if(current.NativeId!=identity||current.NativeClass!="MOJunction"||current.Pose!=source.Pose||current.JunctionNodeWord!=current.Pointer)
                throw new InvalidDataException("Junction target primary object conflicts with an existing scene-load binding.");
            return current;
        }
        map.BindNew(source.Id,identity,source.Pose,"MOJunction");
        var entry=map.Resolve(source.Id);
        // The old field name is retained for compatibility. The executed
        // original receiver+4c value is its primary MapObject pointer, not a
        // knot ID. Scene handles are the existing desktop pointer adapter.
        map.Bind(source.Id,entry.Pointer,identity,source.Pose,"MOJunction",entry.Pointer);
        return map.Resolve(source.Id);
    }
    public NativeMapObjectIdentityMap.Entry Resolve(string routeId)
    {
        if(!graph.TryJunction("route:"+routeId,out var junction)||
            !junction.Source.CanonicalKey.StartsWith("route:",StringComparison.Ordinal)||
            !sources.TryGetValue(junction.Source.CanonicalKey[6..],out var source)||
            !ReferenceEquals(source.Junction,junction))
            throw new InvalidDataException("Junction target is not a canonical current source object.");
        return Bind(source);
    }
}
