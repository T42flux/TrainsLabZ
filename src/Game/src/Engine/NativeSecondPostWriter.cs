namespace TrainzLab.Engine;

/// <summary>The decoded first slice of SecondPost (native 0x54225c).
///
/// Steps implemented exactly as decoded (and corrected by the executed inputs decode):
///  4. acquire the specification frame's use token (+0x38);
///  5. total mass = (float)spec[+0x2d0] (the FLOAT tare mass) + product/cargo mass
///     (the member+0x390 GSOProductQueue query), as a float addition, then add the physics
///     virtual +0x24 offset as a double;
///  6. release the token, then stamp spec[+0x34] from the global frame counter (dec BEFORE
///     stamp, verified at 0x5422f4/0x5422f8);
///  7. the +0x408 mass-rebase writer (holder 0x89a588: guards, store, momentum rescale);
///  8. when member+0xb5f is zero, call the member speed-sound helper (native 0x5299e8).
///
/// The manager-mode block (step 9 onward) and later branches are separate owners, not part
/// of this slice.</summary>
public static class NativeSecondPostWriter
{
    /// <summary>Run steps 4-8. Returns the computed total mass and whether the writer
    /// changed it.</summary>
    public static double Apply(NativeSpecificationFrame specification,
        NativeMemberProductMass productMass, double physicsMassOffset,
        NativeMemberPostTime holder, NativeVehicleSoundGate soundGate,
        NativeMemberSpeedSound speedSound, Func<uint> frameStamp,
        float publishedSpeed, bool audioAdmitted, bool derailed, out bool wrote)
    {
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentNullException.ThrowIfNull(productMass);
        ArgumentNullException.ThrowIfNull(holder);
        ArgumentNullException.ThrowIfNull(soundGate);
        ArgumentNullException.ThrowIfNull(speedSound);
        ArgumentNullException.ThrowIfNull(frameStamp);
        specification.UseToken.Acquire();
        double totalMass;
        try
        {
            float addition = specification.Value2d0 + (float)productMass.Read();
            totalMass = (double)addition + physicsMassOffset;
        }
        finally
        {
            specification.UseToken.Release();
        }
        specification.Word34 = frameStamp();
        wrote = holder.SetMass(totalMass);
        if (!soundGate.SuppressesHelper)
            speedSound.Update(publishedSpeed, audioAdmitted, derailed);
        return totalMass;
    }
}
