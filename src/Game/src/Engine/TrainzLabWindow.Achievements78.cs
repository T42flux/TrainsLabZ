using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private IAchievementsHost83? _achievementsHost78;
    private SourceAchievements78? _achievements78;
    private readonly List<DetailsPaint78> _achievementsPaint78=[];
    private bool _achievementsFormatting78;
    private bool _achievementsAwardFormatting78;
    private readonly List<DetailsPaint78> _achievementsAwardPaint78=[];
    private sealed class AchievementsPane78(string id,float x,float y,float width,float height)
    {public string Id=id;public float X=x,Y=y,W=width,H=height,ContentH,Scroll;public readonly List<DetailsPaint78> Paint=[];}
    private readonly List<AchievementsPane78> _achievementsPanes78=[];
    private string? _achievementsDragPane78;
    private Vector2 _achievementsPress78;
    private float _achievementsPressScroll78,_achievementsThumbOffset78;
    private bool _achievementsMoved78,_achievementsThumb78;
    private float AchievementsDensity78=>DriverDp;
    private void OpenSourceAchievements78()
    {
        if (UsesRestoreDock98 && _achievementsMinimized97 && _achievements78 is { MainVisible: true })
        {
            RestoreAchievements98();
            return;
        }
        try
        {
            ResetSourceAchievements78();
#if TRAINZLAB_PLAYER
            _achievementsHost78=new DirectAchievementsHost83(_options.AssetsDir,GameplayAchievementStorePath83);
#else
            _achievementsHost78=CompiledGameplayBackend83.Requested
                ?new DirectAchievementsHost83(_options.AssetsDir,GameplayAchievementStorePath83)
                :new SourceAchievementsHost78(_options.VmSidecarPath??RuntimePaths.Sidecar(_options.AssetsDir),
                    _options.AssetsDir,GameplayAchievementStorePath83);
#endif
            float d=AchievementsDensity78;
            _achievements78=_achievementsHost78.Request("open",(int)(ShellUiW/d),(int)(ShellUiH/d));
            _browserPopup=false;_driverMenuOpen=false;
        }
        catch(Exception error)when(error is IOException or InvalidOperationException or TimeoutException or System.Text.Json.JsonException)
        {ResetSourceAchievements78();PlayerMessage(error.Message);}
    }
    private void CloseSourceAchievements78()
    {
        // Award source SetCloseEnabled(false) keeps its active frame open;
        // the actual Browser-Button/ok callback acknowledges that window.
        if(_achievements78?.Award is not null)return;
        CloseSourceAchievementsMain78();
    }
    private void CloseSourceAchievementsMain78()
    {
        try{if(_achievementsHost78 is{}host&&_achievements78 is{MainVisible:true}){float d=AchievementsDensity78;_achievements78=host.Request("close",(int)(ShellUiW/d),(int)(ShellUiH/d));}}
        catch(Exception error)when(error is IOException or InvalidOperationException or TimeoutException){PlayerMessage(error.Message);}
        finally{if(_achievements78 is null)ResetSourceAchievements78();}
    }
    private void ResetSourceAchievements78()
    {_achievementsMinimized97=false;_achievements78=null;_achievementsPaint78.Clear();_achievementsAwardPaint78.Clear();_achievementsPanes78.Clear();_achievementsDragPane78=null;_achievementsHost78?.Dispose();_achievementsHost78=null;}
    private void AcknowledgeSourceAchievementAward78()
    {
        if(_achievementsHost78 is not{}host||_achievements78?.Award is null)return;
        try{float d=AchievementsDensity78;_achievements78=host.Request("close-award",(int)(ShellUiW/d),(int)(ShellUiH/d));if(_achievements78 is null)ResetSourceAchievements78();}
        catch(Exception error)when(error is IOException or InvalidOperationException or TimeoutException){PlayerMessage(error.Message);}
    }
    private void ActivateSourceAchievements78(string url)
    {
        if(_achievementsHost78 is not{}host)return;
        try{float d=AchievementsDensity78;_achievements78=host.Request("click",(int)(ShellUiW/d),(int)(ShellUiH/d),url);foreach(var pane in _achievementsPanes78)pane.Scroll=0;}
        catch(Exception error)when(error is IOException or InvalidOperationException or TimeoutException){PlayerMessage(error.Message);}
    }
    private void ScrollSourceAchievements78(string id,float amount)
    {var pane=_achievementsPanes78.FirstOrDefault(p=>p.Id==id);if(pane is not null)pane.Scroll=Math.Clamp(pane.Scroll+amount,0,Math.Max(0,pane.ContentH-pane.H));}
    private float LayoutAchievementsSpanTable78(DetailsNode78 table,float x,float y,float available,DetailsStyle78 style)
    {
        var rows=table.Children.Where(n=>n.Tag=="tr").ToArray();
        int Span(DetailsNode78 cell)=>Math.Max(1,(int)DetailsNumber78(cell,"colspan",1));
        int columns=rows.Max(r=>r.Children.Where(c=>c.Tag=="td").Sum(Span));if(columns==0)return 0;
        float spacing=DetailsNumber78(table,"cellspacing",1),inset=spacing+DetailsNumber78(table,"cellpadding",1);
        float target=DetailsDimension78(table,"width",available,available);
        var preferred=new float[columns];var minimum=new float[columns];var fixedWidth=new bool[columns];
        foreach(var row in rows)
        {
            int index=0;float left=0;
            foreach(var cell in row.Children.Where(c=>c.Tag=="td"))
            {
                int span=Span(cell);float required=Math.Max(DetailsNatural78(cell,style,false,cell.Attributes.ContainsKey("width")?DetailsDimension78(cell,"width",target):Math.Max(1,target-left-2*inset))+2*inset,
                    cell.Attributes.ContainsKey("width")?DetailsDimension78(cell,"width",target)+4*inset:0);
                float min=DetailsNatural78(cell,style,true,target)+2*inset;
                if(span==1){preferred[index]=Math.Max(preferred[index],required);minimum[index]=Math.Max(minimum[index],min);fixedWidth[index]|=cell.Attributes.ContainsKey("width");}
                left+=required;index+=span;
            }
        }
        // Original4b29e8 publishes preferences from single-column cells;
        // colspan content consumes the resulting sum without widening it.
        if(!table.Attributes.ContainsKey("width"))target=Math.Min(target,preferred.Sum());target=Math.Max(target,minimum.Sum());
        float[] sizes=ExtraContentColumns78(target,preferred,minimum);int surplus=(int)(target-sizes.Sum());
        if(surplus>0){int count=fixedWidth.Count(v=>!v);bool all=count==0;if(all)count=columns;int each=surplus/count,remainder=surplus%count;for(int i=0;i<columns;i++)if(all||!fixedWidth[i])sizes[i]+=each+(remainder-->0?1:0);}
        int tableFirst=_vehicleDetailsPaint78.Count;float top=y;
        foreach(var row in rows)
        {
            int index=0;float left=x,rowHeight=DetailsNumber78(row,"height");
            var cells=new List<(DetailsNode78 Node,float X,float W,List<DetailsPaint78> Paint)>();
            foreach(var cell in row.Children.Where(c=>c.Tag=="td"))
            {
                int span=Span(cell);float width=sizes.Skip(index).Take(span).Sum();int first=_vehicleDetailsPaint78.Count;
                float height=LayoutDetailsNodes78(cell.Children,left+inset,top+inset,Math.Max(1,width-2*inset),style);
                var paint=_vehicleDetailsPaint78.GetRange(first,_vehicleDetailsPaint78.Count-first);_vehicleDetailsPaint78.RemoveRange(first,paint.Count);
                cells.Add((cell,left,width,paint));rowHeight=Math.Max(rowHeight,height+2*inset);left+=width;index+=span;
            }
            foreach(var cell in cells)
            {
                string? background=cell.Node.Attributes.GetValueOrDefault("bgcolor")??row.Attributes.GetValueOrDefault("bgcolor");
                if(background is not null)_vehicleDetailsPaint78.Add(new(cell.X+spacing,top+spacing,Math.Max(0,cell.W-2*spacing),Math.Max(0,rowHeight-2*spacing),"",null,null,DetailsColor78(background,Vector4.Zero),0,true));
                _vehicleDetailsPaint78.AddRange(cell.Paint);
            }
            top+=rowHeight;
        }
        if(table.Attributes.TryGetValue("bgcolor",out string? color))_vehicleDetailsPaint78.Insert(tableFirst,new(x,y,sizes.Sum(),top-y,"",null,null,DetailsColor78(color,Vector4.Zero),0,true));
        if(style.Link is not null)_vehicleDetailsPaint78.Add(new(x,y,sizes.Sum(),top-y,"",style.Link,null,Vector4.Zero,style.Flags,true));
        return top-y;
    }
    private void PrepareAchievementsImages78(DetailsNode78 node,SourceAchievements78 page)
    {
        if(node.Tag=="img")
        {
            if(!node.Attributes.TryGetValue("src",out string? source)||!page.Images.TryGetValue(source,out string? file)||Art(file)is not UiImage image)
                throw new InvalidDataException("Original Achievements image has no installed source bitmap.");
            node.Attributes.TryAdd("width",image.Width.ToString(System.Globalization.CultureInfo.InvariantCulture));
            node.Attributes.TryAdd("height",image.Height.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        foreach(var child in node.Children)PrepareAchievementsImages78(child,page);
    }
    private void RebuildSourceAchievements78()
    {
        if(_achievements78 is not{}page||_ui is null)return;
        var oldScroll=_achievementsPanes78.ToDictionary(p=>p.Id,p=>p.Scroll);
        _achievementsPanes78.Clear();_achievementsPaint78.Clear();var saved=_vehicleDetailsPaint78.ToArray();_vehicleDetailsPaint78.Clear();
        _achievementsFormatting78=true;
        try
        {
            var main=ParseDetailsHtml78(page.Html);
            IEnumerable<DetailsNode78> All(DetailsNode78 n)=>new[]{n}.Concat(n.Children.SelectMany(All));
            var nodes=All(main).ToArray();var table=nodes.First(n=>n.Tag=="table");
            var left=nodes.Single(n=>n.Tag=="trainz-object"&&n.Attributes.GetValueOrDefault("id")=="leftpane");
            var right=nodes.Single(n=>n.Tag=="trainz-object"&&n.Attributes.GetValueOrDefault("id")=="rightpane");
            float width=page.Rect[2]-page.Rect[0],inset=DetailsNumber78(table,"cellpadding",1)+DetailsNumber78(table,"cellspacing",1);
            float lw=DetailsNumber78(left,"width"),percent=DetailsNumber78(right,"width")/100;
            float first=lw+1+2*inset,second=percent*(width-first-2*inset)+1+2*inset;
            float divider=Art(page.Images["divider.tga"])is UiImage im?im.Height:throw new InvalidDataException("Original divider is missing.");
            // Original two-object factory r9: (8,56,240,328) and
            // (265,56,501.9795,328), before its style1 four-unit outset.
            foreach(var pane in new[]{new AchievementsPane78("leftpane",inset,divider+16+inset,lw,DetailsNumber78(left,"height")),
                new AchievementsPane78("rightpane",first+inset,divider+16+inset,percent*second,DetailsNumber78(right,"height"))})
            {
                if(!page.Elements.TryGetValue(pane.Id,out var element)||!element.TryGetValue("html",out string? html))throw new InvalidDataException("Original Achievements child HTML is missing.");
                var root=ParseDetailsHtml78(html);PrepareAchievementsImages78(root,page);
                _vehicleDetailsPaint78.Clear();pane.ContentH=LayoutDetailsNodes78(root.Children,0,0,pane.W,new(Vector4.One,0x80));
                if(pane.ContentH>pane.H){_vehicleDetailsPaint78.Clear();pane.ContentH=LayoutDetailsNodes78(root.Children,0,0,pane.W-16,new(Vector4.One,0x80));}
                pane.Paint.AddRange(_vehicleDetailsPaint78);pane.Scroll=Math.Clamp(oldScroll.GetValueOrDefault(pane.Id),0,Math.Max(0,pane.ContentH-pane.H));
                _achievementsPanes78.Add(pane);
                _achievementsPaint78.AddRange(pane.Paint.Select(p=>p with{X=p.X+pane.X,Y=p.Y+pane.Y-pane.Scroll}));
            }
        }
        finally{_achievementsFormatting78=false;_vehicleDetailsPaint78.Clear();_vehicleDetailsPaint78.AddRange(saved);}
    }
    private void LayoutSourceAchievements78(float w,float h)
    {
        if(_achievements78 is not{}page||_shellSettingsOpen)return;
        if(page.MainVisible&&(!_achievementsMinimized97||!UsesRestoreDock98))LayoutSourceAchievementsMain78(w,h);
        LayoutSourceAchievementAward78();
    }
    private void LayoutSourceAchievementsMain78(float w,float h)
    {
        if(_achievements78 is not{}page||_shellSettingsOpen)return;RebuildSourceAchievements78();
        var (x,y,cw,ch,d)=AchievementsMainFrame98(page);
        if(_achievementsMinimized97){AddControl(new UiControl{Id="achievements78-close",Text="Close",X=x+cw+7*d,Y=y-44*d,W=24*d,H=25*d,HitOnly=true,OnClick=CloseSourceAchievementsMain78});
        AddControl(new UiControl{Id="achievements78-minimize",Text="Minimize",X=x+cw-20.7f*d,Y=y-44.5f*d,W=25*d,H=25*d,HitOnly=true,OnClick=()=>_achievementsMinimized97=!_achievementsMinimized97}); // build97: original minimize
        return;}
        AddControl(new UiControl{Id="achievements78-body",Text="",X=x-36*d,Y=y-47*d,W=cw+77*d,H=ch+102*d,HitOnly=true});
        AddControl(new UiControl{Id="achievements78-close",Text="Close",X=x+cw+7*d,Y=y-44*d,W=24*d,H=25*d,HitOnly=true,OnClick=CloseSourceAchievementsMain78});
        AddControl(new UiControl{Id="achievements78-minimize",Text="Minimize",X=x+cw-20.7f*d,Y=y-44.5f*d,W=25*d,H=25*d,HitOnly=true,OnClick=()=>_achievementsMinimized97=!_achievementsMinimized97}); // build97: original minimize
        AddControl(new UiControl{Id="achievements78-ok",Text="OK",X=x+cw-31*d,Y=y+ch+3*d,W=32*d,H=32*d,HitOnly=true,OnClick=CloseSourceAchievementsMain78});
        ApplyNativeDialogFooterHits926(NativeDialogFooter926.AtFrame(new(x-36*d,y-47*d,cw+77*d,ch+102*d),d,false),"achievements78-ok");
        foreach(var pane in _achievementsPanes78)
        {
            float px=x+pane.X*d,py=y+pane.Y*d,bodyWidth=pane.W-(pane.ContentH>pane.H?16:0);
            AddControl(new UiControl{Id="achievements78-pane-"+pane.Id,Text="",X=px,Y=py,W=bodyWidth*d,H=pane.H*d,HitOnly=true});
            for(int i=0;i<pane.Paint.Count;i++)
            {
                var run=pane.Paint[i];if(run.Link is not{}url)continue;
                float top=Math.Max(0,run.Y-pane.Scroll),bottom=Math.Min(pane.H,run.Y-pane.Scroll+run.H),right=Math.Min(bodyWidth,run.X+run.W);
                if(bottom<=top||right<=run.X)continue;
                AddControl(new UiControl{Id="achievements78-link-"+pane.Id+"-"+i,Text=url,X=px+run.X*d,Y=py+top*d,W=(right-run.X)*d,H=(bottom-top)*d,HitOnly=true,OnClick=()=>ActivateSourceAchievements78(url)});
            }
            if(pane.ContentH<=pane.H)continue;
            float sx=px+(pane.W-16)*d;
            AddControl(new UiControl{Id="achievements78-track-"+pane.Id,Text="",X=sx,Y=py,W=16*d,H=pane.H*d,HitOnly=true});
            AddControl(new UiControl{Id="achievements78-up-"+pane.Id,Text="Scroll up",X=sx,Y=py,W=16*d,H=16*d,HitOnly=true,OnClick=()=>ScrollSourceAchievements78(pane.Id,-40)});
            AddControl(new UiControl{Id="achievements78-down-"+pane.Id,Text="Scroll down",X=sx,Y=py+(pane.H-16)*d,W=16*d,H=16*d,HitOnly=true,OnClick=()=>ScrollSourceAchievements78(pane.Id,40)});
        }
    }
    private void DrawSourceAchievements78(float w,float h)
    {
        if(_achievements78 is not{}page)return;
        if(page.MainVisible&&(!_achievementsMinimized97||!UsesRestoreDock98))DrawSourceAchievementsMain78(w,h);
        DrawSourceAchievementAward78();
    }
    private void DrawSourceAchievementsMain78(float w,float h)
    {
        if(_achievements78 is not{}page||_ui is null)return;RebuildSourceAchievements78();
        var (x,y,cw,ch,d)=AchievementsMainFrame98(page);
        if(_achievementsMinimized97){DrawAchievementsMinimized97(page.Title,x,y,cw,d);return;} // build97
        NativeBrowserFrame(x-36*d,y-47*d,cw+77*d,ch+102*d,d);
        float titleWidth=_ui.AndroidTextWidth(page.Title,d)/d;
        if(Art("hud_standard-dialog.png")is UiImage titleAtlas)_ui.ImageRegion(titleAtlas,x+(cw-(titleWidth+16)*d)/2,y-44*d,(titleWidth+16)*d,17*d,96,156,127,18,Vector4.One);
        _ui.AndroidText(x+(cw-titleWidth*d)/2,y-44*d,page.Title,Vector4.One,d);
        _ui.BeginClip(x,y,cw,ch);
        if(page.Images.TryGetValue("divider.tga",out string? image))DriverImage(image,x,y,cw,32*d);
        else throw new InvalidDataException("Original Achievements divider image is missing.");
        _ui.EndClip();
        foreach(var pane in _achievementsPanes78)
        {
            float px=x+pane.X*d,py=y+pane.Y*d;
            float left=MathF.Floor(pane.X-4),top=MathF.Floor(pane.Y-4),right=MathF.Floor(pane.X+pane.W+4),bottom=MathF.Floor(pane.Y+pane.H+4);
            SkinSlice("hud_background-well.png",x+left*d,y+top*d,(right-left)*d,(bottom-top)*d,0,0,16,16,8,8,8,8,d);
            float bodyWidth=pane.W-(pane.ContentH>pane.H?16:0);_ui.BeginClip(px,py,bodyWidth*d,pane.H*d);
            foreach(var run in pane.Paint)
            {
                float xx=px+run.X*d,yy=py+(run.Y-pane.Scroll)*d;
                if(run.Rectangle)_ui.Rect(xx,yy,run.W*d,run.H*d,run.Ink);
                else if(run.Image is{}key){if(!page.Images.TryGetValue(key,out string? file))throw new InvalidDataException("Unresolved Achievements image "+key);DriverImage(file,xx,yy,run.W*d,run.H*d);}
                else _ui.AndroidText(xx,yy,run.Text,run.Ink,d,1,1,run.Flags);
            }
            _ui.EndClip();if(pane.ContentH<=pane.H)continue;
            float sx=px+(pane.W-16)*d;_ui.Rect(sx,py,16*d,pane.H*d,new(48/255f,61/255f,67/255f,1));
            void Arrow(string direction,float yy)
            {string id="achievements78-"+(direction=="up"?"up-":"down-")+pane.Id;var control=_shellControls.FirstOrDefault(c=>c.Id==id);var feedback=control is null?new NativeUiButtonFeedback(true,0,false):UiButtonFeedback(control);string file="hud_native_arrow"+direction+"_"+feedback.OnOff+".png";DriverImage(file,sx,yy,16*d,16*d);RecordUiButtonPaint(control,feedback,file);}
            Arrow("up",py);Arrow("down",py+(pane.H-16)*d);
            DriverImage("hud_native_scrollbar.png",sx,py+(16+(pane.H-48)*pane.Scroll/(pane.ContentH-pane.H))*d,16*d,16*d);
        }
        if(Art("hud_standard-dialog.png")is UiImage closeAtlas)
        {
            var close=_shellControls.FirstOrDefault(c=>c.Id=="achievements78-close");
            var feedback=close is null?new NativeUiButtonFeedback(true,0,false):UiButtonFeedback(close);
            int column=feedback.StandardColumn+3;
            _ui.ImageRegion(closeAtlas,x+cw+7*d,y-44*d,24*d,25*d,column,101,24,25,Vector4.One);
            RecordUiButtonPaint(close,feedback,"hud_standard-dialog.png",column,101);
        }
        DrawAchievementsMinimize97(x,y,cw,d); // build97
        DrawNativeDialogFooter926(NativeDialogFooter926.AtFrame(new(x-36*d,y-47*d,cw+77*d,ch+102*d),d,false),"achievements78-ok");
    }
    private void RebuildSourceAchievementAward78()
        =>RebuildSourceAchievementAward78(_achievements78?.Award,_achievementsAwardPaint78);
    private void RebuildSourceAchievementAward78(SourceAchievementAward78? award,List<DetailsPaint78> paint)
    {
        paint.Clear();if(award is null||_ui is null)return;
        float width=award.Rect[2]-award.Rect[0],height=award.Rect[3]-award.Rect[1];
        var root=ParseDetailsHtml78(award.Html);
        void Images(DetailsNode78 node)
        {
            if(node.Tag=="img")
            {
                if(!node.Attributes.TryGetValue("src",out string? key)||!award.Images.TryGetValue(key,out string? file)||Art(file)is not UiImage image)
                    throw new InvalidDataException("Original award image is unresolved.");
                foreach(var dimension in new[]{("width",width,(float)image.Width),("height",height,(float)image.Height)})
                    node.Attributes[dimension.Item1]=DetailsDimension78(node,dimension.Item1,dimension.Item2,dimension.Item3).ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            foreach(var child in node.Children)Images(child);
        }
        Images(root);var saved=_vehicleDetailsPaint78.ToArray();_vehicleDetailsPaint78.Clear();_achievementsFormatting78=_achievementsAwardFormatting78=true;
        try
        {
            // Original HTML contains separate image/text BODY layers. Each
            // starts at the client origin; the text never follows the image.
            foreach(var html in root.Children.Where(n=>n.Tag=="html"))
                foreach(var body in html.Children.Where(n=>n.Tag=="body"))
                    LayoutDetailsNodes78(body.Children,0,0,width,new(Vector4.One,0x80));
            paint.AddRange(_vehicleDetailsPaint78);
        }
        finally{_achievementsFormatting78=_achievementsAwardFormatting78=false;_vehicleDetailsPaint78.Clear();_vehicleDetailsPaint78.AddRange(saved);}
    }
    private void LayoutSourceAchievementAward78()
    {
        if(_achievements78?.Award is not{}award)return;
        LayoutSourceAchievementAward78(award,_achievementsAwardPaint78,"achievements78-award",AcknowledgeSourceAchievementAward78);
    }
    private void LayoutSourceAchievementAward78(SourceAchievementAward78 award,List<DetailsPaint78> paint,string prefix,Action acknowledge)
    {
        RebuildSourceAchievementAward78(award,paint);float d=AchievementsDensity78;
        float x=award.Rect[0]*d,y=award.Rect[1]*d,cw=(award.Rect[2]-award.Rect[0])*d,ch=(award.Rect[3]-award.Rect[1])*d;
        AddControl(new UiControl{Id=prefix+"-body",Text="",X=x-36*d,Y=y-47*d,W=cw+77*d,H=ch+102*d,HitOnly=true});
        AddControl(new UiControl{Id=prefix+"-ok",Text="OK",X=x+cw-31*d,Y=y+ch+3*d,W=32*d,H=32*d,HitOnly=true,OnClick=acknowledge});
        ApplyNativeDialogFooterHits926(NativeDialogFooter926.AtFrame(new(x-36*d,y-47*d,cw+77*d,ch+102*d),d,false),prefix+"-ok");
    }
    private void DrawSourceAchievementAward78()
    {
        if(_achievements78?.Award is not{}award)return;
        DrawSourceAchievementAward78(award,_achievementsAwardPaint78,"achievements78-award");
    }
    private void DrawSourceAchievementAward78(SourceAchievementAward78 award,List<DetailsPaint78> paint,string prefix)
    {
        if(_ui is null)return;RebuildSourceAchievementAward78(award,paint);float d=AchievementsDensity78;
        float x=award.Rect[0]*d,y=award.Rect[1]*d,cw=(award.Rect[2]-award.Rect[0])*d,ch=(award.Rect[3]-award.Rect[1])*d;
        NativeBrowserFrame(x-36*d,y-47*d,cw+77*d,ch+102*d,d);_ui.BeginClip(x,y,cw,ch);
        foreach(var run in paint)
        {
            if(run.Image is{}key)DriverImage(award.Images[key],x+run.X*d,y+run.Y*d,run.W*d,run.H*d);
            else if(run.Rectangle)_ui.Rect(x+run.X*d,y+run.Y*d,run.W*d,run.H*d,run.Ink);
            else _ui.AndroidText(x+run.X*d,y+run.Y*d,run.Text,run.Ink,d,1,1,run.Flags);
        }
        _ui.EndClip();
        DrawNativeDialogFooter926(NativeDialogFooter926.AtFrame(new(x-36*d,y-47*d,cw+77*d,ch+102*d),d,false),prefix+"-ok");
    }
    private bool HandleSourceAchievementsPointer78(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(_achievements78 is not { MainVisible: true } page||_shellSettingsOpen||_achievementsMinimized97)
        {_achievementsDragPane78=null;return false;}
        var (_,y,_,_,d)=AchievementsMainFrame98(page);
        if(pressed)
        {
            _achievementsDragPane78=null;
            foreach(var pane in _achievementsPanes78)
            {
                if(pane.ContentH<=pane.H)continue;
                if(hit?.Id=="achievements78-track-"+pane.Id)
                {
                    _achievementsDragPane78=pane.Id;_achievementsThumb78=true;_achievementsMoved78=true;
                    float top=y+pane.Y*d,knob=top+(16+(pane.H-48)*pane.Scroll/(pane.ContentH-pane.H))*d;
                    _achievementsThumbOffset78=point.Y>=knob&&point.Y<=knob+16*d?point.Y-knob:8*d;break;
                }
                if(hit?.Id=="achievements78-pane-"+pane.Id||hit?.Id.StartsWith("achievements78-link-"+pane.Id+"-",StringComparison.Ordinal)==true)
                {_achievementsDragPane78=pane.Id;_achievementsThumb78=false;_achievementsPress78=point;_achievementsPressScroll78=pane.Scroll;_achievementsMoved78=false;break;}
            }
        }
        var active=_achievementsPanes78.FirstOrDefault(p=>p.Id==_achievementsDragPane78);if(active is null)return false;
        float delta=point.Y-_achievementsPress78.Y;
        if(MathF.Abs(delta)>4*d)_achievementsMoved78=true;
        if(!down)_achievementsDragPane78=null;
        if(!_achievementsMoved78)return false;
        float value=_achievementsThumb78
            ?(point.Y-y-active.Y*d-16*d-_achievementsThumbOffset78)/MathF.Max(d,(active.H-48)*d)*(active.ContentH-active.H)
            :_achievementsPressScroll78-delta/d;
        active.Scroll=Math.Clamp(value,0,Math.Max(0,active.ContentH-active.H));
        _uiPressedControl=_uiPressActivatedControl=null;
        return true;
    }
    private void UpdateSourceAchievementsWheel78(Vector2 point,float delta)
    {
        if(_achievements78 is not{}page||delta==0||_shellSettingsOpen)return;float d=AchievementsDensity78;
        // Independent native Browser windows: the award owns wheel input over
        // its complete frame. Its fitted square content has no scrolling; do
        // not send that event to the covered main browser's old pane bounds.
        if(page.Award is{}award&&point.X>=(award.Rect[0]-36)*d&&point.X<(award.Rect[2]+41)*d&&
            point.Y>=(award.Rect[1]-47)*d&&point.Y<(award.Rect[3]+55)*d)
        {_shellClickConsumed=true;return;}
        if(!page.MainVisible||_achievementsMinimized97)return;
        var (x,y,_,_,mainDensity)=AchievementsMainFrame98(page);
        foreach(var pane in _achievementsPanes78)if(point.X>=x+pane.X*mainDensity&&point.X<x+(pane.X+pane.W)*mainDensity&&
            point.Y>=y+pane.Y*mainDensity&&point.Y<y+(pane.Y+pane.H)*mainDensity)
        {pane.Scroll=Math.Clamp(pane.Scroll-delta*40,0,Math.Max(0,pane.ContentH-pane.H));_shellClickConsumed=true;return;}
    }
}
