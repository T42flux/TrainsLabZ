using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class OriginalRegistrationPoses97f11
{
    private const uint Magic = 0x31525a54;
    private const int MaxRows = 10_000;
    internal const string FileName = "rosworth-vale-sp2-registration-poses.bin";

    internal static Dictionary<(int Edge, long Fraction), NativeTrackCoordinate>? Load(SceneAssets original)
    {
        if (original.MapId != NativeRouteContent111.Rosworth || original.NativeCompletion93 is not null ||
            original.UserTrackInput93 is not null || Environment.GetEnvironmentVariable("TRAINZLAB_PACKED_REGISTRATION_POSES97F11") == "0")
            return null;
        string path = Path.Combine(original.AssetsDir, "prepared-geometry", FileName);
        if (!File.Exists(path)) return null;
        using var timing = new LoadTiming("original registration coordinates");
        try
        {
            using var file = File.OpenRead(path);
            using var header = new BinaryReader(file);
            if (file.Length < 72 || file.Length > 72 + 21 * MaxRows || header.ReadUInt32() != Magic ||
                !header.ReadBytes(32).AsSpan().SequenceEqual(PreparedGeometry97f11.SourceDigest(original)))
                throw new InvalidDataException("Original registration source or dimensions differ.");
            byte[] expected = header.ReadBytes(32);
            byte[] bytes = header.ReadBytes(checked((int)(file.Length - file.Position)));
            if (!SHA256.HashData(bytes).AsSpan().SequenceEqual(expected))
                throw new InvalidDataException("Original registration coordinate checksum differs.");
            using var body = new BinaryReader(new MemoryStream(bytes, writable: false));
            int count = body.ReadInt32();
            if (count < 0 || count > MaxRows || bytes.Length != 4 + count * 21)
                throw new InvalidDataException("Original registration coordinate count differs.");
            var result = new Dictionary<(int, long), NativeTrackCoordinate>(count);
            for (int i = 0; i < count; i++)
            {
                int edge = body.ReadInt32();
                long fraction = body.ReadInt64();
                int handle = body.ReadInt32();
                float distance = body.ReadSingle();
                bool flipped = body.ReadBoolean();
                double t = BitConverter.Int64BitsToDouble(fraction);
                if ((uint)edge >= (uint)original.Track.EdgeCount || !(t >= 0 && t <= 1) || handle < 0 ||
                    !float.IsFinite(distance) || !result.TryAdd((edge, fraction), new(handle, distance, flipped)))
                    throw new InvalidDataException("Invalid original registration coordinate.");
            }
            return result;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Console.WriteLine("loading: original registration coordinates refused: " + error.Message);
            return null;
        }
    }

    internal static int Bake(SceneAssets assets, string destination)
    {
        if (assets.MapId != NativeRouteContent111.Rosworth) throw new InvalidDataException("Wrong registration bake route.");
        using var scope = RoutePreparation926.Scope(null);
        PreparedGeometry97f11.MarkImmutableDriver(assets);
        var network = TrackNetwork.CreateSimNetwork(assets);
        var route = NativeSourceSplineGeometry.RequireCurrentSourceBinding93(assets).Route;
        var poses = new NativeRailPoseMap(assets, network, route);
        string file = Path.Combine(assets.AssetsDir, "maps", assets.MapId, "trackside_scripts.json");
        using var source = File.OpenRead(file);
        using var json = JsonDocument.Parse(source);
        var result = new SortedDictionary<(int Edge, long Fraction), NativeTrackCoordinate>();
        foreach (JsonElement row in json.RootElement.GetProperty("objects").EnumerateArray())
        {
            if (!row.TryGetProperty("host", out var host) || host.ValueKind != JsonValueKind.Object ||
                !host.TryGetProperty("edge", out var edgeValue) || edgeValue.ValueKind != JsonValueKind.Number ||
                !edgeValue.TryGetInt32(out int edge) ||
                !network.TrySourceUnionEdge(0, edge, out int union)) continue;
            double t = host.TryGetProperty("t", out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : 0.5;
            if (!(t >= 0 && t <= 1)) continue;
            var pose = new TrackPose { Edge = union, S = (float)(t * network.Edge(union).Length), Dir = 1 };
            if (poses.TryFromPose(pose, out var coordinate)) result.TryAdd((edge, BitConverter.DoubleToInt64Bits(t)), coordinate);
        }
        if (result.Count is < 1 or > MaxRows) throw new InvalidDataException("Invalid bake registration coordinate count.");
        using var payload = new MemoryStream();
        using (var writer = new BinaryWriter(payload, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(result.Count);
            foreach (var (key, point) in result)
            {
                writer.Write(key.Edge);
                writer.Write(key.Fraction);
                writer.Write(point.Edge);
                writer.Write(point.Distance);
                writer.Write(point.Flipped);
            }
        }
        byte[] bytes = payload.ToArray();
        using var output = new BinaryWriter(File.Open(destination, FileMode.CreateNew));
        output.Write(Magic);
        output.Write(PreparedGeometry97f11.SourceDigest(assets));
        output.Write(SHA256.HashData(bytes));
        output.Write(bytes);
        return result.Count;
    }
}
