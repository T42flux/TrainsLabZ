using System.Text.Json;

namespace TrainzLab.Engine;

public sealed record SourceSessionBrowser83(int Id,bool Visible,int[] Rect,string Title,int Style,
    int[] Buttons,bool CloseEnabled,bool ScrollEnabled,int[]? Grow,bool FitHeight,int ScrollRevision,
    int Version,string Asset,string File,string Html,IReadOnlyDictionary<string,string> Images,string? Owner);

public sealed partial class GslHost
{
    public IReadOnlyList<SourceSessionBrowser83> SessionBrowsers83 {get;private set;}=[];

    // Called by the common frame parser for init, normal/paused frames and
    // restore replies. Absence means an older unrelated reply, not an empty UI.
    private void ParseSessionBrowser83(JsonElement root)
    {
        if(!root.TryGetProperty("sessionBrowsers83",out var rows))return;
        static int[] Words(JsonElement e)=>e.EnumerateArray().Select(x=>x.GetInt32()).ToArray();
        var next=new List<SourceSessionBrowser83>();
        foreach(var r in rows.EnumerateArray())
        {
            int[] rect=Words(r.GetProperty("rect")),buttons=Words(r.GetProperty("buttons"));
            if(rect.Length!=4||rect[2]<=rect[0]||rect[3]<=rect[1]||buttons.Length!=2)
                throw new InvalidDataException("Original session Browser has invalid native window fields.");
            next.Add(new(r.GetProperty("id").GetInt32(),r.GetProperty("visible").GetBoolean(),rect,
                r.GetProperty("title").GetString()??"",r.GetProperty("style").GetInt32(),buttons,
                r.GetProperty("closeEnabled").GetBoolean(),r.GetProperty("scrollEnabled").GetBoolean(),
                r.TryGetProperty("grow",out var grow)&&grow.ValueKind==JsonValueKind.Array?Words(grow):null,
                r.GetProperty("fitHeight").GetBoolean(),r.GetProperty("scrollRevision").GetInt32(),
                r.GetProperty("version").GetInt32(),r.GetProperty("asset").GetString()!,r.GetProperty("file").GetString()!,
                r.GetProperty("html").GetString()!,r.GetProperty("images").EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.GetString()!),
                r.GetProperty("owner").GetString()));
        }
        SessionBrowsers83=next;
    }

    public bool SessionBrowser83(string operation,int browser,out string? error,string? value=null)
    {
        error=null;
        try
        {
            // Fence older frame publications before accepting a synchronous
            // UI event. The source message is pumped by the normal GSContext;
            // this operation never advances its clock or physics.
            double deadline=Now()+15;
            while(_frameInFlight&&_available&&Now()<deadline)
            {Poll();if(_frameInFlight)_nativeDriverTraffic.WaitOne(TimeSpan.FromMilliseconds(2));}
            if(!_available)throw new InvalidOperationException("The script runtime is unavailable.");
            if(_frameInFlight)throw new TimeoutException("The previous script frame did not complete before Session Instructions.");
            Poll();int request=NextId();RememberCurrentNativeControlIdentities(request);
            string reply=RequestSync(JsonSerializer.Serialize(new{id=request,cmd="session-browser83",operation,browser,value}),
                "original session Browser",15);
            using var document=JsonDocument.Parse(reply);var row=document.RootElement;
            if(!row.GetProperty("ok").GetBoolean())
            {error=row.GetProperty("error").GetString();return false;}
            Poll();ParseFrame(reply);return true;
        }
        catch(Exception failure)when(failure is IOException or InvalidOperationException or TimeoutException or JsonException)
        {error=failure.Message;return false;}
    }
}
