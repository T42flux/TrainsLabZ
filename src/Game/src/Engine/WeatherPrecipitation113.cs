using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public readonly record struct WeatherAudioEvent113(long Serial, double BirthSeconds,
    string SourceKey, Vector3 Position);
public enum WeatherParticleKind113 { Rain, FarSnow, CloseSnow, LightningCloud }
public readonly record struct WeatherParticleDraw113(Vector3 Position, Vector2 Size,
    Vector4 Color, float Angle, WeatherParticleKind113 Kind);
public sealed class WeatherLightningBolt113(Vector3[] points, double birthSeconds,
    float duration, double nextArcChange, int sourceWorldFlag)
{
    public Vector3[] Points { get; set; } = points;
    public double BirthSeconds { get; } = birthSeconds;
    public float Duration { get; } = duration;
    public double ExpirySeconds { get; } = birthSeconds + duration;
    public double NextArcChange { get; set; } = nextArcChange;
    public float Alpha113 { get; set; } = -1;
    public int SourceWorldFlag113 { get; } = sourceWorldFlag;
    public float Alpha(double clock) => MathF.Max(0, Alpha113);
}

/// <summary>Original weather grid/particle contracts with a private visual RNG.
/// Rain/snow settings and simulation time are supplied by the existing world;
/// rendering never advances its physics, weather variation or shared RNG.
/// Source contracts/actual ARM births: artifacts/night-weather113-20261030/weather-source.</summary>
public sealed class WeatherPrecipitation113
{
    private sealed class Particle
    {
        public Vector3 Position, Velocity;
        public Vector4 Color;
        public Vector2 Size;
        public float Age, Life, Angle;
    }
    private sealed class Patch
    {
        public Vector3 Origin;
        public readonly List<Particle> Particles = new(128);
        public float ResidualSeconds;
    }
    private sealed record Profile(WeatherParticleKind113 Kind, float Extent, float Spacing,
        float Life, Vector2 Size, float Alpha, float TotalRate);
    private static readonly Profile[] Profiles =
    [
        new(WeatherParticleKind113.Rain, 20, 40, 2, new(1, 8), .2f, 1500),
        new(WeatherParticleKind113.FarSnow, 80, 160, 14, new(4), .8f, 750),
        new(WeatherParticleKind113.CloseSnow, 20, 40, 14, new(.5f), .5f, 350),
    ];
    private readonly Patch[][] _patches = Profiles.Select(_ => Enumerable.Range(0, 25).Select(_ => new Patch()).ToArray()).ToArray();
    private readonly List<WeatherParticleDraw113> _draw = new(20000);
    private readonly List<WeatherAudioEvent113> _sounds = [];
    private readonly List<Particle> _clouds = [];
    private readonly List<WeatherLightningBolt113> _bolts = [];
    private float _cloudResidualSeconds;
    private long _eventSerial;
    private Vector3 _camera;
    private uint _random = 0x11357a9d;
    private double _previousClock;
    private bool _initialized;
    public long Epoch113 { get; private set; }
    public long Emitted { get; private set; }
    public long Retired { get; private set; }
    public IReadOnlyList<WeatherParticleDraw113> Particles => _draw;
    public IReadOnlyList<WeatherAudioEvent113> AudioEvents => _sounds;
    public IReadOnlyList<WeatherLightningBolt113> LightningBolts => _bolts;
    public Func<float, float, float?>? GroundHeight113 { get; set; }
    public long MissingLightningGround113 { get; private set; }
    public float Rain { get; private set; }
    public float Snow { get; private set; }
    public double ClockSeconds { get; private set; }
    public float CloudTextureOffsetV113 { get; private set; } = .5f;
    public static float RainFraction(float rain) => rain > .2f ? (rain - .2f) / .8f : 0;
    public static float SnowLuminance(float rain) => .3f + .8f * (rain < .7f ? 1f + rain / -.7f : 0);

    // Original256be8 retains TIME residual, not fractional particle credit.
    public static int BirthCount(float dt, float rate, ref float residualSeconds)
    {
        if (rate < BitConverter.UInt32BitsToSingle(0x3727c5ac)) return 0;
        float total = dt + residualSeconds;
        int count = (int)(total * rate);
        residualSeconds = total - count / rate;
        return count;
    }

    private float Range(float minimum, float maximum)
    {
        uint x = _random; x ^= x << 13; x ^= x >> 17; x ^= x << 5; _random = x;
        return minimum + (maximum - minimum) * (x / (float)uint.MaxValue);
    }

