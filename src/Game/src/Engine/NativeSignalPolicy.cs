namespace TrainzLab.Engine;

/// <summary>The original signal aspect -&gt; driving policy map, decoded from the
/// binary and verified by executing it.
///
/// The scanner consumer at native 0x56d468 (label LAB_0057d9b4 in the corpus)
/// decides whether a signal ahead stops the train from one field:
/// <c>*(int *)(iVar5 + 0x3e0) == 0</c> latches the object as the current blocking
/// signal. That field - the port's <see cref="NativeManagerSourceServices.ObjectServices.SignalPolicy"/>
/// - is written by native 0x367720 (corpus 0x00377720), a switch on the object's
/// aspect at +0x450 whose only stores are 0, 1 and 2 at +0x3e0. The aspect itself
/// is stored together with the display state by native 0x369bf4 (corpus
/// 0x00379bf4): it reads the state value out of the applied Soup
/// (<c>*(uint *)(*(int *)(*(int *)(spec + 0x14) + 0xc) + 4)</c>), writes it to
/// +0x3e4 and +0x450, then calls the lamp applier (0x367de4) and the clear
/// (0x3680d4). It never touches the classification word at +0x18.
///
/// The mapping below is not transcribed from the decompiler's shape alone: it is
/// the result of running the original for all 256 state values on a synthetic
/// object (tools/research/trace_signal_policy.py). The emulator reported no
/// faults and three policy groups - 0 for state 0 and 40..255 (217 states), 1 for
/// 1..4, 7, 11..20, 31..33 (18) and 2 for 5..6, 8..10, 21..30, 34..39 (21) - and
/// that table is what this class reproduces. The default arm is 0, which is also
/// the safe answer: an aspect index the engine does not recognise stops traffic.
///
/// Policy 0 is "stop" (the consumer zeroes the target and the train brakes),
/// 1 is "caution" (the target speed goes through the demand profile) and 2 is
/// "clear" (no adjustment). Those meanings are the consumer's, decoded at the
/// same sites; this class only derives the value.</summary>
public static class NativeSignalPolicy
{
    /// <summary>The aspect field the original switches on (object +0x450).</summary>
    public const int StateOffset = 0x450;
    /// <summary>The policy field the scanner consumer reads (object +0x3e0).</summary>
    public const int PolicyOffset = 0x3E0;

    /// <summary>Stop: the consumer zeroes the target and brakes.</summary>
    public const uint Stop = 0;
    /// <summary>Caution: the target goes through the demand profile.</summary>
    public const uint Caution = 1;
    /// <summary>Clear: no speed adjustment.</summary>
    public const uint Clear = 2;

    /// <summary>Mirror of the decoded switch. Unrecognised aspects fall to
    /// <see cref="Stop"/>, exactly as the original's default arm does.</summary>
    public static uint FromState(uint state) => state switch
    {
        0 => Stop,
        1 or 2 or 3 or 4 or 7 or 11 or 12 or 13 or 14 or 15 or 16 or 17 or 18
            or 19 or 20 or 31 or 32 or 33 => Caution,
        5 or 6 or 8 or 9 or 10 or 21 or 22 or 23 or 24 or 25 or 26 or 27 or 28
            or 29 or 30 or 34 or 35 or 36 or 37 or 38 or 39 => Clear,
        _ => Stop,
    };

    /// <summary>True when the aspect stops traffic: the consumer's own test
    /// (<c>policy == 0</c>) expressed once so callers do not reinvent it.</summary>
    public static bool IsBlocking(uint policy) => policy == Stop;
}
