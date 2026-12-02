"""Admit the stock additional list lifecycle for fresh and restored Classic sessions."""

edit("ClassicLocalRuleRequirements98.cs", """            ClassicLocalRuleRequirement98.NativeTimeline or ClassicLocalRuleRequirement98.SessionMessage;""",
     """            ClassicLocalRuleRequirement98.NativeTimeline or ClassicLocalRuleRequirement98.SessionMessage or
            ClassicLocalRuleRequirement98.AdditionalListLifecycle;""")

edit("AuthoredListRuntime98.cs", """    private void ScheduleAdditionalList98(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule)""",
     """    internal void ResetNewLocalLists98(string sessionId)
    {
        if (!_sessions.TryGetValue(sessionId, out var session) || session.State != CompiledSessionState83.Registered)
            throw new InvalidDataException("A fresh local rule graph must be prepared before its initial reset.");
        // The freshly authored properties are the stock Set/GetProperties result.
        // Use each list's virtual Reset before the first unpause. Random clears
        // its chosen child here so its normal update takes the native draw.
        foreach (var descriptor in session.Entry.Rules.Where(rule => AdditionalListKind98(rule.ScriptClass) is not null))
            ResetDirectSimultaneousChild89(session, descriptor);
    }

    private void ScheduleAdditionalList98(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule)""")

edit("GslHost.RouteQuickDrive115.cs", """            if (localRuntime is not null) runtime.Activate(localRuntime);""",
     """            if (localRuntime is not null)
            {
                runtime.ResetNewLocalLists98(localRuntime);
                runtime.Activate(localRuntime);
            }""")
