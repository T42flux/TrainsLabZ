using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // SavegameMenu.GetSavegameListHTML enumerates every saved tag and keeps
    // listpane.scroll across refresh. RoutesMenu uses the same child browser.
    // The desktop adapter retains that viewport/scroll owner; files are never
    // truncated to the first nine rows. Source tables supply the row geometry.
    private readonly Dictionary<string,float> _browserListScroll78=new();
    private string? _browserListGesture78;
    private Vector2 _browserListPress78;
    private float _browserListPressScroll78,_browserListThumbOffset78;
    private bool _browserListMoved78,_browserListThumb78;

    private bool BrowserHasList78=>BrowserPage&&!_browserRouteSaves93&&!_browserTutorials121&&(_shellState!=ShellStateKind.MainMenu||_browserSaved);
    private string BrowserListKey78=>_browserSaved&&_shellState==ShellStateKind.MainMenu?"saves":
        _shellState==ShellStateKind.Routes?"routes":_browserTutorials121?"tutorials":"sessions:"+_shellRoute?.Id;
    private bool BrowserListOwnsInput78=>BrowserHasList78&&BrowserScrollOwnsInput98;
    private bool BrowserScrollOwnsInput98=>_shellFocus&&!_shellSettingsOpen&&!_browserPopup&&!_browserDeleteConfirm&&
        !_driverHelpOpen&&!SourceHelpOwnsInput78;
    private static bool BrowserScrollCovered98(UiControl? hit)=>
        hit?.Id.StartsWith("achievements78-",StringComparison.Ordinal)==true;
    private (float X,float Y,float W,float H,float Pitch) BrowserListBounds78(float w,float h)
    {
        return BrowserSourceListBounds78(w,h);
    }
    private int BrowserListCount78=>_browserSaved&&_shellState==ShellStateKind.MainMenu?_browserSaves.Count:
        _shellState==ShellStateKind.Routes?(_shellMenu?.Routes.Count(route=>!route.Hidden97f1)??0)+_userRoutes97f1.Count:
        _shellSessions.Count+InlineRouteSaves93.Count;
    private float BrowserListMax78(float w,float h)
    {
        var b=BrowserListBounds78(w,h);return MathF.Max(0,BrowserSourceContentHeight78(w,h)-b.H);
    }
    private float BrowserListScroll78(float w,float h)
    {
        // Store base-row-relative units (36 source pixels for Saved), including
        // variable-height wrapped rows. These transient units are unchanged;
        // a reference FBO, DPI change or resize
        // does not reinterpret the same scroll as physical pixels at a new size.
        // Reading a passive/capture layout must not alter the retained owner.
        return Math.Clamp(_browserListScroll78.GetValueOrDefault(BrowserListKey78)*BrowserListBounds78(w,h).Pitch,
            0,BrowserListMax78(w,h));
    }
    private void SetBrowserListScroll78(float value)
    {
        _browserListScroll78[BrowserListKey78]=Math.Clamp(value,0,BrowserListMax78(ShellUiW,ShellUiH))/
            BrowserListBounds78(ShellUiW,ShellUiH).Pitch;
        _uiPressedControl=null;_uiPressActivatedControl=null;
    }
    private void RevealSelectedBrowserRoute78()
    {
        if (_shellRoute is not { } selected) return;
        var routes = BrowserRoutes97f1;
        int index = routes.FindIndex(route => route.Id == selected.Id);
        var bounds = BrowserListBounds78(ShellUiW, ShellUiH);
        if (index < 0 || routes.Count * bounds.Pitch <= bounds.H) return;

        // Original RoutesMenu.ScrollListForSelection divides the integer
        // source pane height before writing the selected route's scroll.
        var (density, _, _) = BrowserSourceSpace78(ShellUiW, ShellUiH);
        int sourceHeight = (int)MathF.Round(bounds.H / density);
        SetBrowserListScroll78(index * bounds.Pitch - (sourceHeight / 2) * density);
    }

    private static bool IsBrowserRow78(string id)=>!id.StartsWith("session-browser83-",StringComparison.Ordinal)&&(
        id.StartsWith("route-",StringComparison.Ordinal)||id.StartsWith("session-",StringComparison.Ordinal)||id.StartsWith("saved-row-",StringComparison.Ordinal)||
        id.StartsWith("browser-open-route-",StringComparison.Ordinal)||id.StartsWith("browser-open-session-",StringComparison.Ordinal)||
        id.StartsWith("browser-open-save93-",StringComparison.Ordinal));
    private bool BrowserControlAllowsPoint78(UiControl c,Vector2 point)
    {
        if(!IsBrowserRow78(c.Id))return true;
        if(!BrowserHasList78)return false;
        var b=BrowserListBounds78(ShellUiW,ShellUiH);
        return point.X>=b.X&&point.X<b.X+b.W&&point.Y>=b.Y&&point.Y<b.Y+b.H;
    }

    private IEnumerable<UiControl> BrowserListRows78(float w,float h)
    {
        if(!BrowserHasList78)yield break;
        var b=BrowserListBounds78(w,h);float scroll=BrowserListScroll78(w,h);
        bool Visible(int i)=>b.Y+i*b.Pitch-scroll+b.Pitch>b.Y&&b.Y+i*b.Pitch-scroll<b.Y+b.H;
        if(_browserSaved&&_shellState==ShellStateKind.MainMenu)
        {
            float top=b.Y-scroll;
            for(int i=0;i<_browserSaves.Count;i++)
            {
                float height=BrowserSourceSavedRowHeight78(i,w,h),rowTop=top;top+=height;
                if(rowTop+height<=b.Y||rowTop>=b.Y+b.H)continue;
                BrowserSave saved=_browserSaves[i];
                yield return new UiControl{Id="saved-row-"+i,Text=saved.Name,X=b.X,Y=rowTop,W=b.W,H=height,
                    Selected=ReferenceEquals(saved,_browserSave),OnClick=()=>_browserSave=saved};
            }
        }
        else if(_shellState==ShellStateKind.Routes)
        {
            int i=0;
            foreach(var route in BrowserRoutes97f1)
            {
                int index=i++;if(!Visible(index))continue;
                var row=route;
                yield return new UiControl{Id="route-"+row.Id,Text=InstalledRouteName93(row),X=b.X,Y=b.Y+index*b.Pitch-scroll,W=b.W,H=b.Pitch,
                    Selected=row==_shellRoute,OnClick=()=>SelectBrowserRoute(row)};
            }
        }
        else
        {
            for(int i=0;i<_shellSessions.Count;i++)
            {
                if(!Visible(i))continue;
                var row=_shellSessions[i];
                yield return new UiControl{Id="session-"+row.Id,Text=BrowserSessionName(row),X=b.X,Y=b.Y+i*b.Pitch-scroll,W=b.W,H=b.Pitch,
                    Selected=row==_browserSession&&SelectedInlineSave93 is null,OnClick=()=>{_browserSession=row;_browserSave=null;}};
            }
            // build93: this route's saved states sit inline after its sessions,
            // titled by their save name (fallback game-state-snapshot).
            var saves93=InlineRouteSaves93;
            for(int j=0;j<saves93.Count;j++)
            {
                int i=_shellSessions.Count+j;if(!Visible(i))continue;
                var save=saves93[j];
                yield return new UiControl{Id=InlineSaveRowPrefix93+j,Text=save.Name,X=b.X,Y=b.Y+i*b.Pitch-scroll,W=b.W,H=b.Pitch,
                    Selected=ReferenceEquals(save,_browserSave),OnClick=()=>_browserSave=save};
            }
        }
    }

    private void LayoutBrowserList78(float w,float h)
    {
        float s=w/1932f;
        foreach(var row in BrowserListRows78(w,h))
        {
            AddControl(row);
            if(row.Id.StartsWith("route-",StringComparison.Ordinal))
            {
                string routeId=row.Id[6..];var route=BrowserRoutes97f1.Single(r=>r.Id==routeId);
                AddControl(new UiControl{Id="browser-open-route-"+routeId,X=row.X+row.W-64*s,Y=row.Y,W=64*s,H=row.H,
                    OnClick=()=>{SelectBrowserRoute(route);OpenSelectedRouteSessions98("route-open");}});
            }
            else if(row.Id.StartsWith(InlineSaveRowPrefix93,StringComparison.Ordinal))
            {
                int j=int.Parse(row.Id[InlineSaveRowPrefix93.Length..]);var save=InlineRouteSaves93[j];
                AddControl(new UiControl{Id="browser-open-save93-"+j,X=row.X+row.W-64*s,Y=row.Y,W=64*s,H=row.H,
                    Enabled=save.Error is null,OnClick=()=>{_browserSave=save;ResumeRouteSave93();}});
            }
            else if(row.Id.StartsWith("session-",StringComparison.Ordinal))
            {
                string sessionId=row.Id[8..];var session=_shellSessions.Single(r=>r.Id==sessionId);
                AddControl(new UiControl{Id="browser-open-session-"+sessionId,X=row.X+row.W-64*s,Y=row.Y,W=64*s,H=row.H,
                    Enabled=BrowserProfilePlayable98(session),OnClick=()=>BeginPlayableBrowserSession98(session)});
            }
        }
        if(BrowserListMax78(w,h)<=0)return;
        var b=BrowserListBounds78(w,h);float size=MathF.Min(24*s,b.H*.25f),x=b.X+b.W-size;
        AddControl(new UiControl{Id="browser-list-scrollup",X=x,Y=b.Y,W=size,H=size,HitOnly=true,
            OnClick=()=>SetBrowserListScroll78(BrowserListScroll78(ShellUiW,ShellUiH)-b.Pitch)});
        AddControl(new UiControl{Id="browser-list-scrolldown",X=x,Y=b.Y+b.H-size,W=size,H=size,HitOnly=true,
            OnClick=()=>SetBrowserListScroll78(BrowserListScroll78(ShellUiW,ShellUiH)+b.Pitch)});
        AddControl(new UiControl{Id="browser-list-track93",X=x,Y=b.Y+size,W=size,H=MathF.Max(0,b.H-2*size),HitOnly=true});
        float knobY=b.Y+size+(b.H-3*size)*BrowserListScroll78(w,h)/BrowserListMax78(w,h);
        AddControl(new UiControl{Id="browser-list-scrollthumb",X=x,Y=knobY,W=size,H=size,HitOnly=true});
    }

    private void DrawBrowserListScrollbar78(float w,float h,bool controls)
    {
        float max=BrowserListMax78(w,h);if(max<=0||_ui is null)return;
        var b=BrowserListBounds78(w,h);float size=MathF.Min(24*w/1932f,b.H*.25f),x=b.X+b.W-size;
        _ui.Rect(x,b.Y,size,b.H,new Vector4(48/255f,61/255f,67/255f,1));
        void Arrow(string id,string direction,float y)
        {
            var c=controls?_shellControls.FirstOrDefault(v=>v.Id==id):null;
            var feedback=c is null?new NativeUiButtonFeedback(true,0,false):UiButtonFeedback(c);
            string art="hud_native_arrow"+direction+"_"+feedback.OnOff+".png";
            DriverImage(art,x,y,size,size);
            if(controls)RecordUiButtonPaint(c,feedback,art);
        }
        Arrow("browser-list-scrollup","up",b.Y);Arrow("browser-list-scrolldown","down",b.Y+b.H-size);
        float knobY=b.Y+size+(b.H-3*size)*BrowserListScroll78(w,h)/max;
        DriverImage("hud_native_scrollbar.png",x,knobY,size,size);
    }

    private bool UpdateBrowserListWheel78(Vector2 point,float delta)
    {
        if(!float.IsFinite(delta)||delta==0||_pointerRouter.Cancelled||!BrowserListOwnsInput78||BrowserScrollCovered98(UiControlAt(point)))return false;
        var b=BrowserListBounds78(ShellUiW,ShellUiH);
        if(point.X<b.X||point.X>=b.X+b.W||point.Y<b.Y||point.Y>=b.Y+b.H)return false;
        // An old drag anchor must not overwrite the scroll from this wheel sample.
        _browserListGesture78=null;
        float before=BrowserListScroll78(ShellUiW,ShellUiH);
        SetBrowserListScroll78(before-delta*b.Pitch);
        _shellClickConsumed=true;
        return BrowserListScroll78(ShellUiW,ShellUiH)!=before;
    }

    private bool HandleBrowserListPointer78(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(!_shellFocus||_pointerRouter.Cancelled||_mobileTouch136.SuppressTap||!BrowserListOwnsInput78){_browserListGesture78=null;return false;}
        var b=BrowserListBounds78(ShellUiW,ShellUiH);
        if(pressed&&BrowserScrollCovered98(hit)){_browserListGesture78=null;return false;}
        if(pressed&&BrowserListMax78(ShellUiW,ShellUiH)>0&&
            point.X>=b.X&&point.X<b.X+b.W&&point.Y>=b.Y&&point.Y<b.Y+b.H)
        {
            if(hit?.Id is "browser-list-scrollup" or "browser-list-scrolldown")return false;
            _browserListGesture78=BrowserListKey78;_browserListPress78=point;
            _browserListPressScroll78=BrowserListScroll78(ShellUiW,ShellUiH);_browserListMoved78=false;
            _browserListThumb78=hit?.Id is "browser-list-scrollthumb" or "browser-list-track93";
            _browserListThumbOffset78=hit?.Id=="browser-list-scrollthumb"?point.Y-hit!.Y:hit?.Id=="browser-list-track93"?hit.W*.5f:0;
            if(_browserListThumb78)
            {
                var knob=ScrollKnobGeometry88("browser-list",BrowserListScroll78(ShellUiW,ShellUiH),BrowserListMax78(ShellUiW,ShellUiH));
                if(hit?.Id=="browser-list-track93")SetBrowserListScroll78((point.Y-_browserListThumbOffset78-knob.Top)/MathF.Max(1,knob.Travel)*BrowserListMax78(ShellUiW,ShellUiH));
                _uiPressedControl=null;_shellClickConsumed=true;return true;
            }
        }
        if(_browserListGesture78!=BrowserListKey78)return false;
        _browserListMoved78|=UiMovementExceedsTapSlop98(point,_browserListPress78);
        if(_browserListThumb78||_browserListMoved78)
        {
            var knob=ScrollKnobGeometry88("browser-list",BrowserListScroll78(ShellUiW,ShellUiH),BrowserListMax78(ShellUiW,ShellUiH));
            float value=_browserListThumb78
                ?(point.Y-_browserListThumbOffset78-knob.Top)/MathF.Max(1,knob.Travel)*BrowserListMax78(ShellUiW,ShellUiH)
                :_browserListPressScroll78- (point.Y-_browserListPress78.Y);
            SetBrowserListScroll78(value);_shellClickConsumed=true;
            if(!down)_browserListGesture78=null;
            return true;
        }
        if(!down)_browserListGesture78=null;
        return false;
    }
}
