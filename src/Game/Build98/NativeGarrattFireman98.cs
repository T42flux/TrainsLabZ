namespace TrainzLab.Engine;

/// <summary>The nonanimated stoking and injector branches of the exact TS12 Garratt cab script.</summary>
public sealed record GarrattFiremanSnapshot98(bool Attached, bool Running, bool FirstControlHint,
    int ControlMode, bool OnBreak, int Strength, float UntilCheck, float UntilReady)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GarrattCabSoundSnapshot98? Sounds { get; init; }
}

internal sealed class NativeGarrattFireman98
{
    private const float CheckPeriod = 2.5f;
    private const float NormalShovelPeriod = 20f;
    private const float FastShovelPeriod = 12f;
    private const int NormalStrength = 15;
    private GarrattFiremanSnapshot98 state = new(false, false, true, 2, false, 0, 0, 0);

    private readonly GarrattCabSoundSequence98 sounds = new();
    internal GarrattFiremanSnapshot98 Capture() => state with { Sounds = sounds.Capture() };

    internal static void Validate(GarrattFiremanSnapshot98 saved)
    {
        if (saved.ControlMode is < 0 or > 2 || saved.Strength is < 0 or > 30 ||
            !float.IsFinite(saved.UntilCheck) || saved.UntilCheck is < 0 or > CheckPeriod ||
            !float.IsFinite(saved.UntilReady) || saved.UntilReady is < 0 or > NormalShovelPeriod ||
            saved.Running && !saved.Attached)
            throw new InvalidDataException("Saved Garratt fireman state differs from its source policy.");
        if (saved.Sounds is { } sound) GarrattCabSoundSequence98.Validate(sound);
    }

    internal void Restore(GarrattFiremanSnapshot98 saved)
    {
        Validate(saved);
        state = saved with { Sounds = null };
        sounds.Restore(saved.Sounds);
    }

    internal void ObserveCab(uint mode)
    {
        if (mode > 2) return;
        if (!state.Attached)
            state = state with { Attached = true, Running = mode != 1, ControlMode = (int)mode };
        // The authored Update observes the first explicit driver mode once.
        if (state.FirstControlHint && mode < 2)
            state = state with { FirstControlHint = false, ControlMode = (int)mode };
    }

    internal bool RequestShovel(Func<bool> addCoal, Func<string, float, float>? play = null)
    {
        if (state.OnBreak) return Shovel(addCoal, play);
        if (state.Strength != 0) return false;
        state = state with { Strength = 2 * NormalStrength };
        return true;
    }

    internal void ToggleDuty() => state = state with { OnBreak = !state.OnBreak, Strength = 0 };

    private bool Shovel(Func<bool> addCoal, Func<string, float, float>? play)
    {
        if (state.UntilReady > 0 || !addCoal()) return false;
        float cycle = state.Strength > NormalStrength ? FastShovelPeriod : NormalShovelPeriod;
        state = state with { UntilReady = cycle, Strength = Math.Max(0, state.Strength - 1) };
        sounds.Start(play);
        return true;
    }

    internal void Advance(float elapsed, float velocity, float pressure, float safetyLow, float fireTemperature,
        float maximumFireTemperature, float waterPercent, float blower, float injector,
        Func<bool> addCoal, Action<float> setInjector, Func<string, float, float>? play = null)
    {
        if (!state.Attached || !(elapsed > 0) || !float.IsFinite(elapsed)) return;
        sounds.Advance(elapsed, state.Strength > NormalStrength, play);
        float untilCheck = state.UntilCheck - elapsed;
        state = state with { UntilReady = Math.Max(0, state.UntilReady - elapsed) };
        if (!state.Running || state.ControlMode == 1)
        {
            state = state with { Running = false };
            return;
        }
        if (untilCheck > 0)
        {
            state = state with { UntilCheck = untilCheck };
            return;
        }
        state = state with { UntilCheck = CheckPeriod + untilCheck % CheckPeriod };
        if (state.OnBreak) return;

        // GetPressureParam uses pressure relative to atmosphere. Attach
        // separately converts the source low safety limit and deducts 10 psi.
        const float pressureMultiplier = 1f / (0.145f * 0.0000703f);
        const float atmospheric = 14.7f * 0.0000703f;
        float boiler = pressureMultiplier * (pressure - atmospheric);
        float working = safetyLow > 0 ? safetyLow - 14.7f / 0.14503f - 10f / 0.14503f : 0.95f * safetyLow;
        float fireLife = state.Strength > NormalStrength ? 0.90f : 0.45f;
        if (waterPercent > 0.1f && !(blower < 0.1f && MathF.Abs(velocity) < 0.1f) &&
            boiler < working && fireTemperature < fireLife * maximumFireTemperature)
            _ = Shovel(addCoal, play);
        if (waterPercent < 25f && injector < 1f) setInjector(1);
        else if (waterPercent > 90f && injector > 0) setInjector(0);
    }
}

public sealed partial class TrainSim
{
    internal Func<TrainVehicle, string, float, float>? GarrattCabPlay98 { get; set; }

    private Func<string, float, float>? GarrattCabPlayer98(TrainVehicle car) =>
        GarrattCabPlay98 is { } play ? (name, gain) => play(car, name, gain) : null;

    internal void ObserveGarrattCab98(CabControlRuntime owner)
    {
        if (owner.GarrattFireman98 is { } fireman && _controlOwners.TryGetValue(owner.Vehicle, out var control) &&
            control.SharedControls is { } shared)
            fireman.ObserveCab(unchecked((uint)shared.Mode));
    }

    internal bool TryGarrattCabKey98(TrainVehicle car, string key, out bool changed)
    {
        changed = false;
        if (!cabControlOwners.TryGetValue(car, out var owner) || owner.GarrattFireman98 is not { } fireman) return false;
        ObserveGarrattCab98(owner);
        if (key == "shovel-coal") changed = fireman.RequestShovel(() => FireAddCoal83(car), GarrattCabPlayer98(car));
        else if (key == "wave") { fireman.ToggleDuty(); changed = true; }
        else return false;
        return true;
    }

    private void AdvanceGarrattFireman98(CabControlRuntime owner, float elapsed)
    {
        if (owner.GarrattFireman98 is not { } fireman || !_controlOwners.TryGetValue(owner.Vehicle, out var control) ||
            control.Steam is not { } steam || owner.Vehicle.SourceGeometry is not { } geometry)
            return;
        var car = owner.Vehicle;
        if (!NativeSteamCabEngine.GetParameter(steam, "steam-boiler-pressure", out float pressure) ||
            !NativeSteamCabEngine.GetParameter(steam, "fire-temperature", out float fire) ||
            !NativeSteamCabEngine.GetParameter(steam, "steam-boiler-liquid-percent", out float water) ||
            !NativeSteamCabEngine.GetSetting(steam, "steam-blower", out float blower) ||
            !NativeSteamCabEngine.GetSetting(steam, "injector", out float injector))
            throw new InvalidDataException("The Garratt's native steam cab inputs are absent.");
        fireman.Advance(elapsed, geometry.Speed, pressure, (float)steam.Specification[0x288], fire,
            (float)steam.Specification[0x2b0], water, blower, injector, () => FireAddCoal83(car),
            value => SetNativeEngineSetting(car, "injector", value), GarrattCabPlayer98(car));
    }
}
