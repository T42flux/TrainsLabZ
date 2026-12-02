#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static partial class DriverMode0SignalLamps98
{
    private readonly record struct Emitter(uint Policy, Vector3 Position, float[] Orientation, string Texture);
    private sealed record StockOccurrence(string Kuid, int Placement, string[] Aliases);

    internal static Dictionary<string, NativeLegacySignalLightCatalog83.Light[]> Load(string assetsDirectory)
    {
        var assets = new Dictionary<string, NativeLegacySignalLightCatalog83.Light[]>(StringComparer.Ordinal);
        foreach (var (kuid, emitters) in Emitters)
        {
            var lights = new List<NativeLegacySignalLightCatalog83.Light>(emitters.Length);
            foreach (var point in emitters)
            {
                string texture = Path.Combine(assetsDirectory, point.Texture);
                if (!File.Exists(texture)) continue;
                lights.Add(new(point.Policy switch { 0 => "a.red", 1 => "a.orange", _ => "a.green" },
                    point.Policy, point.Position, NativeLighting.AttachmentFacing(point.Position, point.Orientation), texture));
            }
            assets.Add(kuid, lights.ToArray());
        }
        return assets;
    }

    internal static NativeLegacySignalLightCatalog83.Light[] FromLocal(
        string assetsDirectory, LocalTrackSignal98.LegacyFlare[] flares)
    {
        var received = new List<NativeLegacySignalLightCatalog83.Light>(flares.Length);
        foreach (var flare in flares)
        {
            // Existing staged copies of the original ParticleFX red, yellow and green signal flares.
            var (name, file) = flare.Policy switch
            {
                0 => ("a.red", "0c2b8598fbdb9ea391f0.png"),
                1 => ("a.orange", "2748d4f190dbc39f1fc4.png"),
                2 => ("a.green", "7663864e0889fdf21905.png"),
                _ => throw new InvalidDataException("Unknown local legacy signal flare policy."),
            };
            string texture = Path.Combine(assetsDirectory, "lighting", file);
            if (File.Exists(texture))
                received.Add(new(name, (uint)flare.Policy, flare.Position, flare.Facing, texture));
        }
        return received.ToArray();
    }

    internal static int FindPlacement(string mapId, NativeObsSceneProjection93? edited, GslSignalInfo signal)
    {
        if (signal.RecordIds.Count == 0) return -1;
        if (edited is not null)
        {
            if (!edited.ActorAliases.TryGetValue("route:" + signal.RecordIds[0], out var key) ||
                !edited.Actors.TryGetValue(key, out var actor) || actor.Hidden || actor.DormantTrackside98 ||
                actor.Actor.Tag != Surveyor.ManagedS1.SurveyorTrackside97.Signal ||
                NativeDomainBytes93.Kuid(actor.Actor.Resource) != signal.Kuid || actor.PlacementIndices.Count == 0)
                return -1;
            for (int i = 1; i < signal.RecordIds.Count; i++)
                if (!edited.ActorAliases.TryGetValue("route:" + signal.RecordIds[i], out var alias) || alias != key)
                    return -1;
            return actor.PlacementIndices[0];
        }
        if (Stock.TryGetValue(mapId, out var occurrences))
            foreach (var occurrence in occurrences)
                if (occurrence.Kuid == signal.Kuid && occurrence.Aliases.SequenceEqual(signal.RecordIds, StringComparer.Ordinal))
                    return occurrence.Placement;
        return -1;
    }
}
#endif