    public void Reset()
    {
        foreach (var system in _patches) foreach (var patch in system)
        { Retired += patch.Particles.Count; patch.Particles.Clear(); patch.ResidualSeconds = 0; }
        _draw.Clear(); _sounds.Clear(); _clouds.Clear(); _bolts.Clear(); _cloudResidualSeconds = 0;
        _initialized = false; CloudTextureOffsetV113 = .5f; Epoch113++;
    }

    public void Update(double clockSeconds, Vector3 camera, float rain, float snow)
    {
        if (!double.IsFinite(clockSeconds) || !float.IsFinite(rain) || !float.IsFinite(snow))
            throw new InvalidDataException("Invalid source weather frame.");
        if (_initialized && clockSeconds < _previousClock) Reset();
        _sounds.Clear(); _camera = camera;
        Rain = Math.Clamp(rain, 0, 1); Snow = Math.Clamp(snow, 0, 1); ClockSeconds = clockSeconds;
        UpdateOrigins(camera);
        if (!_initialized) { _previousClock = clockSeconds; _initialized = true; RebuildDraw(); return; }
        double remaining = clockSeconds - _previousClock;
        // Same fixed-world cadence as the ordinary simulator; high display FPS
        // cannot multiply births, integration or per-world-step snow updates.
        while (remaining > 1e-8)
        {
            float dt = (float)Math.Min(remaining, SimulationCadence.SecondsPerStep);
            double stepClock = clockSeconds - remaining + dt;
            Step(dt, stepClock); remaining -= dt;
        }
        _previousClock = clockSeconds; RebuildDraw();
    }

