using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Static EU43 mesh-table effects and the authored endpoint monitor in lights.gs.</summary>
internal sealed class PreparedElectricLamps98
{
    private const string SourceScript = "3dde59b57df9e7c61476a50139088e6624f65d65e16fc4212a2678d0dcda793c";
    private static readonly string[] Positions = ["derailed", "center", "front", "back", "single"];
    // The pinned EU43 SetLamps cases, facing first, reversed second.
    private static readonly int[] AuthoredMasks = [0, 0, 0, 0, 0x01c, 0x0e0, 0x300, 0x003, 0x31c, 0x0e3];
    private readonly Effect[] _effects;
    private readonly double _interval;

    internal readonly record struct Effect(Vector3 Position, Vector3 Facing, string TexturePath, float Size, bool Directional, bool Tail);

    private PreparedElectricLamps98(Effect[] effects, double interval)
    {
        _effects = effects;
        _interval = interval;
    }

    internal static PreparedElectricLamps98 Load(string vehicleDirectory, JsonElement lamps)
    {
        const int count = 10;
        if (lamps.GetProperty("script").GetString() != "lights" || lamps.GetProperty("class").GetString() != "EU43" ||
            lamps.GetProperty("scriptSha256").GetString() != SourceScript ||
            lamps.GetProperty("intervalSeconds").GetDouble() != 3.0)
            throw new InvalidDataException("The prepared lamp program differs from the verified EU43 source.");
        _ = TrainzLab.Assets.PreparedLocalVehicleStore98.Read(
            Path.Combine(vehicleDirectory, "original", "body", "lights.gs"), 1024 * 1024, SourceScript);

        string Texture(string alias)
        {
            const string prefix = "addons/textures/";
            string relative = lamps.GetProperty("textures").GetProperty(alias).GetProperty("texture").GetString() ?? "";
            if (relative.Length != prefix.Length + 64 + ".png".Length || !relative.StartsWith(prefix, StringComparison.Ordinal) ||
                !relative.EndsWith(".png", StringComparison.Ordinal) ||
                !relative.AsSpan(prefix.Length, 64).ToString().All(Uri.IsHexDigit))
                throw new InvalidDataException("Invalid prepared corona texture path.");
            string hash = relative.Substring(prefix.Length, 64);
            string path = Path.Combine(vehicleDirectory, "textures", hash + ".png");
            _ = TrainzLab.Assets.PreparedLocalVehicleStore98.Read(path, 4 * 1024 * 1024, hash);
            return path;
        }

        var paths = new Dictionary<string, string>(StringComparer.Ordinal) { ["red"] = Texture("red"), ["white"] = Texture("white") };
        var effects = new Effect[count];
        var aliases = new string[count];
        int ordinal = 0;
        foreach (var row in lamps.GetProperty("effects").EnumerateArray())
        {
            if (ordinal >= count || row.GetProperty("id").GetInt32() != ordinal)
                throw new InvalidDataException("Invalid authored EU43 lamp ordinal.");
            var att = row.GetProperty("attachment");
            Vector3 point = TrainzLab.Assets.PreparedLocalVehicleStore98.Vector(att.GetProperty("position"));
            float[] rotation = att.GetProperty("orientation").EnumerateArray()
                .Select(TrainzLab.Assets.PreparedLocalVehicleStore98.Number).ToArray();
            if (rotation.Length != 9) throw new InvalidDataException("Invalid authored EU43 lamp frame.");
            string alias = row.GetProperty("texture").GetString() ?? "";
            float size = TrainzLab.Assets.PreparedLocalVehicleStore98.Number(row.GetProperty("size"));
            // Trainz's mesh-table kind corona faces down the attachment's negative Z axis.
            // Convert that source vector and source translation to the renderer basis.
            Vector3 forward = new(-rotation[6], -rotation[8], rotation[7]);
            if (size <= 0 || forward.LengthSquared <= 0 || !paths.TryGetValue(alias, out var path))
                throw new InvalidDataException("Invalid authored EU43 lamp geometry or texture.");
            aliases[ordinal] = alias;
            effects[ordinal++] = new(new(point.X, point.Z, -point.Y), Vector3.Normalize(forward),
                path, size, row.GetProperty("directional").GetBoolean(), alias == "red");
        }
        if (ordinal != count) throw new InvalidDataException("Incomplete authored EU43 lamp effects.");

        var states = lamps.GetProperty("states");
        if (states.EnumerateObject().Count() != AuthoredMasks.Length)
            throw new InvalidDataException("Incomplete authored EU43 lamp states.");
        for (int position = 0; position < Positions.Length; position++)
        {
            VerifyMask(position, true);
            VerifyMask(position, false);
        }
        return new(effects, 3.0);

        void VerifyMask(int position, bool facing)
        {
            var row = states.GetProperty(Positions[position] + (facing ? ":facing" : ":reversed"));
            if (row.GetArrayLength() != count) throw new InvalidDataException("Invalid authored EU43 lamp mask size.");
            int mask = AuthoredMasks[position * 2 + (facing ? 0 : 1)];
            for (int i = 0; i < count; i++)
            {
                string? expected = (mask & (1 << i)) != 0 ? aliases[i] : null;
                if (row[i].GetString() != expected)
                    throw new InvalidDataException("A prepared EU43 lamp state differs from the authored script.");
            }
        }
    }

