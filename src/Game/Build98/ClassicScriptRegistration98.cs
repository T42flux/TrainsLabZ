using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed class ClassicScriptRegistration98
{
    private readonly TrackNetwork network;
    private readonly NativeAuthoredTrackRoute route;
    private readonly NativeRailPoseMap poses;

    internal ClassicScriptRegistration98(string directory, string assetsRoot, string map)
    {
        // A standalone bootstrap and the baseline half of an edited launch may
        // have no matching source scene yet. Read the installed route in that case.
        var assets = PreparedGeometry97f11.RegistrationAssets98(directory) ?? AssetLoader.Load(assetsRoot, map, true);
        route = NativeSourceSplineGeometry.RequireCurrentSourceBinding93(assets).Route;
        // Use the primary rail network for the legacy registration wire. Its
        // edge indices correspond to track.bin, before any road/rail union.
        network = new TrackNetwork(assets.Track, smoothSampling: false);
        poses = new(assets, network, route);
    }

    internal (int Edge, double T, int Facing) Resolve(JsonElement host, string alias)
    {
        int handle = host.GetProperty("source_handle").GetInt32();
        float distance = host.GetProperty("source_distance").GetSingle();
        int facing = host.GetProperty("facing").GetInt32();
        if (handle < 0 || !float.IsFinite(distance) || facing is not (1 or -1))
            throw new InvalidDataException("Classic registry has an invalid source track coordinate: " + alias);
        bool forward = host.TryGetProperty("source_forward", out var direction) ? direction.GetBoolean() : facing == 1;
        var source = NativeTrackTraversal.ClampAttachmentSectionEnd98(route, new(handle, distance, forward));
        var result = NativeTrackTraversal.Advance(route, source, 0);
        if (!result.Completed || !poses.TryResolveDirected(result.Coordinate, true, out var pose) ||
            !network.TrySourceUnionEdge(0, pose.Edge, out int primary) || primary != pose.Edge ||
            network.Edge(pose.Edge).Length is not > 0)
            throw new InvalidDataException("Classic registry coordinate has no fitted source track pose: " + alias);
        return (pose.Edge, (double)pose.S / network.Edge(pose.Edge).Length, pose.Dir);
    }
}
