using System.Globalization;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    // Original tlhdRule::DisplayHTML's private Browser and timeout continuation.
    // The typed context clock replaces the private script wait; it does not
    // publish a fabricated original GS message or use a wall-clock timer.
    private sealed record DirectTimedBrowser83(string SessionId,int RuleIndex,double Due);

    private CompiledSessionEffectResult83 BeginDirectTimedBrowser83(CompiledSessionEffectRequest83 request)
    {
        var p=request.Properties;
        var runtime=compiledSessions83??throw new InvalidOperationException("Timed HTML has no original session runtime.");
        if(!runtime.Sessions.TryGetValue(request.SessionId,out var session))throw new InvalidDataException("Timed HTML has no current source session.");
        int Value(string name,int fallback)
        {
            int value=checked((int)CompiledSessionProperties83.Number(p,name,fallback));
            string variable=CompiledSessionProperties83.Text(p,"v"+name);
            if(variable.Length>0&&session.Statics.TryGetValue("variable:"+variable,out var stored))
                value=checked((int)Convert.ToDouble(stored,CultureInfo.InvariantCulture));
            return value;
        }
        string checkpoint="tlhd-browser:"+request.SessionId+":"+request.RuleIndex;
        var existing=directBrowsers83.Values.FirstOrDefault(b=>b.Timed is{} t&&t.SessionId==request.SessionId&&t.RuleIndex==request.RuleIndex&&b.View.Visible);
        if(existing is not null)return new(true,AwaitCheckpoint:existing.Checkpoint);
        directBrowserCompletions83.Remove(checkpoint);
        int duration=Value("duration",20);
        // Source returns without SetComplete for a negative duration.
        if(duration<0)return new(true,AwaitCheckpoint:checkpoint);
        int canvasWidth=_driverTickerDisplay83[0],canvasHeight=_driverTickerDisplay83[1];
        int width=Math.Clamp(Value("width",canvasWidth/2),canvasWidth/10,9*canvasWidth/10);
        int height=Math.Clamp(Value("height",canvasHeight/2),canvasHeight/10,9*canvasHeight/10);
        int left=Math.Clamp(Value("left",canvasWidth/4),0,canvasWidth-width);
        int top=Math.Clamp(Value("top",canvasHeight/4),0,canvasHeight-height);
        string asset=CompiledSessionProperties83.Text(p,"html-kuid");
        string page=CompiledSessionProperties83.Text(p,"html-page","index")+".html";
        string html=RenderDirectPage83(page,null,asset);
        int id=OpenDirectSessionBrowser83(asset,page,html,[left,top,left+width,top+height],0,[0,0],
            checkpoint:checkpoint,owner:"tlhdRule");
        // DisplayHTML posts its local float argument, even when the static
        // duration0 branch stores86400. Preserve the actual timeout argument.
        directBrowsers83[id].Timed=new(request.SessionId,request.RuleIndex,(float)LastAuthoritativeSubmittedClock+(float)duration);
        compiledSessionsBaseCalls83++;
        return new(true,AwaitCheckpoint:checkpoint);
    }

    private void TickDirectTimedBrowsers83(double clock)
    {
        foreach(var row in directBrowsers83.Values.Where(b=>b.View.Visible&&b.Timed is{} t&&clock>=t.Due).ToArray())
            CloseDirectBrowser83(row.View.Id);
    }

    private void RetireDirectTimedBrowser83(string session,int rule,string className)
    {
        if (className == SessionModeRules98.ControlClass)
        {
            RetireControlMode98(session, rule);
            return;
        }
        if(className==TimetableRule98.Class){RetireTimetableRule98(session,rule);return;}
        if(className is LegacyHtmlRule98.Class or LegacyHtmlRule98.VideoClass)
        {RetireLegacyHtml98(session,rule,className==LegacyHtmlRule98.VideoClass);return;}
        if(className!="tlhdRule")return;
        foreach(var row in directBrowsers83.Values.Where(b=>b.View.Visible&&b.Timed is{} t&&t.SessionId==session&&t.RuleIndex==rule).ToArray())
            CloseDirectBrowser83(row.View.Id);
    }

    private void ValidateDirectTimedBrowser83(DirectTimedBrowser83? timed,SourceSessionBrowser83 view,string? checkpoint)
    {
        if(timed is null)
        {
            if(view.Visible&&view.Owner=="tlhdRule")throw new InvalidDataException("Active timed Browser omitted its source timeout continuation.");
            return; // Older ordinary browsers have no timed owner.
        }
        if(!double.IsFinite(timed.Due)||timed.Due<0||view.Owner!="tlhdRule"||!view.Visible||
            checkpoint!="tlhd-browser:"+timed.SessionId+":"+timed.RuleIndex||
            compiledSessions83?.Catalog.SessionMap.GetValueOrDefault(timed.SessionId)?.Rule(timed.RuleIndex)?.ScriptClass!="tlhdRule")
            throw new InvalidDataException("Timed Browser checkpoint has a foreign source rule, lifetime or deadline.");
    }
}
