using System.Runtime.CompilerServices;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed record DriverQuerySource97f11(int Version, Dictionary<string,string> Aliases,
    IReadOnlyList<NativeAuthoredPlacement> Placements)
{
    private static readonly ConditionalWeakTable<SceneAssets, DriverQuerySource97f11> Inputs = new();

    internal static DriverQuerySource97f11? TryGet(SceneAssets assets, int version)
        => Inputs.TryGetValue(assets, out var input) && input.Version == version ? input : null;

    internal static bool Prepare(SceneAssets assets)
    {
        if (!PreparedGeometry97f11.IsImmutableDriver(assets) ||
            assets.MapId != NativeRouteContent111.Rosworth ||
            Environment.GetEnvironmentVariable("TRAINZLAB_PREPARE_DRIVER_QUERY97F11") == "0") return false;

        try
        {
            using var timing = new LoadTiming("prepared Driver signal query source");
            // Same fresh-session version selection as NativeNormalSession.
            int version = LegacyAuthoredProfilePolicy.UseAuthoredProfileObjects(assets, null) ? 5 : 2;
            var (aliases, placements) = NativeSignalQuerySources83.PrepareInputs97f11(assets, version);
            Inputs.Add(assets, new(version, aliases, placements));
            return true;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
            or NotSupportedException or System.Text.Json.JsonException)
        {
            Console.WriteLine("loading: Driver source query preparation deferred: " + error.Message);
            return false;
        }
    }
}
