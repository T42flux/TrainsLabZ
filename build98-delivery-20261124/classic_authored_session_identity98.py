"""Check for ambiguous compiled session selection when loading the catalogue."""

edit("CompiledSessionRuntime83.cs", '''        foreach (var session in Sessions)
        {
            if (session.Rules.Count != session.RuleCount)''', '''        var sessionIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var session in Sessions)
        {
            if (!sessionIds.Add(session.SessionId))
                errors.Add("duplicate session " + session.SessionId);
            if (session.Rules.Count != session.RuleCount)''')
