namespace TrainzLab.Engine.Android;

/// <summary>Game-source-only AppContext alias. Existing ui/gameplay relative
/// lookups read the actual verified app-private content tree, not the Android
/// assembly-loader directory. System.AppContext and assembly loading are untouched.</summary>
public static class AndroidAppContext
{
    private static string? _content;
    public static string BaseDirectory => Volatile.Read(ref _content)
        ?? throw new InvalidOperationException("Verified Android content must be installed before constructing the actual shell.");
    public static void Install(string verifiedRoot)
    {
        string root=Path.GetFullPath(verifiedRoot)+Path.DirectorySeparatorChar;
        if(!Directory.Exists(root))throw new DirectoryNotFoundException(root);
        if(Interlocked.CompareExchange(ref _content,root,null) is {} previous && previous!=root)
            throw new InvalidOperationException("Cannot change the loaded game's content epoch.");
    }
    public static object? GetData(string name)=>System.AppContext.GetData(name);
    public static void SetData(string name,object? data)=>System.AppContext.SetData(name,data);
    public static bool TryGetSwitch(string name,out bool enabled)=>System.AppContext.TryGetSwitch(name,out enabled);
    public static void SetSwitch(string name,bool enabled)=>System.AppContext.SetSwitch(name,enabled);
}
