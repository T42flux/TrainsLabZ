using System.Globalization;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

// Authored TFX data decoded at packaging. Native tables are in Trainz XYZ
// until they pass through the published mesh attachment frame.
internal sealed class EngineFileSmoke98
{
    internal const string Descriptor = "tender-smoke98.json";

    internal readonly record struct EmitterSettings(float Rate, Vector3 PositionScatter, Vector3 VelocityScatter,
        float LiftScatter, float Life, float LifeScatter, Vector2 SizeRange, float SizeScatter,
        float SpinRange, float Gravity, float Wind);

    internal string Kuid { get; }
    internal string Emitter { get; }
    internal string Attachment { get; }
    internal string File { get; }
    internal string ConfigSha256 { get; }
    internal Vector3 Offset { get; }
    internal Quaternion Rotation { get; }
    internal float InheritVelocity { get; }
    internal Vector2 VerticalSpeed { get; }
    internal EmitterSettings Settings { get; }
    private readonly float _sizeAgeScale;
    private readonly Vector3 _drag;
    private readonly Curve _size;
    private readonly Curve _color;

    internal static EngineFileSmoke98? Read(string folder)
    {
        string path = Path.Combine(folder, Descriptor);
        if (!System.IO.File.Exists(path)) return null;
        using var document = JsonDocument.Parse(System.IO.File.ReadAllBytes(path));
        return new EngineFileSmoke98(document.RootElement);
    }

    private EngineFileSmoke98(JsonElement source)
    {
        if (Name(source, "schema") != "trainzlab-tender-smoke/1" || Name(source, "sprite") != "-1:6329")
            throw new InvalidDataException("Unknown file-backed steam descriptor or sprite.");
        string revisioned = Name(source, "kuid");
        int revision = revisioned.LastIndexOf(':');
        if (revision <= revisioned.IndexOf(':')) throw new InvalidDataException("File smoke requires a source asset revision.");
        Kuid = revisioned[..revision];
        Emitter = Name(source, "emitter");
        Attachment = Name(source, "attachment");
        File = Name(source, "file");
        ConfigSha256 = Name(source, "configSha256");
        Offset = ReadVector(source.GetProperty("originWords"), 3).Xyz;
        var rotation = ReadVector(source.GetProperty("rotationWords"), 4);
        Rotation = new Quaternion(rotation.X, rotation.Y, rotation.Z, rotation.W);
        InheritVelocity = Word(source.GetProperty("inheritVelocityWord"));
        _sizeAgeScale = Word(source.GetProperty("ageScaleWord"));
        var drag = ReadVector(source.GetProperty("dragWords"), 3);
        _drag = new(drag.X, drag.Z, drag.Y);
        VerticalSpeed = ReadVector(source.GetProperty("velocityClampWords"), 2).Xy;

        var curves = source.GetProperty("curves");
        Curve Table(string offset, int width) => new(curves.GetProperty(offset), width);
        Vector4 AtZero(string offset, int width) => Table(offset, width).At(0f);
        // The stock tender binds a sink-only custom channel. Its native phase
        // stays zero and the independent emission multiplier stays one.
        Settings = new(AtZero("0x54", 1).X, AtZero("0x4c", 3).Xyz, AtZero("0x60", 3).Xyz,
            AtZero("0x68", 1).X, AtZero("0x78", 1).X, AtZero("0x80", 1).X,
            AtZero("0x88", 2).Xy, AtZero("0x90", 1).X, AtZero("0xa8", 1).X,
            AtZero("0xb0", 1).X, AtZero("0xc0", 1).X);
        _size = Table("0x98", 1);
        _color = Table("0xa0", 4);
        if (Settings.Rate < 0f || Settings.Life <= Settings.LifeScatter || VerticalSpeed.X > VerticalSpeed.Y)
            throw new InvalidDataException("Invalid file-backed steam rate, life or vertical speed range.");
    }

