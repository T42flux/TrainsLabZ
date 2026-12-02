using OpenTK.Mathematics;



namespace TrainzLab.Engine;



public sealed partial class TrainzLabWindow

{

    private readonly Dictionary<int,(int Revision,float Scroll,Vector2 Offset)> _sessionBrowserUi83=[];

    private readonly Dictionary<int,List<DetailsPaint78>> _sessionBrowserPaint83=[];

    private readonly Dictionary<int,(float Height,float Client)> _sessionBrowserHeights83=[];

    private readonly Dictionary<int,(int Version,string Html,int Width)> _sessionBrowserCache83=[];

    private bool _sessionBrowserFormatting83;

    private int? _sessionBrowserGesture83;

    private Vector2 _sessionBrowserPress83,_sessionBrowserPressOffset83;

    private float _sessionBrowserPressScroll83;

    private bool _sessionBrowserMoved83,_sessionBrowserDragWindow83;

    private bool _sessionBrowserDragThumb83;
    private int _sessionBrowserGestureRevision98;
    private void CancelSessionBrowserGesture98()=>_sessionBrowserGesture83=null;

    private float _sessionBrowserThumbOffset83;

    private bool SessionBrowserOwnsInput83=>_gslHost?.SessionBrowsers83.Any(p=>p.Visible)??false;

    private IEnumerable<SourceSessionBrowser83> SessionBrowserPages83=>

        (_gslHost?.SessionBrowsers83??[]).Concat(SourceResourceBrowsers83).Where(p=>p.Visible);

    private bool SessionBrowserUiAllowed83=>_shellState is ShellStateKind.Driver or ShellStateKind.Paused;
    private bool SessionBrowserInputCovered98=>_shellSettingsOpen||_driverSettingsOpen||DriverConfirmOpen||
        _driverSaveNameOpen||SourceHelpOwnsInput78||GameplayAwardOwnsInput83||ExceptionModal98;



    private void ResetSourceSessionBrowser83()

    {_sessionBrowserUi83.Clear();_sessionBrowserPaint83.Clear();_sessionBrowserHeights83.Clear();_sessionBrowserCache83.Clear();_sessionBrowserGesture83=null;}

    private void SessionBrowserAction83(string operation,int id=0,string? value=null)

    {

        if(TryResourceBrowserAction83(operation,id,value))return;

        if(_gslHost is not{Available:true}host)return;

        if(!host.SessionBrowser83(operation,id,out string? error,value))PlayerMessage(error??"The session instruction page changed.");

        else ObserveCompiledBrowserAction83(operation,id,value);

    }

    private void ToggleSourceSessionInstructions83()=>SessionBrowserAction83("toggle-help");

    private void CloseSourceSessionBrowser83()

    {

        var page=SessionBrowserPages83.LastOrDefault();

        if(page is{CloseEnabled:true})SessionBrowserAction83("close",page.Id);

    }

    private (int Revision,float Scroll,Vector2 Offset) SessionBrowserUi83(SourceSessionBrowser83 page)

    {

        var state=_sessionBrowserUi83.GetValueOrDefault(page.Id,(page.ScrollRevision,0,Vector2.Zero));

        if(state.Revision!=page.ScrollRevision)state=(page.ScrollRevision,0,state.Offset);

        _sessionBrowserUi83[page.Id]=state;return state;

    }

    private Vector2 ClampSessionBrowserOffset98(SourceSessionBrowser83 page,Vector2 offset)
    {
        float d=DriverDp,width=ShellUiW,height=ShellUiH;
        float titleX=(page.Rect[0]-36)*d,titleY=(page.Rect[1]-47)*d;
        float titleWidth=(page.Rect[2]-page.Rect[0]+77)*d;
        float grip=MathF.Min(48*d,MathF.Min(width,titleWidth));
        return new(Math.Clamp(offset.X,grip-titleWidth-titleX,width-grip-titleX),
            Math.Clamp(offset.Y,-titleY,MathF.Max(0,height-47*d)-titleY));
    }

    private (float X,float Y,float W,float H,float D) SessionBrowserBounds83(SourceSessionBrowser83 page)

