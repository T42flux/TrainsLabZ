using System.Text.Json;

namespace TrainzLab.Engine;

public sealed record GslAchievementBrowser83(int Id,int[] Rect,string Title,int Style,
    bool Scroll,bool CloseEnabled,int[] Buttons,bool Visible,string Html,
    Dictionary<string,Dictionary<string,JsonElement>> Elements,Dictionary<string,string> Images);

public sealed partial class GslHost
{
    private string? achievementStorePath83;
    private string? achievementContext83;
    private int achievementReplyRequest83;
    public IReadOnlyList<GslAchievementBrowser83> AchievementBrowsers83 {get;private set;}=[];
    public bool HasGameplayAchievements83=>achievementContext83 is not null;

    private void AppendAchievementInit83(System.Text.StringBuilder sb)
    {
        if(achievementStorePath83 is null)return;
        sb.Append(",\"achievement_store83\":").Append(JsonSerializer.Serialize(achievementStorePath83));
    }
    /// <summary>Adopt only a current request's context. An old asynchronous
    /// frame cannot replace a restored VM's nonce or its Browser references.</summary>
    private void ObserveAchievementReply83(string reply)
    {
        using var doc=JsonDocument.Parse(reply);var root=doc.RootElement;
        if(!root.TryGetProperty("achievementContext83",out var encoded))return;
        if(!root.TryGetProperty("ok",out var ok)||ok.ValueKind!=JsonValueKind.True)return;
        int request=root.GetProperty("id").GetInt32();
        if(request<achievementReplyRequest83)return;
        string context=encoded.GetString()??"";
        if(request<=0||context.Length!=32||context.Any(c=>!Uri.IsHexDigit(c)))
            throw new InvalidDataException("Invalid gameplay Achievements context.");
        var browsers=root.GetProperty("achievementBrowsers83").EnumerateArray().Select(b=>
            new GslAchievementBrowser83(b.GetProperty("id").GetInt32(),
                b.GetProperty("rect").Deserialize<int[]>()??[],b.GetProperty("title").GetString()??"",
                b.GetProperty("style").GetInt32(),SourceBoolean83(b.GetProperty("scroll")),
                SourceBoolean83(b.GetProperty("closeEnabled")),b.GetProperty("buttons").Deserialize<int[]>()??[],
                SourceBoolean83(b.GetProperty("visible")),b.GetProperty("html").GetString()??"",
                b.GetProperty("elements").Deserialize<Dictionary<string,Dictionary<string,JsonElement>>>()??[],
                b.GetProperty("images").Deserialize<Dictionary<string,string>>()??[])).ToArray();
        if(browsers.Length>2||browsers.Select(b=>b.Id).Distinct().Count()!=browsers.Length||
            browsers.Any(b=>b.Id<=0||b.Rect is not{Length:4}||b.Buttons is not{Length:2}||b.Buttons.Any(s=>s is <0 or >6)||
                b.Rect[2]<b.Rect[0]||b.Rect[3]<b.Rect[1]||b.Html is null||b.Html.Length>2*1024*1024||
                b.Images is null||b.Elements is null))
            throw new InvalidDataException("Malformed gameplay Achievements Browser graph.");
        achievementContext83=context;achievementReplyRequest83=request;AchievementBrowsers83=browsers;
    }
    // The original script setter stores its bool argument as an integer;
    // untouched constructor fields are JSON booleans. Admit only those two forms.
    private static bool SourceBoolean83(JsonElement value)=>value.ValueKind switch
    {
        JsonValueKind.True=>true,JsonValueKind.False=>false,
        JsonValueKind.Number when value.TryGetInt32(out int v)&&v is 0 or 1=>v==1,
        _=>throw new InvalidDataException("Invalid original Browser boolean.")
    };
    /// <summary>Called by the actual Game owner only after its native/VM
    /// candidate has been accepted. Global progress is not a session snapshot.</summary>
    public void AdoptGameplayAchievements83()
    {
        if(achievementStorePath83 is null)return;
        if(!Available||achievementContext83 is null)
            throw new InvalidOperationException("Gameplay Achievements candidate has no current context.");
        string reply=RequestSync(JsonSerializer.Serialize(new{id=NextId(),cmd="achievement-adopt83",context=achievementContext83}),
            "gameplay Achievements adoption",15);
        RequireAchievementSuccess83(reply);
    }
    public void SendAchievementBrowserEvent83(int browser,string major,string minor)
    {
        if(!Available||achievementContext83 is null||
            !AchievementBrowsers83.Any(b=>b.Id==browser&&b.Visible))
            throw new InvalidOperationException("Gameplay award has no current visible Browser.");
        string reply=RequestSync(JsonSerializer.Serialize(new{id=NextId(),cmd="achievement-event83",
            context=achievementContext83,browser,major,minor}),"gameplay award input",15);
        RequireAchievementSuccess83(reply);
    }
    private static void RequireAchievementSuccess83(string reply)
    {
        using var doc=JsonDocument.Parse(reply);var root=doc.RootElement;
        if(!root.TryGetProperty("ok",out var ok)||ok.ValueKind!=JsonValueKind.True)
            throw new InvalidDataException("Gameplay Achievements refused: "+
                (root.TryGetProperty("error",out var error)?error.GetString():"missing acknowledgement"));
    }
}
