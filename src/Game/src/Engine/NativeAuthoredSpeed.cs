using System.Text.RegularExpressions;

namespace TrainzLab.Engine;

/// <summary>The authored restriction-speed producer, for the speedboard family.
///
/// The restriction writer (native 0x4b920c) sets the object's 0x2000 classification bit
/// and stores a positive control speed at +0x3a0. The captured original confirms that
/// contract on 46 real speedboards, whose stored values are authored limits in metres per
/// second - exactly 7, 15, 25, 50, 60, 70, 80 and 90 km/h (see
/// docs/handoffs/SIGNAL-POLICY-DECODED-20261017.md).
///
/// Where the value comes from was measured, not assumed: the map's 2Ost record carries no
/// speed in any tested encoding (f32/u16/u32 of km/h, m/s, mph and m/s*10 - zero of 46
/// hits), while the authored asset name states the limit:
/// <c>Sign_Speed_LHS_15k_QR</c>, <c>_25k_</c>, <c>_50k_</c>, <c>_60k_</c>, <c>_70k_</c>,
/// <c>_90k_</c>, and the combined signs <c>_50_25L_</c>, <c>_60_25L_</c>, <c>_60_25R_</c>,
/// <c>_80_25R_</c>. Comparing the stored value with the name-stated limit: 37 of 46 agree
/// exactly, and the seven disagreements are all placements of two assets
/// (46415:23225 and 46415:23240) whose stored values are 50/60/80 rather than the stated
/// 25/50 - recorded as an open decode, not invented over. The two remaining objects are
/// the track mark -1:6131, which carries a per-instance property instead of a name limit.
///
/// So this producer parses the authored asset name and refuses anything it cannot read:
/// no default speed, no kind-based guess.</summary>
public sealed class NativeAuthoredSpeed
{
    /// <summary>Every speedboard asset name starts with this prefix.</summary>
    public const string SpeedboardPrefix = "Sign_Speed_";

    // Combined signs carry the main limit and a secondary one, e.g. _50_25L_/_80_25R_.
    private static readonly Regex Combined = new(@"_(?<main>\d+)_\d+[LR]_", RegexOptions.CultureInvariant);
    private static readonly Regex Single = new(@"_(?<main>\d+)k_", RegexOptions.CultureInvariant);

    /// <summary>The limit in km/h stated by an authored asset name, or null when the name
    /// carries none (a track mark, an industry, ...).</summary>
    public static float? ParseLimitKmh(string? assetName)
    {
        if (string.IsNullOrEmpty(assetName) || !assetName.StartsWith(SpeedboardPrefix, StringComparison.Ordinal))
            return null;
        Match match = Combined.Match(assetName);
        if (!match.Success)
            match = Single.Match(assetName);
        return match.Success ? int.Parse(match.Groups["main"].Value, System.Globalization.CultureInfo.InvariantCulture) : null;
    }

    /// <summary>km/h to metres per second, the unit the original stores at +0x3a0.</summary>
    public static float KmhToMps(float kmh) => kmh / 3.6f;

    /// <summary>The control speed to store for a speedboard object. Refuses by name when the
    /// authored asset does not state a limit: a missing limit is not zero and not an
    /// arbitrary default.</summary>
    public static float ForAssetName(string assetName)
    {
        float? kmh = ParseLimitKmh(assetName);
        return kmh is null
            ? throw new NotSupportedException(
                "Asset '" + assetName + "' states no restriction speed; the captured value " +
                "for such objects comes from a per-instance property that is not decoded. " +
                "Returning a default would invent a limit.")
            : KmhToMps(kmh.Value);
    }
}