    {

        float d=DriverDp;var state=SessionBrowserUi83(page);float height=page.Rect[3]-page.Rect[1];

        if(page.Owner=="misc-resource-tooltip83")return(UiPointer.X+20*d,UiPointer.Y,(page.Rect[2]-page.Rect[0])*d,height*d,d);

        if(page.FitHeight&&_sessionBrowserHeights83.TryGetValue(page.Id,out var measured))height=measured.Client;

        Vector2 offset=state.Offset==Vector2.Zero?state.Offset:ClampSessionBrowserOffset98(page,state.Offset);
        return(page.Rect[0]*d+offset.X,page.Rect[1]*d+offset.Y,(page.Rect[2]-page.Rect[0])*d,height*d,d);

    }

    private UiImage? ProfileRuleBrowserImage98(string file)
    {
        if(Art(file) is { } existing)return existing;
        const string directory="profile-rules/";
        if(!file.StartsWith(directory,StringComparison.Ordinal))return null;
        string name=file[directory.Length..];
        if(Path.GetFileName(name)!=name||
            !(name.StartsWith("message-popup-icon-",StringComparison.Ordinal)&&name.EndsWith(".png",StringComparison.Ordinal)||
              name.StartsWith("session-general-html98-",StringComparison.Ordinal)&&name.EndsWith(".jpg",StringComparison.Ordinal)))return null;
        string path=Path.Combine(_options.AssetsDir,"ui",directory,name);
        if(!File.Exists(path))return null;
        var image=_ui!.Load(path);
        _shellArt.Add(file,image);
        return image;
    }

    private void RebuildSessionBrowser83(SourceSessionBrowser83 page)

    {

        if(_ui is null)return;

        var signature=(page.Version,page.Html,page.Rect[2]-page.Rect[0]);

        if(_sessionBrowserCache83.TryGetValue(page.Id,out var cached)&&cached==signature)return;

        var saved=_vehicleDetailsPaint78.ToArray();bool centered=_achievementsAwardFormatting78;bool sessionFormatting=_sessionBrowserFormatting83;

        try

        {

            _vehicleDetailsPaint78.Clear();_achievementsAwardFormatting78=true;_sessionBrowserFormatting83=true;

            var root=ParseDetailsHtml78(page.Html);
            bool popupText=page.Owner=="MessagePopupRule"&&page.Asset=="-18:1263";

            void ResolveImages(DetailsNode78 node)

            {

                if(node.Tag=="text")

                {
                    node.Text=popupText
                        ?System.Text.RegularExpressions.Regex.Replace(node.Text,@"[ \t\r\n\f]+"," ")
                        :node.Text.Replace("\r","").Replace("\n","").Replace("\t"," ");
                    if(string.IsNullOrWhiteSpace(node.Text))node.Text="";
                }

                if(node.Tag=="img")

                {

                    bool kuid=node.Attributes.TryGetValue("kuid",out var key);

                    if(!kuid&&!node.Attributes.TryGetValue("src",out key))

                        throw new InvalidDataException("Session HTML image lacks its original source reference.");

                    try { key=SessionHtmlImageCatalog89.ResolveKey(page.Images,key!); }
                    catch(InvalidDataException error)
                    {
                        // Bad/missing page art is a logged image failure, not a
                        // fatal render exception that closes a running session.
                        DebugLog.Add(DebugSeverity.Error,"session-browser",error.Message);
                        node.Tag="text";node.Text="";return;
                    }

                    node.Attributes[kuid?"kuid":"src"]=key;

                    string file=page.Images[key];

                    if(ProfileRuleBrowserImage98(file) is not UiImage image)

                    {

                        try

                        {

                            string path=file.StartsWith(TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.ImagePrefix,StringComparison.Ordinal)
                                ? TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.ImagePath(_options.StateDir, file)
                                : SessionHtmlImageCatalog89.InstalledPath(Path.Combine(_options.AssetsDir,"local"),page.Images,key);

                            image=_ui.Load(path);_shellArt.Add(file,image);

                        }

                        catch(Exception error)when(error is InvalidDataException or IOException)

                        {

                            // fix7: a missing page bitmap is logged and left out; it must not close the game

                            // mid-session (it ended Local Passenger at its final page).

                            DebugLog.Add(DebugSeverity.Error,"session-browser",error.Message);

                            node.Tag="text";node.Text="";return;

                        }

                    }

                    // Native IMG intrinsic size comes from the actual bitmap.

                    // Preserve explicit authored dimensions (including scaling).

                    node.Attributes.TryAdd("width",image.Width.ToString(System.Globalization.CultureInfo.InvariantCulture));

                    node.Attributes.TryAdd("height",image.Height.ToString(System.Globalization.CultureInfo.InvariantCulture));

                }

                foreach(var child in node.Children)ResolveImages(child);

            }

            ResolveImages(root);

            float height=LayoutDetailsNodes78(root.Children,0,0,page.Rect[2]-page.Rect[0],new(Vector4.One,0x80));

            if(page.ScrollEnabled&&height>Math.Min(page.Rect[3]-page.Rect[1],page.Grow is{Length:4}g?g[3]:float.MaxValue))

            {_vehicleDetailsPaint78.Clear();height=LayoutDetailsNodes78(root.Children,0,0,page.Rect[2]-page.Rect[0]-16,new(Vector4.One,0x80));}

            _sessionBrowserPaint83[page.Id]=new(_vehicleDetailsPaint78);

            float client=page.Rect[3]-page.Rect[1];

            if(page.FitHeight&&page.Grow is{Length:4}grow)client=Math.Clamp(MathF.Ceiling(height),grow[1],grow[3]);

            _sessionBrowserHeights83[page.Id]=(height,client);_sessionBrowserCache83[page.Id]=signature;

            var state=SessionBrowserUi83(page);_sessionBrowserUi83[page.Id]=(state.Revision,

                Math.Clamp(state.Scroll,0,Math.Max(0,height-client)),state.Offset);

        }

        finally{_vehicleDetailsPaint78.Clear();_vehicleDetailsPaint78.AddRange(saved);_achievementsAwardFormatting78=centered;_sessionBrowserFormatting83=sessionFormatting;}

    }

