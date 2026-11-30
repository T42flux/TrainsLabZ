namespace TrainzLab.Engine;

/// <summary>The decoded gate outcome of one 0x53e10c request. Cooldown/disabled/global-gate
/// refusals are normal contract behaviour (the decoded body returns before any play); the
/// enum makes them observable instead of a silent -1.</summary>
public enum NativeCouplerSlackGate
{
    /// <summary>The event passed every gate and the listener play ran.</summary>
    Played,
    /// <summary>Global audio gate byte (rel 0xF118BC) was nonzero.</summary>
    GlobalGate,
    /// <summary>Per-member enable byte (+0xb5c) was zero.</summary>
    MemberDisabled,
    /// <summary>member+0xb2c + 0.2 s is after the global audio clock.</summary>
    Cooldown,
}

/// <summary>The decoded coupler-slack sound event (native ELF 0x53e10c) as an owner.
///
/// Contract (audio-voices decode, forced-verified): the event plays only when
///  * the global audio gate byte (rel 0xF118BC, captured 0) is zero,
///  * the member's +0xb5c byte is nonzero (captured 1 on all 81 cars), and
///  * the member's +0xb2c cooldown plus 0.2 s is not after the global audio clock
///    (rel 0xF26450, captured 3063.127197265625 s).
/// On play it stamps +0xb2c with the clock, picks native range(0,3) and posts the
/// listener event that resolves "sounds/slack/slack%d.wav" (the port has fx_slack0..2).
/// UINT_MAX produces the inclusive endpoint3; its missing sample is not substituted.
/// It is the decoded gap-state change event of SecondPost step 16.</summary>
public sealed class NativeCouplerSlackSound
{
    public const double CooldownSeconds = 0.2;
    private const float NativeCooldownSeconds = 0.2f;

    /// <summary>member+0xb2c: the audio clock of the last event.</summary>
    public double LastEventSeconds { get; private set; }
    /// <summary>member+0xb5c: per-member enable byte (captured 1).</summary>
    public byte Enabled { get; private set; }
    public Action<byte> EnabledReceiver => value => Enabled = value;

    /// <summary>The outcome of the last <see cref="TriggerDetailed"/> request.</summary>
    public NativeCouplerSlackGate LastGate { get; private set; } = NativeCouplerSlackGate.Played;
    /// <summary>Requests rejected by a gate (global/member/cooldown).</summary>
    public int GateRefusals { get; private set; }
    /// <summary>Requests that passed every gate and ran the listener play.</summary>
    public int PlayedCount { get; private set; }

    /// <summary>Run the decoded gate/cooldown, then play variant and stamp the clock.
    /// Returns the variant played, or -1 when gated.</summary>
    public int Trigger(double audioClock, byte globalGate, Func<int> variant,
        Action<int> play) => TriggerDetailed(audioClock, globalGate, variant, play).Variant;

    /// <summary>Run the decoded gate/cooldown and report which gate decided. A played
    /// request stamps +0xb2c, asks the engine RNG for native range(0,3) and calls the
    /// listener play exactly once.</summary>
    public (NativeCouplerSlackGate Gate, int Variant) TriggerDetailed(double audioClock,
        byte globalGate, Func<int> variant, Action<int> play)
    {
        ArgumentNullException.ThrowIfNull(variant);
        ArgumentNullException.ThrowIfNull(play);
        if (!double.IsFinite(audioClock))
            throw new ArgumentOutOfRangeException(nameof(audioClock));
        if (globalGate != 0) return Refuse(NativeCouplerSlackGate.GlobalGate);
        if (Enabled == 0) return Refuse(NativeCouplerSlackGate.MemberDisabled);
        // 0x53e14c-0x53e178 loads, adds and stores the original binary32 clocks.
        float clock = (float)audioClock;
        if (!float.IsFinite(clock))
            throw new ArgumentOutOfRangeException(nameof(audioClock));
        if ((float)LastEventSeconds + NativeCooldownSeconds > clock)
            return Refuse(NativeCouplerSlackGate.Cooldown);
        LastEventSeconds = clock;
        int chosen = variant();
        PlayedCount++;
        LastGate = NativeCouplerSlackGate.Played;
        play(chosen);
        return (NativeCouplerSlackGate.Played, chosen);
    }

    private (NativeCouplerSlackGate Gate, int Variant) Refuse(NativeCouplerSlackGate gate)
    {
        GateRefusals++;
        LastGate = gate;
        return (gate, -1);
    }
}
