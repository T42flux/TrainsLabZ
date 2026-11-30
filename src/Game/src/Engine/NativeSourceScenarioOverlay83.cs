using System;
using System.Runtime.CompilerServices;

namespace TrainzLab.Engine;

// Staged component only. Native owner: DriverView+0x2b0 -> lyrDriverHUD.
// Current +5364..5370, target +5374..5380, remaining +5384.
// Original setter 44243c; update 44c7ec..44c884 / 44cbac..44cc64.
public sealed class NativeSourceScenarioOverlay83
{
    // Original ctor proves only current RGBA and remaining zero. Target defaults
    // here are inactive port storage until timed Set, not native ctor parity.
    private readonly float[] _current = new float[4];
    private readonly float[] _target = new float[4];
    public float Remaining { get; private set; }
    public float Red => _current[0];
    public float Green => _current[1];
    public float Blue => _current[2];
    public float Alpha => _current[3];
    public bool NativePaintVisible => Alpha > 0.001f; // ARM literal 44c95c = 3a83126f.

    public void Set(float red, float green, float blue, float alpha, float duration)
    {
        // Native BGT selects the timed path. No RGBA clamp or duration cap.
        if (duration > 0f)
        {
            _target[0] = red; _target[1] = green; _target[2] = blue; _target[3] = alpha;
            Remaining = duration;
            return;
        }
        _current[0] = red; _current[1] = green; _current[2] = blue; _current[3] = alpha;
        Remaining = 0f; // Original leaves the now-inactive target words unchanged.
    }

    // elapsed is the actual original global f118ac equivalent, independently of
    // VM sourceClock. This primitive deliberately does not clamp elapsed.
    public void AdvanceNativeUiDelta(float elapsed)
    {
        float remaining = Remaining;
        if (!(remaining > 0f)) return;
        if (remaining < elapsed)
        {
            Array.Copy(_target, _current, 4);
            Remaining = 0f;
            return;
        }
        float weight = Divide(elapsed, remaining);
        float inverse = Subtract(1f, weight);
        // ARM VMLA is nonfused. Separate calls retain each binary32 rounding.
        _current[3] = Blend(weight, inverse, _target[3], _current[3]);
        _current[0] = Blend(weight, inverse, _target[0], _current[0]);
        _current[1] = Blend(weight, inverse, _target[1], _current[1]);
        _current[2] = Blend(weight, inverse, _target[2], _current[2]);
        Remaining = Subtract(remaining, elapsed);
    }

    // Native engine frame owner 350e74 stores min(elapsed, binary32 0.2) into
    // f118ac. Apply only where the real engine input is still uncapped.
    public static float CapNativeEngineElapsed(float elapsed) => elapsed > 0.2f ? 0.2f : elapsed;

    // Order is current RGBA, target RGBA, remaining. Save all nine exact words.
    public float[] Capture() =>
        [_current[0], _current[1], _current[2], _current[3],
         _target[0], _target[1], _target[2], _target[3], Remaining];

    public void Restore(ReadOnlySpan<float> values)
    {
        if (values.Length != 9) throw new ArgumentException("Expected nine native overlay fields.", nameof(values));
        values[..4].CopyTo(_current);
        values.Slice(4, 4).CopyTo(_target);
        Remaining = values[8];
    }

    public uint[] CaptureWords() => Array.ConvertAll(Capture(), BitConverter.SingleToUInt32Bits);

    public void RestoreWords(ReadOnlySpan<uint> words)
    {
        if (words.Length != 9) throw new ArgumentException("Expected nine native overlay words.", nameof(words));
        for (int index = 0; index < 4; index++)
        {
            _current[index] = BitConverter.UInt32BitsToSingle(words[index]);
            _target[index] = BitConverter.UInt32BitsToSingle(words[index + 4]);
        }
        Remaining = BitConverter.UInt32BitsToSingle(words[8]);
    }

    private static float Blend(float weight, float inverse, float target, float current) =>
        Add(Multiply(weight, target), Multiply(inverse, current));
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Multiply(float a, float b) => a * b;
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Add(float a, float b) => a + b;
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Subtract(float a, float b) => a - b;
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Divide(float a, float b) => a / b;
}