    internal float Size(float age, float baseline, float amplitude)
    {
        // 0x25a854 clamps age-scale to 1 before using its fractional part.
        float phase = MathF.Min(age * _sizeAgeScale, 1f);
        return baseline + _size.At(phase - (int)phase).X * amplitude;
    }

    internal Vector4 Color(float normalizedAge)
        => _color.At(normalizedAge - (int)normalizedAge);

    // Original 0x25a854 uses (1 - .01 * drag)^elapsed per axis.
    internal Vector3 Damping(float elapsed) => new(MathF.Pow(1f + _drag.X * -.01f, elapsed),
        MathF.Pow(1f + _drag.Y * -.01f, elapsed), MathF.Pow(1f + _drag.Z * -.01f, elapsed));

    private static string Name(JsonElement source, string key)
        => source.GetProperty(key).GetString() ?? throw new InvalidDataException("Missing file smoke value: " + key);

    private static float Word(JsonElement value)
    {
        string? word = value.GetString();
        if (word?.Length != 8 || !uint.TryParse(word, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint bits))
            throw new InvalidDataException("Invalid file smoke binary32 word.");
        float result = BitConverter.UInt32BitsToSingle(bits);
        return float.IsFinite(result) ? result : throw new InvalidDataException("Non-finite file smoke word.");
    }

    private static Vector4 ReadVector(JsonElement value, int width, int start = 0)
    {
        if (value.GetArrayLength() != width + start) throw new InvalidDataException("Wrong file smoke row width.");
        var vector = Vector4.Zero;
        for (int i = 0; i < width; i++) vector[i] = Word(value[i + start]);
        return vector;
    }

    private sealed class Curve
    {
        private readonly float[] _times;
        private readonly Vector4[] _values;

        internal Curve(JsonElement rows, int width)
        {
            int count = rows.GetArrayLength();
            _times = new float[count];
            _values = new Vector4[count];
            for (int i = 0; i < count; i++)
            {
                _times[i] = Word(rows[i][0]);
                _values[i] = ReadVector(rows[i], width, 1);
                if (i > 0 && _times[i] <= _times[i - 1]) throw new InvalidDataException("Unordered file smoke keys.");
            }
            if (count < 2 || _times[0] != 0f || _times[^1] != 1f) throw new InvalidDataException("Incomplete file smoke curve.");
        }

        internal Vector4 At(float phase)
        {
            if (phase <= 0f) return _values[0];
            for (int i = 1; i < _times.Length; i++)
            {
                if (phase > _times[i]) continue;
                float blend = (phase - _times[i - 1]) / (_times[i] - _times[i - 1]);
                return _values[i - 1] + blend * (_values[i] - _values[i - 1]);
            }
            return _values[^1];
        }
    }
}

public sealed partial class EngineSmokeSystem
{
    private NativeOriginalRandom? _fileSmokeRandom98;

    private void EmitFileSmoke98(EngineSmokeActor actor, EngineSmokeCatalog.Emitter emitter,
        EngineFileSmoke98 file, Owner owner, float elapsed)
    {
        if (elapsed == 0f) return;
        var attachment = emitter.FileAttachment98;
        var basis = new Matrix3(Vector3.TransformVector(attachment.Row0, actor.Body),
            Vector3.TransformVector(attachment.Row1, actor.Body), Vector3.TransformVector(attachment.Row2, actor.Body));
        Vector3 origin = Vector3.TransformPosition(emitter.Offset, actor.Body) + TransformFileVector98(file.Offset, basis);
        Vector3 motion = owner.PreviousOrigin is { } previous ? (origin - previous) / elapsed : Vector3.Zero;
        owner.PreviousOrigin = origin;
        if (actor.NativeInputs is { InTunnel: true }) return;

        float credit = owner.NativeCredit + elapsed * file.Settings.Rate;
        float whole = MathF.Floor(credit);
        owner.NativeCredit = float.IsFinite(credit) ? credit - whole : 0f;
        int births = (int)MathF.Min(whole, MaximumParticles);
        if (births == 0) return;
        long before = Emitted;
        SpawnFileSmoke98(file, origin, basis, motion, elapsed, births);
        owner.Emitted += Emitted - before;
    }

