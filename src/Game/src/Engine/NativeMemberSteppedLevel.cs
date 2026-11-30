namespace TrainzLab.Engine;

/// <summary>The per-member engine-sound stepped peak-hold embedded at member+0x43c:
/// setter native 0x51dc90, reader native 0x51de18 (0x188 / 0x158 bytes).
///
/// Shape (all verified by executed reads on the captured library): seven CLOSED bins and the
/// CURRENT (open) bin, each a (float sum, uint count) pair, a period (captured 5.0 on 81/81
/// cars) and the last step time. <see cref="Period"/> covers eight bins, so the step width is
/// Period/8 (0.625 s at 5.0) and the closed history spans 4.375 s.
///
/// The step boundary is STRICT: the setter shifts only when
/// <c>(now - LastTime) / Period * 8 &gt; 1.0</c>. At exactly one bin it keeps accumulating into
/// the current bin. The shift amount is the truncation of that quotient; above 8 it clears
/// every bin and resets <see cref="LastTime"/> to now. A backwards clock resets
/// <see cref="LastTime"/> but still accumulates the sample (executed on the capture: 0.5 then
/// 0.25 at 499 after 500 gives current 0.75, count 2, read 0.375). A NaN clock takes the same
/// accumulate-only branch and leaves <see cref="LastTime"/> unchanged (executed against the
/// capture: the sample accumulates, the bins do not shift).
///
/// The reader returns the MAXIMUM bin mean, not the current mean: the level rises with the
/// current bin immediately and decays only when the old bins are shifted out. An empty struct
/// returns -100000.0f, the native sentinel, not 0.
///
/// The arithmetic is binary32 in the original's exact order; this class keeps it that way
/// (float subtract, divide, multiply by 8; LastTime += Period * n * 0.125). The result is the
/// engine-sound parameter word at member+0x620 only: no force, brake, throttle or motion owner
/// reads it (only SecondPost's two Step-9 call pairs reference the helpers).</summary>
public sealed class NativeMemberSteppedLevel
{
    /// <summary>Closed bins in the structure (slots 0..6, slot 0 oldest).</summary>
    public const int ClosedBins = 7;
    /// <summary>Total (sum,count) slots: the seven closed bins plus the current/open bin.</summary>
    public const int Bins = 8;
    /// <summary>The current bin is slot 7 in this model (native +0x1c/+0x3c).</summary>
    public const int CurrentBin = 7;
    /// <summary>The captured period on every car.</summary>
    public const float DefaultPeriod = 5.0f;
    /// <summary>The native empty-struct sentinel the reader returns.</summary>
    public const float EmptyLevel = -100000.0f;
    /// <summary>1/8: the period covers eight bins.</summary>
    public const float BinFraction = 0.125f;

    private readonly float[] sums = new float[Bins];
    private readonly uint[] counts = new uint[Bins];

    /// <summary>+0x40: seconds covered by the eight bins (captured 5.0).</summary>
    public float Period { get; private set; } = DefaultPeriod;
    /// <summary>+0x44: the last step time, seconds.</summary>
    public float LastTime { get; private set; }
    /// <summary>Shifts executed since construction (verification surface only).</summary>
    public int Shifts { get; private set; }

    /// <summary>The constructor 0x51db80: store the period and the clock, zero every bin.</summary>
    public void Init(float period, float now)
    {
        if (!float.IsFinite(period) || period <= 0f)
            throw new ArgumentOutOfRangeException(nameof(period));
        if (!float.IsFinite(now)) throw new ArgumentOutOfRangeException(nameof(now));
        Period = period;
        LastTime = now;
        Array.Clear(sums);
        Array.Clear(counts);
    }

    /// <summary>Executed read of one bin's sum (verification surface; index 7 is current).</summary>
    public float BinSum(int bin) => sums[Checked(bin)];
    /// <summary>Executed read of one bin's sample count (index 7 is current).</summary>
    public uint BinCount(int bin) => counts[Checked(bin)];
    /// <summary>+0x1c: the current bin's accumulated sum.</summary>
    public float Current => sums[CurrentBin];
    /// <summary>+0x3c: the current bin's sample count.</summary>
    public uint CurrentCount => counts[CurrentBin];

    /// <summary>The setter 0x51dc90: advance the clock state, shift when the elapsed time
    /// crosses more than one whole bin, then accumulate the sample into the current bin.</summary>
    public void SetTarget(float value, float now)
    {
        // Single precision, in the native order: vsub, vdiv, vmul (#8). The setter does not
        // clamp the sample: the native store has no clamp, so neither does this one.
        float x = (now - LastTime) / Period * 8.0f;
        if (x > 1.0f)
        {
            int n;
            if (x > 8.0f)
            {
                // 0x51dccc/0x51ddf8: n = 8 and LastTime = now (the shift-8 clears every bin).
                n = 8;
                LastTime = now;
            }
            else
            {
                // vcvt.u32.f32 truncates toward zero; the branch above guarantees 1 < x <= 8,
                // so the step count is 1..8. LastTime += Period * n * 0.125 (0x51dcf0..0x51dcfc).
                n = (int)x;
                LastTime += Period * (float)n * BinFraction;
            }
            Shift(n);
        }
        else if (x < 0.0f)
        {
            // 0x51ddc8..0x51dddc: backwards clock resets the step time and still accumulates.
            // NaN takes the accumulate branch without touching LastTime (executed capture
            // behaviour: the ordered vcmp result leaves the store unreached).
            LastTime = now;
        }
        sums[CurrentBin] += value;
        counts[CurrentBin] += 1;
    }

    /// <summary>Shift the closed bins towards the oldest slot by <paramref name="n"/> steps.
    /// A closed slot takes slot i+n; the slot that would take slot 7 takes the old current bin;
    /// every older slot takes zero. The current bin is then cleared. Executed on the capture
    /// for n=1..8: n=1 lands the sample in slot 6, n=3 in slot 4, n=7 in slot 0, n=8 clears.</summary>
    private void Shift(int n)
    {
        for (int i = 0; i < ClosedBins; i++)
        {
            int source = i + n;
            if (source <= ClosedBins - 1)
            {
                sums[i] = sums[source];
                counts[i] = counts[source];
            }
            else if (source == ClosedBins)
            {
                sums[i] = sums[CurrentBin];
                counts[i] = counts[CurrentBin];
            }
            else
            {
                sums[i] = 0f;
                counts[i] = 0;
            }
        }
        sums[CurrentBin] = 0f;
        counts[CurrentBin] = 0;
        Shifts++;
    }

    /// <summary>The reader 0x51de18: the maximum bin mean, floored to the empty sentinel.
    /// Closed bins are visited in order; a zero-count bin contributes nothing. The current bin
    /// uses the same comparison. An unbounded (NaN) mean never wins a comparison, matching the
    /// ordered VFP compares.</summary>
    public float Read()
    {
        float best = counts[0] == 0 ? EmptyLevel : sums[0] / (float)counts[0];
        // vcmpe/ble treats unordered as <=, so a NaN mean falls to the sentinel.
        if (!(best > EmptyLevel)) best = EmptyLevel;
        for (int i = 1; i < ClosedBins; i++)
        {
            if (counts[i] == 0) continue;
            float mean = sums[i] / (float)counts[i];
            if (mean > best) best = mean;
        }
        if (counts[CurrentBin] != 0)
        {
            float mean = sums[CurrentBin] / (float)counts[CurrentBin];
            if (mean > best) best = mean;
        }
        return best;
    }

    private static int Checked(int bin) => bin >= 0 && bin < Bins
        ? bin
        : throw new ArgumentOutOfRangeException(nameof(bin));
}
