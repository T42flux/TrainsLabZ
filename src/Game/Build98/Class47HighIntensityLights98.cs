using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class Class47HighIntensityLights98
{
    internal const string Link = "live://hiheadlight";
    internal const string Caption = "Toggle High Intensity Headlight";
    internal const string MeshSlot = "highintensitylights";

    internal static bool Supports(string kuid) => kuid is "79563:1185" or "79563:1226";
    internal static bool IsEffect(string name) => name is "a.headlight1hiint" or "a.headlight2hiint";

    // Identical highintensity.im and default-body ATCH words on both revisions.
    internal static readonly Vector3[] Positions =
    [
        new(0.2564125061035156f, 1.4775266647338867f, 9.229999542236328f),
        new(-0.2560000419616699f, 1.4775266647338867f, -9.229999542236328f)
    ];
    internal const float Radius = .05f;

    internal static int MeshId(string kuid, IReadOnlyList<MeshData> meshes)
    {
        var (index, name) = kuid switch
        {
            "79563:1185" => (6068, "BR Class 47 blue"),
            "79563:1226" => (6091, "BR Class 47 blue- silver roof"),
            _ => throw new InvalidDataException("Unsupported Class 47 light housing owner.")
        };
        if ((uint)index >= (uint)meshes.Count ||
            meshes[index].Name != name + "/highintensitylights/*highintensity*B3B06B8B*matt bits*m.reflect")
            throw new InvalidDataException("The source Class 47 high-intensity light housing is absent.");
        return index;
    }
}

public sealed partial class Scene
{
    private readonly Dictionary<ConsistDraw, ConsistDraw> _class47LightHousings98 = new();
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<TrainVehicle, ConsistDraw> _class47LightDraws98 = new();
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<TrainVehicle, NativeCoronaState[]> _class47Flares98 = new();

    internal bool TryClass47LightHousing98(ConsistDraw body, out ConsistDraw housing)
        => _class47LightHousings98.TryGetValue(body, out housing!);

    internal int BuildClass47HighIntensityLights98(TrainSim? sim, string? texture, List<SignalLampDraw> output)
    {
        _class47LightHousings98.Clear();
        if (sim?.NativeWorld is not { } native) return 0;
        int flares = 0;
        foreach (var manager in native.Managers)
        {
            bool foundLocomotive = false;
            foreach (var car in manager.Members)
            {
                bool leading = !foundLocomotive && car.Spec.OriginalDccDisabledByte == 0;
                foundLocomotive |= leading;
                if (!car.Class47HighIntensityLight98 || !Class47HighIntensityLights98.Supports(car.Spec.Traincar))
                    continue;
                int ci = car.SourceConsistIndex, vi = car.SourceVehicleIndex;
                if (!TryVehicleBodyFrame(ci, vi, out var frame)) continue;
                var group = Consists[ci];
                int start = group.VehiclePartStarts[vi], count = group.VehiclePartCounts[vi];
                var body = group.Parts.Skip(start).Take(count).First(draw => !draw.IsBogey && !draw.Hidden);
                var housing = _class47LightDraws98.GetValue(car, owner =>
                {
                    int meshId = Class47HighIntensityLights98.MeshId(owner.Spec.Traincar, Assets.Meshes);
                    var mesh = Assets.Meshes[meshId];
                    return new ConsistDraw
                    {
                        Mesh = GetConsistMesh(meshId), Material = Materials[mesh.MaterialId],
                        Name = Class47HighIntensityLights98.MeshSlot, IsBogey = false, StockMeshId98 = meshId,
                        Model = Matrix4.Identity, LocalModel = Matrix4.Identity,
                        WorldMin = mesh.AabbMin, WorldMax = mesh.AabbMax,
                        LocalMin = mesh.AabbMin, LocalMax = mesh.AabbMax,
                    };
                });
                housing.Model = frame.Model;
                (housing.WorldMin, housing.WorldMax) = TransformAabb(housing.LocalMin, housing.LocalMax, housing.Model);
                _class47LightHousings98.Add(body, housing);
                if (!leading || texture is null) continue;
                int end = sim.DirectDriverDirectionRelative83(car) ? 0 : 1;
                Vector3 position = Vector3.TransformPosition(Class47HighIntensityLights98.Positions[end], frame.Model);
                Vector3 facing = Vector3.Normalize(Vector3.TransformNormal(end == 0 ? Vector3.UnitZ : -Vector3.UnitZ, frame.Model));
                var states = _class47Flares98.GetValue(car, static _ => [new(), new()]);
                output.Add(new(position, Vector3.One, Class47HighIntensityLights98.Radius, facing, texture,
                    Headlight: true, SurfaceLight: false, Corona: states[end]));
                flares++;
            }
        }
        return flares;
    }
}
