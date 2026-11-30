namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    /// <summary>Bind an explicitly supplied original set with the SAME route/profile
    /// trackmark identity resolver as native DriveTo. Ambiguous names refuse.</summary>
    public SessionNavigationPoint93[] BindOriginalNavigationRows93(int style,
        IReadOnlyList<OriginalNavigationRow93> rows)
        => OriginalNavigationBinding93.Bind(style, rows, OriginalNamedTrackMark146);

    public IReadOnlyList<SessionNavigationView93> ReadSessionNavigation93(string sessionId,
        IReadOnlyList<SessionNavigationPoint93> points, string selectedVehicleKey)
    {
        var world = NativeServiceWorld;
        if (world?.ResolveSessionNavigationTarget93(selectedVehicleKey) is not { } origin)
            return Array.Empty<SessionNavigationView93>();
        return ReadSessionNavigation93(sessionId, points, origin, world.ResolveSessionNavigationTarget93);
    }

    /// <summary>Stable rule instance IDs are the existing saved continuation IDs:
    /// session:{sessionId}:rule:{index}. Reading never activates a dormant rule.</summary>
    public SessionObjectiveState93 ReadNavigationObjective93(string sessionId, string objectiveId)
    {
        if (compiledSessions83 is null || !compiledSessions83.Sessions.TryGetValue(sessionId, out var session))
            return SessionObjectiveState93.Unknown;
        if (session.State == CompiledSessionState83.Failed) return SessionObjectiveState93.Failed;
        if (session.State == CompiledSessionState83.Complete) return SessionObjectiveState93.Complete;
        if (session.State != CompiledSessionState83.Active) return SessionObjectiveState93.Inactive;
        if (!session.Rules.TryGetValue(objectiveId, out var rule)) return SessionObjectiveState93.Unknown;
        return rule.State switch
        {
            CompiledSessionRuleState83.Waiting => SessionObjectiveState93.Active,
            CompiledSessionRuleState83.Ended => SessionObjectiveState93.Complete,
            CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused => SessionObjectiveState93.Failed,
            _ => SessionObjectiveState93.Inactive,
        };
    }

    public IReadOnlyList<SessionNavigationView93> ReadSessionNavigation93(string sessionId,
        IReadOnlyList<SessionNavigationPoint93> points, SessionNavigationLocation93 origin,
        Func<string, SessionNavigationLocation93?> locate)
        => SessionNavigation93.Project(points, origin,
            objective => ReadNavigationObjective93(sessionId, objective), locate);
}
