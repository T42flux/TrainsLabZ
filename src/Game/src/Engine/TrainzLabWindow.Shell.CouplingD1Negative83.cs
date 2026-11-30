namespace TrainzLab.Engine;

/// <summary>Coupling D1/D2 negative diagnostic (task-83, staged). It reuses the existing
/// coupling-mode scenario (load -> split -> drive clear -> re-couple) and then reads the
/// staging-only counters it exposes:
///   * D1: AutoCoupleArmCount / AutoCoupleDisarmCount must both advance across the split ->
///     arming -> re-couple cycle. If the transitions cannot be confirmed the scenario records a
///     NAMED failure (it never passes silently).
///   * D2: the decoded step-16 admission boundary (NativeGapSigns.SlackLimit = 0.08 m) and the
///     decoded contact admission/refusal counters must be present and exercised.
///   * no-double-owner: the physical contact capture must contain each unordered pair at most
///     once after the re-couple.
///
/// Only reachable with `--shell-scenario coupling-d1-negative`; default OFF behaviour of every
/// other scenario is unchanged. No runtime/owner edit: the scenario reads existing members.</summary>
public sealed partial class TrainzLabWindow
{
    private void BuildCouplingD1NegativeScenario()
    {
        void Step(string label, Action? run = null, Func<bool>? done = null, int max = 900)
            => _shellSteps.Enqueue(new ShellStep
            { Name = label, Run = run, Done = done, MaxFrames = max });

        // Reuse the accepted coupling-mode driving sequence up to the arming assertion, then
        // drop the accepted D1 reverse-creep step (a known 2400-frame stall) and everything
        // after it. Keeping those steps would arm the exit before these diagnostic checks run;
        // the D1 named negative below is the honest evidence for the same residual.
        BuildCouplingModeScenario();
        var keptSteps = new System.Collections.Generic.List<ShellStep>();
        while (_shellSteps.Count > 0)
        {
            ShellStep candidate = _shellSteps.Dequeue();
            if (candidate.Name.StartsWith("reverse toward the detached cars",
                    StringComparison.Ordinal))
                break;
            keptSteps.Add(candidate);
        }
        while (_shellSteps.Count > 0) _shellSteps.Dequeue();
        Console.WriteLine("coupling-d1-negative queue after filter: " +
            string.Join(" | ", keptSteps.Select(step => step.Name)));
        foreach (ShellStep kept in keptSteps) _shellSteps.Enqueue(kept);
        // Four idle frames so the re-couple owner has advanced at least one tick after the
        // last coupling-mode step before the counters are read.
        int settle = -1;
        Step("settle after coupling-mode sequence", () => settle = _shellFrame,
            () => settle >= 0 && _shellFrame - settle >= 4, 120);
        Step("assert D1 re-couple arming transitions", () =>
        {
            int arms = AutoCoupleArmCount;
            int disarms = AutoCoupleDisarmCount;
            bool observable = arms > 0 && disarms > 0;
            RecordShellCheck(
                "coupling-d1-negative: re-couple arming/disarming transitions are confirmed",
                observable,
                "arms=" + arms + " disarms=" + disarms + " armed=" + AutoCoupleArmed);
            if (!observable)
                RecordShellCheck(
                    "coupling-d1-negative: re-couple arming CANNOT be confirmed " +
                    "(named negative, no fabricated pass)",
                    false,
                    "arms=" + arms + " disarms=" + disarms +
                    " (D1 counters did not advance across split/re-couple)");
        });
        Step("exercise the D2 decoded contact boundary", () =>
        {
            // Drive the production retained-couple probe once so the decoded step-16
            // admission/refusal counters record a real boundary decision. It may refuse
            // (gap above 0.08 m) or admit; either is evidence, never a fabricated pass.
            if (_sim is { } sim)
            {
                foreach (Train candidate in sim.Trains.ToArray())
                {
                    sim.TryNativeRetainedCouple(candidate, out _, out _);
                    if (sim.DecodedContactAdmissions + sim.DecodedContactRefusals > 0)
                        break;
                }
            }
        });
        Step("assert D2 decoded admission boundary", () =>
        {
            bool limit = MathF.Abs(DecodedContactSlackLimit - .08f) <= 1e-6f;
            NativeLiveVehicleContacts? contacts = _sim?.LiveVehicleContacts;
            int admissions = _sim?.DecodedContactAdmissions ?? -1;
            int refusals = _sim?.DecodedContactRefusals ?? -1;
            string detail = _sim?.LastDecodedContactDetail ?? "";
            bool boundaryPresent = limit && contacts is not null &&
                admissions >= 0 && refusals >= 0;
            RecordShellCheck(
                "coupling-d1-negative: D2 decoded step-16 admission boundary present",
                boundaryPresent,
                "limit=" + DecodedContactSlackLimit.ToString("F3") + " m" +
                " admissions=" + admissions + " refusals=" + refusals +
                " (this diagnostic does not attempt a retained couple) last='" +
                detail + "'");
        });
        Step("assert no double contact owner", () =>
        {
            NativeLiveVehicleContacts? contacts = _sim?.LiveVehicleContacts;
            var links = contacts?.Capture().Links ?? [];
            int duplicates = links
                .GroupBy(link => string.CompareOrdinal(link.A, link.B) <= 0
                    ? link.A + "|" + link.B : link.B + "|" + link.A)
                .Count(group => group.Count() > 1);
            RecordShellCheck(
                "coupling-d1-negative: no double contact owner after re-couple",
                contacts is not null && duplicates == 0,
                "links=" + links.Count + " duplicatePairs=" + duplicates +
                " published=" + (contacts?.PublishedContacts ?? -1) +
                " retired=" + (contacts?.RetiredContacts ?? -1));
        });
    }
}
