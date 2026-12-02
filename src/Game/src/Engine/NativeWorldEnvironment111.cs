using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public readonly record struct NativeWorldEnvironmentSample111(float Phase,
    Vector3 FirstPacket, Vector3 SecondPacket, Vector3 DirectionToLight,
    Vector3 FogColor, float FogDensity, float NightFactor)
{
    public Vector3 CloudColor113 { get; init; }
    public Vector3 SkyColor113 { get; init; }
}

/// <summary>Original Simulator ANG1 FXEnvironmental26a7bc/26cd98 world path.
/// Source GND records and config latitude per installed route, preserved
/// as float32 data. The desktop keeps smooth ground/per-fragment rasterization;
/// these are the source light/fog inputs, not a whole raster equivalence claim.
/// Provenance: artifacts/renderer-lighting-fog111-20261030/authored-environment.json.
/// No showroom .9 multiplier or zero-latitude context is used here.</summary>
public static class NativeWorldEnvironment111
{
    private sealed record Route(double Latitude, float[][] Keys, double? SavedStartHours = null);

    internal static double? SavedRouteStartHours98(string mapId)
        => Routes.TryGetValue(mapId, out var route) ? route.SavedStartHours : null;
    private static readonly Dictionary<string, Route> Routes = new(StringComparer.Ordinal)
    {
        // Older Highland 946830:100004:0 GND14 lighting bank at byte 396.
        ["highland-valley-industries-legacy"] = new(38.89000003333334, new uint[][]
        {
            new uint[] {0x3f3851ecu, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3ecccccdu, 0x3ecccccdu, 0x3f19999au, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u},
            new uint[] {0x3f428f5cu, 0x3f19999au, 0x3f19999au, 0x3f19999au, 0x3f800000u, 0x3f19999au, 0x3f000000u, 0x3ecccccdu, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f4ccccdu, 0x3f333333u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x3f000000u, 0x3ecccccdu, 0x3e99999au, 0x3f800000u},
            new uint[] {0x3f47ae14u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f666666u, 0x3f333333u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x3f333333u, 0x3f4ccccdu, 0x3f666666u, 0x3f800000u},
            new uint[] {0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x3f333333u, 0x3f4ccccdu, 0x3f666666u, 0x3f800000u},
            new uint[] {0x3e800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f666666u, 0x3f800000u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x3f333333u, 0x3f4ccccdu, 0x3f666666u, 0x3f800000u},
            new uint[] {0x3e8a3d71u, 0x3f000000u, 0x3f000000u, 0x3f000000u, 0x3f800000u, 0x3f000000u, 0x3f000000u, 0x3f19999au, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f4ccccdu, 0x3f333333u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x3f000000u, 0x3ecccccdu, 0x3e99999au, 0x3f800000u},
            new uint[] {0x3e947ae1u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3ecccccdu, 0x3ecccccdu, 0x3f19999au, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u},
        }.Select(row => row.Select(BitConverter.UInt32BitsToSingle).ToArray()).ToArray()),
        // Original Highland TRS22 GND28 keys at 1272, 112 bytes per row.
        [HighlandProfile4Placement98.Map] = new(38.89000003333334, new uint[][]
        {
            new uint[] {0x00000000u, 0x3f000000u, 0x3f000000u, 0x3efae148u, 0x3f800000u, 0x3f333333u, 0x3f30a3d7u, 0x3f266666u, 0x3f800000u, 0x40500000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f7d70a4u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f4f5c29u, 0x3f4ccccdu, 0x3f800000u},
            new uint[] {0x3e051eb8u, 0x3ec7ae14u, 0x3ed70a3du, 0x3ecccccdu, 0x3f800000u, 0x3f23d70au, 0x3f2147aeu, 0x3f11eb85u, 0x3f800000u, 0x40600000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f7d70a4u, 0x3f7d70a4u, 0x3f7d70a4u, 0x3f800000u, 0x3f7ae148u, 0x3f7d70a4u, 0x3f7d70a4u, 0x3f800000u, 0x3f4ccccdu, 0x3f4f5c29u, 0x3f4ccccdu, 0x3f800000u},
            new uint[] {0x3e6147aeu, 0x3e99999au, 0x3e4ccccdu, 0x3df5c28fu, 0x3f800000u, 0x3f266666u, 0x3f028f5cu, 0x3ecccccdu, 0x3f800000u, 0x40a75c29u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3d4ccccdu, 0x00000000u, 0x3f547ae1u, 0x3f547ae1u, 0x3f51eb85u, 0x3f800000u, 0x3f547ae1u, 0x3f547ae1u, 0x3f51eb85u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f451eb8u, 0x3f800000u},
            new uint[] {0x3e75c28fu, 0x3e8f5c29u, 0x3e428f5cu, 0x3e0f5c29u, 0x3f800000u, 0x3e800000u, 0x3e2e147bu, 0x3df5c28fu, 0x3f800000u, 0x40cae148u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3d75c28fu, 0x00000000u, 0x3f4a3d71u, 0x3f4a3d71u, 0x3f451eb8u, 0x3f800000u, 0x3f4a3d71u, 0x3f47ae14u, 0x3f451eb8u, 0x3f800000u, 0x3f4ccccdu, 0x3f4a3d71u, 0x3f451eb8u, 0x3f800000u},
            new uint[] {0x3e8f5c29u, 0x3d8f5c29u, 0x3d4ccccdu, 0x3c23d70au, 0x3f800000u, 0x3e23d70au, 0x3e2e147bu, 0x3e3851ecu, 0x3f800000u, 0x40133333u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3e4ccccdu, 0x00000000u, 0x3dcccccdu, 0x3e051eb8u, 0x3df5c28fu, 0x3f800000u, 0x3e3851ecu, 0x3e19999au, 0x3d4ccccdu, 0x3f800000u, 0x3df5c28fu, 0x3e051eb8u, 0x3e0f5c29u, 0x3f800000u},
            new uint[] {0x3eb33333u, 0x3c23d70au, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3e570a3du, 0x3e3851ecu, 0x3e2e147bu, 0x3f800000u, 0x3f68f5c3u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3ec28f5cu, 0x00000000u, 0x3cf5c28fu, 0x3d23d70au, 0x3ca3d70au, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u},
            new uint[] {0x3f000000u, 0x3ca3d70au, 0x3ca3d70au, 0x3c23d70au, 0x3f800000u, 0x3e3851ecu, 0x3e3851ecu, 0x3e3851ecu, 0x3f800000u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3ef0a3d7u, 0x00000000u, 0x3cf5c28fu, 0x3d23d70au, 0x3ca3d70au, 0x3f800000u, 0x3ca3d70au, 0x3ca3d70au, 0x3c23d70au, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u},
            new uint[] {0x3f2147aeu, 0x3cf5c28fu, 0x3cf5c28fu, 0x3ca3d70au, 0x3f800000u, 0x3e428f5cu, 0x3e3851ecu, 0x3e3851ecu, 0x3f800000u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3ef0a3d7u, 0x00000000u, 0x3d23d70au, 0x3d4ccccdu, 0x3cf5c28fu, 0x3f800000u, 0x3d23d70au, 0x3cf5c28fu, 0x3d23d70au, 0x3f800000u, 0x3c23d70au, 0x3c23d70au, 0x3c23d70au, 0x3f800000u},
            new uint[] {0x3f2b851fu, 0x3db851ecu, 0x3d75c28fu, 0x00000000u, 0x3f800000u, 0x3e570a3du, 0x3e570a3du, 0x3e570a3du, 0x3f800000u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3ee147aeu, 0x00000000u, 0x3e0f5c29u, 0x3db851ecu, 0x3cf5c28fu, 0x3f800000u, 0x3e051eb8u, 0x3e051eb8u, 0x3da3d70au, 0x3f800000u, 0x3d8f5c29u, 0x3d75c28fu, 0x3d4ccccdu, 0x3f800000u},
            new uint[] {0x3f333333u, 0x3e2e147bu, 0x3e051eb8u, 0x3d8f5c29u, 0x3f800000u, 0x3f19999au, 0x3f19999au, 0x3f19999au, 0x3f800000u, 0x3faf5c29u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3ee147aeu, 0x00000000u, 0x3f666666u, 0x3f428f5cu, 0x3f07ae14u, 0x3f800000u, 0x3f0f5c29u, 0x3f07ae14u, 0x3efae148u, 0x3f800000u, 0x3ef5c28fu, 0x3ee147aeu, 0x3ec28f5cu, 0x3f800000u},
            new uint[] {0x3f3ae148u, 0x3df5c28fu, 0x3da3d70au, 0x3c23d70au, 0x3f800000u, 0x3e800000u, 0x3e6b851fu, 0x3e23d70au, 0x3f800000u, 0x409d70a4u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3e23d70au, 0x00000000u, 0x3f6147aeu, 0x3f4ccccdu, 0x3f28f5c3u, 0x3f800000u, 0x3f6e147bu, 0x3f4f5c29u, 0x3f3851ecu, 0x3f800000u, 0x3f51eb85u, 0x3f4ccccdu, 0x3f547ae1u, 0x3f800000u},
            new uint[] {0x3f4ccccdu, 0x3ef0a3d7u, 0x3eae147bu, 0x3e75c28fu, 0x3f800000u, 0x3f2147aeu, 0x3f0f5c29u, 0x3f051eb8u, 0x3f800000u, 0x409c28f6u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f7d70a4u, 0x3f7d70a4u, 0x3f7d70a4u, 0x3f800000u, 0x3f7ae148u, 0x3f7d70a4u, 0x3f7d70a4u, 0x3f800000u, 0x3f4ccccdu, 0x3f4f5c29u, 0x3f4ccccdu, 0x3f800000u},
        }.Select(row => row.Select(BitConverter.UInt32BitsToSingle).ToArray()).ToArray(),
            10.000000476837158),
        // Original Northbay TS10 GND13, 728 exact diurnal bytes at 628.
        [NorthbayFreeDrive98.MapId] = new(38.89000003333334, new uint[][]
        {
                new uint[] {0x3f3851ecu, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3ecccccdu, 0x3ecccccdu, 0x3f19999au, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u},
                new uint[] {0x3f428f5cu, 0x3f19999au, 0x3f19999au, 0x3f19999au, 0x3f800000u, 0x3f19999au, 0x3f000000u, 0x3ecccccdu, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f4ccccdu, 0x3f333333u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x3f000000u, 0x3ecccccdu, 0x3e99999au, 0x3f800000u},
                new uint[] {0x3f47ae14u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f666666u, 0x3f333333u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x3f333333u, 0x3f4ccccdu, 0x3f666666u, 0x3f800000u},
                new uint[] {0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x3f333333u, 0x3f4ccccdu, 0x3f666666u, 0x3f800000u},
                new uint[] {0x3e800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f666666u, 0x3f800000u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x3f333333u, 0x3f4ccccdu, 0x3f666666u, 0x3f800000u},
                new uint[] {0x3e8a3d71u, 0x3f000000u, 0x3f000000u, 0x3f000000u, 0x3f800000u, 0x3f000000u, 0x3f000000u, 0x3f19999au, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f4ccccdu, 0x3f333333u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x3f000000u, 0x3ecccccdu, 0x3e99999au, 0x3f800000u},
                new uint[] {0x3e947ae1u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3ecccccdu, 0x3ecccccdu, 0x3f19999au, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u},
        }.Select(row => row.Select(BitConverter.UInt32BitsToSingle).ToArray()).ToArray()),
        // Exact compatible Rosworth GND11diurnal bytes at2252, not another
        // route's preset. Latitude is the authored world-origin54deg39.329899'.
        ["rosworth-vale-sp2"] = new(54.655498316666666, new float[][]
        {
            [0.720000029f, 0f, 0f, 0f, 1f, 0.400000006f, 0.400000006f, 0.600000024f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0f, 0f, 0f, 1f],
            [0.75999999f, 0.600000024f, 0.600000024f, 0.600000024f, 1f, 0.600000024f, 0.5f, 0.400000006f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 0.800000012f, 0.699999988f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.5f, 0.400000006f, 0.300000012f, 1f],
            [0.779999971f, 1f, 1f, 1f, 1f, 1f, 0.899999976f, 0.699999988f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.699999988f, 0.800000012f, 0.899999976f, 1f],
            [0f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.699999988f, 0.800000012f, 0.899999917f, 1f],
            [0.25f, 1f, 1f, 1f, 1f, 0.800000012f, 0.899999976f, 1f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.699999988f, 0.800000012f, 0.899999976f, 1f],
            [0.270000011f, 0.5f, 0.5f, 0.5f, 1f, 0.5f, 0.5f, 0.600000024f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 0.800000012f, 0.699999988f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.5f, 0.400000006f, 0.300000012f, 1f],
            [0.289999992f, 0f, 0f, 0f, 1f, 0.400000006f, 0.400000006f, 0.600000024f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0f, 0f, 0f, 1f],
        }),
        ["british-midlands"] = new(51.483333333333334, new float[][]
        {
            [0.720000029f, 0f, 0f, 0f, 1f, 0.400000006f, 0.400000006f, 0.600000024f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0f, 0f, 0f, 1f],
            [0.75999999f, 0.600000024f, 0.600000024f, 0.600000024f, 1f, 0.600000024f, 0.5f, 0.400000006f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 0.800000012f, 0.699999988f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.5f, 0.400000006f, 0.300000012f, 1f],
            [0.779999971f, 1f, 1f, 1f, 1f, 1f, 0.899999976f, 0.699999988f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.699999988f, 0.800000012f, 0.899999976f, 1f],
            [0f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.699999988f, 0.800000012f, 0.899999976f, 1f],
            [0.25f, 1f, 1f, 1f, 1f, 0.800000012f, 0.899999976f, 1f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.699999988f, 0.800000012f, 0.899999976f, 1f],
            [0.270000011f, 0.5f, 0.5f, 0.5f, 1f, 0.5f, 0.5f, 0.600000024f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 0.800000012f, 0.699999988f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.5f, 0.400000006f, 0.300000012f, 1f],
            [0.289999992f, 0f, 0f, 0f, 1f, 0.400000006f, 0.400000006f, 0.600000024f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0f, 0f, 0f, 1f],
        }),
        ["outback-australia"] = new(-27.466666666666665, new float[][]
        {
            [0.25f, 1f, 1f, 1f, 1f, 0.800000012f, 0.899999976f, 1f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.699999988f, 0.800000012f, 0.899999976f, 1f],
            [0.270000011f, 0.5f, 0.5f, 0.5f, 1f, 0.5f, 0.5f, 0.600000024f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 0.800000012f, 0.699999988f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.5f, 0.400000006f, 0.300000012f, 1f],
            [0.289999992f, 0f, 0f, 0f, 1f, 0.400000006f, 0.400000006f, 0.600000024f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0f, 0f, 0f, 1f],
            [0.720000029f, 0f, 0f, 0f, 1f, 0.400000006f, 0.400000006f, 0.600000024f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0f, 0f, 0f, 1f],
            [0.75999999f, 0.600000024f, 0.600000024f, 0.600000024f, 1f, 0.600000024f, 0.5f, 0.400000006f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 0.800000012f, 0.699999988f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.5f, 0.400000006f, 0.300000012f, 1f],
            [0.779999971f, 1f, 1f, 1f, 1f, 1f, 0.899999976f, 0.699999988f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.699999988f, 0.800000012f, 0.899999976f, 1f],
            [0.880437791f, 1f, 0.847426116f, 0.800234377f, 1f, 1f, 0.801611841f, 0.548761666f, 1f, 0f, 0f, 0f, 0f, 0f, 0.880192876f, 0.821307123f, 0.769133627f, 1f, 0.656329274f, 0.58324641f, 0.729413211f, 1f, 1f, 0.842294216f, 0.671610296f, 1f],
        }),
        ["usa-city-and-country"] = new(38.890000033333337, new float[][]
        {
            [0f, 0.641046584f, 0.5780918f, 0.423190862f, 1f, 1f, 1f, 1f, 1f, 0f, 0f, 0f, 0f, 0f, 0.744381428f, 0.745123327f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.699999988f, 0.800000012f, 0.899999976f, 1f],
            [0.18216598f, 0.556755722f, 0.499420494f, 0.41527459f, 1f, 0.86017555f, 0.777047336f, 0.72077179f, 1f, 0.853422821f, 0.818394542f, 0.712247193f, 0f, 0f, 0.875107169f, 0.875469685f, 1f, 1f, 0.90228188f, 0.730594993f, 0.655883789f, 1f, 0.853422821f, 0.818394542f, 0.712247193f, 1f],
            [0.323702455f, 0.476225942f, 0.424259484f, 0.407711536f, 1f, 0.726590037f, 0.564042747f, 0.454002649f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 1f, 0.664286792f, 0.327121943f, 1f, 1f, 0.835968316f, 0.532871962f, 1f],
            [0.388175666f, 0f, 0f, 0f, 1f, 0.400000006f, 0.400000006f, 0.600000024f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0f, 0f, 0f, 1f],
            [0.720000029f, 0f, 0f, 0f, 1f, 0.400000006f, 0.400000006f, 0.600000024f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 1f, 0.663696229f, 0.451232612f, 1f, 0f, 0f, 0f, 1f],
            [0.75999999f, 0.600000024f, 0.600000024f, 0.600000024f, 1f, 0.600000024f, 0.5f, 0.400000006f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 0.800000012f, 0.699999988f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.592280447f, 0.430577725f, 0.548755944f, 1f],
            [0.779999971f, 1f, 1f, 1f, 1f, 1f, 0.829207659f, 0.658848047f, 1f, 0f, 0f, 0f, 0f, 0f, 0.691093922f, 0.467124134f, 0.534764826f, 1f, 0.656325877f, 0.623455763f, 0.63827908f, 1f, 0.699999988f, 0.800000012f, 0.899999917f, 1f],
        }),
        ["black-forest"] = new(52.45, new float[][]
        {
            [0f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.699999988f, 0.800000012f, 0.899999976f, 1f],
            [0.00244506565f, 1f, 1f, 1f, 1f, 0.997877717f, 0.998938859f, 1f, 1f, 0.699999988f, 0.800000012f, 0.899999976f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.74387759f, 0.800000012f, 0.899999917f, 1f],
            [0.230415389f, 1f, 1f, 1f, 1f, 0.800000012f, 0.899999976f, 1f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.699999988f, 0.800000012f, 0.899999976f, 1f],
            [0.265235275f, 0.59839052f, 0.59839052f, 0.59839052f, 1f, 0.559034288f, 0.578712404f, 0.678712428f, 1f, 0.132724047f, 0.117800914f, 0.102877758f, 0f, 0.75392133f, 1f, 0.839356184f, 0.759034276f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.539356172f, 0.47871241f, 0.418068588f, 1f],
            [0.268998832f, 0.5f, 0.5f, 0.5f, 1f, 0.5f, 0.5f, 0.600000024f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 0.800000012f, 0.699999988f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.5f, 0.400000006f, 0.300000012f, 1f],
            [0.27098015f, 0.466660112f, 0.466660112f, 0.466660112f, 1f, 0.493332028f, 0.493332028f, 0.600000024f, 1f, 0.0674043f, 0.0539234392f, 0.0404425822f, 0f, 0.855560184f, 1f, 0.813335955f, 0.720003903f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.466660112f, 0.37332809f, 0.279996067f, 1f],
            [0.286375105f, 0f, 0f, 0f, 1f, 0.400000006f, 0.400000006f, 0.600000024f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0f, 0f, 0f, 1f],
            [0.720000029f, 0f, 0f, 0f, 1f, 0.400000006f, 0.400000006f, 0.600000024f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0f, 0f, 0f, 1f],
            [0.75999999f, 0.600000024f, 0.600000024f, 0.600000024f, 1f, 0.600000024f, 0.5f, 0.400000006f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 0.800000012f, 0.699999988f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.5f, 0.400000006f, 0.300000012f, 1f],
            [0.779999971f, 1f, 1f, 1f, 1f, 1f, 0.899999976f, 0.699999988f, 1f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0.800000012f, 0.800000012f, 1f, 1f, 0.699999988f, 0.800000012f, 0.899999976f, 1f],
        }),
    };

