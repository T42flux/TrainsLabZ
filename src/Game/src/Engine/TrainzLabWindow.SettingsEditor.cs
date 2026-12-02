using System.Text;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private NativeSettingsEditor _settingsUsername=new(false),_settingsPassword=new(true);
    private string? _settingsEditorFocus,_settingsEditorPointer;
    private float _settingsUsernameScroll,_settingsPasswordScroll;
    internal readonly record struct SettingsEditorEvent(string Field,int NativeCode);
    private readonly List<SettingsEditorEvent> _settingsEditorEvents=new();
    internal readonly record struct SettingsEditorPaint(bool Focused,bool Masked,bool Selected,
        int Glyphs,float Scroll,float Prefix,float Clock,bool Caret,Vector4 Ink,float Width,float Height);
    private readonly Dictionary<string,SettingsEditorPaint> _settingsEditorPaint=new();
    private bool SettingsEditorOwnsInput=>_shellSettingsOpen&&_settingsTab==0&&_settingsEditorFocus is not null;
    private NativeSettingsEditor SettingsEditor(string id)=>id=="settings-password"?_settingsPassword:_settingsUsername;
    private void ResetSettingsEditors()
    {
        _settingsUsername.Clear();_settingsPassword.Clear();_settingsEditorFocus=_settingsEditorPointer=null;
        _settingsUsernameScroll=_settingsPasswordScroll=0;_settingsEditorEvents.Clear();
        _settingsEditorPaint.Clear();
    }
    private void BlurSettingsEditor(){_settingsEditorFocus=_settingsEditorPointer=null;}
    private void ActivateSettingsEditor(string id)
    {
        _settingsEditorFocus=id;_settingsEditorPointer=null;
        SettingsEditor(id).SetCaret(SettingsEditorPointerIndex(id,_shellActionPointer));
    }
    private void RecordSettingsEditorNotification(string field,NativeSettingsEditor editor)
    {
        if(editor.LastNotification!=0)_settingsEditorEvents.Add(new(field,editor.LastNotification));
        // Local widget notifications are separate from the unavailable account
        //service. No entered value, password or fabricated login is logged/saved.
    }
    private bool HandleSettingsEditorText(string text)
    {
        if(!SettingsEditorOwnsInput)return false;
        var editor=SettingsEditor(_settingsEditorFocus!);editor.InsertText(text);
        RecordSettingsEditorNotification(_settingsEditorFocus!,editor);return true;
    }
    internal static (byte Code,byte Flags,bool Mapped) SettingsEditorDesktopKey(Keys key,bool control,bool shift)
    {
        byte flags=(byte)(0x80|(control?2:0)|(shift?4:0));
        byte code=key switch{Keys.Left=>0x61,Keys.Right=>0x62,Keys.Home=>0x5e,Keys.End=>0x63,
            Keys.Backspace=>0x0f,Keys.Delete=>0x67,Keys.Enter or Keys.KeyPadEnter=>0x1d,Keys.A when control=>0x1f,_=>0};
        return(code,flags,code!=0);
    }
    protected override void OnKeyDown(KeyboardKeyEventArgs args)
    {
        base.OnKeyDown(args);
        if (ShellActive && args.Key == Keys.Escape) return; // ShellHandleEscape owns the frame edge.
        bool control=KeyboardState.IsKeyDown(Keys.LeftControl)||KeyboardState.IsKeyDown(Keys.RightControl);
        bool shift=KeyboardState.IsKeyDown(Keys.LeftShift)||KeyboardState.IsKeyDown(Keys.RightShift);
#if TRAINZLAB_SURVEYOR_90S1
        if(HandleSurveyorKey90(args.Key,control,shift))return;
        if(HandleSurveyorDialogShortcut98(args.Key,args.IsRepeat))return;
#endif
        if(HandleSourceHelpKey78(args.Key,control,shift))return;
        if (HandleImportedContentKey98(args.Key, control, shift)) return;
        if(HandleQuickDriveDateKey98(args.Key,control,shift))return;
        if(args.Key==Keys.Backspace&&HandleConsistNameBackspace98())return;
        if(!SettingsEditorOwnsInput)return;
        HandleSettingsEditorKey(args.Key,control,shift);
    }
    private bool HandleSettingsEditorKey(Keys key,bool control=false,bool shift=false)
    {
        if(!SettingsEditorOwnsInput)return false;
        var mapped=SettingsEditorDesktopKey(key,control,shift);if(!mapped.Mapped)return false;
        var editor=SettingsEditor(_settingsEditorFocus!);
        bool result=editor.ApplySourceKey(mapped.Code,mapped.Flags);
        RecordSettingsEditorNotification(_settingsEditorFocus!,editor);return result;
    }
    private (float X,float Y,float W,float H,float Density) SettingsEditorRect(float w,float h,bool password)
    {
        var p=SettingsSourceTextPoint(w,h,652,password?167:143);
        return(p.X,p.Y,180*p.Density,16*p.Density,p.Density);
    }
    private int SettingsEditorPointerIndex(string id,Vector2 point)
    {
        var editor=SettingsEditor(id);var r=SettingsEditorRect(ShellUiW,ShellUiH,id=="settings-password");
        float scroll=id=="settings-password"?_settingsPasswordScroll:_settingsUsernameScroll;
        float local=(point.X-r.X)/r.Density-5-scroll;var positions=editor.Boundaries();
        float previous=0;
        for(int i=1;i<positions.Count;i++)
        {
            float next=_ui!.AndroidTextWidth(editor.PrefixAt(positions[i]),1,0x101);
            // Actual28cffc places the insertion byte index at the adjacent
            //advance midpoint. The PC pointer is first converted to source units.
            if(local<(previous+next)*.5f)return positions[i-1];previous=next;
        }
        return editor.ByteLength;
    }
    private bool HandleSettingsEditorPointer(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(!_shellSettingsOpen||_settingsTab!=0){BlurSettingsEditor();return false;}
        if(pressed)
        {
            if(hit is not{Enabled:true}||hit.Id is not("settings-username"or"settings-password"))
            {BlurSettingsEditor();return false;}
            _settingsEditorFocus=_settingsEditorPointer=hit.Id;_uiPressedControl=null;
            SettingsEditor(hit.Id).SetCaret(SettingsEditorPointerIndex(hit.Id,point));
        }
        if(_settingsEditorPointer is not{} id)return false;
        if(!pressed)SettingsEditor(id).SetCaret(SettingsEditorPointerIndex(id,point),true);
        if(!down)_settingsEditorPointer=null;
        _shellClickConsumed=true;return true;
    }
    private void DrawSettingsEditorContents(float w,float h,bool password)
    {
        string id=password?"settings-password":"settings-username";
        var editor=SettingsEditor(id);bool focused=SettingsEditorOwnsInput&&_settingsEditorFocus==id;
        if(editor.ByteLength==0&&!focused)return;
        var r=SettingsEditorRect(w,h,password);float d=r.Density;
        float prefix=_ui!.AndroidTextWidth(editor.PrefixAt(editor.Cursor),1,0x101);
        float scroll=password?_settingsPasswordScroll:_settingsUsernameScroll;
        // Original Draw stores scroll in triple font units. Its30-unit edge
        //margin is10 source pixels; width180 yields a160px caret threshold.
        float right=r.W/d-20;
        if(prefix+scroll>right||editor.Cursor==editor.ByteLength)scroll=Math.Min(0,right-prefix);
        else if(prefix+scroll<0)scroll=Math.Min(0,10-prefix);
        if(password)_settingsPasswordScroll=scroll;else _settingsUsernameScroll=scroll;
        float textX=r.X+(5+scroll)*d;
        float clock=(float)_shellWall.Elapsed.TotalSeconds;
        bool caret=focused&&!editor.HasSelection&&NativeSettingsEditor.CaretVisible(clock);
        _ui.BeginClip(r.X,r.Y,r.W,r.H);
        try
        {
            if(focused&&editor.HasSelection)
            {
                float first=_ui.AndroidTextWidth(editor.PrefixAt(editor.SelectionStart),1,0x101),
                    last=_ui.AndroidTextWidth(editor.PrefixAt(editor.SelectionEnd),1,0x101);
                _ui.Rect(textX+(first-1)*d,r.Y,(last-first)*d,16*d,new(.3f,.6f,1,1));
            }
            _ui.AndroidText(textX,r.Y,editor.DisplayText,Vector4.One,d,1,1,0x101);
            if(caret)
                _ui.Rect(textX+(prefix-1)*d,r.Y,d,16*d,Vector4.One);
            _settingsEditorPaint[id]=new(focused,editor.Masked,focused&&editor.HasSelection,
                editor.DisplayText.EnumerateRunes().Count(),scroll,prefix,clock,caret,Vector4.One,r.W/d,r.H/d);
        }
        finally{_ui.EndClip();}
    }
}
