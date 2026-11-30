using System.Diagnostics;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Original Base.ja401543:1120 ExtraContentMenu.GetMenuHTML/GetIconHTML.
    // This is a child of MainMenu, like Saved Sessions. It adds no saved enum.
    private bool _browserExtraContent78;
    private int _extraContentTab78;
    private sealed record ExtraContentCatalog78(string Kuid,Dictionary<string,string> Strings,
        Dictionary<string,string> Images);
    private ExtraContentCatalog78? _extraContentCatalog78;
    private string? _extraContentExternalUrl78;
    private Action<string>? _extraContentExternalNavigation78;
    private readonly Dictionary<string,string> _extraContentFrames78=new();
    private const string ExtraContentRegistration78="https://www.auran.com/planetauran/register.php";
    // The original Android glyph owner keeps six-unit spaces here: the
    // account line advance1072.8 produces its measured1068px ink width. The
    // actual original IBrowser component emits0x85 for b/i and0x87 for links.
    // Linked SPACE is3; plain SPACE remains6. Native glyph pixels are shared.
    private const uint ExtraContentFontFlags78=0x85u;
    private const uint ExtraContentLinkFontFlags78=0x87u;
    private static uint ExtraContentRunFlags78(ExtraContentRun78 run)
        =>run.Url is null?ExtraContentFontFlags78:ExtraContentLinkFontFlags78;

    private void LoadExtraContent78()
    {
        string path=Path.Combine(AppContext.BaseDirectory,"ui","browser_extra78_catalog.json");
        if(!File.Exists(path))return;
        var catalog=JsonSerializer.Deserialize<ExtraContentCatalog78>(File.ReadAllText(path));
        if(catalog?.Kuid!="401543:1120")throw new InvalidDataException("Unexpected Extra Content source identity.");
        _extraContentCatalog78=catalog;
    }
    private string ExtraContentString78(string key)
        =>_extraContentCatalog78?.Strings.GetValueOrDefault(key)??"";
    private string ExtraContentImage78(string key)
        =>_extraContentCatalog78?.Images.GetValueOrDefault(key)??"";
    private void OpenExtraContent78()
    {
        if(_extraContentCatalog78 is null)
        { _shellMessage="The Extra Content interface resources are unavailable.";return; }
        _browserSaved=false;_browserPopup=false;_browserSave=null;
        _browserExtraContent78=true;_extraContentTab78=0;_shellMessage="";
    }
    private void CloseExtraContent78()
    {
        _browserExtraContent78=false;_browserPopup=false;_shellMessage="";
        _importedSearchFocus98=false;
        ReleaseImportedPreview98();
    }

    // General's current editor buffers are the actual local inputs. They reset
    // on open/close and are not persistent credentials. No account provider or
    // login success is inferred: both populated buffers select offline guidance.
    private bool ExtraContentHasLocalCredentials78
        =>!string.IsNullOrWhiteSpace(_settingsUsername.Text)&&!string.IsNullOrWhiteSpace(_settingsPassword.Text);
    private string ExtraContentAccess78=>ExtraContentHasLocalCredentials78?"offline":"no-login";
    private string ExtraContentMessage78=>ExtraContentHasLocalCredentials78
        ?ExtraContentString78("err-offline")
        :ExtraContentString78("err-no-login-touch")+ExtraContentString78("err-extra-create-account-touch");

    private sealed record ExtraContentRun78(string Text,string? Url);
    private List<List<ExtraContentRun78>> ExtraContentLines78()
    {
        var result=new List<List<ExtraContentRun78>>();
        foreach(string line in Regex.Split(ExtraContentMessage78,"<br\\s*/?>",RegexOptions.IgnoreCase))
        {
            var runs=new List<ExtraContentRun78>();int position=0;
            foreach(Match match in Regex.Matches(line,"<a\\s+href=['\"]([^'\"]+)['\"]>(.*?)</a>",RegexOptions.IgnoreCase))
            {
                if(match.Index>position)runs.Add(new(WebUtility.HtmlDecode(line[position..match.Index]),null));
                runs.Add(new(WebUtility.HtmlDecode(match.Groups[2].Value),match.Groups[1].Value));
                position=match.Index+match.Length;
            }
            if(position<line.Length)runs.Add(new(WebUtility.HtmlDecode(line[position..]),null));
            result.Add(runs);
        }
        return result;
    }

    private (float Density,int Width,int Height) ExtraContentSpace78(float w,float h)
    {
        float density=2.4f*w/3020f;
        return(density,(int)MathF.Floor(w/density+.0001f),(int)MathF.Floor(h/density+.0001f));
    }
    // Original IBrowser4b29e8 supplies IMG preferred width=authored width+1.
    // Its4b4394 shrink branch removes int(.9+excess*(preferred-min)/elastic)
    // independently from each column. It does not redistribute the rounding
    // remainder. Two fresh native1258-wide runs give header13,159,156,897,16,13
    // and frame13,16,1196,16,13; the resulting table remains four units short.
    private static float[] ExtraContentColumns78(float width,float[] preferred,float[] minimum)
    {
        float preferredWidth=0,minimumWidth=0;
        for(int i=0;i<preferred.Length;i++)
        {preferredWidth+=preferred[i];minimumWidth+=minimum[i];}
        float elastic=preferredWidth-minimumWidth;
        float excess=MathF.Min(elastic,preferredWidth-MathF.Max(width,minimumWidth));
        if(excess>0&&elastic>0)
            for(int i=0;i<preferred.Length;i++)
            {
                float change=preferred[i]-minimum[i];
                if(change>0)preferred[i]-=(int)(.9f+excess*(change/elastic));
            }
        return preferred;
    }
    private static float[] ExtraContentHeaderColumns78(int width)
    {
        float stretch=width-14-159-156-16-16;
        return ExtraContentColumns78(width,new float[]{16,160,157,stretch+1,17,16},
            new float[]{0,159,156,stretch,16,0});
    }
    private static float[] ExtraContentFrameColumns78(int width)
        =>ExtraContentColumns78(width,new float[]{16,17,width-61,17,16},
            new float[]{0,16,width-62,16,0});
    private IEnumerable<(string Id,string Text,string Url,float X,float Y,float W,float H)>
        ExtraContentLinks78(float w,float h)
    {
        var(d,width,height)=ExtraContentSpace78(w,h);var lines=ExtraContentLines78();
        float maxWidth=lines.Count==0?0:lines.Max(line=>line.Sum(run=>_ui!.AndroidTextWidth(run.Text,1,ExtraContentRunFlags78(run))));
        var columns=ExtraContentFrameColumns78(width);
        float x=(columns[0]+columns[1]+BrowserSourceCenteredText78(columns[2],maxWidth))*d,
            y=(156+(height-272)*.2f)*d;
        foreach(var line in lines)
        {
            float cursor=x;
            foreach(var run in line)
            {
                float length=_ui!.AndroidTextWidth(run.Text,d,ExtraContentRunFlags78(run));
                if(run.Url is {} url)
                {
                    string id=url=="live://open-settings/"?"extra78-settings":"extra78-registration";
                    yield return(id,run.Text,url,cursor,y,length,16*d);
                }
                cursor+=length;
            }
            y+=16*d;
        }
    }
    private void ActivateExtraContentLink78(string url)
    {
        if(url=="live://open-settings/"){OpenNativeSettings();return;}
        // This fixed original URL is opened only by the explicit link click.
        // No credential or dynamic URL reaches the desktop shell.
        if(url!=ExtraContentRegistration78)return;
        _extraContentExternalUrl78=url;
        if(_extraContentExternalNavigation78 is {} observer){observer(url);return;}
        try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
        catch(Exception error)when(error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {_shellMessage="The account registration page could not be opened.";}
    }
    private void LayoutExtraContent78(float w,float h)
    {
        var(d,width,height)=ExtraContentSpace78(w,h);
        var header=ExtraContentHeaderColumns78(width);
        for(int i=0;i<2;i++)
        {
            int tab=i;
            AddControl(new UiControl{Id="extra78-tab-"+i,Text=ExtraContentString78(i==0?"tab-download":"tab-upload"),
                X=(header[0]+(i==0?0:header[1]))*d,Y=84*d,W=header[i+1]*d,H=48*d,
                Selected=_extraContentTab78==i,HitOnly=true,OnClick=()=>_extraContentTab78=tab});
        }
        foreach(var link in ExtraContentLinks78(w,h))
        {
            string url=link.Url;
            AddControl(new UiControl{Id=link.Id,Text=link.Text,X=link.X,Y=link.Y,W=link.W,H=link.H,
                HitOnly=true,OnClick=()=>ActivateExtraContentLink78(url)});
        }
        // Source footer: recttop=displayHeight-96, first row8, nested spacing6.
        // Label origin remains a measured HTML table adapter, independently of
        // the exact64-square authored sprite and the source glyph advances.
        float iconX=22*d,iconY=(height-82)*d,labelX=111.3f*d,labelY=(height-66.7f)*d;
        string label=ExtraContentString78("button-exit");
        AddControl(new UiControl{Id="extra78-back",Text=label,X=iconX,Y=iconY,
            W=MathF.Max(64*d,labelX+_ui!.AndroidTextWidth(label,d,ExtraContentFontFlags78)-iconX),
            H=64*d,HitOnly=true,OnClick=CloseExtraContent78});
    }
    private void DrawExtraContent78(float w,float h,bool controls)
    {
        if(_ui is null)return;
        var(d,width,height)=ExtraContentSpace78(w,h);_extraContentFrames78.Clear();
        var header=ExtraContentHeaderColumns78(width);var frame=ExtraContentFrameColumns78(width);
        void Image(string key,float x,float y,float iw,float ih)
            =>DriverImage(ExtraContentImage78(key),x*d,y*d,iw*d,ih*d);
        void Text(float x,float y,string text)=>_ui.AndroidText(x*d,y*d,text,Vector4.One,d,1,1,ExtraContentFontFlags78);
        string title=ExtraContentString78("menu-title");
        _ui.AndroidText(BrowserSourceCenteredText78(width,_ui.AndroidTextWidth(title,1,ExtraContentFontFlags78))*d,
            48*d,title,Vector4.One,d,1,1,ExtraContentFontFlags78);
        for(int i=0;i<2;i++)
        {
            string id="extra78-tab-"+i;
            UiControl? c=controls?_shellControls.FirstOrDefault(c=>c.Id==id):null;
            string key="tab"+(i+1)+(_extraContentTab78==i?"":c is not null&&UiHover(c)?"_over":"_off");
            Image(key,header[0]+(i==0?0:header[1]),84,header[i+1],48);
            _extraContentFrames78[id]=ExtraContentImage78(key);
            if(c is not null)RecordUiButtonPaint(c,UiButtonFeedback(c),ExtraContentImage78(key));
        }
        float topLeft=header[0]+header[1]+header[2],left=frame[0],listLeft=left+frame[1],
            listWidth=frame[2],right=listLeft+listWidth,listHeight=height-272;
        Image("border_top",topLeft,84,header[3],48);
        Image("border_topright",topLeft+header[3],84,header[4],48);
        _ui.Rect(listLeft*d,132*d,listWidth*d,(24+listHeight)*d,new(56/255f,87/255f,101/255f,1));
        Image("border_left",left,132,frame[1],24);
        Image("border_left",left,156,frame[1],listHeight);
        Image("border_right",right,132,frame[3],24);
        Image("border_right",right,156,frame[3],listHeight);
        Image("border_bottomleft",left,156+listHeight,frame[1],16);
        Image("border_bottom",listLeft,156+listHeight,listWidth,16);
        Image("border_bottomright",right,156+listHeight,frame[3],16);
        Text(32,96,ExtraContentString78("tab-download"));
        Text(188,96,ExtraContentString78("tab-upload"));
        var lines=ExtraContentLines78();
        float maxWidth=lines.Count==0?0:lines.Max(line=>line.Sum(run=>_ui.AndroidTextWidth(run.Text,1,ExtraContentRunFlags78(run))));
        float start=(listLeft+BrowserSourceCenteredText78(listWidth,maxWidth))*d,y=(156+listHeight*.2f)*d;
        _ui.BeginClip(listLeft*d,156*d,listWidth*d,listHeight*d);
        foreach(var line in lines)
        {
            float x=start;
            foreach(var run in line)
            {
                uint flags=ExtraContentRunFlags78(run);
                _ui.AndroidText(x,y,run.Text,Vector4.One,d,1,1,flags);
                x+=_ui.AndroidTextWidth(run.Text,d,flags);
            }
            y+=16*d;
        }
        _ui.EndClip();
        var back=controls?_shellControls.FirstOrDefault(c=>c.Id=="extra78-back"):null;
        string backKey=back is not null&&UiDown(back)?"exit_click":back is not null&&UiHover(back)?"exit_over":"exit";
        Image(backKey,22,height-82,64,64);Text(111.3f,height-66.7f,ExtraContentString78("button-exit"));
        _extraContentFrames78["extra78-back"]=ExtraContentImage78(backKey);
        if(back is not null)RecordUiButtonPaint(back,UiButtonFeedback(back),ExtraContentImage78(backKey));
    }

    private void BuildExtraContent78Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Click(string id)=>Step("Extra Content actual click "+id,()=>ShellSyntheticClick(id));
        void Wait(){int frame=0;Step("Extra Content current paint",()=>frame=_shellFrame,()=>_shellFrame-frame>=2);}
        void Check(string name,Func<bool> check)=>Step(name,()=>RecordShellCheck(name,check(),null));
        Step("Extra Content park pointer",()=>{_uiFixturePointer=new(-10,-10);_uiFixtureDown=false;_extraContentExternalNavigation78=_=>{};});
        Check("Extra Content and installed Tutorials are accessible",()=>
            _shellControls.Single(c=>c.Id=="main-content").Enabled&&_shellControls.Single(c=>c.Id=="main-tutorials").Enabled);
        Click("main-content");Wait();
        Check("Extra Content retains MainMenu enum and original account-required local state",()=>
            _shellState==ShellStateKind.MainMenu&&_browserExtraContent78&&!_browserSaved&&ExtraContentAccess78=="no-login");
        Step("Extra Content source account reference capture",()=>CaptureUiReference74("extra78-account-download"));
        Check("Download owns actual active source tab and Upload idle source tab",()=>
            _extraContentFrames78.GetValueOrDefault("extra78-tab-0")==ExtraContentImage78("tab1")&&
            _extraContentFrames78.GetValueOrDefault("extra78-tab-1")==ExtraContentImage78("tab2_off"));
        Click("extra78-tab-1");Wait();
        Check("Upload switches the actual page state and source tab frames",()=>
            _extraContentTab78==1&&_extraContentFrames78.GetValueOrDefault("extra78-tab-0")==ExtraContentImage78("tab1_off")&&
            _extraContentFrames78.GetValueOrDefault("extra78-tab-1")==ExtraContentImage78("tab2"));
        Step("Extra Content upload reference capture",()=>CaptureUiReference74("extra78-account-upload"));
        Click("extra78-settings");Wait();
        Check("Source settings link opens actual General and retains page child",()=>_shellSettingsOpen&&_settingsTab==0&&_browserExtraContent78);
        Step("Extra Content Settings passive background capture",()=>CaptureUiReference74("extra78-settings"));
        Click("settings-cancel");Wait();
        Check("Settings return restores current Extra Content tab and local empty input state",()=>
            !_shellSettingsOpen&&_browserExtraContent78&&_extraContentTab78==1&&ExtraContentAccess78=="no-login");
        Click("extra78-registration");
        Check("Registration click selects only the exact fixed source HTTPS URL",()=>_extraContentExternalUrl78==ExtraContentRegistration78);
        Step("Explicit transient populated editor adapter",()=>{_settingsUsername.InsertText("fixture");_settingsPassword.InsertText("fixture");});Wait();
        Check("Populated transient fields select honest offline status without authenticated actions",()=>
            ExtraContentAccess78=="offline"&&!_shellControls.Any(c=>c.Id is "extra78-settings" or "extra78-registration"));
        Step("Extra Content source offline reference capture",()=>CaptureUiReference74("extra78-offline-upload"));
        Step("Clear transient editor fixture",ResetSettingsEditors);Click("extra78-back");Wait();
        Check("Back returns to the five tile MainMenu",()=>!_browserExtraContent78&&_shellState==ShellStateKind.MainMenu&&_shellControls.Any(c=>c.Id=="main-content"));
        Step("Extra Content clear scenario observer",()=>{_extraContentExternalNavigation78=null;_uiFixturePointer=null;_uiFixtureDown=null;});
    }
}