    private static string SessionBrowserControl83(int id,string part)=>"session-browser83-"+id+"-"+part;

    private float SessionBrowserScrollMax83(SourceSessionBrowser83 page)

    {

        var measured=_sessionBrowserHeights83.GetValueOrDefault(page.Id);

        return page.ScrollEnabled?Math.Max(0,measured.Height-measured.Client):0;

    }

    private void SetSessionBrowserScroll83(SourceSessionBrowser83 page,float value)

    {

        var state=SessionBrowserUi83(page);

        _sessionBrowserUi83[page.Id]=(state.Revision,Math.Clamp(value,0,SessionBrowserScrollMax83(page)),state.Offset);

    }

    private void LayoutSourceSessionBrowser83(float w,float h)

    {

        if(!SessionBrowserUiAllowed83||SessionBrowserInputCovered98)return;

        LayoutObjectiveButton98();
        var admitted=SessionBrowserPages83.Select(p=>p.Id).ToHashSet();

        foreach(int id in _sessionBrowserUi83.Keys.Where(id=>!admitted.Contains(id)).ToArray())

        {_sessionBrowserUi83.Remove(id);_sessionBrowserPaint83.Remove(id);_sessionBrowserHeights83.Remove(id);_sessionBrowserCache83.Remove(id);}

        foreach(var page in SessionBrowserPages83)

        {

            if(page.Owner=="misc-resource-tooltip83")continue;

            RebuildSessionBrowser83(page);var b=SessionBrowserBounds83(page);float d=b.D;

            AddControl(new UiControl{Id=SessionBrowserControl83(page.Id,"body"),Text="",X=b.X-36*d,Y=b.Y-47*d,W=b.W+77*d,H=b.H+102*d,HitOnly=true});

            AddControl(new UiControl{Id=SessionBrowserControl83(page.Id,"title"),Text="",X=b.X-36*d,Y=b.Y-47*d,W=b.W+77*d,H=47*d,HitOnly=true});

            if(page.CloseEnabled)AddControl(new UiControl{Id=SessionBrowserControl83(page.Id,"close"),Text="Close",X=b.X+b.W+7*d,Y=b.Y-44*d,W=24*d,H=25*d,HitOnly=true,OnClick=()=>SessionBrowserAction83("close",page.Id)});

            var state=SessionBrowserUi83(page);

            int index=0;foreach(var run in _sessionBrowserPaint83.GetValueOrDefault(page.Id)??[])

            {

                if(run.Link is{}url)

                {

                    float x=Math.Max(b.X,b.X+run.X*d),right=Math.Min(b.X+b.W-(SessionBrowserScrollMax83(page)>0?16*d:0),b.X+(run.X+run.W)*d);

                    float y=Math.Max(b.Y,b.Y+(run.Y-state.Scroll)*d),bottom=Math.Min(b.Y+b.H,b.Y+(run.Y+run.H-state.Scroll)*d);

                    if(right>x&&bottom>y)AddControl(new UiControl{Id=SessionBrowserControl83(page.Id,"link-"+index),Text=url,X=x,Y=y,W=right-x,H=bottom-y,HitOnly=true,OnClick=()=>SessionBrowserAction83("url",page.Id,url)});

                }

                index++;

            }

            float max=SessionBrowserScrollMax83(page);

            if(max>0)

            {

                float sx=b.X+b.W-16*d,knob=b.Y+16*d+(b.H-48*d)*state.Scroll/max;

                AddControl(new UiControl{Id=SessionBrowserControl83(page.Id,"scroll-track"),X=sx,Y=b.Y,W=16*d,H=b.H,HitOnly=true,

                    OnClick=()=>SetSessionBrowserScroll83(page,SessionBrowserUi83(page).Scroll+(UiPointer.Y<knob?-1:1)*b.H/d)});

                AddControl(new UiControl{Id=SessionBrowserControl83(page.Id,"scroll-up"),X=sx,Y=b.Y,W=16*d,H=16*d,HitOnly=true,

                    OnClick=()=>SetSessionBrowserScroll83(page,SessionBrowserUi83(page).Scroll-16)});

                AddControl(new UiControl{Id=SessionBrowserControl83(page.Id,"scroll-down"),X=sx,Y=b.Y+b.H-16*d,W=16*d,H=16*d,HitOnly=true,

                    OnClick=()=>SetSessionBrowserScroll83(page,SessionBrowserUi83(page).Scroll+16)});

                AddControl(new UiControl{Id=SessionBrowserControl83(page.Id,"scroll-thumb"),X=sx,Y=knob,W=16*d,H=16*d,HitOnly=true});

            }

            Footer(0,page.Buttons[0]);Footer(1,page.Buttons[1]);

            void Footer(int slot,int style)

            {

                if(style==0)return;bool enabled=style is 1 or 3 or 5 or 7;

                string action=style is 1 or 2?"left-arrow":style is 3 or 4?"right-arrow":style is 7 or 8?"cancel":"ok";

                bool pair926=page.Buttons.Count(value=>value!=0)>1;
                var plan926=NativeDialogFooter926.AtFrame(new(b.X-36*d,b.Y-47*d,b.W+77*d,b.H+102*d),d,pair926);
                var box926=pair926&&slot==1?plan926.Second:plan926.First;
                AddControl(new UiControl{Id=SessionBrowserControl83(page.Id,"footer-"+slot),Text=action,

                    X=box926.X,Y=box926.Y,W=box926.Z,H=box926.W,HitOnly=true,Enabled=enabled,

                    OnClick=()=>SessionBrowserAction83("button",page.Id,action)});

            }

        }

    }