    internal Instance CreateInstance() => new(this);

    internal static NativeRailyardVehicleControls78.Definition PreviewHeadlights(
        TrainzLab.Assets.PreparedLocalVehicle98 vehicle, NativeRailyardVehicleControls78.Definition controls)
    {
        if (vehicle.AuthoredElectricHeadlights98 is { } authored)
            return controls with
            {
                Emitters = authored.Emitters, LightColor = authored.Color, LowBeam = authored.LowBeam,
                HighBeam = authored.HighBeam, FlashScale = 1f, RequiresFuel = authored.RequiresFuel,
                Fuel = vehicle.Template.Spec.Engine?.FuelMassKg ?? 0
            };
        if (vehicle.ElectricLamps98 is null) return controls;
        var emitters = Enumerable.Range(0, 2).Select(index => NativeHeadlight(vehicle, index))
            .OfType<NativeRailyardVehicleControls78.Emitter>().ToArray();
        return controls with
        {
            Emitters = emitters, LightColor = Vector3.One, LowBeam = emitters.Select(_ => 2f).ToArray(),
            HighBeam = emitters.Select(_ => 1f).ToArray(), FlashScale = 1f, RequiresFuel = true,
            Fuel = vehicle.Template.Spec.Engine?.FuelMassKg ?? 0
        };
    }

    internal static bool TryHeadlightBody98(TrainzLab.Assets.PreparedLocalVehicle98 vehicle, out VehicleAnimationCatalogue.Model source)
    {
        string prefix = vehicle.HighlandC41Audio98 is null ? "local:" : "highland:";
        return vehicle.Skeletons.TryGetValue(prefix + vehicle.Template.Kuid + "/body", out source!);
    }

    internal static NativeRailyardVehicleControls78.Emitter? NativeHeadlight(TrainzLab.Assets.PreparedLocalVehicle98 vehicle, int index)
    {
        if (!TryHeadlightBody98(vehicle, out var source)) return null;
        string name = "a.light" + index.ToString(CultureInfo.InvariantCulture);
        var frame = source.Attachments.FirstOrDefault(point => point.Name == name);
        if (frame is null) return null;
        Vector3 point = new(frame.Position.X, frame.Position.Z, -frame.Position.Y);
        return new(index, point, NativeLighting.AttachmentFacing(point, frame.Orientation), false);
    }

    internal sealed class Instance(PreparedElectricLamps98 source)
    {
        private readonly NativeCoronaState?[] _effects = new NativeCoronaState?[10];
        private double _sampleAt = double.PositiveInfinity;
        private double _previousTime;
        private bool _initialized;
        private int _position;
        private int _mask;

        /// <summary>Source PosCheck uses first and last in GetVehicles order. A center car
        /// starts a new monitor when coupling exposes an end. An existing monitor wakes every three seconds.</summary>
        internal int Sample(bool first, bool last, bool facing, bool derailed, double clock)
        {
            int position = derailed ? -1 : (first ? 1 : 0) + (last ? 2 : 0);
            if (!_initialized || clock < _previousTime || position == -1 ||
                _position <= 0 && position != _position || clock >= _sampleAt)
            {
                int previous = _mask;
                _position = position;
                _mask = AuthoredMasks[2 * (position + 1) + (facing ? 0 : 1)];
                _sampleAt = position > 0 ? clock + source._interval : double.PositiveInfinity;
                for (int id = 0; id < _effects.Length; id++)
                    if (((previous ^ _mask) & (1 << id)) != 0) _effects[id] = null;
                _initialized = true;
            }
            _previousTime = clock;
            return _mask;
        }

        internal (int White, int Red) Append(Matrix4 body, List<SignalLampDraw> output)
        {
            int white = 0, red = 0;
            for (int i = 0; i < source._effects.Length; i++)
            {
                if ((_mask & (1 << i)) == 0) continue;
                var effect = source._effects[i];
                var state = _effects[i] ??= new NativeCoronaState
                {
                    Growth = 2, DistanceScale = 60, MinimumDistance = 1, MaximumDistance = 1000,
                    Directional = effect.Directional
                };
                Vector3 point = Vector3.TransformPosition(effect.Position, body);
                Vector3 facing = Vector3.Normalize(Vector3.TransformNormal(effect.Facing, body));
                output.Add(new(point, Vector3.One, effect.Size, facing, effect.TexturePath,
                    Headlight: true, Intensity: .4f, SurfaceLight: false, Corona: state));
                if (effect.Tail) red++;
                else white++;
            }
            return (white, red);
        }
    }
}

public sealed partial class Scene
{
    private readonly ConditionalWeakTable<TrainVehicle, PreparedElectricLamps98.Instance> _electricMarkerOwners98 = new();
    private readonly ConditionalWeakTable<TrainVehicle, NativeCoronaState[]> _electricHeadlampOwners98 = new();
    private Dictionary<string, TrainzLab.Assets.PreparedLocalVehicle98>? _electricLampAssets98;

