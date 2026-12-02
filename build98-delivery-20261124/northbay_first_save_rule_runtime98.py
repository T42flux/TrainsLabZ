"""Restore the proved Northbay original DAT4 rule checkpoint through the typed native host."""

add("GslHost.NorthbayFirstSaveRules98.cs")

edit("GslHost.DriverLifecycle.cs",
    """        if(!ReferenceEquals(NativeServiceWorld,world))
        {
            NativeServiceWorld?.UnbindInProcessTrainCleanup98(CleanupInProcessTrain83);""",
    """        if(!ReferenceEquals(NativeServiceWorld,world))
        {
            ResetNorthbayFirstSaveRules98();
            NativeServiceWorld?.UnbindInProcessTrainCleanup98(CleanupInProcessTrain83);""")

edit("GslHost.CompiledSessionDomainCheckpoint83.cs",
    """    private void ResetCompiledSessionDomain83()
    {
        directBrowsers83=[];""",
    """    private void ResetCompiledSessionDomain83()
    {
        ResetNorthbayFirstSaveRules98();
        directBrowsers83=[];""")
