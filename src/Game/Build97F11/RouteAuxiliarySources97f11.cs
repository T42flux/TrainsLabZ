using System.Runtime.CompilerServices;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class RouteAuxiliarySources97f11
{
    private sealed record Prepared(IReadOnlyList<NativeSignalQuerySources83.Auxiliary> Rows);
    private static readonly ConditionalWeakTable<SceneAssets, Prepared> OnScene = new();

    internal static IReadOnlyList<NativeSignalQuerySources83.Auxiliary> Read(SceneAssets assets) =>
        OnScene.TryGetValue(assets, out var prepared)
            ? prepared.Rows
            : NativeSignalQuerySources83.AuxiliarySources(assets);

    private static NativeSignalQuerySources83.Auxiliary[]? ReadPrepared98(SceneAssets assets)
    {
        if (!OperatingSystem.IsWindows()) return null;
        string path = Path.Combine(assets.AssetsDir, "prepared-geometry", "rosworth-auxiliary98.bin");
        if (!File.Exists(path)) return null;

        try
        {
            using var file = File.OpenRead(path);
            using var reader = new BinaryReader(file);
            const int headerBytes = 72;
            if (file.Length <= headerBytes || file.Length > 64 * 1024 ||
                !reader.ReadBytes(8).AsSpan().SequenceEqual("TZLAUX98"u8) ||
                !reader.ReadBytes(32).AsSpan().SequenceEqual(PreparedGeometry97f11.SourceDigest(assets)))
                throw new InvalidDataException("Prepared auxiliary source identity or extent differs.");
            byte[] expected = reader.ReadBytes(32);
            byte[] body = reader.ReadBytes((int)file.Length - headerBytes);
            if (!System.Security.Cryptography.SHA256.HashData(body).AsSpan().SequenceEqual(expected))
                throw new InvalidDataException("Prepared auxiliary payload checksum differs.");
            var rows = JsonSerializer.Deserialize<NativeSignalQuerySources83.Auxiliary[]>(body);
            if (rows is not { Length: > 0 })
                throw new InvalidDataException("Prepared auxiliary payload has no rows.");
            Console.WriteLine($"loading: prepared Rosworth auxiliary pack admitted {rows.Length} source rows");
            return rows;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            Console.WriteLine("loading: prepared Rosworth auxiliary pack refused: " + error.Message);
            return null;
        }
    }

    internal static void Prepare(SceneAssets assets)
    {
        if (!PreparedGeometry97f11.IsImmutableDriver(assets) ||
            assets.MapId != NativeRouteContent111.Rosworth ||
            Environment.GetEnvironmentVariable("TRAINZLAB_PREPARE_AUX_SOURCES97F11") == "0")
            return;

        // Decode only the route rows here. Binding identities and validating a
        // restored session still belong to the live owner on the game thread.
        try
        {
            using var timing = new LoadTiming("prepared native auxiliary source rows");
            var rows = ReadPrepared98(assets) ?? NativeSignalQuerySources83.AuxiliarySources(assets);
            OnScene.Add(assets, new(rows));
        }
        catch (Exception error) when (error is IOException or InvalidDataException
            or UnauthorizedAccessException or JsonException)
        {
            Console.WriteLine("loading: auxiliary preparation deferred: " + error.Message);
        }
    }
}
