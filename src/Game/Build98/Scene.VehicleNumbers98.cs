using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    private Dictionary<int, (PreparedVehicleNumbers98 Bank, PreparedVehicleNumbers98.Surface Surface)>? _numberSurfaces98;
    private readonly Dictionary<TextureImage, Texture> _numberTextures98 = [];
    private readonly Dictionary<(SceneMaterial, TextureImage), SceneMaterial> _numberMaterials98 = [];
    private readonly Dictionary<(int Consist, int Vehicle), string> _runningNumbers98 = [];

    internal void UpdateVehicleNumbers98()
    {
        if (_numberSurfaces98 is null)
        {
            _numberSurfaces98 = [];
            foreach (var vehicle in Assets.PreparedVehicles98)
                if (vehicle.AlphaNumbers98 is { } bank)
                    foreach (var (mesh, surface) in bank.Surfaces)
                        _numberSurfaces98.Add(mesh, (bank, surface));
        }
        if (_numberSurfaces98.Count == 0) return;

        _runningNumbers98.Clear();
        if ((_vehicleAnimationWorld ?? _viewerSim) is { } world)
            foreach (var train in world.Trains)
                foreach (var car in train.Vehicles)
                    if (world.TryGetNativeRunningNumber126(car, out var number) && number is not null ||
                        world.NativeWorld is null && (number = car.AuthoredRunningNumber98) is not null)
                        _runningNumbers98[(car.SourceConsistIndex, car.SourceVehicleIndex)] = number;

        for (int ci = 0; ci < Consists.Count; ci++)
        {
            var consist = Consists[ci];
            for (int vi = 0; vi < consist.VehicleCount; vi++)
            {
                string number = _runningNumbers98.GetValueOrDefault((ci, vi), "");
                int end = consist.VehiclePartStarts[vi] + consist.VehiclePartCounts[vi];
                for (int i = consist.VehiclePartStarts[vi]; i < end; i++)
                {
                    var draw = consist.Parts[i];
                    Apply(draw, number);
                    if (draw.LodAlternates is { } alternates)
                        foreach (var alternate in alternates) Apply(alternate, number);
                }
            }
        }
    }

    private void Apply(ConsistDraw draw, string number)
    {
        if (!_numberSurfaces98!.TryGetValue(draw.StockMeshId98, out var digit)) return;
        var image = digit.Bank.TextureFor(digit.Surface, number);
        var key = (draw.OriginalMaterial98, image);
        if (!_numberMaterials98.TryGetValue(key, out var material))
        {
            if (!_numberTextures98.TryGetValue(image, out var texture))
            {
                texture = new Texture(image, deferGpuUpload: true);
                _textures.Add(texture);
                _numberTextures98.Add(image, texture);
            }
            _numberMaterials98.Add(key, material = key.Item1.WithNumberTexture98(texture));
        }
        draw.NumberMaterial98 = material;
    }
}
