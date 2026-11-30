using System.Globalization;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

internal static class CouplerStrain98
{
    internal static (NativeMotionVehicle? First, double Force) Select(IReadOnlyList<TrainVehicle> cars)
    {
        // ANG1 0x51dff8 selects the higher absolute stress per member.
        // 0x56acb0 keeps the first strict maximum in manager order.
        double maximum = 0;
        NativeMotionVehicle? first = null;
        for (int i = 0; i < cars.Count; i++)
        {
            if (cars[i].SourceGeometry?.Motion is not { } motion) continue;
            double front = Math.Abs(motion.FrontReadback), rear = Math.Abs(motion.RearReadback);
            bool useFront = motion.Front is not null && motion.FrontConnected && rear < front;
            var peer = useFront ? motion.Front : motion.RearConnected && rear > 0 ? motion.Rear : null;
            double force = useFront ? front : rear;
            if (peer is null || force <= maximum) continue;
            maximum = force;
            first = i + 1 < cars.Count && cars[i + 1].SourceGeometry?.Motion != peer ? peer : motion;
        }

        return (first, maximum);
    }

    internal static (int Index, string Image) Sample(IReadOnlyList<TrainVehicle> cars)
    {
        var (first, _) = Select(cars);
        if (first is null) return (-1, "green");
        int i = 0;
        for (; i + 1 < cars.Count; i++)
        {
            var car = cars[i];
            if (car.SourceGeometry?.Motion != first) continue;
            var next = cars[i + 1].SourceGeometry?.Motion;
            // ANG1 0x520d5c narrows the signed endpoint readback before the Script HUD divides.
            float stress = next is null ? 0 :
                next == first.Front ? (float)first.FrontReadback :
                next == first.Rear ? (float)first.RearReadback : 0;
            float limit = stress < 0 ? car.Spec.MaxExpansionStressN : car.Spec.MaxCompressionStressN;
            float ratio = limit > 0 ? MathF.Abs(stress) / limit : 0;
            return (i, ratio < .015f ? "green" : ratio < .035f ? "yellow" : "red");
        }
        // The original script retains the exhausted loop index on a non-adjacent result.
        return (i, "green");
    }
}

public sealed partial class TrainzLabWindow
{
    private bool _couplerStrainVisible98;
    private double _couplerStrainTick98 = double.NegativeInfinity;
    private uint[] _couplerStrainMembers98 = [];
    private int _couplerStrainTimeout98;
    private (int Index, string Image) _couplerStrainDisplay98 = (-1, "green");

    private void SetCouplerStrainVisibility98(bool visible)
    {
        _couplerStrainVisible98 = visible;
        _couplerStrainTimeout98 = 0;
        _couplerStrainTick98 = double.NegativeInfinity;
        _couplerStrainDisplay98 = (-1, "green");
        _couplerStrainMembers98 = [];
    }

    private IReadOnlyList<TrainVehicle> CouplerStrainTarget98() =>
        FreeCameraActive || DriverMapVisible || _cameraService.MapObjectTarget89 is not null
            ? Array.Empty<TrainVehicle>() : ActiveUiMembers();

    private void ObserveCouplerStrainBreak98(uint member)
    {
        if (!_couplerStrainVisible98 || _couplerStrainTimeout98 == 10) return;
        int index = Array.IndexOf(_couplerStrainMembers98, member);
        if (index < 0) return;
        _couplerStrainDisplay98 = (index, "grey_cross");
        _couplerStrainTimeout98 = 10;
    }

    private void AdvanceCouplerStrain98(double now)
    {
        if (!_couplerStrainVisible98) return;
        var cars = CouplerStrainTarget98();
        bool changed = cars.Count != _couplerStrainMembers98.Length;
        for (int i = 0; !changed && i < cars.Count; i++)
            changed = cars[i].NativeIdentity != _couplerStrainMembers98[i];
        if (changed) _couplerStrainMembers98 = cars.Select(car => car.NativeIdentity).ToArray();
        if (now < _couplerStrainTick98) return;
        _couplerStrainTick98 = now + .5;
        if (cars.Count > 0 && _couplerStrainTimeout98 > 0)
        {
            _couplerStrainTimeout98--;
            return;
        }
        _couplerStrainDisplay98 = CouplerStrain98.Sample(cars);
    }

    private void DrawCouplerStrain98(float width, float height, float top)
    {
        if (!_couplerStrainVisible98 || !_compiledCustomHud83 || _ui is not { } ui) return;
        string file = $"profile-rules/coupler-strain-{_couplerStrainDisplay98.Image}.png";
        if (Art(file) is null)
            _shellArt.Add(file, ui.Load(Path.Combine(_options.AssetsDir, "ui", file)));
        float density = DriverHudFontDensity(width, height), x = width - 183 * density;
        ui.BeginClip(x, top, 183 * density, 37 * density);
        try
        {
            DriverImage(file, x, top, 183 * density, 38 * density);
            Vector4 green = new(0, 1, 0, 1);
            const string caption = "COUPLER STRAIN:";
            // Keep the authored no-wrap caption and both numbers inside their HTML cells.
            float textDensity = density * Math.Min(1f, 89 / ui.AndroidTextWidth(caption, 1f));
            float textTop = top + 12 * density;
            ui.AndroidText(x + 8 * density, textTop, caption, green, textDensity);
            int index = _couplerStrainDisplay98.Index;
            if (index >= 0)
            {
                ui.AndroidText(x + 97 * density, textTop, index.ToString("D2", CultureInfo.InvariantCulture), green, textDensity);
                ui.AndroidText(x + 156 * density, textTop, (index + 1).ToString("D2", CultureInfo.InvariantCulture), green, textDensity);
            }
        }
        finally { ui.EndClip(); }
    }
}