    private void UpdateOrigins(Vector3 camera)
    {
        for (int system = 0; system < Profiles.Length; system++)
        {
            var profile = Profiles[system];
            int cx = (int)MathF.Floor(camera.X / profile.Spacing), cz = (int)MathF.Floor(-camera.Z / profile.Spacing);
            for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++)
            {
                int cellX = cx + x, cellY = cz + y;
                int index = Mod(cellX, 5) + Mod(cellY, 5) * 5;
                _patches[system][index].Origin = new((cellX + .5f) * profile.Spacing,
                    camera.Y, -(cellY + .5f) * profile.Spacing);
            }
        }
        static int Mod(int value, int modulus) => (value % modulus + modulus) % modulus;
    }

    private void Step(float dt, double stepClock)
    {
        CloudTextureOffsetV113 += dt * .0065f;
        float snowLum = SnowLuminance(Rain);
        for (int system = 0; system < Profiles.Length; system++)
        {
            var profile = Profiles[system];
            float rate = profile.TotalRate / 25f * (profile.Kind == WeatherParticleKind113.Rain ? RainFraction(Rain) : Snow);
            foreach (var patch in _patches[system])
            {
                foreach (var particle in patch.Particles) particle.Position += particle.Velocity * dt;
                // Original lifecycle tests old age, retires, then increments.
                Retired += patch.Particles.RemoveAll(p => p.Age > p.Life);
                foreach (var particle in patch.Particles) particle.Age += dt;
                int births = BirthCount(dt, rate, ref patch.ResidualSeconds);
                for (int i = 0; i < births; i++)
                {
                    Vector3 sourcePosition = new(Range(-profile.Extent, profile.Extent),
                        Range(-profile.Extent, profile.Extent), Range(-10, 10) + 50);
                    float angle = profile.Kind == WeatherParticleKind113.Rain ? 0 : Range(-20, 20);
                    Vector3 sourceVelocity = profile.Kind == WeatherParticleKind113.Rain ? new(5, 3, -70) : new(0, 0, Range(-7, -4));
                    float lum = profile.Kind == WeatherParticleKind113.Rain ? 1 : snowLum;
                    patch.Particles.Add(new Particle { Position = Convert(sourcePosition), Velocity = Convert(sourceVelocity),
                        Size = profile.Size, Color = new(lum, lum, lum, profile.Alpha), Life = profile.Life, Angle = angle });
                    Emitted++;
                }
            }
        }
        StepStorm(dt, stepClock);
    }

    private int IntRange(int minimum, int maximum) => Math.Min(maximum - 1, (int)Range(minimum, maximum));

    private void StepStorm(float dt, double clock)
    {
        foreach (var bolt in _bolts)
        {
            bolt.Alpha113 = bolt.Alpha113 < 0 ? 1 : bolt.Alpha113 - dt * 5;
            if (clock < bolt.ExpirySeconds && bolt.NextArcChange < clock)
            {
                var points = new Vector3[129];
                Vector3 top = bolt.Points[0], ground = bolt.Points[128];
                points[0] = new(top.X, -top.Z, top.Y); points[128] = new(ground.X, -ground.Z, ground.Y);
                FillLightningArc113(points, 0, 128, Range);
                for (int i = 0; i < points.Length; i++) points[i] = Convert(points[i]);
                bolt.Points = points; bolt.Alpha113 = 1;
                bolt.NextArcChange = clock + Range(bolt.Duration - .09f, bolt.Duration);
            }
        }
        _bolts.RemoveAll(b => b.ExpirySeconds < clock && b.Alpha113 <= 0);
        foreach (var cloud in _clouds)
        {
            float fade = cloud.Age > cloud.Life * .75f ? MathF.Max(0, (cloud.Life - cloud.Age) / (cloud.Life * .25f)) : 1;
            cloud.Color.W = Range(0, .5f) * fade;
        }
        _clouds.RemoveAll(p => p.Age > p.Life);
        foreach (var cloud in _clouds) cloud.Age += dt;
        float fraction = RainFraction(Rain), rate = fraction < .7f ? 0 : fraction * 5;
        int births = BirthCount(dt, rate, ref _cloudResidualSeconds);
        for (int i = 0; i < births; i++)
        {
            float x, y;
            do { x = Range(-1000, 1000); y = Range(-1000, 1000); } while (x * x + y * y < 40000);
            Vector3 local = new(x, y, Range(20, 100));
            float size = Range(90, 200), life = Range(.15f, 1);
            var cloud = new Particle { Position = Convert(local), Size = new(size), Color = Vector4.One, Life = life };
            _clouds.Add(cloud);
            int variant = IntRange(0, 3), admit = IntRange(0, 100);
            Vector3 position = _camera + cloud.Position;
            if (admit >= 50 && admit <= 55)
            {
                string key = variant == 0 ? "close thunder.wav" : variant == 1 ? "middle thunder.wav" : "distant thunder.wav";
                _sounds.Add(new(++_eventSerial, clock, "sounds/thunder/" + key, position));
            }
            if (IntRange(0, 100) == 50)
            {
                float? ground = GroundHeight113?.Invoke(position.X, position.Z);
                if (ground is null) { MissingLightningGround113++; continue; }
                SpawnBolt(new(position.X, ground.Value, position.Z), clock, variant == 0 ? 1 : 0);
            }
        }
    }

    private void SpawnBolt(Vector3 ground, double clock, int sourceWorldFlag)
    {
        string key = "sounds/thunder/thunderbolt" + (IntRange(0, 3) + 1) + ".wav";
        _sounds.Add(new(++_eventSerial, clock, key, ground));
        float duration = Range(.1f, .3f);
        float fade = Range(duration - .09f, duration);
        var points = new Vector3[129];
        // Work in original source axes; midpoint jitter affects X/Y only.
        points[0] = new(ground.X + Range(-30, 30), -ground.Z + Range(-30, 30), ground.Y + 200);
        points[128] = new(ground.X, -ground.Z, ground.Y);
        FillLightningArc113(points, 0, 128, Range);
        for (int i = 0; i < points.Length; i++) points[i] = Convert(points[i]);
        // Preserve the original variant flag as evidence. Its separate World
        // service413160/c98 side effect is not replaced with a guessed action.
        _bolts.Add(new(points, clock, duration, clock + fade, sourceWorldFlag));
    }

    public static void FillLightningArc113(Vector3[] points, int first, int last, Func<float, float, float> range)
    {
        while (true)
        {
            int middle = (first + last) / 2;
            if (middle - first < 1) return;
            float jitter = (last - first) * .3f;
            points[middle] = new((points[first].X + points[last].X) * .5f + range(-jitter, jitter),
                (points[first].Y + points[last].Y) * .5f + range(-jitter, jitter),
                (points[first].Z + points[last].Z) * .5f);
            if (middle - first < 2) return;
            FillLightningArc113(points, first, middle, range);
            first = middle;
        }
    }

    private static Vector3 Convert(Vector3 source) => new(source.X, source.Z, -source.Y);
    private void RebuildDraw()
    {
        _draw.Clear();
        for (int system = 0; system < Profiles.Length; system++) foreach (var patch in _patches[system])
            foreach (var particle in patch.Particles)
                _draw.Add(new(patch.Origin + particle.Position, particle.Size, particle.Color, particle.Angle, Profiles[system].Kind));
        foreach (var cloud in _clouds)
            _draw.Add(new(_camera + cloud.Position, cloud.Size, cloud.Color, 0, WeatherParticleKind113.LightningCloud));
    }
}
