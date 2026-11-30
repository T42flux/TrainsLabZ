namespace TrainzLab.Engine;

/// <summary>member +0x408: the post-time holder SecondPost writes through.
///
/// CORRECTION (from the executed inputs decode): the writer (native 0x89a588) is a MASS
/// REBASE used by SecondPost's step 7 - if the new total mass equals the stored mass it
/// returns; a nonpositive mass returns; otherwise it stores the mass and rescales the
/// physics owner's momentum by newMass/oldMass, preserving velocity. The holder also carries
/// the member's connected-mode holder (the same +0x408 object the membership lifecycle
/// publishes modes through).</summary>
public sealed class NativeMemberPostTime
{
    public required NativeConnectedModeHolder Mode { get; init; }
    public required NativeMemberMotionSample Physics { get; init; }

    /// <summary>holder[+0x10]: the stored total mass.</summary>
    public double MassKg { get; private set; }

    /// <summary>Seed the stored mass without a rebase.</summary>
    public void SeedMass(double totalMassKg)
    {
        if (!double.IsFinite(totalMassKg) || totalMassKg < 0)
            throw new ArgumentOutOfRangeException(nameof(totalMassKg));
        MassKg=totalMassKg;
    }

    /// <summary>The decoded mass-rebase writer. Returns true when the mass changed.</summary>
    public bool SetMass(double totalMassKg)
    {
        if (!double.IsFinite(totalMassKg))
            throw new ArgumentOutOfRangeException(nameof(totalMassKg),
                "The mass must be finite.");
        if (totalMassKg==MassKg) return false;
        if (!(totalMassKg>0)) return false;
        MassKg=totalMassKg;
        Physics.RebaseMass(totalMassKg);
        return true;
    }
}
