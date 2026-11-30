using OpenTK.Mathematics;
using System.Text;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Base.ja447264:1015 SavegameMenu and447264:1006 RoutesMenu source tables.
    // The source bitmap quads include transparent margins: the old flat panel
    // copied their visible edge and discarded every authored corner/edge.
    private readonly record struct BrowserSourceRect78(float X,float Y,float W,float H);
    private string? _browserDescriptionIdentity78;
    private float _browserDescriptionScroll78,_browserDescriptionPressScroll78,_browserDescriptionThumbOffset78;
    private Vector2 _browserDescriptionPress78;
    private bool _browserDescriptionGesture78,_browserDescriptionMoved78,_browserDescriptionThumb78;
    private (float Density,int Width,int Height) BrowserSourceSpace78(float w,float h)
    {
        float d=2.4f*MobileUiMetricWidth87(w)/3020f;
        return(d,(int)MathF.Floor(w/d+.0001f),(int)MathF.Floor(h/d+.0001f));
    }
    private static (int List,int Description) BrowserSourcePaneHeights98(int nativeList,bool saved)
    {
        if(saved)return(Math.Max(0,nativeList),0);
        int nativeDescription=nativeList-128;
        int transfer=Math.Clamp(64-nativeDescription,0,Math.Max(0,nativeList-64));
        return(Math.Max(0,nativeList-transfer),Math.Max(0,nativeDescription+transfer));
    }
    private (float X,float Y,float W,float H,float Pitch) BrowserSourceListBounds78(float w,float h)
    {
        var(d,width,height)=BrowserSourceSpace78(w,h);
        bool saved=_browserSaved&&_shellState==ShellStateKind.MainMenu;
        int remaining=saved?(int)(height*.9f):height-40-height/20;
        var panes=BrowserSourcePaneHeights98((int)(remaining*(saved?.75f:.5f))-32,saved);
        int top=saved?(int)(height*.02f)+36+(int)(height*.04f)+4:40+height/20+40;
        return(292*d,(top+16)*d,(width-(saved?584:600))*d,panes.List*d,(saved?36:34)*d);
    }
    private BrowserSourceRect78 BrowserSourceOuter78(float w,float h,bool saved,bool description=false)
    {
        var(d,width,height)=BrowserSourceSpace78(w,h);
        int remaining=saved?(int)(height*.9f):height-40-height/20;
        var panes=BrowserSourcePaneHeights98((int)(remaining*(saved?.75f:.5f))-32,saved);
        int top=saved?(int)(height*.02f)+36+(int)(height*.04f)+4:40+height/20+40;
        if(description)top+=panes.List+64;
        return new(276*d,top*d,
            (width-(saved?584:600)+32)*d,((description?panes.Description:panes.List)+32)*d);
    }
    private void BrowserSourceFrame78(BrowserSourceRect78 r,float d)
    {
        float edge=16*d;
        _ui!.Rect(r.X+edge,r.Y+edge,MathF.Max(0,r.W-2*edge),MathF.Max(0,r.H-2*edge),
            new(56/255f,87/255f,101/255f,1));
        void Image(string part,float x,float y,float iw,float ih)
            =>DriverImage("browser_info_border_"+part+".png",x,y,iw,ih);
        Image("topleft",r.X,r.Y,edge,edge);Image("topedge",r.X+edge,r.Y,r.W-2*edge,edge);
        Image("topright",r.X+r.W-edge,r.Y,edge,edge);
        Image("leftedge",r.X,r.Y+edge,edge,r.H-2*edge);
        Image("rightedge",r.X+r.W-edge,r.Y+edge,edge,r.H-2*edge);
        Image("bottomleft",r.X,r.Y+r.H-edge,edge,edge);
        Image("bottomedge",r.X+edge,r.Y+r.H-edge,r.W-2*edge,edge);
        Image("bottomright",r.X+r.W-edge,r.Y+r.H-edge,edge,edge);
    }
    private void DrawBrowserSourceTitle78(string title,float w,float h,bool saved)
    {
        var(d,width,height)=BrowserSourceSpace78(w,h);
        float advance=_ui!.AndroidTextWidth(title,d,0x84u)/d;
        float left=BrowserSourceCenteredText78(width,advance);
        if(saved)
        {
            // Source49%/natural/49% columns; same4b29e8/4b4394 order as
            // Loading, with zero cell padding. Preserve integer reduction.
            float side=width*.49f,middle=advance+1,preferred=side+middle+side;
            if(width<preferred)
            {
                float elastic=preferred-advance,excess=MathF.Min(preferred-width,elastic);
                side-=(int)(.9f+excess*(side/elastic));
            }
            left=side;
        }
        // Actual original IBrowser source table paint: ROUTES glyph quad
        // begins602,40 at1258x600. The30-unit row does not add vertical7.
        float top=saved?(int)(height*.02f)+36:40;
        _ui.AndroidText(left*d,top*d,title,Vector4.One,d,1,1,0x84u);
    }
    // Actual original IBrowser title/body paints join the formatter's natural
    // advance+1 and integer alignment. Routes52 ->602; Extra112 ->572;
    // account longest line650 in1196 ->272. No screenshot offset is applied.
    private static float BrowserSourceCenteredText78(float width,float advance)
        =>MathF.Floor((width-advance-1f)/2f);
    private void DrawBrowserSourceRow78(UiControl c,float w,float h,bool controls)
    {
        var(d,_,_)=BrowserSourceSpace78(w,h);
        var routes = c.Id.StartsWith("route-", StringComparison.Ordinal) ? BrowserRoutes97f1 : null;
        int index=c.Id.StartsWith("saved-row-",StringComparison.Ordinal)?int.Parse(c.Id[10..]):
            routes is not null?routes.FindIndex(r=>"route-"+r.Id==c.Id):
            c.Id.StartsWith(InlineSaveRowPrefix93,StringComparison.Ordinal)?_shellSessions.Count+int.Parse(c.Id[InlineSaveRowPrefix93.Length..]):
            _shellSessions.FindIndex(s=>"session-"+s.Id==c.Id);
        _ui!.Rect(c.X,c.Y,c.W,c.H,index%2==0?new(0,0,0,5/255f):new(1,1,1,5/255f));
        if(c.Selected||controls&&UiHover(c))_ui.Rect(c.X,c.Y,c.W,c.H,new(82/255f,136/255f,159/255f,1));
        if(controls&&UiDown(c))_ui.Rect(c.X,c.Y,c.W,c.H,new(.25f,.43f,.52f,1));
        void Text(float x,float y,string value,Vector4 ink,uint flags=0x80u)
            =>_ui.AndroidText(x,y,value,ink,d,1,1,flags);
        if(c.Id.StartsWith("saved-row-",StringComparison.Ordinal))
        {
            var saved=_browserSaves[index];
            string mapName=BrowserSavedRouteName98(saved);
            string date=BrowserSessionsText.FormatSavedTime(saved.Date),played=BrowserSessionsText.FormatPlayed(saved.Played);
            // Source cellpadding2 and40/35/25 columns wrap the cell text.
            // Their tallest content sets the cumulative row height.
            void Cell(float x,float width,string value,float inset)
            {
                _ui.BeginClip(x,c.Y,width,c.H);float y=c.Y+2*d;
                foreach(string line in BrowserDescriptionLines78(value,width-4*d,d))
                {Text(x+inset,y,line,Vector4.One);y+=16*d;}
                _ui.EndClip();
            }
            Cell(c.X,c.W*.4f,saved.Name,2*d);
            Cell(c.X+c.W*.4f,c.W*.35f,mapName,0);
            Cell(c.X+c.W*.75f,c.W*.25f,date+"\n"+played,0);
            if(ReferenceEquals(saved,_browserSave)){_browserSavedTimeDrawn=date;_browserSavedPlayedDrawn=played;}
            return;
        }
        if(c.Id.StartsWith(InlineSaveRowPrefix93,StringComparison.Ordinal))
        {
            // Saved state inline with the sessions: original savegame (file)
            // icon, save title, and the same open arrow as a session row.
            int j=int.Parse(c.Id[InlineSaveRowPrefix93.Length..]);
            DriverImage("browser_savegame.png",c.X+d,c.Y+d,32*d,32*d);
            float saveQvs=c.X+c.W-33*d;
            var openSave=controls?_shellControls.FirstOrDefault(v=>v.Id=="browser-open-save93-"+j):null;
            DriverImage(openSave is not null&&UiHover(openSave)?"browser_qvs-mouseover.png":"browser_qvs.png",saveQvs,c.Y+d,32*d,32*d);
            _ui.BeginClip(c.X+34*d,c.Y,MathF.Max(0,saveQvs-c.X-34*d),c.H);Text(c.X+34*d,c.Y+9*d,c.Text,Vector4.One);_ui.EndClip();
            return;
        }
        var routeRow = routes?[index];
        bool route = routeRow is not null;
        var origin = routeRow?.BrowserOrigin98 ?? _shellSessions[index].BrowserOrigin98;
        // Base.ja, 447264:1006 routesmenu.gs, route and session row formatters.
        var (icon, rowInk) = origin switch
        {
            BrowserAssetOrigin98.BuiltInOrPayware => ("paid", new Vector4(242/255f,192/255f,92/255f,1)),
            BrowserAssetOrigin98.Local => ("local", new Vector4(112/255f,215/255f,112/255f,1)),
            _ => ("free", Vector4.One)
        };
        DriverImage($"browser_{(route ? "route" : "session")}-{icon}.png",c.X+d,c.Y+d,32*d,32*d);
        float textX=c.X+34*d,textY=c.Y+9*d;
        // Actual qvs.tga source image replaces the invented double triangles.
        float qvsX=c.X+c.W-33*d;
        string openId=(route?"browser-open-route-":"browser-open-session-")+c.Id[(route?6:8)..];
        var open=controls?_shellControls.FirstOrDefault(v=>v.Id==openId):null;
        DriverImage(open is not null&&UiHover(open)?"browser_qvs-mouseover.png":"browser_qvs.png",qvsX,c.Y+d,32*d,32*d);
        float nameRight=route?c.X+c.W-113*d:qvsX;
        _ui.BeginClip(textX,c.Y,MathF.Max(0,nameRight-textX),c.H);Text(textX,textY,c.Text,rowInk);_ui.EndClip();
        if(routeRow is { } row)
        {
            Text(c.X+c.W-103*d,textY,row.SessionCount.ToString(),rowInk);
            Text(c.X+c.W-69*d,textY,IsUserRoute97f1(row)?RegionCode97f1(row.Region97f1):row.Id switch {"british-midlands"=>"UK","rosworth-vale-sp2"=>"UK","outback-australia"=>"AU","black-forest"=>"DE",_=>"US"},rowInk);
        }
    }
    private string BrowserSavedRouteName98(BrowserSave save)
    {
        if (save.Map == NativeRouteContent111.NewRoute97f1 && save.UserId is { } userId &&
            _userRouteVersions97f1.FirstOrDefault(version => version.Row.UserId == userId) is { } version)
            return RouteNameOf97f1(version.Row);
        return _shellMenu!.Routes.FirstOrDefault(route => route.Id == save.Map)?.Name ?? save.Map;
    }

    private sealed record BrowserSavedMetrics98(List<BrowserSave> Owner,int Count,float Width,float Density,object Canvas,
        object? Menu,IReadOnlyList<UserRouteVersion97f1> UserRouteVersions,
        System.Globalization.CultureInfo Culture,float[] RowHeights,float Total);
    private BrowserSavedMetrics98? _browserSavedMetrics98;
    private BrowserSavedMetrics98 PrepareBrowserSavedMetrics98(float width,float density)
    {
        var culture=System.Globalization.CultureInfo.CurrentCulture;
        if(_browserSavedMetrics98 is { } cached&&ReferenceEquals(cached.Owner,_browserSaves)&&
            cached.Count==_browserSaves.Count&&cached.Width==width&&cached.Density==density&&
            ReferenceEquals(cached.Canvas,_ui)&&ReferenceEquals(cached.Menu,_shellMenu)&&
            ReferenceEquals(cached.UserRouteVersions,_userRouteVersions97f1)&&Equals(cached.Culture,culture))
            return cached;
        var heights=new float[_browserSaves.Count];
        float total=0;
        for(int i=0;i<heights.Length;i++)
        {
            heights[i]=MeasureBrowserSavedRowHeight98(_browserSaves[i],width,density);
            total+=heights[i];
        }
        return _browserSavedMetrics98=new(_browserSaves,_browserSaves.Count,width,density,_ui!,_shellMenu,
            _userRouteVersions97f1,culture,heights,total);
    }
    private float BrowserSourceSavedRowHeight78(int index,float w,float h)
    {
        var b=BrowserSourceListBounds78(w,h);
        return _ui is null?b.Pitch:PrepareBrowserSavedMetrics98(b.W,BrowserSourceSpace78(w,h).Density).RowHeights[index];
    }
    private float MeasureBrowserSavedRowHeight98(BrowserSave saved,float width,float d)
    {
        string map=BrowserSavedRouteName98(saved);
        string date=BrowserSessionsText.FormatSavedTime(saved.Date)+"\n"+
            BrowserSessionsText.FormatPlayed(saved.Played);
        int lines=Math.Max(2,Math.Max(BrowserDescriptionLines78(saved.Name,width*.4f-4*d,d).Count,
            Math.Max(BrowserDescriptionLines78(map,width*.35f-4*d,d).Count,
            BrowserDescriptionLines78(date,width*.25f-4*d,d).Count)));
        return(lines*16+4)*d;
    }
    private float BrowserSourceContentHeight78(float w,float h)
    {
        if(!_browserSaved||_shellState!=ShellStateKind.MainMenu)return BrowserListCount78*BrowserSourceListBounds78(w,h).Pitch;
        var b=BrowserSourceListBounds78(w,h);
        return _ui is null?_browserSaves.Count*b.Pitch:PrepareBrowserSavedMetrics98(b.W,BrowserSourceSpace78(w,h).Density).Total;
    }
    private string BrowserDescriptionText78()
    {
        _browserMetadata.TryGetValue(_shellRoute?.Id??"",out var metadata);
        if(_shellState==ShellStateKind.Sessions&&SelectedInlineSave93 is{} save93)return InlineSaveDescription93(save93);
        if(_shellState==ShellStateKind.Routes&&IsUserRoute97f1(_shellRoute))return UserRouteDescription97f1(_shellRoute!); /* build97-fix1 */
        return _shellState==ShellStateKind.Routes?metadata?.Description??"":
            _browserSession?.AuthoredProfileId is not null?_browserSession.Description:
            metadata?.SessionDescription??_browserSession?.Description??"Select a session.";
    }
    private string BrowserDescriptionKey78=>_shellState+":"+_shellRoute?.Id+":"+
        (_shellState==ShellStateKind.Sessions?SelectedInlineSave93?.Path??_browserSession?.Id:"");
    private bool BrowserDescriptionOwnsInput78=>BrowserHasList78&&_shellState!=ShellStateKind.MainMenu&&BrowserScrollOwnsInput98;
    private BrowserSourceRect78 BrowserDescriptionBounds78(float w,float h)
    {
        float d=BrowserSourceSpace78(w,h).Density;var f=BrowserSourceOuter78(w,h,false,true);
        return new(f.X+16*d,f.Y+16*d,f.W-32*d,f.H-32*d);
    }
    private List<string> BrowserDescriptionLines78(string text,float width,float d)
    {
        var lines=new List<string>();
        string value=(text??"").Replace("\r\n","\n").Replace('\r','\n');
        foreach(string raw in value.Split('\n'))
        {
            string paragraph=BrowserPrintable(raw),line="";
            foreach(string word in paragraph.Split(' ',StringSplitOptions.RemoveEmptyEntries))
            {
                if(width>0&&_ui!.AndroidTextWidth(word,d)>width)
                {
                    if(line.Length>0){lines.Add(line);line="";}
                    foreach(var rune in word.EnumerateRunes())
                    {
                        string piece=rune.ToString();
                        if(line.Length>0&&_ui.AndroidTextWidth(line+piece,d)>width)
                        {lines.Add(line);line="";}
                        line+=piece;
                    }
                    continue;
                }
                string next=line.Length==0?word:line+" "+word;
                if(line.Length>0&&_ui!.AndroidTextWidth(next,d)>width)
                {lines.Add(line);line=word;}
                else line=next;
            }
            lines.Add(line);
        }
        return lines;
    }
    private sealed record BrowserDescriptionLayout98(string Text,float Width,float Height,float Density,
        object? Canvas,List<string> Lines,float Maximum);
    private BrowserDescriptionLayout98? _browserDescriptionLayout98;
    private BrowserDescriptionLayout98 GetBrowserDescriptionLayout98(string text,float w,float h)
    {
        float d=BrowserSourceSpace78(w,h).Density;var b=BrowserDescriptionBounds78(w,h);
        if(_browserDescriptionLayout98 is {} cached&&cached.Text==text&&cached.Width==b.W&&cached.Height==b.H&&
            cached.Density==d&&ReferenceEquals(cached.Canvas,_ui))return cached;
        var lines=BrowserDescriptionLines78(text,b.W,d);
        // Reserve the existing source scroll art only when the plain body exceeds its viewport.
        if(lines.Count*16*d>b.H)lines=BrowserDescriptionLines78(text,b.W-BrowserDescriptionScrollbarSize98(d,b.H),d);
        return _browserDescriptionLayout98=new(text,b.W,b.H,d,_ui,lines,MathF.Max(0,lines.Count*16-b.H/d));
    }
    private static float BrowserDescriptionScrollbarSize98(float density,float height)
        =>MathF.Min(16*density,height*.25f);
    private float BrowserDescriptionMax78(float w,float h)
        =>GetBrowserDescriptionLayout98(BrowserDescriptionText78(),w,h).Maximum;
    private float BrowserDescriptionScroll78(float w,float h)=>_browserDescriptionIdentity78==BrowserDescriptionKey78
        ?Math.Clamp(_browserDescriptionScroll78,0,BrowserDescriptionMax78(w,h)):0;
    private void SetBrowserDescriptionScroll78(float value)
    {
        _browserDescriptionScroll78=Math.Clamp(value,0,BrowserDescriptionMax78(ShellUiW,ShellUiH));
        _uiPressedControl=_uiPressActivatedControl=null;
    }
    private void LayoutBrowserDescription78(float w,float h)
    {
        // Original RefreshHTML preserves descpane.scroll only while selection
        // is unchanged; changing the selected route/session resets it.
        if(_browserDescriptionIdentity78!=BrowserDescriptionKey78)
        {_browserDescriptionIdentity78=BrowserDescriptionKey78;_browserDescriptionScroll78=0;_browserDescriptionGesture78=false;}
        var b=BrowserDescriptionBounds78(w,h);float d=BrowserSourceSpace78(w,h).Density,size=BrowserDescriptionScrollbarSize98(d,b.H);
        AddControl(new UiControl{Id="browser-description78",X=b.X,Y=b.Y,W=b.W,H=b.H,HitOnly=true});
        float max=BrowserDescriptionMax78(w,h);if(max<=0)return;
        float x=b.X+b.W-size,knobY=b.Y+size+(b.H-3*size)*BrowserDescriptionScroll78(w,h)/max;
        AddControl(new UiControl{Id="browser-desc-up78",X=x,Y=b.Y,W=size,H=size,HitOnly=true,
            OnClick=()=>SetBrowserDescriptionScroll78(BrowserDescriptionScroll78(ShellUiW,ShellUiH)-16)});
        AddControl(new UiControl{Id="browser-desc-down78",X=x,Y=b.Y+b.H-size,W=size,H=size,HitOnly=true,
            OnClick=()=>SetBrowserDescriptionScroll78(BrowserDescriptionScroll78(ShellUiW,ShellUiH)+16)});
        AddControl(new UiControl{Id="browser-desc-thumb78",X=x,Y=knobY,W=size,H=size,HitOnly=true});
    }
    private void UpdateBrowserDescriptionWheel78(Vector2 point,float delta)
    {
        if(delta==0||!BrowserDescriptionOwnsInput78||BrowserScrollCovered98(UiControlAt(point)))return;
        var b=BrowserDescriptionBounds78(ShellUiW,ShellUiH);
        if(point.X<b.X||point.X>=b.X+b.W||point.Y<b.Y||point.Y>=b.Y+b.H)return;
        SetBrowserDescriptionScroll78(BrowserDescriptionScroll78(ShellUiW,ShellUiH)-delta*48);
        _shellClickConsumed=true;
    }
    private bool HandleBrowserDescriptionPointer78(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(!BrowserDescriptionOwnsInput78||pressed&&BrowserScrollCovered98(hit))
        {_browserDescriptionGesture78=false;return false;}
        var b=BrowserDescriptionBounds78(ShellUiW,ShellUiH);float max=BrowserDescriptionMax78(ShellUiW,ShellUiH);
        if(pressed&&max>0&&point.X>=b.X&&point.X<b.X+b.W&&point.Y>=b.Y&&point.Y<b.Y+b.H)
        {
            if(hit?.Id is "browser-desc-up78" or "browser-desc-down78")return false;
            _browserDescriptionGesture78=true;_browserDescriptionMoved78=false;_browserDescriptionPress78=point;
            _browserDescriptionPressScroll78=BrowserDescriptionScroll78(ShellUiW,ShellUiH);
            _browserDescriptionThumb78=hit?.Id=="browser-desc-thumb78";
            _browserDescriptionThumbOffset78=_browserDescriptionThumb78?point.Y-hit!.Y:0;
            if(_browserDescriptionThumb78){_uiPressedControl=null;_shellClickConsumed=true;return true;}
        }
        if(!_browserDescriptionGesture78)return false;
        _browserDescriptionMoved78|=UiMovementExceedsTapSlop98(point,_browserDescriptionPress78);
        if(_browserDescriptionThumb78||_browserDescriptionMoved78)
        {
            float d=BrowserSourceSpace78(ShellUiW,ShellUiH).Density,size=BrowserDescriptionScrollbarSize98(d,b.H);
            float value=_browserDescriptionThumb78?(point.Y-_browserDescriptionThumbOffset78-b.Y-size)/MathF.Max(1,b.H-3*size)*max:
                _browserDescriptionPressScroll78-(point.Y-_browserDescriptionPress78.Y)/d;
            SetBrowserDescriptionScroll78(value);_shellClickConsumed=true;
            if(!down)_browserDescriptionGesture78=false;
            return true;
        }
        if(!down)_browserDescriptionGesture78=false;
        return false;
    }
    private void DrawBrowserSourceDescription78(string text,float w,float h,bool controls)
    {
        float d=BrowserSourceSpace78(w,h).Density;var b=BrowserDescriptionBounds78(w,h);
        var layout=GetBrowserDescriptionLayout98(text,w,h);
        float max=layout.Maximum,size=BrowserDescriptionScrollbarSize98(d,b.H);
        float width=b.W-(max>0?size:0),y=b.Y-BrowserDescriptionScroll78(w,h)*d;
        _ui!.BeginClip(b.X,b.Y,width,b.H);
        foreach(string line in layout.Lines)
        {_ui.AndroidText(b.X,y,line,Vector4.One,d);y+=16*d;}
        _ui.EndClip();
        if(max<=0)return;
        float x=b.X+b.W-size;
        foreach(var item in new[]{(Id:"browser-desc-up78",Y:b.Y,Direction:"up"),(Id:"browser-desc-down78",Y:b.Y+b.H-size,Direction:"down")})
        {
            var c=controls?_shellControls.FirstOrDefault(c=>c.Id==item.Id):null;
            var state=c is null?new NativeUiButtonFeedback(true,0,false):UiButtonFeedback(c);
            string art="hud_native_arrow"+item.Direction+"_"+state.OnOff+".png";
            DriverImage(art,x,item.Y,size,size);if(c is not null)RecordUiButtonPaint(c,state,art);
        }
        float knobY=b.Y+size+(b.H-3*size)*BrowserDescriptionScroll78(w,h)/max;
        DriverImage("hud_native_scrollbar.png",x,knobY,size,size);
    }
    private void BuildBrowserText78Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Wait(){int frame=0;Step("Browser text current layout",()=>frame=_shellFrame,()=>_shellFrame-frame>=2);}
        void Click(string id)=>Step("Browser text actual click "+id,()=>ShellSyntheticClick(id));
        void Check(string name,Func<bool> pass)=>Step(name,()=>RecordShellCheck(name,pass(),null));
        string input=string.Join(" ",Enumerable.Repeat("WWWWWWWW",12)),expected=input[..80];
        string? savedPath=null;BrowserMetadata? originalMetadata=null;
        Step("Browser text actual installed route load",()=>{_uiFixturePointer=new(-10,-10);_uiFixtureDown=false;BeginShellLoad(_shellMenu!.Sessions("outback-australia").First());});
        Step("Browser text waits for actual world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("Browser text actual save-name editor",()=>
        {
            savedPath=ShellSavePath;RequestSaveShellSession();
            while(_driverSaveName.Length>0)ShellSyntheticBackspace();ShellSyntheticText(input);
        });Wait();
        Check("Actual save-name editor enforces its legal80-character limit",()=>_driverSaveNameOpen&&_driverSaveName==expected);
        Click("save-name-accept");Wait();
        Step("Browser text explicit isolated-state replacement if needed",()=>{if(DriverConfirmOpen)ShellSyntheticClick("confirm-accept");});Wait();
        Check("Actual saved snapshot persists the complete legal display name",()=>savedPath is not null&&SnapshotStore.Load(savedPath,out _)?.Ui?.SaveName==expected);
        Step("Browser text returns through actual menu action",ReturnToMenu);Wait();Click("main-saved");Wait();
        Step("Browser text selects the actual saved file",()=>
        {
            int i=_browserSaves.FindIndex(s=>s.Path==savedPath);if(i>=0)ShellSyntheticClick("saved-row-"+i);
        });Wait();
        Check("Legal long saved name wraps and expands its real row",()=>
        {
            int i=_browserSaves.FindIndex(s=>s.Path==savedPath);if(i<0)return false;
            var row=_shellControls.FirstOrDefault(c=>c.Id=="saved-row-"+i);
            return _browserSave?.Path==savedPath&&_browserSave.Name==expected&&row is not null&&
                row.H>BrowserListBounds78(ShellUiW,ShellUiH).Pitch&&
                row.OnClick is not null;
        });
        Step("Browser text long saved reference capture",()=>CaptureUiReference74("browser78-legal80-saved-name"));
        Click("saved-back");Click("main-routes");Wait();
        Step("Browser text explicit long-description provider fixture",()=>
        {
            string id=_shellRoute!.Id;originalMetadata=_browserMetadata[id];
            _browserMetadata[id]=originalMetadata with{Description=string.Join("\r\n\r\n",Enumerable.Repeat(originalMetadata.Description,8))};
            LayoutShellControls();
        });Wait();
        Check("Description fixture exposes actual scroll controls",()=>BrowserDescriptionMax78(ShellUiW,ShellUiH)>0&&_shellControls.Any(c=>c.Id=="browser-desc-down78"));
        Step("Browser text description wheel to final paragraph",()=>
        {
            var b=BrowserDescriptionBounds78(ShellUiW,ShellUiH);
            UpdateBrowserDescriptionWheel78(new(b.X+b.W/2,b.Y+b.H/2),-100);
        });Wait();
        Check("Description wheel reaches its bounded final paragraph",()=>MathF.Abs(BrowserDescriptionScroll78(ShellUiW,ShellUiH)-BrowserDescriptionMax78(ShellUiW,ShellUiH))<.001f);
        Step("Browser text description drag back toward first paragraph",()=>
        {
            var b=BrowserDescriptionBounds78(ShellUiW,ShellUiH);var p=new Vector2(b.X+b.W/2,b.Y+b.H/2);
            var c=_shellControls.First(v=>v.Id=="browser-description78");
            HandleBrowserDescriptionPointer78(p,c,true,true);
            HandleBrowserDescriptionPointer78(p+new Vector2(0,50),c,false,true);
            HandleBrowserDescriptionPointer78(p+new Vector2(0,50),c,false,false);
        });Wait();
        Check("Description drag moves retained offset without activating a row",()=>BrowserDescriptionScroll78(ShellUiW,ShellUiH)<BrowserDescriptionMax78(ShellUiW,ShellUiH)&&_uiPressedControl is null);
        Step("Browser text restore provider and release",()=>
        {
            if(originalMetadata is not null)_browserMetadata[_shellRoute!.Id]=originalMetadata;
            _uiFixturePointer=null;_uiFixtureDown=null;SetShellState(ShellStateKind.MainMenu,"browser-text-done");
        });
    }
}