    // Original ELF globals begin zero-filled. The native receiver clamps good
    // fog to at least .6; the untouched original cache confirms density .0012.
    // Bad-weather fog is a separate preference multiplier, initially zero.
    public const float DefaultGoodWeatherFog = 0f;
    public const float DefaultBadWeatherFog = 0f;

    /// <summary>build97-fix10: the route's authored diurnal key times in hours (Surveyor Environment clock marks).</summary>
    public static double[] KeyHours97f10(string mapId)
    {
        if (!Routes.TryGetValue(mapId == "new-route" ? "outback-australia" : mapId, out var route)) return Array.Empty<double>();
        var hours = new double[route.Keys.Length];
        for (int i = 0; i < hours.Length; i++) hours[i] = (route.Keys[i][0] * 24d + 12d) % 24d;
        return hours;
    }
    internal static float[][] CloneAuthoredKeys97f11(string mapId)
    {
        if (!Routes.TryGetValue(mapId == "new-route" ? "outback-australia" : mapId, out var route))
            throw new InvalidDataException("No original world environment for route: " + mapId);
        return route.Keys.Select(key => (float[])key.Clone()).ToArray();
    }

    internal static double ResetClockHours97f11 => BitConverter.UInt32BitsToSingle(0x3f6aaaaau) * 24d;
    internal static float[][] ResetKeys97f11() => new uint[][]
    {
        new uint[] {0x3f3851ecu, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3ecccccdu, 0x3ecccccdu, 0x3f19999au, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u},
        new uint[] {0x3f428f5cu, 0x3f19999au, 0x3f19999au, 0x3f19999au, 0x3f800000u, 0x3f19999au, 0x3f000000u, 0x3ecccccdu, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f4ccccdu, 0x3f333333u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x3f000000u, 0x3ecccccdu, 0x3e99999au, 0x3f800000u},
        new uint[] {0x3f47ae14u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f666666u, 0x3f333333u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x3f333333u, 0x3f4ccccdu, 0x3f666666u, 0x3f800000u},
        new uint[] {0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x3f333333u, 0x3f4ccccdu, 0x3f666666u, 0x3f800000u},
        new uint[] {0x3e800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f666666u, 0x3f800000u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x3f333333u, 0x3f4ccccdu, 0x3f666666u, 0x3f800000u},
        new uint[] {0x3e8a3d71u, 0x3f000000u, 0x3f000000u, 0x3f000000u, 0x3f800000u, 0x3f000000u, 0x3f000000u, 0x3f19999au, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f4ccccdu, 0x3f333333u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x3f000000u, 0x3ecccccdu, 0x3e99999au, 0x3f800000u},
        new uint[] {0x3e947ae1u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3ecccccdu, 0x3ecccccdu, 0x3f19999au, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f800000u, 0x3f4ccccdu, 0x3f4ccccdu, 0x3f800000u, 0x3f800000u, 0x00000000u, 0x00000000u, 0x00000000u, 0x3f800000u}
    }.Select(row => row.Select(BitConverter.UInt32BitsToSingle).ToArray()).ToArray();

