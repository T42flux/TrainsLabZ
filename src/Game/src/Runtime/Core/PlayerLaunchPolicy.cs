namespace TrainzLab.Runtime.Core;

/// <summary>Explicit standalone-player boundary. Research tools remain separate;
/// accepting a launch never enables an interpreter or an automatic fallback.</summary>
public static class PlayerLaunchPolicy
{
    public static void ValidateBackend(string? backend)
    {
        if(backend?.Trim().ToLowerInvariant() is not (null or "" or "csharp" or "compiled"))
            throw new NotSupportedException("This player uses C# gameplay only. Interpreter/research backends are not included in this entry point.");
    }

    public static void Validate(string[] arguments,string? backend)
    {
        ArgumentNullException.ThrowIfNull(arguments);ValidateBackend(backend);
        foreach(string argument in arguments)
        {
            if(IsResearchOption(argument))
                throw new NotSupportedException("Research option is not available in the standalone player: "+argument);
        }
    }

    private static bool IsResearchOption(string argument)
        =>argument.StartsWith("--vm-",StringComparison.Ordinal)||
          argument.StartsWith("--native-",StringComparison.Ordinal)||
          argument.StartsWith("--vehicle-integrity-",StringComparison.Ordinal)||
          argument.StartsWith("--save-continuation-",StringComparison.Ordinal)||
          argument.StartsWith("--",StringComparison.Ordinal)&&
              (argument.EndsWith("-check",StringComparison.Ordinal)||argument.EndsWith("-test",StringComparison.Ordinal)||
               argument.EndsWith("-audit",StringComparison.Ordinal))||
          argument is "--legacy-python-research" or "--ja-check" or "--scan-db" or "--selftest" or "--shell-scenario";
}