    internal (int White, int Red) BuildPreparedElectricLamps98(TrainSim? sim, string? headlightTexture,
        float environmentFactor, List<SignalLampDraw> output)
    {
        if (sim?.NativeWorld is not { } native) return default;
        _electricLampAssets98 ??= Assets.PreparedVehicles98.Where(vehicle => vehicle.ElectricLamps98 is not null ||
            vehicle.AuthoredElectricHeadlights98 is { Emitters.Length: > 0 } || vehicle.HighlandC41Audio98 is not null)
            .ToDictionary(vehicle => vehicle.Template.Kuid, StringComparer.Ordinal);
        if (_electricLampAssets98.Count == 0) return default;
        int white = 0, red = 0;
        foreach (var manager in native.Managers)
        {
            var members = manager.Members;
            for (int index = 0; index < members.Count; index++)
            {
                var car = members[index];
                if (!_electricLampAssets98.TryGetValue(car.Spec.Traincar, out var vehicle)) continue;
                bool derailed = sim.DerailState(car).Derailed != 0;
                PreparedElectricLamps98.Instance? lamp = null;
                if (vehicle.ElectricLamps98 is { } electric)
                {
                    lamp = _electricMarkerOwners98.GetValue(car, _ => electric.CreateInstance());
                    lamp.Sample(index == 0, index == members.Count - 1, sim.DirectDriverDirectionRelative83(car), derailed,
                        sim.FrameTime.Seconds);
                }
                if (!TryVehicleBodyFrame(car.SourceConsistIndex, car.SourceVehicleIndex, out var body)) continue;
                if (lamp is not null)
                {
                    var counts = lamp.Append(body.Model, output);
                    white += counts.White;
                    red += counts.Red;
                }
                if (!derailed && headlightTexture is not null)
                    white += BuildPreparedHeadlight98(sim, car, vehicle, body.Model, headlightTexture, environmentFactor, output);
            }
        }
        return (white, red);
    }

    private int BuildPreparedHeadlight98(TrainSim sim, TrainVehicle car, TrainzLab.Assets.PreparedLocalVehicle98 vehicle,
        Matrix4 body, string texture, float environment, List<SignalLampDraw> output)
    {
        if (!car.HeadlightPower || car.SourceGeometry is not { } geometry ||
            !PreparedElectricLamps98.TryHeadlightBody98(vehicle, out var source)) return 0;
        var authored = vehicle.AuthoredElectricHeadlights98;
        bool forward = sim.DirectDriverDirectionRelative83(car);
        int end = NativeLighting.ActiveEnd(true, authored?.RequiresFuel ?? true, sim.EngineControls(car).Fuel,
            (byte)(forward ? 0 : 1), geometry.Motion.Front is not null, geometry.Motion.Rear is not null);
        if (end == 0) return 0;
        var states = _electricHeadlampOwners98.GetValue(car, _ => Enumerable.Range(0, authored?.Emitters.Length ?? 2)
            .Select(_ => new NativeCoronaState()).ToArray());
        string endName = end == 1 ? "a.limfront" : "a.limback";
        var limit = source.Attachments.FirstOrDefault(point => point.Name == endName);
        Vector3 Basis(Vector3 value) => new(value.X, value.Z, -value.Y);
        Vector3 facing = Vector3.Normalize(Vector3.TransformNormal(end == 1 ? Vector3.UnitZ : -Vector3.UnitZ, body));
        Vector3? beamOrigin = limit is null ? null : Vector3.TransformPosition(Basis(limit.Position), body);
        int count = 0;
        for (int i = 0; i < states.Length; i++)
        {
            var light = authored is null ? PreparedElectricLamps98.NativeHeadlight(vehicle, i) : authored.Emitters[i];
            if (light is null) continue;
            float direction = authored is null ? light.Position.Z : Vector3.Normalize(light.Position).Z;
            float threshold = authored is null ? 0 : .2f;
            int emitterEnd = direction > threshold ? 1 : direction < -threshold || authored is null ? 2 : 0;
            if (emitterEnd != end) continue;
            float alpha = NativeLighting.TargetAlpha(environment, car.Highbeam, false, false, i, 0, 1,
                authored?.LowBeam[i] ?? 2, authored?.HighBeam[i] ?? 1);
            output.Add(new(Vector3.TransformPosition(light.Position, body), authored?.Color ?? Vector3.One, alpha * .2f,
                Vector3.Normalize(Vector3.TransformNormal(light.Facing, body)), texture, Headlight: true, Intensity: alpha,
                Corona: states[i], SurfaceId: car.SourceKey, SurfacePosition: beamOrigin, SurfaceFacing: facing,
                SurfacePower: environment > .1f && beamOrigin is not null ? car.Highbeam ? 1f : .25f : 0,
                SurfaceRangeScale: car.Highbeam ? 1f : .25f, SurfaceConeScale: car.Highbeam ? 1f : .5f));
            count++;
        }
        return count;
    }
}