    public static NativeWorldEnvironmentSample111 Sample(string mapId, double hours,
        float rain = 0, float snow = 0, float goodFog = DefaultGoodWeatherFog,
        float badFog = DefaultBadWeatherFog)
        => SampleLighting97f11(mapId, hours, rain, snow, goodFog, badFog);

    internal static NativeWorldEnvironmentSample111 SampleLighting97f11(string mapId, double hours,
        float rain = 0, float snow = 0, float goodFog = DefaultGoodWeatherFog,
        float badFog = DefaultBadWeatherFog, float[][]? lightingKeys = null, double? latitude = null)
    {
        // The New Route template keeps the original Outback world origin.
        if (!Routes.TryGetValue(mapId == "new-route" ? "outback-australia" : mapId, out var route) &&
            (lightingKeys is null || latitude is null))
            throw new InvalidDataException("No original world environment for route: " + mapId);
        float phase = SurveyorLighting97f11.Phase(hours);
        float night = NativeLighting.EnvironmentNightFactorFromPhase(phase);
        Bracket97f11(lightingKeys ?? route!.Keys, phase, out var a, out var b, out float t);
        float Channel(int index) => a[index] + t * (b[index] - a[index]);
        Vector3 Color(int index) => new(Channel(index), Channel(index + 1), Channel(index + 2));
        Vector3 sampledFog = Color(SurveyorLighting97f11.Channel(3, a.Length)) * (1f - night);
        Vector3 rainFog = sampledFog + (new Vector3(.4f, .5f, .6f) - sampledFog) * rain;
        Vector3 weatherFog = rainFog + (new Vector3(.95f) - rainFog) * snow;
        Vector3 fog = weatherFog * (1f - night);
        float minimumFog = MathF.Max(goodFog, .6f) * .002f;
        float density = minimumFog + (.01f - minimumFog) * badFog * MathF.Max(rain, snow);
        return new(phase, Color(1), Color(5), Direction(phase, latitude ?? route!.Latitude), fog, density, night)
        {
            CloudColor113 = Color(SurveyorLighting97f11.Channel(1, a.Length)),
            SkyColor113 = Color(SurveyorLighting97f11.Channel(2, a.Length)),
        };
    }

