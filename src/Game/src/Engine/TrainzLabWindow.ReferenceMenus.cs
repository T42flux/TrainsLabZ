using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace TrainzLab.Engine;

/// <summary>Mobile-reference menu and Find Object presentation over live owners.
/// Reference: Driver/Main-Menu/13-53-39-418, Help/19-39-27-619 and
/// Find-Object/19-39-01-540 in the user's original capture library.</summary>
public sealed partial class TrainzLabWindow
{
    private bool _driverHelpOpen;
    private string _driverFindType="All",_driverFindName="",_driverFindQuery="";
    private string? _driverFindSelected;
    private WeakReference<TrainSim>? _driverFindSelectionWorld98;
    private bool _driverFindTyping,_driverFindSelectAll,_driverFindMinimized;
    private bool _driverFindTypeOpen93;
    private bool _findScrollCapture93;
    private int _findScrollPointer93=-1;
    private float _findScrollGrab93;
    private static readonly string[] FindTypes={"All","Trains","Junctions","Signals","Trackmarks","Industries","Crossings","Trackside objects"};
    private sealed record FindEntry(string Key,string Name,string Type,Vector3 Position);
    private static string FindSplitKey98(uint managerIdentity)
        => "split:" + managerIdentity.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private List<FindEntry> FindEntries()
    {
        static bool Named(string name,string kuid)
        {
            if(string.IsNullOrWhiteSpace(name))return false;
            // The VM substitutes an asset KUID for unnamed track objects.
            // Original Find Object lists named placements, not those debug identities.
            string cleaned=name.Replace("kuid", "",StringComparison.OrdinalIgnoreCase)
                .Replace("_","-").Replace(" ","").Replace(":","");
            return !string.Equals(cleaned,kuid.Replace(":",""),StringComparison.OrdinalIgnoreCase);
        }
        var rows=new List<FindEntry>();
        if(_sim is not null)foreach(var train in _sim.Trains.Where(t=>!t.Consumed))
            rows.Add(new("train:"+train.ConsistIndex,train.Name,"Trains",train.FrontPosition));
        if(_sim is { } sim&&_driverFindType is "All" or "Trains")
        {
            foreach(var clone in sim.ActiveCloneManagers.Where(sim.IsSplitCloneActive))
            {
                var target=new NativeQuickDriveRouteTarget(sim,clone,clone.ManagerIdentity);
                if(sim.TryQuickDriveRouteMembers(target,out var members))
                    rows.Add(new(FindSplitKey98(clone.ManagerIdentity), clone.Name, "Trains", MapCarPosition(members[0])));
            }
        }
        if(_gslHost is not null)foreach(var obj in _gslHost.RouteObjects)
        {
            string name97=string.IsNullOrWhiteSpace(obj.MapName)?obj.Name:obj.MapName; // build97: the map name, as the original lists it
            if(!Named(name97,obj.Kuid))continue;
            string type=obj.Kind switch {"junction_lever"=>"Junctions","signal"=>"Signals","trackmark"=>"Trackmarks","industry"=>"Industries","crossing"=>"Crossings",_=>"Trackside objects"};
            rows.Add(new("object:"+obj.Index,name97,type,obj.Position));
        }
        if (_gslHost is not null) foreach (var signal in _gslHost.Signals)
        {
            string name = string.IsNullOrWhiteSpace(signal.MapName) ? signal.Name : signal.MapName;
            if (Named(name, signal.Kuid)) rows.Add(new("signal:" + signal.Index, name, "Signals", signal.Position));
        }
        return rows.Where(r=>(_driverFindType=="All"||r.Type==_driverFindType) &&
            (_driverFindQuery.Length==0||r.Name.Contains(_driverFindQuery,StringComparison.OrdinalIgnoreCase)))
            .OrderBy(r=>r.Name,StringComparer.OrdinalIgnoreCase).ToList();
    }
    private (float X,float Y,float S) FindBounds(float w,float h)
    {
        float s=MathF.Min(w/1600f,(h-40)/364f);
        return ((w-530.33f*s)/2-.795f*s,(h-364f*s)/2-1.325f*s,s);
    }
    private void OpenFindObject()
    {
        if (_sim is { } world && (_driverFindSelectionWorld98 is null ||
            !_driverFindSelectionWorld98.TryGetTarget(out var preceding) || !ReferenceEquals(preceding, world)))
        {
            // A retained key may name a different actor in a replacement world.
            _driverFindSelectionWorld98 = new(world);
            _driverFindSelected = null;
            _driverFindMinimized = false;
        }
        if (_driverFindOpen && _driverFindMinimized)
        {
            RestoreFindObject98();
            return;
        }
        _driverMenuOpen=_driverHelpOpen=false;_driverFindOpen=true;
        _driverFindPage=0;_driverFindQuery="";_driverFindTyping=false;_driverFindMinimized=false;
        _driverFindTypeOpen93=false;_driverFindSelectAll=true; // build97
        var rows=FindEntries();
        string currentTrainKey = HasSelectedNativeRouteManager && _quickDriveNativeSelection is { } split
            ? FindSplitKey98(split.ManagerIdentity) : "train:" + _consistIndex;
        var selected=rows.FirstOrDefault(r=>r.Key==_driverFindSelected)
            ??rows.FirstOrDefault(r=>r.Key==currentTrainKey)??rows.FirstOrDefault();
        _driverFindSelected=selected?.Key;_driverFindName=selected?.Name??"";
        KeepFindSelectionVisible98(rows);
    }
    private void SelectFindEntry(FindEntry row)
    {
        _driverFindSelected=row.Key;_driverFindName=row.Name;_driverFindTyping=false;_driverFindQuery="";_driverFindSelectAll=true;
        KeepFindSelectionVisible98(FindEntries());
    }
    private void KeepFindSelectionVisible98(List<FindEntry> rows)
    {
        const int visible=6;
        int last=Math.Max(0,rows.Count-visible);
        _driverFindPage=Math.Clamp(_driverFindPage,0,last);
        int selected=rows.FindIndex(row=>row.Key==_driverFindSelected);
        if(selected<0)return;
        if(selected<_driverFindPage)_driverFindPage=selected;
        else if(selected>=_driverFindPage+visible)_driverFindPage=selected-visible+1;
    }
    private void CycleFindType(int direction)
    {
        int i=Array.IndexOf(FindTypes,_driverFindType);
        SelectFindType98(FindTypes[(i+direction+FindTypes.Length)%FindTypes.Length]);
    }
    private void SelectFindType98(string type)
    {
        _driverFindType=type;
        _driverFindTyping=false;_driverFindSelectAll=true;
        _driverFindPage=0;_driverFindQuery="";
        var first=FindEntries().FirstOrDefault();_driverFindSelected=first?.Key;_driverFindName=first?.Name??"";
    }
    private void ScrollFind(int rows)
        =>_driverFindPage=Math.Clamp(_driverFindPage+rows,0,Math.Max(0,FindEntries().Count-6));
    private bool FindSelectionAvailable98(List<FindEntry> rows)
        =>_driverFindSelected is not null&&rows.Exists(row=>row.Key==_driverFindSelected);

