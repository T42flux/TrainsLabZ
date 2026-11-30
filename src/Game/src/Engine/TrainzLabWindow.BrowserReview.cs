using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Original RoutesMenu/SavegameMenu GetButtonHTML table consumers. Source
    // action links wrap only the64x64 icon; labels are passive bold italic text.
    private sealed record BrowserActionLayout(float IconX,float IconY,float Size,
        float TextX,float TextY,float TextScale,float TextXScale);
    private readonly Dictionary<string,BrowserActionLayout> _browserActions=new();
    private float _browserLayoutW,_browserLayoutH;

    private (float X,float Y,float W,float H,float D) BrowserPopupBounds78(float w,float h)
    {
        // Actual MenuBar3a8554 MENU notification calls3a2420, which passes
        // x0 and its header height36 to the same native popup factory used
        // by Commands. The component clamps x to10, keeps y36, uses normal
        // rows30 and14 units of frame, and measures its own101 font.
        float d=BrowserSourceSpace78(w,h).Density;
        float width=MathF.Max(160,new[]{"Options...","Achievements","Exit","Debug settings..."}.Max(s=>_ui!.AndroidTextWidth(s,1,0x101u)+26));
        return(10*d,36*d,width*d,134*d,d);
    }
    private void LayoutBrowserPopup78(float w,float h)
    {
        var b=BrowserPopupBounds78(w,h);
        var rows=new[]{("main-settings","Options...",(Action)(()=>{_browserPopup=false;OpenNativeSettings();})),
            ("main-achievements","Achievements",(Action)OpenSourceAchievements78),
            ("main-exit","Exit",(Action)ExitShellApp),
            ("main-port-settings","Debug settings...",(Action)OpenPortSettings922)};
        for(int i=0;i<rows.Length;i++)
            AddControl(new UiControl{Id=rows[i].Item1,Text=rows[i].Item2,X=b.X,Y=b.Y+(4+30*i)*b.D,W=b.W,H=30*b.D,OnClick=rows[i].Item3});
    }
    private void DrawBrowserPopup78(float w,float h)
    {
        var b=BrowserPopupBounds78(w,h);float d=b.D;
        SkinSlice("hud_elements.png",b.X,b.Y,b.W,b.H,0,32,128,43,4,4,4,4,d);
        _ui!.BeginClip(b.X+3*d,b.Y+3*d,b.W-6*d,b.H-6*d);
        foreach(var c in _shellControls.Where(c=>c.Id is "main-settings" or "main-achievements" or "main-exit" or "main-port-settings"))
        {
            RecordUiButtonPaint(c,UiButtonFeedback(c),"hud_elements.png");
            if(ReferenceEquals(UiControlAt(UiPointer),c))
            {
                _ui.Rect(b.X+3*d,c.Y,b.W-6*d,c.H+d,new(0,0,0,1));
                _ui.Rect(b.X+4*d,c.Y+d,b.W-8*d,c.H-d,new(.5f,.6f,.7f,.8f));
            }
            _ui.AndroidText(b.X+12*d,c.Y+7*d,c.Text,Vector4.One,d,1,1,0x101u);
        }
        _ui.EndClip();
    }

    private static int BrowserActionTop98(int preferred,int height,int earlierOffset=0)
        =>Math.Clamp(Math.Min(preferred,height-68-earlierOffset),40,Math.Max(40,height-64));

    private void LayoutBrowserAction(UiControl c)
    {
        float w=_browserLayoutW,h=_browserLayoutH;
        var(d,width,height)=BrowserSourceSpace78(w,h);
        bool saved=c.Id.StartsWith("saved-",StringComparison.Ordinal);
        bool right=BrowserButtonIconRight(c.Id);
        float ix,iy;
        if(saved)
        {
            ix=(c.Id=="saved-resume"?width-263:25)*d;
            // Use the same source binary32 arithmetic as BrowserSourceOuter78.
            // The isolated Python VM's unrounded intermediate47/539 packet is
            // retained separately; it does not replace this source UI policy.
            int top=(int)(height*.02f)+36+(int)(height*.04f);
            int remaining=(int)(height*.9f),buttonHeight=(int)(remaining*.25f);
            iy=(top+(c.Id=="saved-delete"?2:3)*buttonHeight+9)*d;
        }
        else
        {
            int title=40+height/20,remaining=height-title,buttonHeight=remaining/4;
            ix=(right?width-111:21)*d;
            int row=c.Id=="browser-create"?0:c.Id=="browser-edit"?1:c.Id=="browser-delete"?2:3;
            iy=(right?title+Math.Max(0,2*buttonHeight-237)+272+5+(c.Id=="routes-quick"?0:buttonHeight):title+35+row*buttonHeight+5)*d;
        }
        int earlierOffset=c.Id=="routes-quick"?Math.Max(64,(height-40-height/20)/4):0;
        iy=BrowserActionTop98((int)MathF.Round(iy/d),height,earlierOffset)*d;
        float size=64*d,advance=_ui!.AndroidTextWidth(c.Text,d,0x85u);
        float tx=right&&!saved?ix-21*d-advance:ix+(saved?83:84)*d,ty=iy+16*d;
        var layout=new BrowserActionLayout(ix,iy,size,tx,ty,d,1);
        _browserActions[c.Id]=layout;
        c.X=ix;c.Y=iy;c.W=size;c.H=size;
    }

    private void DrawBrowserMenuLabel(float w,bool active=false,float? density=null)
    {
        // Actual39fa64: Main menu button client(10,6)..(128,31),
        // TTFont14/flags101, centred advance and vertical centre. Its source
        // active tint is(.9,.9,.7,1); idle iswhite. AndroidText's16-unit glyph
        // cell starts eight units above that centre. No extra coverage pass.
        float d=density??2.4f*MobileUiMetricWidth87(w)/3020f;
        const uint flags=0x101u;const string text="Main menu";
        float advance=_ui!.AndroidTextWidth(text,d,flags);
        _ui.AndroidText(10*d+(118*d-advance)/2,(6+(25-16)/2f)*d,text,
            active?new Vector4(.9f,.9f,.7f,1):Vector4.One,d,1,1,flags);
    }
}