    internal static void Bracket97f11(float[][] keys, float phase, out float[] a, out float[] b, out float t)
    {
        if (keys.Length == 1) { a = b = keys[0]; t = 0; return; }
        a = b = null!; t = 0;
        for (int i = 0; i < keys.Length; i++)
        {
            var first = keys[i]; var next = keys[(i + 1) % keys.Length];
            float start = first[0], end = next[0];
            if (end < start) { if (end < phase) end += 1; else start -= 1; }
            if (start <= phase && phase <= end)
            { a = first; b = next; t = (phase - start) / (end - start); break; }
        }
        if (a is null || b is null) throw new InvalidDataException("Original environment keys do not bracket phase.");
    }

    /// <summary>Original rotates a source1000m vector by phase and half latitude,
    /// adds latitude*10 to source X, then normalizes to6000m. Convert x,z,-y
    /// after this source-space operation. The shader consumes direction-to-light.</summary>
    public static Vector3 Direction(float phase, double latitude)
    {
        float angle = -(phase + phase) * MathF.PI;
        float halfLatitude = (float)latitude * -.01745329238474369f * .5f;
        float phaseCos = (float)Math.Cos(angle), phaseSin = (float)Math.Sin(angle);
        float latCos = (float)Math.Cos(halfLatitude), latSin = (float)Math.Sin(halfLatitude);
        Vector3 source = new(-latSin * phaseCos * 1000f + (float)latitude * 10f,
            phaseSin * 1000f, latCos * phaseCos * 1000f);
        return Vector3.Normalize(new Vector3(source.X, source.Z, -source.Y));
    }

