namespace TrainzLab.Engine;

/// <summary>M3.2a effect sink for the compiled command runtime.
///
/// The compiled dispatch owns admission/queue/wait/cancel counters; these delegates are the
/// single application point for the actual gameplay effects, bound once by the window from
/// the existing owners (AudioEngine horn/bell, native control application, decoded
/// TryAutoCouple/decouple entry). The sink is null by default, so the compiled dispatch is
/// wiring-only until a window explicitly binds it: verify mode counts a fallback and keeps
/// the existing Python path, own mode refuses by name - a migrated command can never be
/// silently swallowed.</summary>
public sealed class CompiledCommandEffects83
{
    public sealed record EffectResult(bool Ok, string Detail, Train? Coupled = null);

    /// <summary>Start the SND-04 driven-locomotive horn (id resolved by the compiled owner from
    /// the bound per-car resolver; car is null for a consist-name mapping).</summary>
    public required Action<Train, TrainVehicle?, string> StartHorn { get; init; }

    /// <summary>Set the bell state for the consist.</summary>
    public required Action<Train, bool> SetBell { get; init; }

    /// <summary>One typed native control demand (M3.2b adds the autopilot/target path).</summary>
    public sealed record CompiledControlDemand(float? Dcc, bool? Headlight, bool? Highbeam,
        bool? DitchFlashing, int? AutopilotMode, int? TargetEdge, float? TargetT,
        bool ClearTarget);

    /// <summary>Apply the native control demand through the existing application owner.</summary>
    public required Action<Train, CompiledControlDemand> ApplyControl { get; init; }

    /// <summary>Run the decoded couple merge (TryAutoCouple admission included).</summary>
    public required Func<Train, EffectResult> TryCouple { get; init; }

    /// <summary>Run the decouple entry (the existing marker-split decouple mode).</summary>
    public required Func<Train, EffectResult> TryDecouple { get; init; }
}
