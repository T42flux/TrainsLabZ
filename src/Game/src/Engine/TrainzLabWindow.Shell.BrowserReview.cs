using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void QueueBrowserReviewAcceptance(
        Action<string,Action?,Func<bool>?,int> step,
        Action<string> capture,
        Action<string,Func<bool>,Func<string>?> check)
    {
        int start=0;
        void Step(string name,Action action)=>step(name,action,null,900);
        void Wait()=>step("draw browser review state",()=>start=_shellFrame,
            ()=>_shellFrame-start>=2,900);
        void Click(string id){Step("activate "+id,()=>ShellSyntheticClick(id));Wait();}
        UiControl? Ctl(string id)=>_shellControls.FirstOrDefault(c=>c.Id==id);
        bool Near(float a,float b)=>MathF.Abs(a-b)<.05f;
        Vector2 Centre(string id)
        {
            var a=_browserActions[id];return new(a.IconX+a.Size/2,a.IconY+a.Size/2);
        }
        void ReleaseAway()
        {
            _uiFixturePointer=new Vector2(ShellUiW/2,60*ShellUiW/1600);
            _uiFixtureDown=false;
            HandleUiPointer(UiPointer,false,false);
        }
        Step("start browser review on the real main menu",()=>
        {
            _browserSaved=false;_browserPopup=false;_shellSettingsOpen=false;
            _uiFixturePointer=new Vector2(1,1);_uiFixtureDown=false;
            SetShellState(ShellStateKind.MainMenu,"browser-review");
        });Wait();capture("browser-review-main");
        check("Tutorials, Railyard and Extra Content have actual menu consumers",()=>
            Ctl("main-tutorials") is {Enabled:true,OnClick:not null}&&
            new[]{"main-routes","main-saved","main-railyard","main-content"}.All(id=>Ctl(id) is {Enabled:true}),null);
        Step("hover the measured main menu button",()=>
        {
            var c=Ctl("browser-menu")!;_uiFixturePointer=new(c.X+c.W/2,c.Y+c.H/2);_uiFixtureDown=false;
        });Wait();capture("browser-review-header-hover");
        Step("press the measured main menu button",()=>
        {
            _uiFixtureDown=true;HandleUiPointer(UiPointer,true,true);
        });Wait();capture("browser-review-header-pressed");
        check("main menu press is routed through its displayed frame",()=>Ctl("browser-menu") is {} c && UiDown(c),null);
        Step("cancel the main menu press away from the frame",ReleaseAway);Wait();
        check("main menu release outside cancels popup activation",()=>!_browserPopup && _uiPressedControl is null,null);
        Click("main-routes");capture("browser-review-routes");
        check("route full sprites use measured quads at the matched width",()=>
        {
            float k=ShellUiW/1600f;
            return _browserActions.TryGetValue("routes-back",out var back) &&
                _browserActions.TryGetValue("routes-sessions",out var next) &&
                _browserActions.TryGetValue("routes-quick",out var quick) &&
                Near(back.IconX,27*k) && Near(back.IconY,ShellUiH-119*k) && Near(back.Size,81*k) &&
                Near(next.IconX,ShellUiW-141*k) && Near(next.IconY,ShellUiH-119*k) && Near(next.Size,81*k) &&
                Near(quick.IconX,ShellUiW-141*k) && Near(quick.IconY,.63f*ShellUiH-4.69f*k) && Near(quick.Size,81*k);
        },()=>string.Join(" | ",_browserActions.Where(p=>p.Key.StartsWith("routes-"))
            .Select(p=>$"{p.Key}={p.Value.IconX:F2},{p.Value.IconY:F2},{p.Value.Size:F2}")));
        check("route hit unions cover full icon and the label",()=>
            new[]{"routes-back","routes-sessions","routes-quick"}.All(id=>
            {
                var a=_browserActions[id];var c=Ctl(id);
                return c is not null && ReferenceEquals(UiControlAt(Centre(id)),c) &&
                    ReferenceEquals(UiControlAt(new(a.IconX+.1f,a.IconY+.1f)),c) &&
                    ReferenceEquals(UiControlAt(new(a.IconX+a.Size-.1f,a.IconY+a.Size-.1f)),c) &&
                    ReferenceEquals(UiControlAt(new(a.TextX+2,a.TextY+5)),c);
            }),null);
        foreach(string id in new[]{"routes-back","routes-sessions","routes-quick"})
        {
            string action=id;
            Step("hover "+action,()=>{_uiFixturePointer=Centre(action);_uiFixtureDown=false;});Wait();
            check(action+" hover reaches its displayed icon",()=>Ctl(action) is {} c && UiHover(c),null);
            capture("browser-review-"+action+"-hover");
            Step("press "+action,()=>
            {
                _uiFixturePointer=Centre(action);_uiFixtureDown=true;
                HandleUiPointer(UiPointer,true,true);
            });Wait();
            check(action+" press reaches its displayed icon",()=>Ctl(action) is {} c && UiDown(c),null);
            capture("browser-review-"+action+"-pressed");
            Step("drag and release away from "+action,ReleaseAway);Wait();
            check(action+" release outside cancels activation",()=>
                _shellState==ShellStateKind.Routes && _uiPressedControl is null,null);
        }
        // Real common press/release routing, not direct invocation of OnClick.
        Step("release Sessions on its displayed icon",()=>
        {
            _uiFixturePointer=Centre("routes-sessions");_uiFixtureDown=true;
            HandleUiPointer(UiPointer,true,true);_uiFixtureDown=false;
            HandleUiPointer(UiPointer,false,false);
        });Wait();capture("browser-review-sessions");
        check("Sessions release opens real registered route sessions",()=>
            _shellState==ShellStateKind.Sessions && _shellSessions.Count>0 &&
            _shellControls.Count(c=>c.Id.StartsWith("session-"))==_shellSessions.Count,null);
        check("session actions share the measured route sprite anchors",()=>
        {
            float k=ShellUiW/1600f;
            return _browserActions.TryGetValue("sessions-back",out var back) &&
                _browserActions.TryGetValue("sessions-drive",out var drive) &&
                Near(back.IconX,27*k) && Near(drive.IconX,ShellUiW-141*k) &&
                Near(back.IconY,ShellUiH-119*k) && Near(drive.IconY,back.IconY) &&
                Near(back.Size,81*k) && Near(drive.Size,81*k);
        },null);
        check("Surveyor actions stay explicitly disabled",()=>
            Ctl("browser-create") is {Enabled:false} && Ctl("browser-edit") is {Enabled:false},null);
        Click("sessions-back");Click("routes-back");Click("main-saved");
        capture("browser-review-saved");
        check("saved actions retain their separately measured left-icon layout",()=>
        {
            float k=ShellUiW/1600f;
            return _browserActions.TryGetValue("saved-back",out var back) &&
                _browserActions.TryGetValue("saved-resume",out var resume) &&
                Near(back.IconX,33*k) && Near(back.IconY,ShellUiH-144*k) && Near(back.Size,80*k) &&
                Near(resume.IconX,ShellUiW-334*k) && Near(resume.IconY,back.IconY) && Near(resume.Size,80*k) &&
                resume.TextX>resume.IconX+resume.Size;
        },null);
        check("unselected saved actions remain disabled",()=>
            _browserSave is null && Ctl("saved-resume") is {Enabled:false} && Ctl("saved-delete") is {Enabled:false},null);
        Click("saved-back");Click("browser-menu");Click("main-settings");
        capture("browser-review-settings");
        check("rendered raised settings footer has the original plateau",()=>
        {
            var frame=R10Capture("browser-review-settings");if(frame is null)return false;
            float k=frame.Width/1600f,dy=.11f*(frame.Height-763*k);
            int x=(int)MathF.Round(1095*k),top=-1;
            for(int y=(int)MathF.Round(658*k+dy);y<(int)MathF.Round(716*k+dy);y++)
            {
                var(r,g,b)=frame.At(x,y);
                if(r>=g*.93f && r>=b*.85f){top=y;break;}
            }
            return top>=0 && MathF.Abs(top-(669*k+dy))<=2*k;
        },null);
        Click("settings-cancel");
        Step("release browser review fixture pointer",()=>{_uiFixturePointer=null;_uiFixtureDown=null;});
    }
}
