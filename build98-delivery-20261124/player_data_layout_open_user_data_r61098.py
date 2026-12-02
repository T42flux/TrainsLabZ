"""Keep the resolved UserData path in the legacy migration entry point."""

edit("PlayerDataLayout98.cs",
    '''    private static Context Open(string? stateDir)
    {
        var context = ResolveContext98(stateDir);
        var (root, _, legacy) = context;''',
    '''    private static Context Open(string? stateDir)
    {
        var context = ResolveContext98(stateDir);
        var (root, userData, legacy) = context;''')
