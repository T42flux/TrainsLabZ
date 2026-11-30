using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public readonly record struct NativeSmokeInputs(float Velocity, float Load, bool InTunnel, float Cycle, float CycleSpeed);

public sealed partial class EngineSmokeSystem
{
    private readonly record struct SmokeKey(int Index, float Blend)
    {
        public float Sample(float[] values)
        {
            float first = values[Math.Min(Index, values.Length - 1)];
            if (Blend == 0) return first;
            float next = values[Math.Min(Index + 1, values.Length - 1)];
            return Blend * next + (1f - Blend) * first;
        }
    }

    private static bool TrySelectSmokeKey(EngineSmokeCatalog.Emitter emitter, float input,
        bool interpolate, bool limitedWindow, out SmokeKey key)
    {
        for (int index = emitter.Starts.Length - 1; index >= 0; index--)
        {
            float start = emitter.Starts[index];
            if (input < start) continue;
            if (limitedWindow && emitter.Period >= 0 && input >= start + emitter.Period) break;
            float blend = interpolate && index + 1 < emitter.Starts.Length
                ? (input - start) / (emitter.Starts[index + 1] - start) : 0f;
            key = new(index, blend);
            return true;
        }
        key = default;
        return false;
    }

    private int SourceEmission(EngineSmokeActor actor, EngineSmokeCatalog.Emitter emitter, Owner owner,
        float dt, out SmokeKey key, out float sequence)
    {
        var input = actor.NativeInputs;
        bool legacy = emitter.Kind == "legacy-adapter";
        bool animated = emitter.Mode == "anim";
        bool timed = emitter.Mode == "time";
        bool liveCycle = input is { } phase && float.IsFinite(phase.Cycle) && float.IsFinite(phase.CycleSpeed);
        float speed = MathF.Abs(input?.Velocity ?? actor.SpeedMps);
        sequence = timed ? (float)owner.Age : speed;
        key = default;
        if (input is { InTunnel: true } || dt == 0f) return 0;

        if (animated && !liveCycle)
            return DistanceEmission(actor, emitter, owner, out sequence);

        if (legacy && !input.HasValue)
        {
            // Keep the existing path for scene actors that have no native vehicle owner.
            float demand = Math.Clamp(actor.Demand, 0f, 1f);
            if (demand > 0f)
                owner.Credit += EngineSmokeCatalog.Sample(emitter.Starts, emitter.Rate, speed) * (.5f + .5f * demand) * dt;
            return TakeCompatibilityCredit(owner);
        }

        if (animated) sequence = Math.Clamp(input!.Value.Cycle, 0f, 1f);
        if (!animated && !timed && emitter.Mode != "speed") return 0;
        if (!TrySelectSmokeKey(emitter, sequence, !timed && !animated, timed || animated, out key))
        {
            owner.NativeCredit = 0f;
            return 0;
        }

        // The embedded diesel specification stores .2/.1 directly. The named
        // load channel multiplies those keys in 0x275d28.
        float rate = legacy
            ? key.Index == 0 ? key.Blend * .1f + (1f - key.Blend) * .2f : .1f
            : key.Sample(emitter.Rate);
        if (animated)
        {
            float duration = emitter.Period > 0 ? emitter.Period
                : key.Index + 1 < emitter.Starts.Length ? emitter.Starts[key.Index + 1] - emitter.Starts[key.Index] : 1f;
            rate /= duration;
        }
        float multiplier = legacy ? input!.Value.Load : animated ? input!.Value.CycleSpeed : 1f;
        return NativeParticleCount98(ref owner.NativeCredit, dt, rate, multiplier, Range(.8f, 1.2f),
            legacy ? 1f : emitter.MinRate, legacy ? 10f : emitter.MaxRate);
    }

    internal static int NativeParticleCount98(ref float credit, float dt, float rate,
        float multiplier, float variation, float minimum, float maximum)
    {
        float bounded = MathF.Min(multiplier * rate * variation, maximum);
        if (!(bounded > minimum))
        {
            credit = 0f;
            return 0;
        }
        credit += dt * bounded;
        int count = (int)MathF.Min(128f, MathF.Floor(credit));
        credit -= count;
        return count;
    }

    private static int TakeCompatibilityCredit(Owner owner)
    {
        int count = (int)Math.Min(128, Math.Floor(owner.Credit));
        owner.Credit -= count;
        return count;
    }

