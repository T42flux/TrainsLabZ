using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool _tutorialWebSelected93;
    private int _tutorialGridPage93;
    // Root/gameplay supplies canonical persisted completion by session.Id.
    // Unknown is NOT inferred as completed because a menu item was selected.
    private Func<string,bool?>? _tutorialCompletion93;
    private Action? _openTutorialWebsite93;
    private void OpenTutorialGrid93()
    {OpenBrowserTutorials121();_tutorialWebSelected93=true;_tutorialGridPage93=0;}
    private static (float X,float Y,float W,float H) TutorialCell93(int slot,float w,float h,bool web=false)
    {
        // Original TutorialMenu GS214..243,310..332,390..395. Keep source
        // integer truncation, six slots, 16-unit borders and 4:3 previews.
        float d=2.4f*w/3020;int sw=(int)(w/d),sh=(int)(h/d);
        int row1=(int)(sh*.02f)+36,row2=(int)(sh*.04f),cw=sw/5,ch=Math.Max(1,(sh-row1-row2-64)/3);
        int imagew=cw*.9f<ch?(int)(cw*.9f):ch,innerw=Math.Max(1,imagew-32),innerh=(int)(innerw*.75f),imageh=innerh+32;
        int tick=(int)((ch-imageh)*.6f),borderh=(int)((ch-imageh-tick)*.333f),borderw=web?16:(cw-imagew)/2;
        return(((slot%3+1)*cw+borderw+16)*d,(row1+row2+slot/3*ch+borderh+16)*d,innerw*d,innerh*d);
    }
    private void LayoutTutorialGrid93(float w,float h)
    {
        float d=w/3020;
        int pages=Math.Max(1,(_shellSessions.Count+6)/6);_tutorialGridPage93=Math.Clamp(_tutorialGridPage93,0,pages-1);
        for(int i=0;i<6;i++)
        {
            int index=_tutorialGridPage93*6+i-1;
            if(index==-1)
            {
                var web=TutorialCell93(i,w,h,true);
                AddControl(new UiControl{Id="tutorial93-web",Text="Tutorials on the web",X=web.X-22*d,Y=web.Y-22*d,W=web.W+44*d,H=web.H+44*d,HitOnly=true,OnClick=()=>_tutorialWebSelected93=true});continue;
            }
            if(index>=_shellSessions.Count)continue;
            var session=_shellSessions[index];var box=TutorialCell93(i,w,h);
            AddControl(new UiControl{Id="tutorial93-session-"+session.Id,Text=session.Name,X=box.X,Y=box.Y,W=box.W,H=box.H,HitOnly=true,OnClick=()=>
            {_tutorialWebSelected93=false;_browserSession=session;_shellRoute=_shellMenu!.Routes.FirstOrDefault(r=>r.Id==session.RouteId)??_shellRoute;}});
        }
        var back=TutorialActionBounds93(false,w,h);var play=TutorialActionBounds93(true,w,h);
        BrowserButton("tutorial93-back","Back to Menu","browser_tutorial93_exit.png",back.X,back.Y,back.Size,back.Size,BackFromBrowserSessions121);
        BrowserButton("tutorial93-play","Play Tutorial","browser_tutorial93_play.png",play.X,play.Y,play.Size,play.Size,()=>
        {if(_tutorialWebSelected93)OpenOriginalTutorialWebsite93();else BeginPlayableBrowserSession98(_browserSession);},
            _tutorialWebSelected93||BrowserProfilePlayable98(_browserSession),"Select an available tutorial.");
        float arrow=h*.085f;
        AddControl(new UiControl{Id="tutorial93-prev",Text="Previous",X=w*.075f,Y=h*.462f,W=arrow,H=arrow,HitOnly=true,Enabled=_tutorialGridPage93>0,OnClick=()=>_tutorialGridPage93--});
        AddControl(new UiControl{Id="tutorial93-next",Text="Next",X=w*.88f,Y=h*.462f,W=arrow,H=arrow,HitOnly=true,Enabled=_tutorialGridPage93+1<pages,OnClick=()=>_tutorialGridPage93++});
    }
    private void DrawTutorialGrid93(float w,float h)
    {
        if(_ui is null)return;float d=w/3020;
        DrawTutorialTitle93(w,h);
        for(int i=0;i<6;i++)
        {
            int index=_tutorialGridPage93*6+i-1;
            if(index==-1)
            {
                var web=TutorialCell93(i,w,h,true);
                if(_tutorialWebSelected93)DrawTutorialBorder93("selection",web.X-38.4f*d,web.Y-38.4f*d,web.W+76.8f*d,web.H+76.8f*d,2.4f*d);
                DriverImage("browser_tutorial93_web.png",web.X,web.Y,web.W,web.H);
                {float d24=2.4f*w/3020;int cw24=(int)(w/d24)/5;float cx24=((i%3+1)*cw24+cw24*.5f)*d24; // build97: centred on its grid cell, as the original
                _ui.AndroidText(cx24-_ui.AndroidTextWidth("Tutorials on the web",2.4f*d)/2,web.Y+web.H+48*d,"Tutorials on the web",Vector4.One,2.4f*d);}continue;
            }
            if(index>=_shellSessions.Count)continue;
            var session=_shellSessions[index];var box=TutorialCell93(i,w,h);
            if(!_tutorialWebSelected93&&_browserSession==session)DrawTutorialBorder93("selection",box.X-38.4f*d,box.Y-38.4f*d,box.W+76.8f*d,box.H+76.8f*d,2.4f*d);
            string image=_sessionPreviews83.Resolve(session.SourceIdentity,"");
            if(image.Length>0)DriverImage(image,box.X,box.Y,box.W,box.H);
            bool? complete=_tutorialCompletion93?.Invoke(session.Id);
            if(complete.HasValue)DriverImage(complete.Value?"browser_tutorial93_tickon.png":"browser_tutorial93_tickoff.png",box.X+box.W/2-20*d,box.Y+box.H+48*d,40*d,40*d);
        }
        // Original RefreshHTML: descpane background-style1. Native well centre
        //41,74,91 matches the reference; the former flat51,84,99 did not.
        SkinSlice("hud_background-well.png",w*.20f,h*.628f,w*.595f,h*.264f,0,0,16,16,8,8,8,8,2.4f*d);
        string description=_tutorialWebSelected93?"Go online to find the latest video tutorials":_browserSession?.Description??"Select a tutorial.";
        _ui.BeginClip(w*.207f,h*.64f,w*.58f,h*.24f);
        DrawTutorialDescription93(description,w*.207f,h*.643f,w*.58f,h*.24f,2.4f*d);_ui.EndClip();
        void Arrow(string id,float x,bool flip)
        {
            var control=_shellControls.FirstOrDefault(c=>c.Id==id);
            string state=control?.Enabled!=true?"-disabled":UiHover(control)?"-mouseover":"";
            if(Art("browser_tutorial93_arrow"+state+".png") is {} arrow)
            {float size=h*.085f;_ui.ImageRegion(arrow,x,h*.462f,size,size,flip?arrow.Width:0,0,flip?-arrow.Width:arrow.Width,arrow.Height,Vector4.One);}
        }
        Arrow("tutorial93-prev",w*.075f,false);Arrow("tutorial93-next",w*.88f,true);
        DrawTutorialAction93(false,w,h);DrawTutorialAction93(true,w,h);
    }
    private static (float X,float Y,float Size,float TextX,float TextY) TutorialActionBounds93(bool play,float w,float h)
    {
        if(!float.IsFinite(w)||!float.IsFinite(h)||w<=0||h<=0)return default;
        float density=2.4f*w/3020f;int sourceWidth=(int)(w/density);
        // Original GetButtonHTML: padding32, icon64, right cell256. Labels are
        // passive. Their origin is measured from the original277/2682,1133 ink.
        float x=(play?sourceWidth-256+32:32)*density,y=h*.765f;
        return(x,y,64*density,x+82*density,y+11*density);
    }
    private void DrawTutorialTitle93(float w,float h)
    {
        var(d,width,height)=BrowserSourceSpace78(w,h);const string title="TUTORIALS";const uint flags=0x84u;
        float advance=_ui!.AndroidTextWidth(title,d,flags)/d;
        // Tutorial GS rowHeight1, not Routes'40. The one-unit horizontal
        // adapter closes the measured1425vs1423 ink origin in this role only.
        float left=BrowserSourceCenteredText78(width,advance)-1;
        _ui.AndroidText(left*d,((int)(height*.02f)+36)*d,title,Vector4.One,d,1,1,flags);
    }
    private void DrawTutorialAction93(bool play,float w,float h)
    {
        string id=play?"tutorial93-play":"tutorial93-back",stem=play?"browser_tutorial93_play":"browser_tutorial93_exit";
        var control=_shellControls.FirstOrDefault(c=>c.Id==id);
        bool enabled=!play||_tutorialWebSelected93||_browserSession is not null&&_browserSession.State!="unavailable";
        string state=control is null?(enabled?"":"-disabled"):UiButtonFeedback(control).BrowserSuffix;
        string file=stem+state+".png";if(Art(file)is null)file=stem+".png";
        var b=TutorialActionBounds93(play,w,h);DriverImage(file,b.X,b.Y,b.Size,b.Size);
        _ui!.AndroidText(b.TextX,b.TextY,play?"Play Tutorial":"Back to Menu",enabled?Vector4.One:new Vector4(96/255f,96/255f,96/255f,1),2.4f*w/3020,1,1,0x85u);
        if(control is not null)RecordUiButtonPaint(control,UiButtonFeedback(control),file);
    }
    private void DrawTutorialDescription93(string text,float x,float y,float width,float height,float d)
    {
        text=System.Text.RegularExpressions.Regex.Replace(text,"<br\\s*/?>","\n",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        text=System.Net.WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(text,"<[^>]+>",""));
        int rows=Math.Max(1,(int)(height/(18*d))),drawn=0;
        foreach(string paragraph in text.Replace("\r\n","\n").Split('\n'))
        {
            string line="";
            foreach(string word in paragraph.Split(' ',StringSplitOptions.RemoveEmptyEntries))
            {
                if(_ui!.AndroidTextWidth(word,d)>width)
                {
                    if(line.Length>0){_ui.AndroidText(x,y+drawn++*18*d,line,Vector4.One,d);if(drawn>=rows)return;line="";}
                    foreach(char c in word)
                    {
                        if(line.Length>0&&_ui.AndroidTextWidth(line+c,d)>width)
                        {_ui.AndroidText(x,y+drawn++*18*d,line,Vector4.One,d);if(drawn>=rows)return;line="";}
                        line+=c;
                    }
                    continue;
                }
                string next=line.Length==0?word:line+" "+word;
                if(line.Length>0&&_ui!.AndroidTextWidth(next,d)>width)
                {_ui.AndroidText(x,y+drawn++*18*d,line,Vector4.One,d);if(drawn>=rows)return;line=word;}
                else line=next;
            }
            _ui!.AndroidText(x,y+drawn++*18*d,line,Vector4.One,d);if(drawn>=rows)return;
        }
    }
    private void DrawTutorialBorder93(string prefix,float x,float y,float width,float height,float d)
    {
        float edge=16*d;
        void Image(string part,float px,float py,float pw,float ph)=>DriverImage("browser_tutorial93_"+prefix+"_"+part+".png",px,py,pw,ph);
        Image("topleft",x,y,edge,edge);Image("topedge",x+edge,y,width-2*edge,edge);Image("topright",x+width-edge,y,edge,edge);
        Image("leftedge",x,y+edge,edge,height-2*edge);Image("rightedge",x+width-edge,y+edge,edge,height-2*edge);
        Image("bottomleft",x,y+height-edge,edge,edge);Image("bottomedge",x+edge,y+height-edge,width-2*edge,edge);Image("bottomright",x+width-edge,y+height-edge,edge,edge);
    }
    private void OpenOriginalTutorialWebsite93()
    {
        if(_openTutorialWebsite93 is {} observer){observer();return;}
        string url=OperatingSystem.IsAndroid()?"http://www.trainzmobile.com/android.php":"http://game.ts2009.com/home.php";
        OpenBrowserWebsite93(url,"The original tutorial website could not be opened.");
    }
}