    private void DrawSourceSessionBrowser83(float w,float h)

    {

        if(!SessionBrowserUiAllowed83)return;
        DrawObjectiveButton98();

        foreach(var page in SessionBrowserPages83)

        {

            RebuildSessionBrowser83(page);var b=SessionBrowserBounds83(page);float d=b.D;var state=SessionBrowserUi83(page);

            if(page.Style!=2)NativeBrowserFrame(b.X-36*d,b.Y-47*d,b.W+77*d,b.H+102*d,d);

            float max=SessionBrowserScrollMax83(page);

            _ui!.BeginClip(b.X,b.Y,b.W-(max>0?16*d:0),b.H);

            foreach(var run in _sessionBrowserPaint83.GetValueOrDefault(page.Id)??[])

            {

                float x=b.X+run.X*d,y=b.Y+(run.Y-state.Scroll)*d;

                if(run.Rectangle)_ui.Rect(x,y,run.W*d,run.H*d,run.Ink);

                else if(run.Image is{}key)DriverImage(page.Images[key],x,y,run.W*d,run.H*d);

                else _ui.AndroidText(x,y,run.Text,run.Ink,d,1,1,run.Flags);

            }

            _ui.EndClip();

            if(max>0)

            {

                float sx=b.X+b.W-16*d;

                foreach(var (part,yy,direction)in new[]{("scroll-up",b.Y,"up"),("scroll-down",b.Y+b.H-16*d,"down")})

                {

                    var control=_shellControls.FirstOrDefault(c=>c.Id==SessionBrowserControl83(page.Id,part));

                    var feedback=control is null?new NativeUiButtonFeedback(true,0,false):UiButtonFeedback(control);

                    string image="hud_native_arrow"+direction+"_"+feedback.OnOff+".png";

                    DriverImage(image,sx,yy,16*d,16*d);if(control is not null)RecordUiButtonPaint(control,feedback,image);

                }

                DriverImage("hud_native_scrollbar.png",sx,b.Y+16*d+(b.H-48*d)*state.Scroll/max,16*d,16*d);

            }

            if(Art("hud_standard-dialog.png")is UiImage atlas&&page.CloseEnabled)

            {

                var control=_shellControls.FirstOrDefault(c=>c.Id==SessionBrowserControl83(page.Id,"close"));

                var feedback=control is null?new NativeUiButtonFeedback(true,0,false):UiButtonFeedback(control);

                _ui.ImageRegion(atlas,b.X+b.W+7*d,b.Y-44*d,24*d,25*d,feedback.StandardColumn+3,101,24,25,Vector4.One);

                RecordUiButtonPaint(control,feedback,"hud_standard-dialog.png",feedback.StandardColumn+3,101);

            }

            if(page.Buttons.Any(style=>style!=0))

            {

                // Original66ea3c over the source[2,3] footer: outer120x52

                // at(clientRight-87,clientBottom-9); rigid40/14/20/24.

                bool pair926=page.Buttons.Count(value=>value!=0)>1;
                var plan926=NativeDialogFooter926.AtFrame(new(b.X-36*d,b.Y-47*d,b.W+77*d,b.H+102*d),d,pair926);
                DrawNativeDialogFooterPlate926(plan926.Plate.X,plan926.Plate.Y,plan926.Plate.Z,d);

                for(int slot=0;slot<2;slot++)

                {

                    int style=page.Buttons[slot];if(style==0)continue;

                    var control=_shellControls.FirstOrDefault(c=>c.Id==SessionBrowserControl83(page.Id,"footer-"+slot));

                    var feedback=control is null?new NativeUiButtonFeedback(style is 1 or 3 or 5 or 7,0,false):UiButtonFeedback(control);

                    int row=style is 1 or 2?0:style is 3 or 4?32:style is 7 or 8?96:64;

                    if(Art("hud_standard-buttons.png")is UiImage buttons)

                    {
                        var box926=pair926&&slot==1?plan926.Second:plan926.First;
                        _ui.ImageRegion(buttons,box926.X,box926.Y,box926.Z,box926.W,feedback.StandardColumn,row,32,32,Vector4.One);
                    }

                    RecordUiButtonPaint(control,feedback,"hud_standard-buttons.png",feedback.StandardColumn,row);

                }

            }

        }

    }

