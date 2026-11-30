using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public readonly record struct EngineSmokeActor(string Id,string Kuid,Matrix4 Body,float SpeedMps,float Demand,
    double DistanceMetres, bool Running = true, IReadOnlyDictionary<int,bool>? EffectOverrides = null,
    NativeSmokeInputs? NativeInputs = null);
public readonly record struct EngineSmokeParticle(Vector3 Position, float Size, Vector4 Color, float Rotation,
    bool SteamTexture = false)
{
    internal bool MirrorV98 { get; init; }
}

/// <summary>Bounded desktop particle adapter over source emitters. Its visual
/// RNG is private: rendering can never consume the native simulation RNG.</summary>
public sealed partial class EngineSmokeSystem
{
    public const int MaximumParticles=4096;
    private sealed class Particle
    {
        public Vector3 Position, Velocity, Acceleration;
        public Vector4 Color, EndColor;
        public float Age, Life, Minimum, Maximum, Rotation, Spin;
        public float WindGain;
        public bool SteamTexture;
        public EngineFileSmoke98? FileSmoke98;
        public float FileSize98;
        public bool MirrorV98;
    }
    private sealed class Owner
    {
        public double Credit, PreviousCycles, Age;
        public float NativeCredit;
        public bool Seeded;
        public Vector3? PreviousOrigin;
        public long Emitted;
    }
    private readonly EngineSmokeCatalog _catalog;
    // fix7: owners keyed by (actor id, emitter id) instead of a string built per emitter per frame.
    private readonly Dictionary<(string Actor,string Emitter),Owner> _owners=new();
    private readonly HashSet<(string Actor,string Emitter)> _live927=new();
    private readonly List<(string Actor,string Emitter)> _stale927=new();
    private readonly List<Particle> _particles=[];
    private readonly List<EngineSmokeParticle> _draw=[];
    private uint _random=0x63e9b741;
    public long Emitted {get;private set;}
    public long Retired {get;private set;}
    public int Count=>_particles.Count;
    public string TexturePath => _catalog.TexturePath;
    public string? SteamTexturePath => _catalog.SteamTexturePath;
    public IReadOnlyList<EngineSmokeParticle> Particles=>_draw;
    /// <summary>Observed emissions by a currently active actor's actual emitters.
    /// This is a readback counter; it never changes simulation or particle RNG.</summary>
    public long EmittedByActor83(string actor)=>_owners.Where(row=>string.Equals(row.Key.Actor,actor,StringComparison.Ordinal)).Sum(row=>row.Value.Emitted);
    public EngineSmokeSystem(EngineSmokeCatalog catalog)=>_catalog=catalog;
    private float Unit(){uint x=_random;x^=x<<13;x^=x>>17;x^=x<<5;_random=x;return x/(float)uint.MaxValue;}
    /// <summary>CCG PFX anim contract: rate is the particle count over the
    /// normalized active start/period, rather than particles per second.</summary>
    public static double AnimationCredits(float[] starts,float[] rates,float period,double from,double to)
    {
        double Cumulative(double cycle)
        {
            double whole=Math.Floor(cycle),phase=cycle-whole,total=0;
            for(int i=0;i<starts.Length;i++)
            {
                double duration=period<0?(i+1<starts.Length?starts[i+1]:1)-starts[i]:period;
                if(duration<=0)continue;
                double count=rates[Math.Min(i,rates.Length-1)];
                total+=count*(whole+Math.Clamp((phase-starts[i])/duration,0,1));
            }
            return total;
        }
        return Math.Abs(Cumulative(to)-Cumulative(from));
    }
    public void Clear(){Retired+=_particles.Count;_particles.Clear();_draw.Clear();_owners.Clear();}
    public void Advance(IReadOnlyList<EngineSmokeActor> actors,float dt,bool enabled=true,Vector3 wind=default)
    {
        if(!float.IsFinite(dt)||dt<0)throw new ArgumentOutOfRangeException(nameof(dt));
        if(!enabled){Clear();return;}
        // The caller supplies simulation elapsed time; pause therefore freezes
        // both emission and existing particles without a wall-clock workaround.
        if (dt > 0f)
        {
            // ANG1 0x2892cc drops particles whose previous age exceeds life.
            // Their last advancement is unobservable after removal.
            Retired += _particles.RemoveAll(static particle => particle.Age > particle.Life);
            Vector3 fileDamping = _catalog.FileSmoke98?.Damping(dt) ?? Vector3.One;
            foreach (var particle in _particles)
            {
                if (particle.FileSmoke98 is { } file)
                    AdvanceFileSmoke98(particle, file, dt, wind, fileDamping);
                else
                    (particle.Position, particle.Velocity) = ParticlePose98(particle.Position, particle.Velocity,
                    particle.Acceleration, dt, particle.WindGain, wind);
                particle.Age += dt;
            }
        }
        var live=_live927;live.Clear();
        foreach(var actor in actors)
        {
            if(!actor.Running||!_catalog.Vehicles.TryGetValue(actor.Kuid,out var emitters))continue;
            foreach(var emitter in emitters)
            {
                bool active=emitter.InitiallyEnabled;
                if(emitter.ScriptIndex>=0&&actor.EffectOverrides?.TryGetValue(emitter.ScriptIndex,out bool requested)==true)active=requested;
                if(!active)continue;
                var key=(actor.Id,emitter.Id);live.Add(key);
                if(!_owners.TryGetValue(key,out var owner))_owners.Add(key,owner=new());
                owner.Age += dt;
                if (emitter.FileSmoke98 is { } file)
                {
                    EmitFileSmoke98(actor, emitter, file, owner, dt);
                    continue;
                }
                int count = SourceEmission(actor, emitter, owner, dt, out var selection, out float sequence);
                if (count == 0 && emitter.InheritVelocity == 0f) continue;
                Vector3 origin = Vector3.TransformPosition(emitter.Offset, actor.Body);
                Vector3 motion = Vector3.Zero;
                if (emitter.InheritVelocity != 0f && dt > 0f)
                {
                    if (owner.PreviousOrigin is Vector3 previous) motion = (origin - previous) / dt;
                    owner.PreviousOrigin = origin;
                }
                long before = Emitted;
                SpawnParticles(actor, emitter, origin, motion, count, dt, selection, sequence);
                owner.Emitted += Emitted - before;
            }
        }
        _stale927.Clear();
        foreach(var key in _owners.Keys)if(!live.Contains(key))_stale927.Add(key);
        foreach(var key in _stale927)_owners.Remove(key);
        _draw.Clear();
        foreach(var particle in _particles)
        {
            if (particle.FileSmoke98 is not null)
            {
                // TFX stores half-extents. The shared instanced quad uses full width.
                _draw.Add(new(particle.Position, 2f * particle.FileSize98, particle.Color, particle.Rotation, true)
                    { MirrorV98 = particle.MirrorV98 });
                continue;
            }
            float t = particle.Age / particle.Life;
            Vector4 color = Vector4.Lerp(particle.Color, particle.EndColor, t);
            // The steam update at 0x271f10 clamps the updated alpha.
            color.W = Math.Clamp(color.W, 0f, 1f);
            _draw.Add(new(particle.Position, particle.Minimum + (particle.Maximum - particle.Minimum) * t,
                color, particle.Rotation + particle.Spin * particle.Age, particle.SteamTexture));
        }
    }
}
