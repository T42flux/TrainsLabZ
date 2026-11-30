namespace TrainzLab.Engine;

/// <summary>One car's physics/window owner at vehicle +0x410.
///
/// CORRECTION (from the executed inputs decode, native 0x54225c writer 0x89a588): the pair
/// is **momentum and mass**, not value/time. The writer is a MASS REBASE: it stores the new
/// total mass at +0x20 and scales momentum (+0x10) by newMass/oldMass, which preserves
/// velocity. The captured values settle it: +0x20 holds 11,000..116,000 kg (the total mass =
/// specification tare mass + product/cargo mass), and the specification frame's +0x2d0 is a
/// FLOAT tare mass (11,000..116,000 kg). The earlier value/time reading (and its distance
/// units) is superseded.</summary>
public sealed class NativeMemberMotionSample
{
    private NativeMotionVehicle? motionOwner;
    private NativeDccMomentum? forceOwner;
    private double momentum,mass;
    /// <summary>Production aliases the actual physical owners. Standalone
    /// component fixtures retain ordinary local stores.</summary>
    public void BindPhysics(NativeMotionVehicle motion,NativeDccMomentum force)
    {
        if(motionOwner is not null||forceOwner is not null)throw new InvalidOperationException("Retain the existing physics mass owner.");
        motionOwner=motion;forceOwner=force;
    }
    /// <summary>vehicle +0x410[+0x10]: momentum in kg*m/s.</summary>
    public double MomentumKgMps
    {
        get=>forceOwner?.Momentum??momentum;
        private set{momentum=value;if(forceOwner is {} force)force.Momentum=value;if(motionOwner is {} motion)motion.MomentumKgMps=value;}
    }

    /// <summary>vehicle +0x410[+0x20]: total mass in kg.</summary>
    public double MassKg {get=>motionOwner?.MassKg??mass;private set{mass=value;if(motionOwner is {} motion)motion.MassKg=value;}}

    /// <summary>The decoded derivation: momentum (kg*m/s) / mass (kg) = metres per second.</summary>
    public double SpeedMetresPerSecond()
    {
        if (!(MassKg > 0))
            throw new InvalidOperationException(
                "A physics window with no mass cannot produce the published speed.");
        return MomentumKgMps / MassKg;
    }

    /// <summary>Publish the current momentum and total mass from the physics owner.</summary>
    public void Publish(double momentumKgMps, double massKg)
    {
        if (!double.IsFinite(momentumKgMps))
            throw new ArgumentOutOfRangeException(nameof(momentumKgMps),
                "The physics window only accepts finite momentum.");
        if (!double.IsFinite(massKg) || massKg < 0)
            throw new ArgumentOutOfRangeException(nameof(massKg),
                "The physics window only accepts a finite nonnegative mass.");
        MomentumKgMps=momentumKgMps;
        MassKg=massKg;
    }

    /// <summary>The decoded mass-rebase writer (native 0x89a588): equality returns; a
    /// nonpositive mass returns; otherwise store the new mass and scale momentum by
    /// newMass/oldMass (preserving velocity).</summary>
    public bool RebaseMass(double totalMassKg)
    {
        if (!double.IsFinite(totalMassKg))
            throw new ArgumentOutOfRangeException(nameof(totalMassKg),
                "The mass must be finite.");
        if (totalMassKg==MassKg) return false;
        if (!(totalMassKg>0)) return false;
        double previous=MassKg;
        MassKg=totalMassKg;
        if (previous>0) MomentumKgMps*=totalMassKg/previous;
        return true;
    }

    /// <summary>Seed the total mass without a rebase (the specification tare mass at
    /// install; cargo mass enters through the product-queue query).</summary>
    public void SeedMass(double totalMassKg)
    {
        if (!double.IsFinite(totalMassKg) || totalMassKg < 0)
            throw new ArgumentOutOfRangeException(nameof(totalMassKg),
                "The seeded mass must be finite and nonnegative.");
        MassKg=totalMassKg;
    }
}
