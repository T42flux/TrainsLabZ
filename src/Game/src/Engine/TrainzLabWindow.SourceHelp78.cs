using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Original MenuBar3a006c creates23d31c, loading Surveyor/DlgHelpSearch.txt.
    // This generic Help search component also belongs to Simulator/Loading.
    // Installed mobile cursor setter68ebf4 is bx lr for both7 and0.
    private bool _sourceHelpOpen78,_sourceHelpFocused78,_sourceHelpPointer78,_sourceHelpDirty78;
    private readonly NativeSettingsEditor _sourceHelpEditor78=new(false);
    private float _sourceHelpScroll78;
    private string? _sourceHelpExternalUrl78;
    private Action<string>? _sourceHelpExternalNavigation78;
    private const string SourceHelpBase78="http://game.ts2009.com/help.php?text=";
    private bool SourceHelpPage78=>BrowserPage||_shellState is ShellStateKind.Loading or ShellStateKind.Railyard;
    private bool SourceHelpOwnsInput78=>_sourceHelpOpen78&&_sourceHelpFocused78&&SourceHelpPage78&&
        !_shellSettingsOpen&&!_browserDeleteConfirm;

    private void SetSourceHelpMode78(bool open)
    {
        _sourceHelpOpen78=open;_sourceHelpFocused78=open;_sourceHelpPointer78=false;
        _sourceHelpDirty78=false;_sourceHelpScroll78=0;_sourceHelpEditor78.Clear();
        _uiPressedControl=_uiPressActivatedControl=null;
    }
    private (float X,float Y,float W,float H,float Density) SourceHelpRect78(float w,float h)
    {
        float d=_shellState==ShellStateKind.Loading?NativeLoadingLayout74.Density(MobileUiMetricHeight87(h)):BrowserSourceSpace78(w,h).Density;
        // Borderless160x24 window, right-aligned; radio bottom31 plus5.
        // Exact native EDIT object is local4,2..158,22.
        return(w-156*d,38*d,154*d,20*d,d);
    }
    private void LayoutSourceHelp78(float w,float h)
    {
        if(!_sourceHelpOpen78||!SourceHelpPage78||_browserDeleteConfirm)return;
        var r=SourceHelpRect78(w,h);
        AddControl(new UiControl{Id="source-help-edit78",Text="",X=r.X,Y=r.Y,W=r.W,H=r.H,HitOnly=true,
            OnClick=()=>_sourceHelpFocused78=true});
    }
    private bool HandleSourceHelpText78(string text)
    {
        if(!SourceHelpOwnsInput78)return false;
        _sourceHelpEditor78.InsertText(text);
        if(_sourceHelpEditor78.LastNotification==0x6c)_sourceHelpDirty78=true;
        return true;
    }
    private bool HandleSourceHelpKey78(Keys key,bool control=false,bool shift=false)
    {
        if(!SourceHelpOwnsInput78)return false;
        if(key==Keys.Escape){SetSourceHelpMode78(false);return true;}
        var mapped=SettingsEditorDesktopKey(key,control,shift);
        if(!mapped.Mapped)return false;
        int before=_sourceHelpEditor78.ByteLength;
        _sourceHelpEditor78.ApplySourceKey(mapped.Code,mapped.Flags);
        if(_sourceHelpEditor78.LastNotification==0x6c||_sourceHelpEditor78.ByteLength!=before)_sourceHelpDirty78=true;
        if(_sourceHelpEditor78.LastNotification==0x6d)SubmitSourceHelp78();
        return true;
    }
    // Actual23cbb0 ignores hover changes after the first EDIT0x6c notice;
    // otherwise it replaces the topic and selects the whole source string.
    private void SetSourceHelpTopic78(string topic)
    {
        if(!_sourceHelpOpen78||_sourceHelpDirty78)return;
        _sourceHelpEditor78.Clear();_sourceHelpEditor78.InsertText(topic);
        _sourceHelpEditor78.SetCaret(0);_sourceHelpEditor78.SetCaret(_sourceHelpEditor78.ByteLength,true);
    }
    private void SubmitSourceHelp78()
    {
        // Original23ce6c tokenizes on SPACE and joins with+, dispatches227528,
        // then closes via3a01d8(0). The fixed base comes from69d56c global+4.
        // URI escaping is the desktop adapter for explicit user-entered text.
        string[] tokens=_sourceHelpEditor78.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(tokens.Length>0)
        {
            string url=SourceHelpBase78+string.Join("+",tokens.Select(Uri.EscapeDataString));
            var uri=new Uri(url,UriKind.Absolute);
            if(uri.Scheme=="http"&&uri.Host=="game.ts2009.com"&&uri.AbsolutePath=="/help.php")
            {
                _sourceHelpExternalUrl78=url;
                if(_sourceHelpExternalNavigation78 is{} observer)observer(url);
                else OpenBrowserWebsite93(url,"The help page could not be opened.");
            }
        }
        SetSourceHelpMode78(false);
    }
    private int SourceHelpPointerIndex78(Vector2 point)
    {
        var r=SourceHelpRect78(ShellUiW,ShellUiH);float local=(point.X-r.X)/r.Density-5-_sourceHelpScroll78;
        var positions=_sourceHelpEditor78.Boundaries();float previous=0;
        for(int i=1;i<positions.Count;i++)
        {
            float next=_ui!.AndroidTextWidth(_sourceHelpEditor78.PrefixAt(positions[i]),1,0x101);
            if(local<(previous+next)*.5f)return positions[i-1];previous=next;
        }
        return _sourceHelpEditor78.ByteLength;
    }
    private bool HandleSourceHelpPointer78(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(!_sourceHelpOpen78||!SourceHelpPage78||_shellSettingsOpen||_browserDeleteConfirm)
        {_sourceHelpPointer78=false;return false;}
        if(pressed)
        {
            if(hit?.Id!="source-help-edit78")
            {_sourceHelpFocused78=false;_sourceHelpPointer78=false;return false;}
            _sourceHelpFocused78=_sourceHelpPointer78=true;_uiPressedControl=null;
            _sourceHelpEditor78.SetCaret(SourceHelpPointerIndex78(point));
        }
        if(!_sourceHelpPointer78)return false;
        if(!pressed)_sourceHelpEditor78.SetCaret(SourceHelpPointerIndex78(point),true);
        if(!down)_sourceHelpPointer78=false;
        _shellClickConsumed=true;return true;
    }
    private void DrawSourceHelp78(float w,float h,bool controls=true)
    {
        if(!_sourceHelpOpen78||!SourceHelpPage78||_browserDeleteConfirm||_ui is null)return;
        var r=SourceHelpRect78(w,h);float d=r.Density;
        // Actual complete IEditBox paint emits36 vertices: object rect expanded
        // by4 per side,16x16 background-well with8 rigid borders, RGBA1.
        SkinSlice("hud_background-well.png",r.X-4*d,r.Y-4*d,r.W+8*d,r.H+8*d,
            0,0,16,16,8,8,8,8,d);
        bool focused=controls&&SourceHelpOwnsInput78;var editor=_sourceHelpEditor78;
        float prefix=_ui.AndroidTextWidth(editor.PrefixAt(editor.Cursor),1,0x101),right=r.W/d-20;
        if(prefix+_sourceHelpScroll78>right||editor.Cursor==editor.ByteLength)_sourceHelpScroll78=Math.Min(0,right-prefix);
        else if(prefix+_sourceHelpScroll78<0)_sourceHelpScroll78=Math.Min(0,10-prefix);
        float x=r.X+(5+_sourceHelpScroll78)*d,y=r.Y+(r.H/d-16)*.5f*d;
        _ui.BeginClip(r.X,r.Y,r.W,r.H);
        if(focused&&editor.HasSelection)
        {
            float first=_ui.AndroidTextWidth(editor.PrefixAt(editor.SelectionStart),1,0x101),
                last=_ui.AndroidTextWidth(editor.PrefixAt(editor.SelectionEnd),1,0x101);
            _ui.Rect(x+(first-1)*d,y,(last-first)*d,16*d,new(.3f,.6f,1,1));
        }
        _ui.AndroidText(x,y,editor.DisplayText,Vector4.One,d,1,1,0x101);
        if(focused&&!editor.HasSelection&&NativeSettingsEditor.CaretVisible((float)_shellWall.Elapsed.TotalSeconds))
            _ui.Rect(x+(prefix-1)*d,y,d,16*d,Vector4.One);
        _ui.EndClip();
    }
    private void DrawSourceHelpRadio78(UiControl? c,float w,float h)
    {
        float d=SourceHelpRect78(w,h).Density;
        float x=c?.X??w-47*d,y=c?.Y??5*d,size=c?.W??26*d;
        var paint=NativeUiRadioFeedback.Evaluate(c?.Enabled??true,
            c is not null&&(_sourceHelpOpen78||_driverHelpOpen&&c.Id=="browser-help"||UiDown(c)),
            c is null?0u:UiPointerState(c),true);
        if(c is not null)_uiRadioFeedbackDrawn[c.Id]=paint;
        string file=paint.BaseFrame==1?"hud_native_help6261_frame1.png":"hud_native_help6261_frame0.png";
        var tint=new Vector4(paint.Grey,paint.Grey,paint.Grey,1);
        if(paint.BaseAdditive&&Art(file)is{} image)_ui!.ImageAdditive(image,x,y,size,size,tint);
        else DriverImage(file,x,y,size,size,tint);
        if(paint.HoverFrame&&Art("hud_native_help6261_frame2.png")is{} glow)
        {
            if(paint.Additive)_ui!.ImageAdditive(glow,x,y,size,size,Vector4.One);
            else _ui!.Image(glow,x,y,size,size,Vector4.One);
        }
        if(c is not null)RecordUiButtonPaint(c,UiButtonFeedback(c),file);
    }
    private void BuildSourceHelp78Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Click(string id)=>Step("Help actual click "+id,()=>ShellSyntheticClick(id));
        void Wait(){int frame=0;Step("Help current layout",()=>frame=_shellFrame,()=>_shellFrame-frame>=2);}
        void Check(string name,Func<bool> pass)=>Step(name,()=>RecordShellCheck(name,pass(),null));
        Step("Help explicit external navigation observer",()=>{_uiFixturePointer=new(-10,-10);_uiFixtureDown=false;_sourceHelpExternalNavigation78=_=>{};});
        Click("browser-help");Wait();Click("hud-help-2");Wait();
        Check("Help opens actual source search mode and source EDIT geometry",()=>_sourceHelpOpen78&&SourceHelpOwnsInput78&&_shellControls.Any(c=>c.Id=="source-help-edit78"));
        Step("Help source reference capture",()=>CaptureUiReference74("help78-browser-search"));
        Step("Help source topic and local text",()=>{SetSourceHelpTopic78("Main Screen");HandleSourceHelpKey78(Keys.End);HandleSourceHelpText78(" route");SetSourceHelpTopic78("must not overwrite typed query");});
        Check("Source dirty EDIT prevents contextual overwrite",()=>_sourceHelpDirty78&&_sourceHelpEditor78.Text=="Main Screen route");
        Step("Help native Enter notification",()=>HandleSourceHelpKey78(Keys.Enter));Wait();
        Check("Help Enter dispatches fixed source URL then leaves mode",()=>!_sourceHelpOpen78&&_sourceHelpExternalUrl78==SourceHelpBase78+"Main+Screen+route");
        Click("browser-help");Wait();Click("browser-help");Wait();
        Check("Help radio toggles menu off",()=>!_driverHelpOpen&&!_sourceHelpOpen78&&!_shellControls.Any(c=>c.Id=="hud-help-2"));
        Step("Help actual asynchronous Loading owner",()=>
        {
            BeginShellLoad(_shellMenu!.Sessions("outback-australia").First());LayoutShellControls();ShellSyntheticClick("loading-help");LayoutShellControls();
            RecordShellCheck("Loading Help runs the same source search owner",_shellState==ShellStateKind.Loading&&_sourceHelpOpen78&&_shellControls.Any(c=>c.Id=="source-help-edit78"),null);
            CaptureLoadingSource74("help78-loading-search");SetSourceHelpMode78(false);
        });
        Step("Help source route completes normally",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Check("Loading Help leaves real route completion intact",()=>_scene is not null&&_sim is not null&&!_sourceHelpOpen78);
        Step("Help scenario release",()=>{_sourceHelpExternalNavigation78=null;_uiFixturePointer=null;_uiFixtureDown=null;ShellUnloadWorld();SetShellState(ShellStateKind.MainMenu,"help-review-done");});
    }
}