    private static int DistanceEmission(EngineSmokeActor actor, EngineSmokeCatalog.Emitter emitter,
        Owner owner, out float sequence)
    {
        sequence = 0f;
        if (emitter.AnimationDistance <= 0) return 0;
        double cycles = actor.DistanceMetres / emitter.AnimationDistance;
        if (!owner.Seeded) { owner.PreviousCycles = cycles; owner.Seeded = true; }
        owner.Credit += AnimationCredits(emitter.Starts, emitter.Rate, emitter.Period, owner.PreviousCycles, cycles);
        owner.PreviousCycles = cycles;
        sequence = (float)(cycles - Math.Floor(cycles));
        return TakeCompatibilityCredit(owner);
    }

    // FXSteamEmitter 0x271f10. Wind moves the particle directly and also contributes to acceleration.
    internal static (Vector3 Position, Vector3 Velocity) ParticlePose98(Vector3 position, Vector3 velocity,
        Vector3 acceleration, float dt, float gain, Vector3 wind)
    {
        Vector3 windStep = wind * (dt * gain);
        Vector3 combined = acceleration + windStep;
        Vector3 displacement = (velocity + (combined * .5f) * dt) * dt + windStep;
        return (position + displacement, velocity + combined * dt);
    }

    private float Range(float minimum, float maximum) => minimum + (maximum - minimum) * Unit();

    private void SpawnParticles(EngineSmokeActor actor, EngineSmokeCatalog.Emitter emitter,
        Vector3 origin, Vector3 motion, int count, float dt, SmokeKey key, float sequence)
    {
        if (count == 0 || _particles.Count == MaximumParticles) return;
        bool legacy = emitter.Kind == "legacy-adapter";
        bool compatibility = legacy ? actor.NativeInputs is null : emitter.Mode == "anim" &&
            (actor.NativeInputs is not { } phase || !float.IsFinite(phase.Cycle) || !float.IsFinite(phase.CycleSpeed));
        float Sample(float[] values) => compatibility ? EngineSmokeCatalog.Sample(emitter.Starts, values, sequence) : key.Sample(values);

        Vector3 direction = Vector3.Normalize(Vector3.TransformVector(emitter.Direction, actor.Body));
        // The native cone perturbs two transverse coordinates before the direction is normalized.
        Vector3 reference = MathF.Abs(emitter.Direction.Y) < .99f ? Vector3.UnitY : Vector3.UnitZ;
        Vector3 side = Vector3.Normalize(Vector3.Cross(emitter.Direction, reference));
        Vector3 lateral = Vector3.Normalize(Vector3.TransformVector(side, actor.Body));
        Vector3 vertical = Vector3.Cross(lateral, direction);
        Vector3 cone = legacy ? new(emitter.Spread, emitter.Spread, 1f) : emitter.ConeSize ?? new Vector3(.2f, .2f, 1f);
        float lifetime = Sample(emitter.Life), velocity = Sample(emitter.Velocity);
        float minimum = Sample(emitter.MinSize), maximum = Sample(emitter.MaxSize);
        float step = dt / count;
        Vector3 position = origin;
        for (int i = 0; i < count && _particles.Count < MaximumParticles; i++)
        {
            float variation = Range(.9f, 1.1f);
            float scale = Range(.9f, 1.1f);
            Vector3 aim = direction * cone.Z
                + lateral * Range(-cone.X, cone.X) + vertical * Range(-cone.Y, cone.Y);
            Vector3 puffVelocity = aim.LengthSquared > 0f ? Vector3.Normalize(aim) * (velocity * variation) : Vector3.Zero;
            position += puffVelocity * step;
            _particles.Add(new()
            {
                Position = position, Velocity = puffVelocity + motion * emitter.InheritVelocity,
                Acceleration = emitter.Acceleration, Color = emitter.Color,
                EndColor = emitter.EndColor ?? new Vector4(emitter.Color.Xyz, 0f),
                Life = MathF.Max(.0001f, lifetime * (2f - variation)),
                Minimum = minimum * scale, Maximum = maximum * (2f - variation),
                Rotation = Range(0f, 6.28f), Spin = Range(-1f, 1f), SteamTexture = !legacy, WindGain = emitter.WindGain,
            });
            Emitted++;
        }
    }
}