    public static EnvironmentState Apply(string mapId, in EnvironmentState skyAdapter,
        NativeWorldSettings? settings) => Apply(mapId, skyAdapter, settings, null);

    internal static EnvironmentState Apply(string mapId, in EnvironmentState skyAdapter,
        NativeWorldSettings? settings, PreparedRouteWorldEnvironment98? route)
    {
        var state = SampleLighting97f11(mapId, skyAdapter.TimeOfDayHours,
            settings?.RainValue ?? 0, settings?.SnowValue ?? 0, lightingKeys: settings?.LightingKeys97f11 ?? route?.Keys,
            latitude: settings?.AuthoredWorldOrigin98?.Latitude ?? route?.Latitude);
        // Original GPU ParallelLight is .375*packets; original COLOR_X2 gives
        // .75. Device ambient is black. Do not add the unused CPU ambient owner.
        // r96 material ambient/diffuse ratio and emission remain in the shader.
        Vector3 ambient = state.SecondPacket * .75f;
        return skyAdapter with { SunDirection = state.DirectionToLight,
            // Native 0x26cd98 sends the first packet at full strength for specular.
            SunSpecular = state.FirstPacket,
            SunColor = state.FirstPacket * .75f, AmbientSky = ambient,
            AmbientGround = ambient, FogColor = state.FogColor,
            SkyHorizon = state.FogColor, NightFactor = state.NightFactor,
            FogDensity = state.FogDensity };
    }
}