    private static Vector3 TransformFileVector98(Vector3 value, Matrix3 frame)
        => frame.Row0 * value.X + frame.Row1 * value.Y + frame.Row2 * value.Z;

    // Original TFX allocation at 0x259fd4. The extra visual emitter owns a
    // private R250 stream so enabling it cannot alter existing smoke or gameplay.
    private void SpawnFileSmoke98(EngineFileSmoke98 file, Vector3 origin, Matrix3 frame,
        Vector3 motion, float elapsed, int births)
    {
        if (_particles.Count == MaximumParticles) return;
        var stock = file.Settings;
        var random = _fileSmokeRandom98 ??= new NativeOriginalRandom(0x63e9b741);
        float interval = elapsed / births;
        Vector3 position = origin - motion * elapsed;
        Vector3 step = motion * interval;
        Vector3 inherited = motion * file.InheritVelocity;
        float age = 0f;
        for (int i = 0; i < births && _particles.Count < MaximumParticles; i++)
        {
            bool mirrored = random.Range(0, 2) != 0;
            float life = stock.Life + random.Range(-stock.LifeScatter, stock.LifeScatter);
            var scatter = stock.PositionScatter;
            Vector3 positionOffset = new(random.Range(-scatter.X, scatter.X),
                random.Range(-scatter.Y, scatter.Y), random.Range(-scatter.Z, scatter.Z));
            var range = stock.VelocityScatter;
            Vector3 velocity = new(random.Range(-range.X, range.X), range.Y + random.Range(-stock.LiftScatter, stock.LiftScatter),
                random.Range(-range.Z, range.Z));
            velocity = TransformFileVector98(Vector3.Transform(velocity, file.Rotation), frame) + inherited;
            float rotation = stock.SpinRange == 0f ? 0f : random.Range(0f, 6.28f);
            float spin = stock.SpinRange == 0f ? 0f : random.Range(-stock.SpinRange, stock.SpinRange);
            float baseline = stock.SizeRange.X + (stock.SizeScatter == 0f ? 0f : random.Range(-stock.SizeScatter, stock.SizeScatter));
            float amplitude = stock.SizeRange.Y - stock.SizeRange.X;
            _particles.Add(new Particle
            {
                Position = position + new Vector3(positionOffset.X, positionOffset.Z, -positionOffset.Y), Velocity = velocity,
                Color = file.Color(0f), Age = age, Life = life, Rotation = rotation, Spin = spin,
                Minimum = baseline, Maximum = amplitude, FileSize98 = file.Size(0f, baseline, amplitude),
                WindGain = stock.Wind, SteamTexture = true, FileSmoke98 = file, MirrorV98 = mirrored,
            });
            position += step;
            age += interval;
            Emitted++;
        }
    }

    private static void AdvanceFileSmoke98(Particle particle, EngineFileSmoke98 file,
        float elapsed, Vector3 wind, Vector3 damping)
    {
        Vector3 drift = wind * (elapsed * particle.WindGain);
        Vector3 velocity = particle.Velocity;
        Vector3 position = particle.Position;
        // 0x25a854 applies wind after planar motion and before vertical motion.
        float height = drift.Y + position.Y + velocity.Y * elapsed;
        position += velocity * elapsed;
        position += drift;
        position.Y = height;
        velocity.Y -= file.Settings.Gravity * elapsed;
        velocity *= damping;
        velocity.Y = Math.Clamp(velocity.Y, file.VerticalSpeed.X, file.VerticalSpeed.Y);

        particle.Position = position;
        particle.Velocity = velocity;
        particle.Rotation += elapsed * particle.Spin;
        particle.FileSize98 = file.Size(particle.Age, particle.Minimum, particle.Maximum);
        particle.Color = file.Color(particle.Age / particle.Life);
    }
}
