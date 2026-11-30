namespace TrainzLab.Engine;

/// <summary>fix-20261103 diagnostic: console-only session trigger/stop tracing.</summary>
internal static class FixTrace20261103
{
    private static readonly HashSet<string> Seen=new(StringComparer.Ordinal);
    private static readonly Dictionary<string,int> Counts=new(StringComparer.Ordinal);
    public static void Once(string key,string message){lock(Seen){if(!Seen.Add(key))return;}Console.WriteLine("fix-session: "+message);}
    public static void Limited(string key,string message,int maximum=25)
    {lock(Seen){Counts.TryGetValue(key,out int n);if(n>=maximum)return;Counts[key]=n+1;}Console.WriteLine("fix-session: "+message);}
}
