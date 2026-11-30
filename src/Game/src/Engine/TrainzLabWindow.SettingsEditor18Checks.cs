using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Normal-window widget consumers. Scripted PC text/key events are explicit
    //adapters, separate from Android JNI dispatch and original phone cadence.
    private void BuildSettingsEditor18Scenario()
    {
        void Step(string name,Action action)=>_shellSteps.Enqueue(new(){Name=name,Run=action,MaxFrames=900});
        void Wait(string name){int start=0;_shellSteps.Enqueue(new(){Name=name,Run=()=>start=_shellFrame,Done=()=>_shellFrame-start>=2,MaxFrames=900});}
        void Check(string name,Func<bool> check)=>Step(name,()=>RecordShellCheck(name,check(),null));
        Vector2 Point(bool password,float local)
        {var r=SettingsEditorRect(ShellUiW,ShellUiH,password);return new(r.X+local*r.Density,r.Y+8*r.Density);}
        void Pointer(Vector2 p,bool press,bool down)
        {_uiFixturePointer=p;_uiFixtureDown=down;HandleUiPointer(p,press,down);}
        void Click(bool password,float local=5)
        {var p=Point(password,local);Pointer(p,true,true);Pointer(p,false,false);}
        void Text(string text){foreach(char c in text)OnTextInput(new TextInputEventArgs(c));}
        void Capture(string name)=>Step(name,()=>CaptureUiReference74(name));

        Step("Settings editor18 open General",()=>
        {_uiFixturePointer=new(-10,-10);_uiFixtureDown=false;OpenNativeSettings();LayoutShellControls();});
        Wait("Settings editor18 idle General paint");
        Check("Settings editor18 original field hits180x16",()=>
        {
            var r=SettingsEditorRect(ShellUiW,ShellUiH,false);var c=_shellControls.Single(c=>c.Id=="settings-username");
            return c.X==r.X&&c.Y==r.Y&&c.W==r.W&&c.H==r.H;
        });
        Step("Settings editor18 production pointer focuses Username",()=>Click(false));
        Check("Settings editor18 pointer owns input on press and release",()=>SettingsEditorOwnsInput&&_settingsEditorFocus=="settings-username"&&_settingsEditorPointer is null);
        Step("Settings editor18 normal text hook",()=>Text("Trainz"));
        Wait("Settings editor18 Username paint");
        Check("Settings editor18 source text buffer and change notification",()=>_settingsUsername.Text=="Trainz"&&_settingsUsername.Cursor==6&&_settingsEditorEvents.Any(e=>e.Field=="settings-username"&&e.NativeCode==0x6c)&&!_settingsAuranNotice);
        Check("Settings editor18 actual new glyph and caret ink is source white",()=>_settingsEditorPaint["settings-username"].Ink==Vector4.One&&MathF.Abs(_settingsEditorPaint["settings-username"].Width-180)<.001f&&MathF.Abs(_settingsEditorPaint["settings-username"].Height-16)<.001f);
        Check("Settings editor18 actual painter consumes global clock phase",()=>
        {var p=_settingsEditorPaint["settings-username"];return p.Focused&&!p.Masked&&!p.Selected&&p.Glyphs==6&&p.Caret==NativeSettingsEditor.CaretVisible(p.Clock);});
        Step("Settings editor18 pointer selects first four glyphs",()=>
        {
            Pointer(Point(false,5),true,true);
            float advance=_ui!.AndroidTextWidth("Trai",1,0x101);
            Pointer(Point(false,5+advance),false,true);Pointer(Point(false,5+advance),false,false);
        });
        Wait("Settings editor18 selection paint");
        Check("Settings editor18 captured pointer selection and painter",()=>_settingsUsername.Cursor==4&&_settingsUsername.Anchor==0&&_settingsEditorPaint["settings-username"].Selected&&!_settingsEditorPaint["settings-username"].Caret);
        Step("Settings editor18 replaces selection through text hook",()=>Text("X"));
        Check("Settings editor18 source selected range replacement",()=>_settingsUsername.Text=="Xnz"&&_settingsUsername.Cursor==1&&!_settingsUsername.HasSelection);
        Step("Settings editor18 desktop word key adapter",()=>
        {HandleSettingsEditorKey(Keys.A,true);Text("one two");HandleSettingsEditorKey(Keys.Home);HandleSettingsEditorKey(Keys.Right,true);});
        Check("Settings editor18 original CtrlRight retains first-step anchor",()=>_settingsUsername.Cursor==4&&_settingsUsername.Anchor==1);
        Step("Settings editor18 desktop CtrlLeft",()=>HandleSettingsEditorKey(Keys.Left,true));
        Check("Settings editor18 original CtrlLeft word and raw anchor",()=>_settingsUsername.Cursor==0&&_settingsUsername.Anchor==1);
        Step("Settings editor18 Enter widget notification",()=>HandleSettingsEditorKey(Keys.Enter));
        Check("Settings editor18 commit is local source6d notification",()=>_settingsEditorEvents.Any(e=>e.Field=="settings-username"&&e.NativeCode==0x6d)&&!_settingsAuranNotice);
        void Seed(){HandleSettingsEditorKey(Keys.A,true);Text("one two");}
        Step("Settings editor18 modifier regression seed",()=>
        {Seed();HandleSettingsEditorKey(Keys.Home);for(int i=0;i<3;i++)HandleSettingsEditorKey(Keys.Right);HandleSettingsEditorKey(Keys.Home,true);});
        Check("Settings editor18 CtrlHome preserves source raw anchor",()=>_settingsUsername.Cursor==0&&_settingsUsername.Anchor==3);
        Step("Settings editor18 CtrlEnd regression",()=>HandleSettingsEditorKey(Keys.End,true));
        Check("Settings editor18 CtrlEnd preserves source raw anchor",()=>_settingsUsername.Cursor==7&&_settingsUsername.Anchor==3);
        Step("Settings editor18 CtrlBackspace regression",()=>HandleSettingsEditorKey(Keys.Backspace,true));
        Check("Settings editor18 CtrlBackspace edits cursor and preserves anchor",()=>_settingsUsername.Text=="one tw"&&_settingsUsername.Cursor==6&&_settingsUsername.Anchor==3);
        Step("Settings editor18 selected Delete regression",()=>
        {Seed();HandleSettingsEditorKey(Keys.Home);for(int i=0;i<3;i++)HandleSettingsEditorKey(Keys.Right,false,true);HandleSettingsEditorKey(Keys.Delete);});
        Check("Settings editor18 original Delete removes span then next character",()=>_settingsUsername.Text=="two"&&_settingsUsername.Cursor==0&&_settingsUsername.Anchor==-1);
        Step("Settings editor18 reverse selected Backspace regression",()=>
        {Seed();for(int i=0;i<4;i++)HandleSettingsEditorKey(Keys.Left,false,true);HandleSettingsEditorKey(Keys.Backspace);});
        Check("Settings editor18 original Backspace removes span then previous character",()=>_settingsUsername.Text=="on"&&_settingsUsername.Cursor==2&&_settingsUsername.Anchor==-1);
        Step("Settings editor18 Right at end regression",()=>{Seed();HandleSettingsEditorKey(Keys.Right);});
        Check("Settings editor18 Right at end retains absent anchor",()=>_settingsUsername.Cursor==7&&_settingsUsername.Anchor==-1);
        Step("Settings editor18 printable source composition regression",()=>
        {Seed();HandleSettingsEditorKey(Keys.Home);for(int i=0;i<3;i++)HandleSettingsEditorKey(Keys.Right,false,true);Text("A");});
        Check("Settings editor18 PC composed text equals original printable key plus character",()=>_settingsUsername.Text=="A two"&&_settingsUsername.Cursor==1&&_settingsUsername.Anchor==-1);
        Step("Settings editor18 stale source anchor regression",()=>
        {Seed();for(int i=0;i<4;i++)HandleSettingsEditorKey(Keys.Left,false,true);HandleSettingsEditorKey(Keys.Backspace,true);Text("A");});
        Check("Settings editor18 source stale anchor clamps selected bytes before text",()=>_settingsUsername.Text=="onA"&&_settingsUsername.Cursor==3&&_settingsUsername.Anchor==-1);
        Step("Settings editor18 stale cursor CtrlLeft regression",()=>
        {Seed();for(int i=0;i<4;i++)HandleSettingsEditorKey(Keys.Left,false,true);HandleSettingsEditorKey(Keys.Backspace,true);HandleSettingsEditorKey(Keys.Right);HandleSettingsEditorKey(Keys.Left,true);});
        Check("Settings editor18 source stale cursor word motion remains bounded",()=>_settingsUsername.Text=="on two"&&_settingsUsername.Cursor==3&&_settingsUsername.Anchor==6);
        Step("Settings editor18 stale cursor Backspace regression",()=>
        {Seed();for(int i=0;i<4;i++)HandleSettingsEditorKey(Keys.Left,false,true);HandleSettingsEditorKey(Keys.Backspace,true);HandleSettingsEditorKey(Keys.Right);HandleSettingsEditorKey(Keys.Backspace);});
        Check("Settings editor18 source stale cursor Backspace clamps byte removal",()=>_settingsUsername.Text=="on two"&&_settingsUsername.Cursor==6&&_settingsUsername.Anchor==-1);
        Step("Settings editor18 collapsed stale selection Backspace regression",()=>
        {Seed();for(int i=0;i<4;i++)HandleSettingsEditorKey(Keys.Left,false,true);HandleSettingsEditorKey(Keys.Backspace,true);HandleSettingsEditorKey(Keys.Right);HandleSettingsEditorKey(Keys.Right,false,true);HandleSettingsEditorKey(Keys.Backspace);});
        Check("Settings editor18 source collapsed stale Backspace preserves text",()=>_settingsUsername.Text=="on two"&&_settingsUsername.Cursor==6&&_settingsUsername.Anchor==-1);
        Step("Settings editor18 collapsed stale selection Delete regression",()=>
        {Seed();for(int i=0;i<4;i++)HandleSettingsEditorKey(Keys.Left,false,true);HandleSettingsEditorKey(Keys.Backspace,true);HandleSettingsEditorKey(Keys.Right);HandleSettingsEditorKey(Keys.Right,false,true);HandleSettingsEditorKey(Keys.Delete);});
        Check("Settings editor18 source collapsed stale Delete retains raw cursor",()=>_settingsUsername.Text=="on two"&&_settingsUsername.Cursor==7&&_settingsUsername.Anchor==-1);
        Step("Settings editor18 production pointer focuses Password",()=>{Click(true);Text("Secret");});
        Wait("Settings editor18 masked paint");
        Check("Settings editor18 real password buffer uses original star mask",()=>_settingsPassword.Text=="Secret"&&_settingsPassword.DisplayText=="******"&&_settingsEditorPaint["settings-password"].Masked&&_settingsEditorPaint["settings-password"].Glyphs==6&&!_settingsEditorPaint["settings-username"].Focused);
        Capture("settings18-general-typed-masked");
        Step("Settings editor18 scroll long Username",()=>
        {Click(false);HandleSettingsEditorKey(Keys.A,true);Text(string.Concat(Enumerable.Repeat("Trainz",12)));});
        Wait("Settings editor18 long field scroll paint");
        Check("Settings editor18 source horizontal caret threshold160",()=>
        {var p=_settingsEditorPaint["settings-username"];return p.Scroll<0&&MathF.Abs(p.Prefix+p.Scroll-160)<.001f&&MathF.Abs(p.Width-180)<.001f&&MathF.Abs(p.Height-16)<.001f;});
        Capture("settings18-general-horizontal-scroll");
        Step("Settings editor18 Home restores left text edge",()=>HandleSettingsEditorKey(Keys.Home));
        Wait("Settings editor18 left edge paint");
        Check("Settings editor18 source left scroll recovery",()=>_settingsUsername.Cursor==0&&_settingsUsernameScroll==0);
        Step("Settings editor18 outside press exits focus",()=>
        {var p=Point(false,5);Pointer(new(p.X-100,p.Y+100),true,true);Pointer(new(p.X-100,p.Y+100),false,false);});
        Check("Settings editor18 outside input is unowned",()=>!SettingsEditorOwnsInput&&_settingsEditorPointer is null&&!HandleSettingsEditorText("ignored")&&_settingsUsername.ByteLength==72);
        Step("Settings editor18 category exits focus",()=>{Click(false);ShellSyntheticClick("settings-tab-2");LayoutShellControls();});
        Check("Settings editor18 tab clears focus and text ownership",()=>_settingsTab==2&&!SettingsEditorOwnsInput&&_settingsEditorFocus is null&&!HandleSettingsEditorText("ignored"));
        Step("Settings editor18 close clears transient credentials",()=>CloseNativeSettings(false));
        Check("Settings editor18 close clears local editor state",()=>!_shellSettingsOpen&&_settingsUsername.ByteLength==0&&_settingsPassword.ByteLength==0&&_settingsEditorEvents.Count==0&&!SettingsEditorOwnsInput);
        Step("Settings editor18 reopen remains empty",()=>OpenNativeSettings());
        Check("Settings editor18 account service has no invented side effect",()=>_settingsUsername.ByteLength==0&&_settingsPassword.ByteLength==0&&!_settingsAuranNotice);
        Step("Settings editor18 close",()=>CloseNativeSettings(false));
    }
}
