using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class TrackNetwork
{
    private const uint NetworkMagic97f11 = 0x4e4c5a54;
    private const int NetworkPackLimit97f11 = 64 * 1024 * 1024;

    private TrackNetwork(SceneAssets assets, BinaryReader reader)
    {
        _track = assets.Track;
        _vertices = ReadNetworkArray97f11<Vector3>(reader, 1_000_000);
        _primaryVertexCanonical = ReadNetworkArray97f11<int>(reader, _track.VertexCount);
        if (_vertices.Length < _track.VertexCount || _primaryVertexCanonical.Length != _track.VertexCount ||
            !MemoryMarshal.AsBytes(_vertices.AsSpan(0, _track.VertexCount))
                .SequenceEqual(MemoryMarshal.AsBytes(_track.Vertices.AsSpan())) ||
            _primaryVertexCanonical.Any(v => (uint)v >= (uint)_track.VertexCount))
            throw new InvalidDataException("Prepared network primary vertices differ");

        _edges = new EdgeInfo[NetworkCount97f11(reader, 1_000_000)];
        for (int e = 0; e < _edges.Length; e++)
        {
            int a = reader.ReadInt32(), b = reader.ReadInt32();
            float length = reader.ReadSingle();
            byte category = reader.ReadByte();
            if ((uint)a >= (uint)_vertices.Length || (uint)b >= (uint)_vertices.Length || !float.IsFinite(length) ||
                length < 0f || category > 4)
                throw new InvalidDataException("Prepared network edge differs");
            _edges[e] = new EdgeInfo { A = a, B = b, Length = length, Class = category };
        }
        _incident = BuildIncidence(_vertices.Length, _edges, out _degree);
        _drivable = ReadOptionalNetworkArray97f11<bool>(reader, _edges.Length);
        _connectorBlocked = ReadOptionalNetworkArray97f11<bool>(reader, _edges.Length);
        _driveOnly = ReadOptionalNetworkArray97f11<bool>(reader, _edges.Length);
        if (_edges.Length < _track.EdgeCount ||
            (_drivable?.Length ?? _edges.Length) != _edges.Length ||
            (_connectorBlocked?.Length ?? _edges.Length) != _edges.Length ||
            (_driveOnly?.Length ?? _edges.Length) != _edges.Length)
            throw new InvalidDataException("Prepared network edge flags differ");
        _explicitConnectorPolicy = reader.ReadBoolean();
        var unreviewed = ReadOptionalNetworkArray97f11<int>(reader, _edges.Length);
        _unreviewedConnectors = unreviewed?.ToList();
        _junctionNumber = new();
        int junctions = NetworkCount97f11(reader, _vertices.Length);
        for (int i = 0; i < junctions; i++) _junctionNumber.Add(reader.ReadInt32(), reader.ReadInt32());
        int sources = NetworkCount97f11(reader, _edges.Length);
        _sourceEdgeUnion.EnsureCapacity(sources);
        for (int i = 0; i < sources; i++)
        {
            byte category = reader.ReadByte();
            int source = reader.ReadInt32(), edge = reader.ReadInt32();
            if ((uint)edge >= (uint)_edges.Length || source < 0 || _edges[edge].Class != category)
                throw new InvalidDataException("Prepared network source mapping differs");
            _sourceEdgeUnion.Add((category, source), edge);
        }
        int bindings = NetworkCount97f11(reader, assets.LinkHandles.Count);
        for (int i = 0; i < bindings; i++)
            _linkBindings.Add(new LinkBinding
            {
                Handle = reader.ReadUInt32(), Class = reader.ReadString(), Kuid = reader.ReadString(),
                Verdict = reader.ReadString(), SourceEdges = ReadNetworkArray97f11<int>(reader, _edges.Length),
                UnionEdges = ReadNetworkArray97f11<int>(reader, _edges.Length),
            });
        if (reader.BaseStream.Position != reader.BaseStream.Length)
            throw new InvalidDataException("Prepared network has additional data");
        if (_drivable is not null) BuildDrivableIncidence();
    }

    private static int NetworkCount97f11(BinaryReader reader, int maximum)
    {
        int count = reader.ReadInt32();
        if (count < 0 || count > maximum) throw new InvalidDataException("Prepared network extent");
        return count;
    }

    private static T[] ReadNetworkArray97f11<T>(BinaryReader reader, int maximum) where T : unmanaged
    {
        var data = new T[NetworkCount97f11(reader, maximum)];
        reader.BaseStream.ReadExactly(MemoryMarshal.AsBytes(data.AsSpan()));
        return data;
    }

    private static T[]? ReadOptionalNetworkArray97f11<T>(BinaryReader reader, int maximum) where T : unmanaged
        => reader.ReadBoolean() ? ReadNetworkArray97f11<T>(reader, maximum) : null;

    private static void WriteNetworkArray97f11<T>(BinaryWriter writer, T[] data) where T : unmanaged
    {
        writer.Write(data.Length);
        writer.Write(MemoryMarshal.AsBytes(data.AsSpan()));
    }

    private static void WriteOptionalNetworkArray97f11<T>(BinaryWriter writer, T[]? values) where T : unmanaged
    {
        writer.Write(values is not null);
        if (values is not null) WriteNetworkArray97f11(writer, values);
    }

    private byte[] NetworkBody97f11()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        WriteNetworkArray97f11(writer, _vertices);
        WriteNetworkArray97f11(writer, _primaryVertexCanonical);
        writer.Write(_edges.Length);
        foreach (var edge in _edges)
        {
            writer.Write(edge.A); writer.Write(edge.B); writer.Write(edge.Length); writer.Write(edge.Class);
        }
        WriteOptionalNetworkArray97f11(writer, _drivable);
        WriteOptionalNetworkArray97f11(writer, _connectorBlocked);
        WriteOptionalNetworkArray97f11(writer, _driveOnly);
        writer.Write(_explicitConnectorPolicy);
        WriteOptionalNetworkArray97f11(writer, _unreviewedConnectors?.ToArray());
        writer.Write(_junctionNumber.Count);
        foreach (var pair in _junctionNumber) { writer.Write(pair.Key); writer.Write(pair.Value); }
        writer.Write(_sourceEdgeUnion.Count);
        foreach (var pair in _sourceEdgeUnion)
        {
            writer.Write(pair.Key.Class); writer.Write(pair.Key.Source); writer.Write(pair.Value);
        }
        writer.Write(_linkBindings.Count);
        foreach (var link in _linkBindings)
        {
            writer.Write(link.Handle); writer.Write(link.Class); writer.Write(link.Kuid); writer.Write(link.Verdict);
            WriteNetworkArray97f11(writer, link.SourceEdges);
            WriteNetworkArray97f11(writer, link.UnionEdges);
        }
        writer.Flush();
        return stream.ToArray();
    }

    private static TrackNetwork ReadNetworkPack97f11(SceneAssets assets, string path)
    {
        using var file = File.OpenRead(path);
        using var header = new BinaryReader(file);
        if (header.ReadUInt32() != NetworkMagic97f11 || header.ReadInt32() != 1 ||
            !header.ReadBytes(32).AsSpan().SequenceEqual(PreparedGeometry97f11.SourceDigest(assets)))
            throw new InvalidDataException("Prepared network fingerprint differs");
        int size = NetworkCount97f11(header, NetworkPackLimit97f11);
        byte[] sha = header.ReadBytes(32), data = new byte[size];
        using (var zip = new DeflateStream(file, CompressionMode.Decompress, true))
        {
            zip.ReadExactly(data);
            if (zip.ReadByte() >= 0) throw new InvalidDataException("Prepared network trailer");
        }
        if (!sha.AsSpan().SequenceEqual(SHA256.HashData(data))) throw new InvalidDataException("Prepared network checksum");
        using var body = new BinaryReader(new MemoryStream(data, writable: false));
        return new TrackNetwork(assets, body);
    }

    private static TrackNetwork? TryPreparedNetwork97f11(SceneAssets assets, bool smoothSampling)
    {
        if (!smoothSampling || !PreparedGeometry97f11.IsImmutableDriver(assets) || assets.MapId != "rosworth-vale-sp2" ||
            Environment.GetEnvironmentVariable("TRAINZLAB_PREPARED_GEOMETRY97F11") == "0" ||
            Environment.GetEnvironmentVariable("TRAINZLAB_PACKED_NETWORK97F11") == "0") return null;
        string file = Path.Combine(assets.AssetsDir, "prepared-geometry", assets.MapId + "-network.bin");
        if (!File.Exists(file)) return null;
        try
        {
            using var timing = new LoadTiming("prepared union track network");
            var network = ReadNetworkPack97f11(assets, file);
            network.ApplySmoothPath(assets);
            return network;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or OverflowException or ArgumentException)
        {
            Console.WriteLine("loading: prepared union track network refused: " + error.Message);
            return null;
        }
    }

    internal static void BakeNetworkPack97f11(SceneAssets assets, string path)
    {
        if (PreparedGeometry97f11.IsImmutableDriver(assets))
            throw new InvalidOperationException("Prepared network baking must use the normal producer");
        var normal = CreateSimNetwork(assets);
        var data = normal.NetworkBody97f11();
        if (data.Length > NetworkPackLimit97f11) throw new InvalidDataException("Prepared network extent");
        using (var file = File.Create(path))
        using (var header = new BinaryWriter(file))
        {
            header.Write(NetworkMagic97f11);
            header.Write(1);
            header.Write(PreparedGeometry97f11.SourceDigest(assets));
            header.Write(data.Length);
            header.Write(SHA256.HashData(data));
            using var zip = new DeflateStream(file, CompressionLevel.Optimal, true);
            zip.Write(data);
        }
        var reopened = ReadNetworkPack97f11(assets, path);
        if (!data.AsSpan().SequenceEqual(reopened.NetworkBody97f11()) ||
            !Enumerable.Range(0, reopened._vertices.Length).All(i => normal._incident[i].AsSpan().SequenceEqual(reopened._incident[i]) &&
                (normal._drivableIncident is null || normal._drivableIncident[i].AsSpan().SequenceEqual(reopened._drivableIncident![i]))))
            throw new InvalidDataException("Prepared network did not match the normal producer");
        Console.WriteLine($"Prepared union network {data.Length} equal source bytes, " +
            $"{normal._vertices.Length} vertices, {normal._edges.Length} edges, SHA-256 {Convert.ToHexString(SHA256.HashData(data))}");
    }
}
