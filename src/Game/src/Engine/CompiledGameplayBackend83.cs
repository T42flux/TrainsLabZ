namespace TrainzLab.Engine;

/// <summary>Normal gameplay has one C# owner. The interpreter is retained only
/// for explicitly selected legacy research and differential tooling.</summary>
public static class CompiledGameplayBackend83
{
    public enum Backend119 { CSharp, LegacyPythonResearch }
    public static Backend119 Selection119 => Parse119(Environment.GetEnvironmentVariable("TRAINZLAB_GAMEPLAY_BACKEND"));
#if TRAINZLAB_PLAYER
    public static Backend119 Parse119(string? value)
    {Runtime.Core.PlayerLaunchPolicy.ValidateBackend(value);return Backend119.CSharp;}
#else
    public static Backend119 Parse119(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        null or "" or "csharp" or "compiled" => Backend119.CSharp,
        "legacy-python-research" => Backend119.LegacyPythonResearch,
        _ => throw new InvalidOperationException("Unknown gameplay backend '"+value+"'. Normal gameplay uses C#; the explicit legacy research choice is legacy-python-research."),
    };
#endif
    // Compatibility name used by existing runtime owners and tools.
    public static bool Requested => Selection119==Backend119.CSharp;
    public static bool LegacyPythonResearchRequested119 => Selection119==Backend119.LegacyPythonResearch;
    private static int interpreterProcessesStarted119;
    public static int InterpreterProcessesStarted119 => Volatile.Read(ref interpreterProcessesStarted119);
    internal static void RecordInterpreterProcessStarted119() => Interlocked.Increment(ref interpreterProcessesStarted119);

    public static void RequireLegacyPythonResearch119(string component)
    {
#if TRAINZLAB_PLAYER
        throw new NotSupportedException(component+" is a research-only interpreter service, not part of the standalone player.");
#else
        if(!LegacyPythonResearchRequested119)
            throw new NotSupportedException(component+" requires explicit --legacy-python-research. Normal C# gameplay cannot start an interpreter or fall back to Python.");
#endif
    }
    public static void VerifyNormalHost119(bool isInProcess)
    {
        if(Requested&&(!isInProcess||InterpreterProcessesStarted119!=0))
            throw new InvalidOperationException("Normal C# gameplay requires its in-process owner and zero interpreter launches.");
    }
    public static void ConfigureForLaunch119(string[] args)
    {
        if(args.Contains("--legacy-python-research",StringComparer.Ordinal))
            Environment.SetEnvironmentVariable("TRAINZLAB_GAMEPLAY_BACKEND","legacy-python-research");
        ConfigureFromEnvironment();
    }
    public static void ConfigureFromEnvironment()
    {
        if(!Requested)return;
        foreach(string name in new[]{"SIGNALS","EVENTS","RULES","COMMANDS","AI","TRIGGERS"})
            Environment.SetEnvironmentVariable("TRAINZLAB_COMPILED_"+name,"own");
        Environment.SetEnvironmentVariable("TRAINZLAB_COMPILED_SESSIONS","1");
        Environment.SetEnvironmentVariable("TRAINZLAB_COMPILED_SAVE2","1");
    }
}