    private void UpdateSourceSessionBrowserWheel83(Vector2 point,float delta)

    {

        if(delta==0||_shellClickConsumed||!SessionBrowserUiAllowed83||SessionBrowserInputCovered98)return;

        foreach(var page in SessionBrowserPages83.Reverse())

        {

            if(page.Owner=="misc-resource-tooltip83")continue;

            var b=SessionBrowserBounds83(page);

            if(point.X<b.X-36*b.D||point.X>=b.X+b.W+41*b.D||point.Y<b.Y-47*b.D||point.Y>=b.Y+b.H+55*b.D)continue;

            _shellClickConsumed=true;if(!page.ScrollEnabled)return;

            var state=SessionBrowserUi83(page);var measured=_sessionBrowserHeights83.GetValueOrDefault(page.Id);

            _sessionBrowserUi83[page.Id]=(state.Revision,Math.Clamp(state.Scroll-delta*32,0,Math.Max(0,measured.Height-b.H/b.D)),state.Offset);return;

        }

    }

    private bool HandleSourceSessionBrowserPointer83(Vector2 point,UiControl? hit,bool pressed,bool down)

    {

        if(!SessionBrowserUiAllowed83||SessionBrowserInputCovered98){CancelSessionBrowserGesture98();return false;}

        if(pressed)

        {

            _sessionBrowserGesture83=null;

            foreach(var page in SessionBrowserPages83.Reverse())if(hit?.Id.StartsWith(SessionBrowserControl83(page.Id,""),StringComparison.Ordinal)==true)

            {

                if(hit.Id.EndsWith("close",StringComparison.Ordinal)||hit.Id.Contains("-footer-",StringComparison.Ordinal)||hit.Id.EndsWith("scroll-up",StringComparison.Ordinal)||hit.Id.EndsWith("scroll-down",StringComparison.Ordinal)||hit.Id.EndsWith("scroll-track",StringComparison.Ordinal))return false;

                _sessionBrowserGesture83=page.Id;_sessionBrowserPress83=point;
                _sessionBrowserGestureRevision98=page.ScrollRevision;

                var state=SessionBrowserUi83(page);_sessionBrowserPressScroll83=state.Scroll;
                _sessionBrowserPressOffset83=state.Offset==Vector2.Zero?state.Offset:ClampSessionBrowserOffset98(page,state.Offset);

                _sessionBrowserMoved83=false;_sessionBrowserDragWindow83=hit.Id.EndsWith("title",StringComparison.Ordinal);

                _sessionBrowserDragThumb83=hit.Id.EndsWith("scroll-thumb",StringComparison.Ordinal);_sessionBrowserThumbOffset83=_sessionBrowserDragThumb83?point.Y-hit.Y:0;

                if(_sessionBrowserDragThumb83){_uiPressedControl=_uiPressActivatedControl=null;_shellClickConsumed=true;return true;}break;

            }

        }

        if(_sessionBrowserGesture83 is not int id)return false;

        var current=SessionBrowserPages83.FirstOrDefault(page=>page.Id==id);
        if(current is null||current.ScrollRevision!=_sessionBrowserGestureRevision98)
        {
            CancelSessionBrowserGesture98();
            _uiPressedControl=_uiPressActivatedControl=null;
            _shellClickConsumed=true;return true;
        }

        var delta=point-_sessionBrowserPress83;
        if(delta.Length>4*DriverDp)_sessionBrowserMoved83=true;
        if(!_sessionBrowserMoved83&&!_sessionBrowserDragThumb83)
        {
            if(!down)CancelSessionBrowserGesture98();
            return false;
        }

        if(_sessionBrowserDragThumb83)
        {
            var bounds=SessionBrowserBounds83(current);
            SetSessionBrowserScroll83(current,(point.Y-_sessionBrowserThumbOffset83-bounds.Y-16*DriverDp)/
                Math.Max(1,bounds.H-48*DriverDp)*SessionBrowserScrollMax83(current));
        }
        else
        {
            var state=SessionBrowserUi83(current);
            var measured=_sessionBrowserHeights83.GetValueOrDefault(id);
            float scroll=!_sessionBrowserDragWindow83&&current.ScrollEnabled?
                Math.Clamp(_sessionBrowserPressScroll83-delta.Y/DriverDp,0,Math.Max(0,measured.Height-measured.Client)):state.Scroll;
            Vector2 offset=_sessionBrowserDragWindow83?ClampSessionBrowserOffset98(current,_sessionBrowserPressOffset83+delta):state.Offset;
            _sessionBrowserUi83[id]=(state.Revision,scroll,offset);
        }

        if(!down)CancelSessionBrowserGesture98();
        _uiPressedControl=_uiPressActivatedControl=null;
        _shellClickConsumed=true;return true;

    }