    private void AcceptFindObject()
    {
        if(_driverFindSelected is null)return;
        var row=FindEntries().FirstOrDefault(r=>r.Key==_driverFindSelected);
        if(row is null)
        {
            _driverFindSelected=null;
            if(!_driverFindTyping)_driverFindName="";
            PlayerMessage("The selected original camera object is no longer available.");
            return;
        }
        if(row.Key.StartsWith("train:",StringComparison.Ordinal)&&int.TryParse(row.Key[6..],out int trainIndex)&&
            _sim is not null&&trainIndex>=0&&trainIndex<_sim.Trains.Count&&!_sim.Trains[trainIndex].Consumed)
            SelectPickedCarCamera89(()=>SelectActiveTrain(trainIndex));
        else if(row.Key.StartsWith("split:",StringComparison.Ordinal)?!SelectFindSplitConsist98(row.Key):!AcceptSourceFindCamera89(row.Key))
        {PlayerMessage("The selected original camera object is no longer available.");return;}
        _driverFindOpen=false;_driverFindTyping=false;
    }
    private bool SelectFindSplitConsist98(string key)
    {
        if(_sim is not { } sim||!uint.TryParse(key.AsSpan(6),System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture,out uint identity))return false;
        var clone=sim.ActiveCloneManagers.FirstOrDefault(row=>row.ManagerIdentity==identity&&sim.IsSplitCloneActive(row));
        if(clone is null)return false;
        var target=new NativeQuickDriveRouteTarget(sim,clone,identity);
        if(!sim.TryQuickDriveRouteMembers(target,out var members))return false;
        string lead=members[0].SourceKey;
        SelectPickedCarCamera89(()=>SelectNativeClone98(target,members,lead),lead);
        return true;
    }
    private void AppendFindText(string text)
    {
        if(!FindOwnsTextInput98)return;
        if(_driverFindSelectAll){_driverFindName="";_driverFindSelectAll=false;}
        _driverFindName=AppendFindQuery98(_driverFindName,text);
        _driverFindQuery=_driverFindName;_driverFindPage=0;
        _driverFindSelected=FindEntries().FirstOrDefault()?.Key;
    }
    private static string AppendFindQuery98(string current,string text)
    {
        foreach(var rune in text.EnumerateRunes())
        {
            if(System.Text.Rune.IsControl(rune))continue;
            if(current.Length+rune.Utf16SequenceLength>120)break;
            current+=rune.ToString();
        }
        return current;
    }
    private static string BackspaceFindQuery98(string current)
        =>current.Length==0?current:current[..System.Globalization.StringInfo.ParseCombiningCharacters(current)[^1]];
    private bool FindOwnsInput98=>DriverFindVisible98&&_shellFocus&&!_shellSettingsOpen&&!_driverSettingsOpen&&
        !DriverConfirmOpen&&!_driverSaveNameOpen&&!SourceHelpOwnsInput78&&!GameplayAwardOwnsInput83&&!ExceptionModal98&&
        !SessionBrowserOwnsInput83;
    private bool FindOwnsTextInput98=>FindOwnsInput98&&_driverFindTyping&&!_driverFindTypeOpen93;
    private bool FindObjectOwnsWheel98(Vector2 point)
    {
        var (x,y,s)=FindBounds(ShellUiW,ShellUiH);
        string? hit=UiControlAt(point)?.Id;
        bool owned=hit is null or "hud-find-prev" or "hud-find-next" or "hud-find-scroll" ||
            hit.StartsWith("hud-found-",StringComparison.Ordinal);
        return owned&&point.X>=x+53.5f*s&&point.X<x+467.8f*s&&point.Y>=y+148.3f*s&&point.Y<y+281.3f*s;
    }
    private void UpdateFindInput()
    {
        if(!FindOwnsInput98)return;
        bool enter=KeyboardState.IsKeyPressed(Keys.Enter)||KeyboardState.IsKeyPressed(Keys.KeyPadEnter);
        if(_driverFindTypeOpen93)
        {
            if(KeyboardState.IsKeyPressed(Keys.Down))CycleFindType(1);
            if(KeyboardState.IsKeyPressed(Keys.Up))CycleFindType(-1);
            if(enter)_driverFindTypeOpen93=false;
            return;
        }
        float wheel=MouseState.ScrollDelta.Y;
        if(wheel!=0 && FindObjectOwnsWheel98(UiPointer))
        {
            ScrollFind(-MathF.Sign(wheel));
            if(_uiPressedControl?.StartsWith("hud-found-",StringComparison.Ordinal)==true)
                _uiPressedControl=_uiPressActivatedControl=null;
        }
        if(_driverFindTyping&&KeyboardState.IsKeyPressed(Keys.Backspace))
        {
            if(_driverFindSelectAll)_driverFindName="";
            else _driverFindName=BackspaceFindQuery98(_driverFindName);
            _driverFindSelectAll=false;_driverFindQuery=_driverFindName;
            _driverFindSelected=FindEntries().FirstOrDefault()?.Key;_driverFindPage=0;
        }
        if(enter){AcceptFindObject();return;}
        if(KeyboardState.IsKeyPressed(Keys.Down))ScrollFind(1);
        if(KeyboardState.IsKeyPressed(Keys.Up))ScrollFind(-1);
    }
    private void LayoutFindObjectOld97(float w,float h)
    {
        _driverBackdropControls.AddRange(_shellControls);_shellControls.Clear();
        var(x,y,s)=FindBounds(w,h);
        void Button(string id,float px,float py,float bw,float bh,Action action,string? icon=null)
            =>DriverButton(id,"",x+px*s,y+py*s,bw*s,bh*s,action,icon);
        Button("hud-find-close",483.709f,3.179f,31.258f,31.258f,()=>_driverFindOpen=false);
        Button("hud-find-minimize",447.682f,1.589f,31.788f,31.788f,()=>_driverFindMinimized=!_driverFindMinimized);
        if(_driverFindMinimized)return;
        Button("hud-find-type",144,62,324,26,()=>{_driverFindTypeOpen93=!_driverFindTypeOpen93;_driverFindTyping=false;});
        Button("hud-find-name",52,122,416,25,()=>{_driverFindTyping=true;_driverFindSelectAll=true;});
        var rows=FindEntries();_driverFindPage=Math.Clamp(_driverFindPage,0,Math.Max(0,rows.Count-6));
        for(int i=0;i<6&&_driverFindPage+i<rows.Count;i++)
        {var row=rows[_driverFindPage+i];Button("hud-found-"+(_driverFindPage+i),52,148+i*21,394,21,()=>SelectFindEntry(row));}
        Button("hud-find-prev",447,148,20,20,()=>ScrollFind(-1),"hud_native_arrowup_off.png");
        Button("hud-find-next",447,254,20,20,()=>ScrollFind(1),"hud_native_arrowdown_off.png");
        Button("hud-find-scroll",447,169,20,84,()=>
            _driverFindPage=(int)MathF.Round(Math.Clamp((_shellActionPointer.Y-(y+179*s))/(64*s),0,1)*Math.Max(0,rows.Count-6)));
        Button("hud-find-accept",418.543f,303.046f,35.497f,35.497f,AcceptFindObject);
        _shellControls[^1].Enabled=FindSelectionAvailable98(rows);
         Button("hud-find-cancel",466.755f,304.106f,35.497f,35.497f,()=>_driverFindOpen=false);
        ApplyNativeDialogFooterHits926(NativeDialogFooter926.AtFrame(new(x,y,530.33f*s,364*s),1.2715f*s,true),"hud-find-accept","hud-find-cancel");
        if(_driverFindTypeOpen93)
        {
            // The open list owns input, including the click-away region. Add it
            // last so it cannot click through to object rows or the footer.
            _shellControls.Clear();
            Button("hud-find-types-dismiss",0,0,530.33f,364,()=>_driverFindTypeOpen93=false);
            for(int i=0;i<FindTypes.Length;i++)
            {
                int choice=i;Button("hud-find-type-choice-"+i,144,88+i*24,324,24,()=>
                {
                    SelectFindType98(FindTypes[choice]);
                    _driverFindTypeOpen93=false;
                });
            }
        }
    }
    private void DrawFindObjectOld97(float w,float h)
    {
        var(x,y,s)=FindBounds(w,h);
        NativeDialog(x,y,530.33f*s,(_driverFindMinimized?40:364)*s,"Find Object",1.2715f*s);
        DrawUiAtlasButton("hud-find-close",x+483.709f*s,y+3.179f*s,31.258f*s,100);
        DrawUiAtlasButton("hud-find-minimize",x+447.682f*s,y+1.589f*s,31.788f*s,125);
        if(_driverFindMinimized)return;
        // Full original footer-part source: native1706,910,288x122.4.
        // Its9px-high plateau becomes y931.6, matching original932..934.
        void Text(float px,float py,string text,Vector4 ink,float size=1f)
            =>_ui!.Text(x+px*s,y+py*s,text,ink,size*s);
        // Actual3020FBO vs original19:39:01: common label ink was6..7px left
        // and4..5px high. Correct only these anchors (s=1.8875); do not alter
        // global glyphs, selected values, live sorting or the modal hit targets.
        Text(60.5f,67.5f,"Type :",ShellInk);Text(60.5f,98.5f,"Objects :",ShellInk);
        void Well(float px,float py,float pw,float ph)
        {
            _ui!.Rect(x+px*s,y+py*s,pw*s,ph*s,new(.145f,.27f,.33f,1));
            _ui.Rect(x+px*s,y+py*s,pw*s,s,new(.04f,.10f,.13f,1));
            _ui.Rect(x+px*s,y+py*s,s,ph*s,new(.04f,.10f,.13f,1));
            _ui.Rect(x+px*s,y+(py+ph-1)*s,pw*s,s,new(.47f,.58f,.63f,1));
        }
        Well(144,62,324,26);
        Text(144+(308-_ui!.TextWidth(_driverFindType,1f))/2,65,_driverFindType,new(.90f,.90f,.40f,1));
        // Reuse the admitted original down-arrow crop rather than ASCII < >.
        if(Art("hud_native_arrowdown_off.png") is {} typeArrow)
            _ui.Image(typeArrow,x+448*s,y+65*s,20*s,20*s,Vector4.One);
        Well(52,122,416,153);
        _ui.Rect(x+53*s,y+123*s,414*s,24*s,new(.13f,.25f,.31f,1));
        if(_driverFindTyping&&_driverFindSelectAll)
            _ui.Rect(x+58*s,y+124*s,Math.Min(400,_ui.TextWidth(_driverFindName,1))*s,21*s,new(.25f,.52f,.81f,1));
        Text(61,124,Fit(_driverFindName,43),ShellInk);
        var rows=FindEntries();
        for(int i=0;i<6&&_driverFindPage+i<rows.Count;i++)
        {
            var row=rows[_driverFindPage+i];
            if(row.Key==_driverFindSelected)_ui.Rect(x+54*s,y+(148+i*21)*s,392*s,21*s,new(.33f,.53f,.62f,1));
            Text(61,148+i*21,Fit(row.Name,42),ShellInk,.94f);
        }
        // Same original standalone arrow/sphere family as native scrollbars;
        // never squash or crop an unrelated AI command-strip button here.
        void Arrow(string id,float py)
        {
            var control=_shellControls.FirstOrDefault(c=>c.Id==id);
            if(control is not null && UiSpriteFile(control) is {} file && Art(file) is {} arrow)
                _ui.Image(arrow,x+447*s,y+py*s,20*s,20*s,Vector4.One);
        }
        Arrow("hud-find-prev",148);Arrow("hud-find-next",254);
        var knob=FindScrollGeometry93(w,h);
        DriverImage("hud_native_scrollbar.png",knob.X,knob.Y,knob.W,knob.H);
        DrawNativeDialogFooter926(NativeDialogFooter926.AtFrame(new(x,y,530.33f*s,364*s),1.2715f*s,true),"hud-find-accept","hud-find-cancel");
        if(_driverFindTypeOpen93)
        {
            NativeMenu(x+144*s,y+88*s,324*s,FindTypes.Length*24*s,s);
            for(int i=0;i<FindTypes.Length;i++)
            {
                if(FindTypes[i]==_driverFindType)_ui.Rect(x+146*s,y+(88+i*24)*s,320*s,24*s,new(.33f,.53f,.62f,1));
                Text(152,92+i*24,FindTypes[i],ShellInk,.94f);
            }
        }
    }
    private (float X,float Y,float W,float H,float Top,float Travel,int Max) FindScrollGeometryOld97(float w,float h)
    {
        var(x,y,s)=FindBounds(w,h);int max=Math.Max(0,FindEntries().Count-6);
        return(x+447*s,y+(169+(max>0?64f*_driverFindPage/max:0))*s,20*s,20*s,y+169*s,64*s,max);
    }
    private bool HandleFindScrollbarPointer93(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(!FindOwnsInput98||_driverFindTypeOpen93||_pointerRouter.Cancelled||_mobileTouch136.SuppressTap)
        {_findScrollCapture93=false;_findScrollPointer93=-1;return false;}
        if(pressed)
        {
            _findScrollCapture93=false;_findScrollPointer93=-1;
            if(hit?.Id!="hud-find-scroll")return false;
        }
        else if(!_findScrollCapture93)return false;
        var g=FindScrollGeometry93(ShellUiW,ShellUiH);
        if(pressed)
        {
            if(g.Max<=0||point.X<g.X||point.X>=g.X+g.W||point.Y<g.Top||point.Y>=g.Top+g.Travel+g.H)return false;
            _findScrollCapture93=true;_findScrollPointer93=PrimaryCaptureId88;
            _findScrollGrab93=point.Y>=g.Y&&point.Y<g.Y+g.H?point.Y-g.Y:g.H*.5f;
        }
        if(!_findScrollCapture93)return false;
        if(WrongCapturePointer88(_findScrollPointer93))
        {_findScrollCapture93=false;_findScrollPointer93=-1;_uiPressedControl=_uiPressActivatedControl=null;return true;}
        float fraction=Math.Clamp((point.Y-_findScrollGrab93-g.Top)/MathF.Max(1,g.Travel),0,1);
        _driverFindPage=(int)MathF.Round(fraction*g.Max);
        _uiPressedControl=_uiPressActivatedControl=null;_shellClickConsumed=true;
        if(!down){_findScrollCapture93=false;_findScrollPointer93=-1;}
        return true;
    }
    private void LayoutReferenceHelp(float w)
    {
        float scale=DriverToolbarScale;
        // build97: the Driver Help menu is the original (View Trainz Help, Get help on..., View Session Instructions),
        // at the original row pitch/position; the menu pages keep How to play. Visit Auran website stays on both.
        string[] labels=BrowserPage?BrowserHelpLabels98:DriverHelpLabels97;
        float row=BrowserPage?42:CameraMenuRow97,left=BrowserPage?242:250;
        for(int i=0;i<labels.Length;i++)
        {
            string label=labels[i];
            DriverButton("hud-help-"+i,label,w-left*scale,(48+i*row)*scale,238*scale,row*scale,()=>
            {
                _driverHelpOpen=false;
                if(label=="Visit Auran website")OpenAuranWebsite93();
                else if(label=="How to play")OpenTutorialGrid93();
                else if(label=="Get help on...")
                {
                    if(BrowserPage)SetSourceHelpMode78(true);
                    else _driverAuxWindow="Control help";
                }
                else if(label=="View Session Instructions")_driverAuxWindow=_driverAuxWindow=="Session instructions"?null:"Session instructions";
                else _driverAuxWindow="Trainz Help";
            });
            _shellControls[^1].FontScale=scale;
        }
    }
}
