using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private const string HighlandWoodchipsGeometrySha98 =
        "e72d57388580b0a3487ab25a3f1096fc604318ea52103ad43fa4c3c6a5065c81";
    private const string HighlandWoodchipsTruckSha98 =
        "2e401ad7b17e23be112702750139369d4c428d9cb78e615bad0b1dc52437a52d";
    private const string HighlandWoodchipsTruckKuid98 = "60723:40000:1";
    private const string HighlandWoodchipsPixelsSha98 =
        "9447eeae06f0a142755d47383a26eeb8fabe82d73a4797439797bba309c6b40a";

    private sealed record HighlandWoodchipsTruck98(VehicleAnimationCatalogue.Model Rig, NativeKinAnimation Clip,
        float Distance, (int id, string parent, Vector3 t, float[] r, RailyardMaterialTerms terms)[] Parts);

    private static HighlandWoodchipsTruck98 ReadHighlandWoodchipsTruck98(string folder, JsonElement truck,
        SurveyorNativeConfig config, Func<JsonElement, int> meshId)
    {
        if (config.ReadText("kind") != "bogey" ||
            config.ReadKuid("kuid") != new SurveyorNativeKuid(40000, 60723u | (1u << 25)))
            throw new InvalidDataException("The original Highland Woodchips bogie identity changed.");
        var slots = truck.GetProperty("slots");
        var level = slots.EnumerateObject().Single().Value.GetProperty("levels").EnumerateArray().Single();
        var mounts = SleeperMounts98(level.GetProperty("mounts"));
        if (!slots.TryGetProperty("default", out _) || mounts.Length != 1 || mounts[0].Name != "a.bog0")
            throw new InvalidDataException("The original Highland Woodchips bogie mount or ground points changed.");
        string clipSha = SleeperText98(truck, "animationSha256");
        var clip = NativeKinAnimation.Read(PreparedLocalVehicleStore98.Read(Path.Combine(folder, "anim.kin"), 64 * 1024, clipSha), clipSha);
        float distance = PreparedElectricVehicle98.Number(config, "animdist");
        if (distance != 2.9f || distance != truck.GetProperty("animationDistanceM").GetSingle() ||
            clip.FrameCount != 30 || clip.FramesPerSecond != 30)
            throw new InvalidDataException("The original Highland Woodchips bogie clock changed.");
        var bones = PreparedElectricVehicle98.Bones(truck.GetProperty("bones"), clip);
        var parts = level.GetProperty("parts").EnumerateArray().Select(part =>
        {
            string parent = SleeperText98(part, "parent");
            if (!bones.Any(bone => bone.Name == parent))
                throw new InvalidDataException("A Highland Woodchips bogie mesh lost its original rig parent.");
            var rest = part.GetProperty("restTrainz");
            var translation = PreparedLocalVehicleStore98.Vector(rest.GetProperty("position"));
            var rotation = rest.GetProperty("rotation").EnumerateArray().SelectMany(axis => axis.EnumerateArray())
                .Select(PreparedLocalVehicleStore98.Number).ToArray();
            return (meshId(part), parent, translation, rotation, Lights(part));
        }).ToArray();
        if (parts.Length != 5 || parts.Select(part => part.Item1).Distinct().Count() != 5)
            throw new InvalidDataException("The Highland Woodchips bogie requires its five exact mesh parts.");
        return new(new(SleeperText98(level, "source"), SleeperText98(level, "sha256"), bones, mounts), clip, distance, parts);
    }

    private static void ValidateHighlandTwoLevelFreightBody98(JsonElement[] levels)
    {
        if (levels.Length != 2 || levels[0].GetProperty("threshold").GetSingle() != .25f ||
            levels[1].GetProperty("threshold").GetSingle() != 1f)
            throw new InvalidDataException("The Highland freight model needs both authored body levels.");
        var low = SleeperMounts98(levels[0].GetProperty("mounts"));
        var high = SleeperMounts98(levels[1].GetProperty("mounts"));
        foreach (string name in new[] { "a.bog0", "a.bog1", "a.limfront", "a.limback" })
        {
            var lowMount = low.Single(mount => mount.Name == name);
            var highMount = high.Single(mount => mount.Name == name);
            if (lowMount.Position != highMount.Position || !lowMount.Orientation.SequenceEqual(highMount.Orientation))
                throw new InvalidDataException("The Highland freight body levels disagree on the source mount: " + name);
        }
    }
}