    private void BuildSourceSessionBrowser83Scenario(bool cold)

    {

        void Step(string name,Action? run=null,Func<bool>? done=null,int max=2400)=>

            _shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});

        SourceSessionBrowser83? Current()=>_gslHost?.SessionBrowsers83.LastOrDefault(p=>p.Visible);

        string first="city_and_country_usa_local_freight.html",second="city_and_country_usa_local_freight_pg2.html",third="city_and_country_usa_local_freight_pg3.html";

        string metadata=Path.Combine(_options.StateDir??".","session-browser83-save.json");int savedId=0;string savedHash="";

        void Check(string name,bool passed)=>RecordShellCheck(name,passed,Current()?.File);

        void Click(string part)

        {

            var page=Current()??throw new InvalidDataException("No actual source session page is visible.");

            LayoutShellControls();ShellSyntheticClick(SessionBrowserControl83(page.Id,part));

        }

        void Wait(string file)=>Step("wait for original instruction "+file,done:()=>Current()?.File==file);

        void Capture(string name)

        {

            var page=Current()??throw new InvalidDataException("Missing instruction page capture owner.");RebuildSessionBrowser83(page);

            var b=SessionBrowserBounds83(page);var paint=_sessionBrowserPaint83[page.Id];

            Directory.CreateDirectory(_options.StateDir??".");

            File.WriteAllText(Path.Combine(_options.StateDir??".",name+".json"),System.Text.Json.JsonSerializer.Serialize(new{

                page.Id,page.File,page.Html,page.Rect,page.Buttons,page.Owner,page.Version,bounds=new{x=b.X,y=b.Y,w=b.W,h=b.H,d=b.D},

                paint=paint.Select(p=>new{p.X,p.Y,p.W,p.H,p.Text,p.Link,p.Image,p.Flags,p.Rectangle,r=p.Ink.X,g=p.Ink.Y,b=p.Ink.Z,a=p.Ink.W})}));

            CaptureUiReference74(name);

        }

        Step("load actual Local Freight source session",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100002")));

        Step("wait for real Local Freight rule Browser",done:()=>_shellState==ShellStateKind.Driver&&_gslHost is{Available:true}&&Current()?.File==first,max:4800);

        Step("pause after original instruction rule initialized",()=>PauseShell("source session Browser acceptance"));

        if(cold)

        {

            Step("restore ordinary instructions save in fresh process",()=>

            {

                using var receipt=System.Text.Json.JsonDocument.Parse(File.ReadAllText(metadata));

                savedId=receipt.RootElement.GetProperty("browser").GetInt32();savedHash=receipt.RootElement.GetProperty("sha256").GetString()!;

                if(SaveHash()!=savedHash)throw new InvalidDataException("Instruction save differs from its warm receipt.");LoadShellSession();

            });

            Wait(second);

            Step("verify fresh original instruction continuation",()=>

            {

                var page=Current()!;Check("cold restore retains canonical Browser receiver and original library owner",page.Id==savedId&&page.Owner=="script-library:-18:1245:0");

                Capture("session-browser83-cold-page2");Click("footer-1");

            });

            Wait(third);

            Step("verify restored original done callback",()=>{Check("restored final page keeps genuine done style",Current()!.Buttons[1]==5);Click("footer-1");});

            Step("wait restored Done hides retained Browser",done:()=>Current()is null);

            Step("verify cold UI never rewrites input save",()=>Check("cold instruction callbacks preserve input save bytes",SaveHash()==savedHash));

        }

        else

        {

            Step("verify original first page controls and actual paint",()=>

            {

                var page=Current()!;Check("initial instruction content comes from canonical installed asset",page.Asset=="447264:100100"&&page.Owner=="script-library:-18:1245:0"&&page.Html.Contains("Drive a local freight in the USA.",StringComparison.Ordinal));

                Check("source first page has disabled Back and enabled Next",page.Buttons.SequenceEqual(new[]{2,3}));Capture("session-browser83-page1");Click("footer-1");

            });

            Wait(second);

            Step("verify original next and return callback",()=>{Check("source second page enables original Back and Next",Current()!.Buttons.SequenceEqual(new[]{1,3}));Capture("session-browser83-page2");Click("footer-0");});

            Wait(first);Step("repeat actual source Next",()=>Click("footer-1"));Wait(second);

            Step("ordinary save retains real instruction receiver and fields",()=>

            {

                savedId=Current()!.Id;SelectDriverCamera("Chase view");

                if(!SaveShellSession())throw new InvalidDataException(_shellMessage);

                savedHash=SaveHash();Directory.CreateDirectory(_options.StateDir??".");

                File.WriteAllText(metadata,System.Text.Json.JsonSerializer.Serialize(new{browser=savedId,sha256=savedHash}));Click("footer-1");

            });

            Wait(third);

            Step("source final page and Done",()=>{Check("source final page exposes original Done",Current()!.Buttons[1]==5);Capture("session-browser83-page3");Click("footer-1");});

            Step("wait original Done hides retained page",done:()=>Current()is null);

            Step("reopen through ordinary Session Instructions menu",()=>

            {LayoutShellControls();ShellSyntheticClick("hud-help");LayoutShellControls();ShellSyntheticClick("hud-help-2");});

            Wait(third);

            Step("verify source retained page reopens without resetting progress",()=>{Check("source help menu reopens current instruction page",Current()!.Id==savedId);Capture("session-browser83-reopened");});

        }

        Step("verify strict original instruction UI services",()=>Check("instruction callbacks retain available original VM and strict physical service guards",

            _gslHost is{Available:true,NativeDriverCallsRefused:0,NativeControlIdentityRefusals:0}&&_gslHost.VmErrors.Count==0));

        string SaveHash()=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(ShellSavePath))).ToLowerInvariant();

    }

}

