using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed record SourceAchievements78(string Html,int[] Rect,string Title,
    Dictionary<string,Dictionary<string,string>> Elements,Dictionary<string,string> Images,
    SourceAchievementAward78? Award=null,bool MainVisible=true);
public sealed record SourceAchievementAward78(string Html,int[] Rect,Dictionary<string,string> Images,bool CloseEnabled);

// The native menu exists before a World. This isolated VM executes the same
// installed Library bodies and local Soup owner without constructing a train.
internal interface IAchievementsHost83 : IDisposable
{
    SourceAchievements78? Request(string action, int width, int height, string? url = null);
}

#if !TRAINZLAB_PLAYER
internal sealed class SourceAchievementsHost78:IAchievementsHost83
{
    private readonly Process _process;
    private readonly Task<string> _stderr;
    private int _id;
    public SourceAchievementsHost78(string sidecar,string assets,string store)
    {
        CompiledGameplayBackend83.RequireLegacyPythonResearch119("The legacy Achievements sidecar");
        string script=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(sidecar))!,"native_achievements78.py");
        if(!File.Exists(script))throw new FileNotFoundException("Original Achievements UI VM is missing.",script);
        string executable=RuntimePaths.PythonExecutable(Path.GetDirectoryName(script))??"python";
        var start=new ProcessStartInfo(executable){WorkingDirectory=Path.GetDirectoryName(script)!,UseShellExecute=false,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true,
            StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=Encoding.UTF8};
        foreach(string arg in new[]{"-B","-X","utf8",script,"--serve","--assets",Path.GetFullPath(assets),"--store",Path.GetFullPath(store)})start.ArgumentList.Add(arg);
        _process=Process.Start(start)??throw new IOException("The Achievements UI VM could not start.");
        CompiledGameplayBackend83.RecordInterpreterProcessStarted119();
        _process.StandardInput.NewLine="\n";_stderr=_process.StandardError.ReadToEndAsync();
    }
    public SourceAchievements78? Request(string action,int width,int height,string? url=null)
    {
        int id=++_id;
        _process.StandardInput.WriteLine(JsonSerializer.Serialize(new{id,action,size=new[]{width,height},url}));_process.StandardInput.Flush();
        var pending=_process.StandardOutput.ReadLineAsync();
        string reply=pending.WaitAsync(TimeSpan.FromSeconds(15)).GetAwaiter().GetResult()??throw new IOException("Achievements UI VM exited: "+(_stderr.IsCompletedSuccessfully?_stderr.Result:""));
        using var document=JsonDocument.Parse(reply);var value=document.RootElement;
        if(value.GetProperty("id").GetInt32()!=id)throw new InvalidDataException("Achievements UI reply identity differs.");
        if(!value.GetProperty("ok").GetBoolean())throw new InvalidOperationException(value.GetProperty("error").GetString());
        if(value.GetProperty("closed").GetBoolean())return null;
        return new(value.GetProperty("html").GetString()!,value.GetProperty("rect").EnumerateArray().Select(x=>x.GetInt32()).ToArray(),
            value.GetProperty("title").GetString()!,
            JsonSerializer.Deserialize<Dictionary<string,Dictionary<string,string>>>(value.GetProperty("elements").GetRawText())!,
            JsonSerializer.Deserialize<Dictionary<string,string>>(value.GetProperty("images").GetRawText())!,
            value.TryGetProperty("award",out var award)&&award.ValueKind==JsonValueKind.Object?
                new(award.GetProperty("html").GetString()!,award.GetProperty("rect").EnumerateArray().Select(x=>x.GetInt32()).ToArray(),
                    JsonSerializer.Deserialize<Dictionary<string,string>>(award.GetProperty("images").GetRawText())!,award.GetProperty("closeEnabled").GetBoolean()):null,
            !value.TryGetProperty("mainVisible",out var visible)||visible.GetBoolean());
    }
    public void Dispose()
    {
        try{_process.StandardInput.Close();if(!_process.WaitForExit(1000)){_process.Kill();_process.WaitForExit(1000);}}
        catch(Exception error)when(error is InvalidOperationException or IOException){}
        finally{_process.Dispose();}
    }
}
#endif
