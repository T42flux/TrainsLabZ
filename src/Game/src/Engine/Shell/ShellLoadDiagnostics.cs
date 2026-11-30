namespace TrainzLab.Engine;

/// <summary>Keep the complete loader failure in diagnostics, not the player band.</summary>
public static class ShellLoadDiagnostics
{
    public static void Report(string routeId, string sourceIdentity, string stage, Exception error)
    {
        string diagnostic = $"shell-load: route={routeId}; session={sourceIdentity}; stage={stage}" +
            Environment.NewLine + error;
        DebugLog.Add(DebugSeverity.Error, "shell-load", diagnostic);
        // Android does not enter Program.Main or its desktop console-capture setup.
        // Write explicitly so a caught background exception still reaches logcat.
        Console.Error.WriteLine(diagnostic);
    }
}
