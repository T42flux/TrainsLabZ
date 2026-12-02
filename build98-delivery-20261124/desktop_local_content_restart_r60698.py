"""Admit desktop inbox packages before the first Imported Content read after a restart."""

edit('AndroidLocalContentRestart98.cs', r'''    public static void ApplyAndroidLocalContentAtStartup98(string assets, string state)
    {
        var result = new LocalKuidAddons98();''',
    r'''    public static void ApplyAndroidLocalContentAtStartup98(string assets, string state)
        => ApplyLocalContentAtStartup98(assets, state, applyAndroidRemovals: true);

    internal static void ApplyDesktopLocalContentAtStartup98(string assets, string? state)
        => ApplyLocalContentAtStartup98(assets, UserSessionSourceCoordinator93.StateRoot(state), applyAndroidRemovals: false);

    private static void ApplyLocalContentAtStartup98(string assets, string state, bool applyAndroidRemovals)
    {
        var result = new LocalKuidAddons98();''')

edit('AndroidLocalContentRestart98.cs', r'''            string removals = AndroidRemovalsDirectory98(userData);
            if (!Directory.Exists(Path.Combine(userData, "editing", "kuid-inbox")) && !Directory.Exists(removals)) return;''',
    r'''            string? removals = applyAndroidRemovals ? AndroidRemovalsDirectory98(userData) : null;
            if (!Directory.Exists(Path.Combine(userData, "editing", "kuid-inbox")) && !Directory.Exists(removals)) return;''')

edit('AndroidLocalContentRestart98.cs', r'''            if (Directory.Exists(removals)) ApplyAndroidLocalRemovals98(state, userData, removals, legacy, index, result);''',
    r'''            if (removals is not null && Directory.Exists(removals))
                ApplyAndroidLocalRemovals98(state, userData, removals, legacy, index, result);''')

edit('Program.cs', r'''            DebugLog.StartFile(logDir);
            using var window = new TrainzLabWindow(new EngineOptions''',
    r'''            DebugLog.StartFile(logDir);
            if (shellMode)
                Assets.AssetLoader.ApplyDesktopLocalContentAtStartup98(assetsDir, stateDir);
            using var window = new TrainzLabWindow(new EngineOptions''')
