namespace TrainzLab.Engine;

// The numbered SteamEngineSound owner is separate from the legacy km/h chuff owner.
internal sealed class NativeNumberedSteamSound98(PreparedSteamRpmAudio98 bank)
{
    private const string Loop = "steam";
    private const string Piston = "piston";
    private float _phase;
    private int _variant;
    private int _index = -1;

    internal static float WheelRpm(float trackSpeed, float circumference, double angularVelocity) =>
        circumference > 0 ? MathF.Abs(trackSpeed) * 60f / circumference :
            MathF.Abs((float)angularVelocity) * 9.54929638f;

    internal static float ExhaustStrength(float cutoff, double chestPressure, double lowPressureKPa)
    {
        double pressureRange = lowPressureKPa * 1000d - 250000d;
        float strength = (float)(Math.Abs((double)cutoff) * 3d * (chestPressure / pressureRange) -
            250000d / pressureRange);
        return strength > 0 ? MathF.Min(1f, strength) : 0f;
    }

    internal void Update(float rpm, float animationPhase, int effectiveStrokes, float strength,
        NativeAudioSeam seam, TrainVehicle car)
    {
        if (!float.IsFinite(rpm) || rpm < 0 || !float.IsFinite(animationPhase) || effectiveStrokes <= 0)
            throw new InvalidDataException("Numbered steam sound requires a valid wheel speed and stroke phase.");
        if (seam.StartNumberedSteamVoice98 is null || seam.SetSteamRate is null ||
            seam.SetSteamPitch is null || seam.ReleaseSteamVoice is null)
            throw new NotSupportedException("Numbered steam sound requires its production voice host.");

        float phase = (animationPhase + animationPhase) * MathF.PI;
        if (_index >= 0 && rpm >= 30f)
        {
            float rate = NativeMemberSteamSound.SampleRate * rpm *
                (effectiveStrokes / (float)bank.Strokes) / bank.Loops[_index];
            seam.SetSteamRate(car, Loop, checked((uint)(int)rate));
            float gain = 0.1f + strength;
            while (_index + 1 < bank.Loops.Length && rpm >= bank.Loops[_index + 1])
                ChangeLoop(_index + 1, gain, seam, car);
            while (_index > 0 && rpm + 3f < bank.Loops[_index])
                ChangeLoop(_index - 1, gain, seam, car);
            seam.SetSteamPitch(car, Loop, gain);
        }
        else
        {
            float spacing = (2f * MathF.PI) / effectiveStrokes;
            if ((int)(_phase / spacing) != (int)(phase / spacing))
            {
                if (rpm >= 30f)
                {
                    _index = 0;
                    StartLoop(30f, 500f, strength, seam, car);
                }
                else
                {
                    ReleaseLoop(seam, car, 0f);
                    string name = PreparedSteamRpmAudio98.PistonName(_variant + 1);
                    if (bank.Samples.ContainsKey(name))
                    {
                        seam.StartNumberedSteamVoice98(car, Piston, bank.Voice(name),
                            50f, 600f, false, NativeMemberSteamSound.SampleRate, strength);
                        seam.ReleaseSteamVoice(car, Piston, -1f);
                    }
                    _variant = (_variant + 1) % bank.Variants;
                }
            }
        }
        _phase = phase;
    }

    internal void ReleaseLoop(NativeAudioSeam seam, TrainVehicle car, float fadeMs)
    {
        if (_index < 0) return;
        seam.ReleaseSteamVoice!(car, Loop, fadeMs);
        _index = -1;
    }

    private void ChangeLoop(int index, float gain, NativeAudioSeam seam, TrainVehicle car)
    {
        ReleaseLoop(seam, car, 1000f);
        _index = index;
        StartLoop(50f, 600f, gain, seam, car);
    }

    private void StartLoop(float reference, float maximum, float gain, NativeAudioSeam seam, TrainVehicle car)
    {
        string name = PreparedSteamRpmAudio98.LoopName(bank.Loops[_index]);
        seam.StartNumberedSteamVoice98!(car, Loop, bank.Voice(name), reference, maximum,
            true, NativeMemberSteamSound.SampleRate, gain);
    }
}
