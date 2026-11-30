using OpenTK.Mathematics;
namespace TrainzLab.Engine;
public sealed partial class TrainzLabWindow
{
    // ITextBox keeps scroll in its formatter's3x units, independently of DPI.
    // Source717b94(true) binds graphic-1:6255 and converts thumb/margins to16.
    private float _sourceMessagesScroll78,_sourceMessagesMax78;
    private string? _sourceMessagesHistory78;
    private object? _sourceMessagesHistoryOwner78;
    private string[]? _sourceMessagesLines98;
    private float _sourceMessagesDensity98;
    private object? _sourceMessagesCanvas98;
    private int _sourceMessagesPart78=-3;
    private bool _sourceMessagesCaptured78,_sourceMessagesThumbDrag78;
    private double _sourceMessagesPointerAt78;
    private static float SourceMessagesMaximum78(int lines)=>Math.Max(0,(lines-2)*48f);
    private static float SourceMessagesWheelValue78(float value,float delta,float maximum)
        =>Math.Clamp(value-delta*48f*.2f,0,maximum);
    private static float SourceMessagesThumbTop78(float value,float maximum)
        =>Math.Clamp(16+16*(maximum>0?value/maximum:0),20,28)-8;
    private static float SourceMessagesPointerValue78(float y,float maximum)
        =>Math.Clamp(maximum*((y-16)/16),0,maximum);
    private static int SourceMessagesPartAt78(float y,float value,float maximum)
    {
        if(maximum<=0)return -3;
        if(y<16)return -2;if(y>32)return 1;
        float top=SourceMessagesThumbTop78(value,maximum);
        return y<top?-1:y>top+16?2:0;
    }
    private string[] PrepareSourceMessages78(float density)
    {
        string text=SourceMessagesText78;
        object? owner=_sim?.DriverMessageEvents.History;
        if(!ReferenceEquals(owner,_sourceMessagesHistoryOwner78)||text!=_sourceMessagesHistory78)
        {
            _sourceMessagesHistoryOwner78=owner;_sourceMessagesHistory78=text;
            _sourceMessagesScroll78=0;_sourceMessagesLines98=null;
        }
        if(_sourceMessagesLines98 is null||_sourceMessagesDensity98!=density||!ReferenceEquals(_sourceMessagesCanvas98,_ui))
        {
            _sourceMessagesLines98=SourceMessageLines78(text,446*density,density).ToArray();
            _sourceMessagesDensity98=density;_sourceMessagesCanvas98=_ui;
        }
        _sourceMessagesMax78=SourceMessagesMaximum78(_sourceMessagesLines98.Length);
        _sourceMessagesScroll78=Math.Clamp(_sourceMessagesScroll78,0,_sourceMessagesMax78);
        if(_sourceMessagesMax78==0)_sourceMessagesCaptured78=false;
        return _sourceMessagesLines98;
    }
    private bool SourceMessagesVisible78=>_messageWindowVisible&&_shellState is ShellStateKind.Driver or ShellStateKind.Paused;
    private string SourceMessagesText78=>_sim?.DriverMessageEvents.History.Text??"";
    private void LayoutSourceMessages78(float w,float h)
    {
        if(!SourceMessagesVisible78)return;
        var(x,y,bw,bh)=MessageWindowBounds(w,h);
        AddControl(new UiControl{Id="source-messages78",Text="",X=x,Y=y,W=bw,H=bh,HitOnly=true});
        PrepareSourceMessages78(DriverDp);
        if(_sourceMessagesMax78>0)
            AddControl(new UiControl{Id="source-messages-scroll78",Text="",X=x+468*DriverDp,Y=y+5*DriverDp,W=16*DriverDp,H=48*DriverDp,HitOnly=true});
    }
    private bool HandleSourceMessagesPointer78(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(!SourceMessagesVisible78||_shellSettingsOpen||_sourceHelpOpen78||DriverConfirmOpen||_driverSaveNameOpen||_driverCommandMenuOpen)
        {_sourceMessagesCaptured78=false;_sourceMessagesPart78=-3;return false;}
        if(_sourceMessagesCaptured78||hit?.Id=="source-messages-scroll78")
        {
            _shellClickConsumed=true;_junctionTap.Cancel();
            var(_,windowY,_,_)=MessageWindowBounds(ShellUiW,ShellUiH);
            float py=(point.Y-windowY)/DriverDp-5;
            double now=_shellWall.Elapsed.TotalSeconds;
            if(pressed){_sourceMessagesCaptured78=true;_sourceMessagesPointerAt78=now;_sourceMessagesPart78=SourceMessagesPartAt78(py,_sourceMessagesScroll78,_sourceMessagesMax78);_sourceMessagesThumbDrag78=_sourceMessagesPart78==0;_uiPressedControl="source-messages-scroll78";}
            if(_sourceMessagesCaptured78)
            {
                // Source6fb128 repeats arrows by20*UI-frame-seconds. Desktop
                // capture supplies elapsed wall time; thumb/track retain the
                // exact6fad04 mapping and6faf2c clamp, including outside drag.
                float dt=(float)Math.Max(0,now-_sourceMessagesPointerAt78);_sourceMessagesPointerAt78=now;
                int part=SourceMessagesPartAt78(py,_sourceMessagesScroll78,_sourceMessagesMax78);
                if(_sourceMessagesThumbDrag78)_sourceMessagesScroll78=SourceMessagesPointerValue78(py,_sourceMessagesMax78);
                else if(part is -2 or 1)
                {
                    float step=20*dt*(part==-2?-1:1),target=SourceMessagesPointerValue78(py,_sourceMessagesMax78);
                    float value=Math.Clamp(_sourceMessagesScroll78+step,0,_sourceMessagesMax78);
                    _sourceMessagesScroll78=part==-2?Math.Max(target,value):Math.Min(target,value);
                }
                else _sourceMessagesScroll78=SourceMessagesPointerValue78(py,_sourceMessagesMax78);
                _sourceMessagesPart78=part;
            }
            if(!down){_sourceMessagesCaptured78=false;_sourceMessagesPart78=-3;_uiPressedControl=null;}
            return true;
        }
        if(hit?.Id!="source-messages78")return false;
        _shellClickConsumed=true;_junctionTap.Cancel();
        if(pressed)_uiPressedControl=hit.Id;
        if(!down)_uiPressedControl=null;
        return true;
    }
    private void UpdateSourceMessagesWheel78(Vector2 point,float delta)
    {
        if(!SourceMessagesVisible78||delta==0||_shellClickConsumed||_shellSettingsOpen||_sourceHelpOpen78||DriverConfirmOpen||_driverSaveNameOpen||_driverCommandMenuOpen)return;
        float d=DriverDp;var(x,y,_,_)=MessageWindowBounds(ShellUiW,ShellUiH);
        if(point.X<x+8*d||point.X>=x+484*d||point.Y<y+5*d||point.Y>=y+53*d)return;
        PrepareSourceMessages78(d);_sourceMessagesScroll78=SourceMessagesWheelValue78(_sourceMessagesScroll78,delta,_sourceMessagesMax78);_shellClickConsumed=true;
    }
    private IEnumerable<string> SourceMessageLines78(string text,float width,float d)
    {
        foreach(string paragraph in text.Replace("\r\n","\n").Replace('\r','\n').Split('\n'))
        {
            string line="";
            foreach(string word in paragraph.Split(' '))
            {
                string next=line.Length==0?word:line+" "+word;
                if(line.Length>0&&_ui!.AndroidTextWidth(next,d,0x101u)>width)
                {yield return line;line=word;}
                else line=next;
            }
            yield return line;
        }
    }
    private void DrawSourceMessages78(float w,float h)
    {
        if(!SourceMessagesVisible78)return;
        float d=DriverDp;var(x,y,bw,bh)=MessageWindowBounds(w,h);
        // Native442ea8 overrides the492-wide prefab to496. Its authored512x64
        // background remains at its original size and is clipped by that window.
        _ui!.BeginClip(x,y,bw,bh);
        DriverImage("hud_ai_messagebar.png",x,y,512*d,64*d);
        _ui.EndClip();
        // dlg_messages.txt uses LTRB8,5,484,53. Newest notifications are already
        // first in the actual20-notification/8192-byte DriverMode history owner.
        float tx=x+8*d,ty=y+5*d,tw=476*d,th=48*d;
        _ui.BeginClip(tx,ty,tw-20*d,th);
        // Original ITextBox7171f4 adds5 inX and fontHeight*3*.2
        // before its1/3 font matrix inY; source font is16/flags0x101.
        // Its formatter width is W-30, while clipping ends at R-20.
        var lines=PrepareSourceMessages78(d);
        float textX=tx+5*d,textY=ty+((16f*3f*.2f)*(1f/3f)-(int)(_sourceMessagesScroll78/3))*d;
        foreach(string line in lines)
        {
            if(textY>=y+53*d)break;
            _ui.AndroidText(textX,textY,line,PlayerMessageInk,d,1,1,0x101u);textY+=16*d;
        }
        _ui.EndClip();
        if(_sourceMessagesMax78>0)
        {
            float sx=tx+460*d,sy=ty;
            int part=_sourceMessagesCaptured78?_sourceMessagesPart78:
                UiPointer.X>=sx&&UiPointer.X<sx+16*d&&UiPointer.Y>=sy&&UiPointer.Y<sy+48*d
                ?SourceMessagesPartAt78((UiPointer.Y-sy)/d,_sourceMessagesScroll78,_sourceMessagesMax78):-3;
            bool less=part==-2||part==-1&&_sourceMessagesCaptured78,more=part==1||part==2&&_sourceMessagesCaptured78;
            _ui.BeginClip(x,y,bw,bh);
            _ui.Rect(sx,sy+4*d,16*d,40*d,new(.2f,.2f,.2f,.65f));
            DriverImage(less?"hud_settings_slider_arrowup_on.png":"hud_settings_slider_arrowup_off.png",sx,sy-4*d,16*d,16*d);
            DriverImage(more?"hud_settings_slider_arrowdown_on.png":"hud_settings_slider_arrowdown_off.png",sx,sy+36*d,16*d,16*d);
            DriverImage("hud_settings_slider_scrollbar.png",sx,sy+SourceMessagesThumbTop78(_sourceMessagesScroll78,_sourceMessagesMax78)*d,16*d,16*d);
            _ui.EndClip();
        }
    }
}
