namespace TrainzLab.Engine;

internal static class SessionCleanup93
{
    // Cleanup failures must be observable, but one failed release must not
    // prevent the remaining owners from releasing or strand the menu transition.
    internal static bool Run(string name,Action action,Action<string,Exception> failed)
    {
        try{action();return true;}
        catch(Exception error){failed(name,error);return false;}
    }
}
