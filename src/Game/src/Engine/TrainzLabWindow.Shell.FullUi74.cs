#if TRAINZLAB_ANDROID
using HostGl = TrainzLab.Engine.Android.GlesGateway;
#else
using HostGl = OpenTK.Graphics.OpenGL4.GL;
#endif
using OpenTK.Graphics.OpenGL4;
using System.Security.Cryptography;
using OpenTK.Mathematics;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Read the actual GL consumer, not just its CPU input or image dimensions.
    private bool VerifySourceMapTerrainUploads74(out string detail)
    {
        detail="no source terrain";
        if(_mapTerrain is null||_mapAssets is null||_mapTiles.Count!=_mapTerrain.Boards.Count)return false;
        GL.GetInteger(GetPName.TextureBinding2D,out int previous);bool pass=true;var rows=new List<object>();
        try
        {
            for(int i=0;i<_mapTiles.Count;i++)
            {
                var tile=_mapTiles[i];var board=_mapTerrain.Boards[i];byte[] rgb=new byte[64*64*3];
                GL.BindTexture(TextureTarget.Texture2D,tile.Image.Handle);
                GL.GetTexImage(TextureTarget.Texture2D,0,PixelFormat.Rgb,PixelType.UnsignedByte,rgb);
                GL.GetTexLevelParameter(TextureTarget.Texture2D,0,GetTextureParameter.TextureWidth,out int width);
                GL.GetTexLevelParameter(TextureTarget.Texture2D,0,GetTextureParameter.TextureHeight,out int height);
                GL.GetTexParameter(TextureTarget.Texture2D,GetTextureParameter.TextureWrapS,out int wrapS);
                GL.GetTexParameter(TextureTarget.Texture2D,GetTextureParameter.TextureWrapT,out int wrapT);
                GL.GetTexParameter(TextureTarget.Texture2D,GetTextureParameter.TextureMinFilter,out int minFilter);
                GL.GetTexParameter(TextureTarget.Texture2D,GetTextureParameter.TextureMagFilter,out int magFilter);
                string hash=Convert.ToHexString(SHA256.HashData(rgb)).ToLowerInvariant();
                bool exact=rgb.AsSpan().SequenceEqual(board.Rgb)&&hash==board.RgbSha256&&width==64&&height==64&&
                    wrapS==(int)TextureWrapMode.Repeat&&wrapT==(int)TextureWrapMode.Repeat&&
                    minFilter==(int)TextureMinFilter.Linear&&magFilter==(int)TextureMagFilter.Linear&&
                    tile.X==board.H*720&&tile.Z==-board.V*720&&tile.W==720&&tile.H==-720;
                pass&=exact;rows.Add(new{board.H,board.V,width,height,wrapS,wrapT,minFilter,magFilter,
                    rgbSha256=hash,sourceRgbSha256=board.RgbSha256,x=tile.X,z=tile.Z,w=tile.W,h=tile.H,
                    uvInset=NativeMapTerrainSource.UvInset,exact});
            }
        }
        finally{GL.BindTexture(TextureTarget.Texture2D,previous);}
        File.WriteAllText(Path.Combine(_options.StateDir??".","map-source-terrain-"+_mapAssets.MapId+".json"),
            JsonSerializer.Serialize(new{mapId=_mapAssets.MapId,_mapTerrain.ManifestSha256,_mapTerrain.SourceGndSha256,
                qualification="Actual normal-scene texture readback and source board placement; whole viewport match remains separate.",rows},
                new JsonSerializerOptions{WriteIndented=true}));
        detail=$"boards={rows.Count}; exact={pass}";return pass;
    }

    /// <summary>Actual normal-scene Map entry/reentry and roaming-owner checks.
    /// Retained-pan inputs exercise the desktop Map adapter, separately from
    /// the original camera-to-Map/input owner proof.</summary>
    private void BuildMapLifecycle74Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,bool pass,string detail="")=>RecordShellCheck(name,pass,detail);
        Step("load normal Map lifecycle route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        Step("wait for normal Map lifecycle world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Camera.Pose? cameraBefore=null,roamingBefore=null;
        int modeBefore=0;float retained=0,heading=0,scale=0;Vector2 centre=default;
        Step("enter normal Map from Chase",()=>
        {
            _uiFixturePointer=new(1,1);_uiFixtureDown=false;
            _shellFocus=true;_shellSettings.AutoPauseOnFocusLoss=false;PauseShell("Map lifecycle review");
            SelectDriverCamera("Chase view");cameraBefore=_camera!.CapturePose();modeBefore=_cameraService.Mode;
            SelectDriverCamera("Map view");
            Check("Map entry converts source retained distance",
                _mapScale==NativeMapLifecycle.ConvertDistanceScale(MapSourceDisplayHeight,1000f),
                $"logicalHeight={MapSourceDisplayHeight}; scale={_mapScale:R}");
            Check("Map entry retains native constructor heading",_mapHeading==NativeMapLifecycle.InitialHeading,$"heading={_mapHeading:R}");
            Check("Map overlay retains Chase camera owner",_cameraService.Mode==modeBefore&&_camera.CapturePose()==cameraBefore);
            Check("Map hides free-camera controls",!DriverCameraPadVisible&&!FreeCameraActive);
            // Explicit adapter pan and source zoom law; no train/owner writes.
            _mapCentre+=new Vector2(47,-31);_mapHeading=.75f;
            _mapScale=NativeMapProjection.Zoom(_mapScale,2f);
            centre=_mapCentre;heading=_mapHeading;scale=_mapScale;
            retained=NativeMapLifecycle.ConvertDistanceScale(MapSourceDisplayHeight,scale);
        });
        Step("leave and reenter normal Map",()=>
        {
            SelectDriverCamera("Chase view");
            Check("Map exit stores inverse source distance",_mapRetainedDistance==retained,$"distance={_mapRetainedDistance:R}");
            Check("Map exit restores existing camera pose",_camera!.CapturePose()==cameraBefore&&_cameraService.Mode==modeBefore);
            SelectDriverCamera("Map view");
            Check("Map reentry converts retained distance",_mapScale==NativeMapLifecycle.ConvertDistanceScale(MapSourceDisplayHeight,retained));
            Check("Map adapter pan and heading survive reentry",_mapCentre==centre&&_mapHeading==heading);
            SelectDriverCamera("Free roaming view");roamingBefore=_camera!.CapturePose();modeBefore=_cameraService.Mode;
            Check("normal roaming controller owns entry",_freeCameraMode!=FreeCameraMode.Off&&_nativeRoamingCamera.IsAdopted);
            SelectDriverCamera("Map view");
            Check("Map preserves roaming controller and pose",_freeCameraMode!=FreeCameraMode.Off&&
                _camera.CapturePose()==roamingBefore&&_cameraService.Mode==modeBefore);
            Check("Map suspends roaming input",!FreeCameraActive&&!DriverCameraPadVisible);
        });
        Step("return to retained roaming owner",()=>
        {
            SelectDriverCamera("Free roaming view");
            Check("Map exit resumes retained roaming owner",FreeCameraActive&&_camera!.CapturePose()==roamingBefore&&_cameraService.Mode==modeBefore);
            string path=Path.Combine(_options.StateDir??".","map-lifecycle74.json");
            File.WriteAllText(path,JsonSerializer.Serialize(new{sourceDisplayHeight=MapSourceDisplayHeight,
                retainedDistance=_mapRetainedDistance,scale=_mapScale,heading=_mapHeading,centre=new[]{_mapCentre.X,_mapCentre.Y},
                cameraMode=_cameraService.Mode,freeMode=_freeCameraMode.ToString(),
                qualification="Normal scene lifecycle; source conversion and retained owner. Complete original pan/follow and raster remain separate."},
                new JsonSerializerOptions{WriteIndented=true}));
        });
    }

    /// <summary>Normal three-route Map consumers. Source names and current
    /// per-frame draws are recorded separately from original raster matching.</summary>
    private void BuildMapSourceNames74Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Wait(int count,string name)
        {
            int start=0;Step(name,()=>start=_shellFrame,()=>_shellFrame-start>=count);
        }
        void Capture(string name)=>Step("capture source Map "+name,()=>
        {
            string directory=_options.ShellCaptureDir??throw new InvalidOperationException("Map source capture directory required.");
            CaptureShellReferenceFrame(Path.Combine(directory,name+".png"),3020,1440,
                ()=>
                {
                    _renderer!.ApplyEnvironment(EnvironmentPalette.Sample(_environment.TimeOfDayHours));
                    BuildLampDraws();_renderer.Draw(_scene!,_camera!,3020f/1440,_wireframe,_debugFlat,_lampDraws);
                },()=>DrawNativeDriverHud(3020,1440));
        });
        foreach(string map in new[]{"outback-australia","british-midlands","usa-city-and-country"})
        {
            Step("load normal source Map "+map,()=>BeginShellLoad(_shellMenu!.Sessions(map).First()));
            Step("wait for source Map world "+map,done:()=>_shellState==ShellStateKind.Driver,max:4800);
            Step("open source Map through the normal camera consumer "+map,()=>
            {
                _uiFixturePointer=new(1,1);_uiFixtureDown=false;
                _shellFocus=true;_shellSettings.AutoPauseOnFocusLoss=false;PauseShell("Map source name review");
                SelectDriverCamera("Map view");_mapOptionsOpen=true;LayoutShellControls();
                RecordShellCheck("normal Map entry uses retained distance "+map,
                    _mapScale==NativeMapLifecycle.ConvertDistanceScale(MapSourceDisplayHeight,NativeMapLifecycle.InitialRetainedDistance),
                    "scale="+_mapScale+"; logicalHeight="+MapSourceDisplayHeight);
            });
            Wait(2,"normal source Map entry draw "+map);
            Capture("map-source-"+map+"-entry");
            Step("set explicit source label fixture "+map,()=>
            {
                _mapScale=160;
                foreach(int option in new[]{1,2,3,4,5,7,8})
                    if(!MapOption(option))ShellSyntheticClick("map-filter-"+option);
            });
            Wait(3,"source Map initial draw "+map);
            Step("verify native initial names "+map,()=>
            {
                int expectedBoards=map=="outback-australia"?3:map=="british-midlands"?17:12;
                RecordShellCheck("normal Map source64 boards loaded "+map,
                    _mapTerrain is{} terrain&&terrain.Boards.Count==expectedBoards&&_mapTiles.Count==expectedBoards&&
                    _mapTiles.All(t=>t.Image.Width==64&&t.Image.Height==64),"boards="+_mapTiles.Count);
                bool uploadsExact=VerifySourceMapTerrainUploads74(out string uploadDetail);
                RecordShellCheck("normal Map actual GPU source64 bytes and placement "+map,uploadsExact,uploadDetail);
                RecordShellCheck("normal Map source ledger loaded "+map,
                    _mapNames is{} names&&names.SourceHashes.Count==4&&names.Records.Count>0,
                    "sourceRecords="+_mapNames?.Records.Count);
                RecordShellCheck("normal Map initial zoom and trackside gate "+map,
                    _mapScale==160&&_mapTracksideLabelCount==0,"zoom="+_mapScale+"; labels="+_mapLabelCount);
                RecordShellCheck("normal Map initial labels all have source identity "+map,_mapUnverifiedNames==0,
                    "unverifiedNames="+_mapUnverifiedNames);
            });
            Capture("map-source-"+map+"-initial");
            Step("zoom above original trackside threshold "+map,()=>_mapScale=MathF.BitIncrement(250));
            Wait(3,"source Map placed labels "+map);
            Step("verify every admitted source name "+map,()=>
            {
                var host=_gslHost??throw new InvalidDataException("No current source Map host.");
                RecordShellCheck("normal Map draws original placed trackside names "+map,_mapTracksideLabelCount>0,
                    "labels="+_mapLabelCount+"; tracksideLabels="+_mapTracksideLabelCount);
                RecordShellCheck("normal Map above-threshold names all resolve "+map,_mapUnverifiedNames==0,
                    "unverifiedNames="+_mapUnverifiedNames);
                var rows=host.RouteObjects.Select(o=>new{o.Index,o.Kind,o.Kuid,o.VmKey,o.Node,assetCaption=o.Name,mapName=MapObjectName(o)}).ToArray();
                var signals=host.Signals.Select(s=>new{s.Index,s.Kuid,s.RecordIds,assetCaption=s.Name,mapName=MapSignalName(s)}).ToArray();
                File.WriteAllText(Path.Combine(_options.StateDir??".","map-source-names-"+map+".json"),
                    JsonSerializer.Serialize(new{mapId=map,zoom=_mapScale,labelCount=_mapLabelCount,tracksideLabels=_mapTracksideLabelCount,
                        unverifiedNames=_mapUnverifiedNames,sourceHashes=_mapNames!.SourceHashes,objects=rows,signals},new JsonSerializerOptions{WriteIndented=true}));
            });
            Capture("map-source-"+map+"-above250");
            Step("disable source Trackside Labels through actual input "+map,()=>ShellSyntheticClick("map-filter-5"));
            Wait(2,"source Map labels option "+map);
            Step("verify live source option "+map,()=>RecordShellCheck("normal Map Trackside Labels hides placed labels "+map,
                !MapOption(5)&&_mapTracksideLabelCount==0,"tracksideLabels="+_mapTracksideLabelCount));
            Step("exit source Map world "+map,()=>SetShellState(ShellStateKind.MainMenu,"Map source route coverage"));
        }
    }

    /// <summary>Positive live consumers for the UI continuation. Queue seeding is
    /// an explicit UI fixture, not proof that AI command execution is complete.
    /// Source raster comparisons are measured separately against these captures.</summary>
    private void BuildFullUi74Scenario(Action<string,Action?,Func<bool>?,int> rawStep,
        Action<string> click,Action<string> capture,
        Action<string,Func<bool>,Func<string>?> rawCheck,
        Action<int,string> waitFrames,Action<ShellStateKind,string,int> waitState)
    {
        void Step(string label,Action action)=>rawStep(label,action,null,900);
        void Check(string label,Func<bool> pass,Func<string>? detail=null)=>rawCheck(label,pass,detail);
        void Capture(string name)=>Step("capture native original viewport "+name,()=>
        {
            string directory=_options.ShellCaptureDir??throw new InvalidOperationException("UI74 capture directory required.");
            CaptureShellReferenceFrame(Path.Combine(directory,name+".png"),3020,1440,
                ()=>
                {
                    if(_scene is not null&&_renderer is not null&&_camera is not null)
                    {
                        _renderer.ApplyEnvironment(EnvironmentPalette.Sample(_environment.TimeOfDayHours));
                        BuildLampDraws();_renderer.Draw(_scene,_camera,3020f/1440,_wireframe,_debugFlat,_lampDraws);
                    }
                    else
                    {
                        HostGl.ClearColor(.015f,.02f,.035f,1);
                        HostGl.Clear(OpenTK.Graphics.OpenGL4.ClearBufferMask.ColorBufferBit|OpenTK.Graphics.OpenGL4.ClearBufferMask.DepthBufferBit);
                    }
                },()=>
                {
                    if(_shellState==ShellStateKind.Loading)DrawLoading(3020,1440);
                    else if(_shellSettingsOpen){if(_scene is not null)DrawFrozenDriverHud(3020,1440);DrawNativeSettings(3020,1440);}
                    else if(BrowserPage)DrawBrowser(3020,1440);
                    else DrawNativeDriverHud(3020,1440);
                });
        });
        Step("park the reference pointer independently of the user's visible game",()=>
        {_uiFixturePointer=new(1,1);_uiFixtureDown=false;});
        Capture("main-menu");
        Step("source tile layout at exact original fractions",()=>
        {
            for(int i=0;i<5;i++)
            {
                var rect=MenuTileRect(i,3020,1440);
                RecordShellCheck("UI74 source tile "+i,
                    MathF.Abs(rect.X-(442+(i%3)*722))<.001f && MathF.Abs(rect.Y-(181+(i/3)*339))<.001f &&
                    MathF.Abs(rect.W-662)<.001f&&MathF.Abs(rect.H-302)<.001f,$"{rect}");
            }
        });
        Check("UI74 map menu-state art is original 16-pixel source",()=>
            Art("hud_map_option_tick.png") is { Width:16,Height:16 } &&
            Art("hud_map_option_cross.png") is { Width:16,Height:16 });
        Step("load a live native route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        Check("UI74 loading capture belongs to the actual load",()=>_shellState==ShellStateKind.Loading);
        Capture("loading");
        waitState(ShellStateKind.Driver,"UI74 route",4800);
        Step("freeze source world for UI review",()=>{_shellFocus=true;_shellSettings.AutoPauseOnFocusLoss=false;PauseShell("UI74");});
        Check("UI74 pause uses the original triangular quarter-cycle alpha",()=>
            PauseGlowAlpha(.25)==.25f&&PauseGlowAlpha(.75)==.75f&&
            PauseGlowAlpha(1.25)==.75f&&PauseGlowAlpha(1.75)==.25f);
        Check("UI74 pause preserves original absolute float-clock phase",()=>
        {
            float edge=5.25f;
            return AdvancePauseGlow(ref edge,5.5f)==.25f&&edge==7.25f&&
                AdvancePauseGlow(ref edge,6.25f)==1f&&
                AdvancePauseGlow(ref edge,7.25f)==0f;
        });
        Step("capture original pause quarter pulse",()=>_pauseGlowFixtureSeconds=.25);
        Capture("pause-quarter-pulse");
        Step("release pause pulse fixture",()=>_pauseGlowFixtureSeconds=null);
        Step("reset explicit toolbar notification fixture",()=>
        {ResetDriverMessageIndicator();_playerMessages.Clear();SetDriverMessageWindowVisible(false);_driverMessageClockFixture=.25f;});
        Check("UI74 tools starts with original normal icon",()=>DriverToolsSprite=="hud_source_kuid_447264_1104_icon.png"&&!_driverHasNewMessages);
        Step("deliver genuine player-message consumer with a declared UI clock",()=>
        {PlayerMessage("UI74 source notification fixture");LayoutShellControls();});
        Check("UI74 hidden message window selects original unread icon and eleven seconds",()=>
            _driverHasNewMessages&&DriverToolsSprite=="hud_source_kuid_447264_1120_icon.png"&&
            _driverMessageBlink.Deadline==11.25f&&_driverMessageBlink.Additive(DriverMessageClock));
        Capture("toolbar-message-flash-on");
        Step("source global clock enters the second half of its period",()=>_driverMessageClockFixture=1.25f);
        Check("UI74 active icon's other half uses ordinary alpha",()=>
            _driverMessageBlink.Active(DriverMessageClock)&&!_driverMessageBlink.Additive(DriverMessageClock));
        Capture("toolbar-message-flash-off");
        Step("open messages through the real toolbar action",()=>
        {LayoutShellControls();ShellSyntheticClick("hud-tools");LayoutShellControls();ShellSyntheticClick("tools-2");});
        Check("UI74 opening messages acknowledges unread but retains the existing source deadline",()=>
            _messageWindowVisible&&!_driverHasNewMessages&&DriverToolsSprite=="hud_source_kuid_447264_1104_icon.png"&&
            _driverMessageBlink.Deadline==11.25f);
        Step("visible message window does not request another flash",()=>
        {_driverMessageClockFixture=2.25f;PlayerMessage("UI74 already visible message fixture");});
        Check("UI74 visible message window suppresses unread and deadline extension",()=>
            !_driverHasNewMessages&&_driverMessageBlink.Deadline==11.25f);
        Step("source deadline is exclusive",()=>_driverMessageClockFixture=11.25f);
        Check("UI74 notification flash ends at its exact original deadline",()=>
            !_driverMessageBlink.Active(DriverMessageClock)&&!_driverMessageBlink.Additive(DriverMessageClock));
        Step("release toolbar notification fixture",()=>
        {SetDriverMessageWindowVisible(false);_playerMessages.Clear();ResetDriverMessageIndicator();});
        Step("empty queue UI fixture for original marker registration",()=>
        {
            var train=ActiveShellTrain()!;
            if(train.Driver is null)AssignDriver(train,_driverCatalog.First());
            train.Driver!.Commands.Clear();train.Driver.Index=0;train.Driver.Running=false;
            SetDriverOrdersFixture([]);
        });
        waitFrames(2,"empty queue draws");
        Capture("queue-empty");
        Step("seed real queue UI state",()=>
        {
            var train=ActiveShellTrain()!;
            if(train.Driver is null)AssignDriver(train,_driverCatalog.First());
            var driver=train.Driver!;driver.Commands.Clear();driver.Index=0;driver.Running=false;
            for(int i=0;i<20;i++)driver.Commands.Add(new DriverCommandState{Kuid="-3:10090",Label="Wait 5 seconds",
                Icon=_commandCatalog["-3:10090"].Icon,Properties=JsonSerializer.SerializeToElement(new{timetowait=new[]{5.0}})});
        });
        waitFrames(3,"queue draws");
        Check("UI74 actual current queue icons are drawn",()=>DriverStripShowsQueueChips&&DriverChipsDrawnLastFrame>0,
            ()=>$"count={DriverChipsDrawnLastFrame}");
        Capture("queue");
        capture("queue-normal-viewport");
        Check("UI74 driver surface fits the actual viewport at native aspect",()=>
        {
            var (x,y,s)=DriverDccBounds(ShellUiW,ShellUiH);
            float expected=2.4f*MathF.Min(ClientSize.X/3020f,ClientSize.Y/1440f);
            return MathF.Abs(s-expected)<.0001f&&MathF.Abs(x+183*s-ShellUiW)<.001f&&
                MathF.Abs(y+130*s-ShellUiH)<.001f;
        },()=>$"viewport={ClientSize}; density={DriverDp}; bounds={DriverDccBounds(ShellUiW,ShellUiH)}");
        Step("scroll right through queue",()=>{_driverOrdersScroll=0;LayoutShellControls();ShellSyntheticClick("hud-orders-right");});
        Check("UI74 strip arrows shift contents without closing the strip",()=>_driverOrdersScroll>0&&DriverHudVisible);
        Step("white held arrow feedback",()=>
        {
            LayoutShellControls();var c=_shellControls.Single(c=>c.Id=="hud-orders-right");
            _uiFixturePointer=new(c.X+c.W/2,c.Y+c.H/2);_uiFixtureDown=true;_uiPressedControl=c.Id;
        });
        waitFrames(1,"pressed arrow");Capture("queue-arrow-pressed");
        Step("release feedback fixture",()=>{_uiFixturePointer=new(1,1);_uiFixtureDown=false;_uiPressedControl=null;});
        Step("show source map",()=>
        {
            SelectDriverCamera("Map view");_mapOptionsOpen=true;
            RecordShellCheck("UI74 Map entry converts retained distance",
                _mapScale==NativeMapLifecycle.ConvertDistanceScale(MapSourceDisplayHeight,_mapRetainedDistance),
                $"logicalHeight={MapSourceDisplayHeight}; retainedDistance={_mapRetainedDistance:R}; scale={_mapScale:R}");
            _mapScale=160; // explicit source label collection fixture
        });
        waitFrames(3,"map builds");
        Check("UI74 map has real terrain tiles and all ten filters",()=>_mapTiles.Count>0&&
            _shellControls.Count(c=>c.Id.StartsWith("map-filter-"))==10&&!_shellControls.Any(c=>c.Id=="hud-free-move"));
        Check("UI74 map draws original junction and signal frames",()=>
            _mapSourceJunctionGlyphs>0&&_mapSourceSignalGlyphs>0&&_mapJunctionQuads.Count>0,
            ()=>$"junctions={_mapSourceJunctionGlyphs}; signals={_mapSourceSignalGlyphs}; hitQuads={_mapJunctionQuads.Count}");
        Check("UI74 map source frames retain original dimensions",()=>
            new[]{"up","left","right","2_left","2_right"}.All(s=>Art("hud_map_junction_"+s+".png") is {Width:64,Height:64})&&
            new[]{"red","amber","green"}.All(s=>Art("hud_map_signal_"+s+".png") is {Width:16,Height:16}));
        Check("UI74 map junction hit uses the same actual draw quad",()=>
            _mapJunctionQuads.Values.All(q=>q.Contains((q.TopLeft+q.TopRight+q.BottomRight+q.BottomLeft)/4)&&
                !q.Contains(q.TopLeft+(q.TopLeft-q.BottomRight))));
        Capture("map-options");
        Check("UI74 source trackside labels stay hidden at native initial zoom160",()=>
            _mapScale==160&&_mapTracksideLabelCount==0,()=>$"zoom={_mapScale}; labels={_mapTracksideLabelCount}");
        Check("UI74 source instance names replace asset captions at initial zoom",()=>
            _mapNames is{} names&&names.Records[150].Name=="Turntable 150"&&
            names.Records[379].Name=="Turntable 379"&&_mapLabelCount==2&&_mapUnverifiedNames==0,
            ()=>$"labels={_mapLabelCount}; unverifiedNames={_mapUnverifiedNames}; sourceRecords={_mapNames?.Records.Count}");
        Step("source outer named-object label edge",()=>_mapScale=50);
        waitFrames(2,"source outer label threshold");
        Check("UI74 source strict zoom50 hides every placed label",()=>_mapLabelCount==0&&_mapUnverifiedNames==0);
        Step("source first float above outer label edge",()=>_mapScale=MathF.BitIncrement(50));
        waitFrames(2,"source first visible placed names");
        Check("UI74 source names appear above zoom50 without trackside labels",()=>
            _mapLabelCount==2&&_mapTracksideLabelCount==0&&_mapUnverifiedNames==0,
            ()=>$"zoom={_mapScale}; labels={_mapLabelCount}; unverifiedNames={_mapUnverifiedNames}");
        Step("source strict trackside label edge",()=>_mapScale=250);
        waitFrames(2,"source label threshold");
        Check("UI74 source strict zoom250 still hides trackside labels",()=>_mapTracksideLabelCount==0);
        Step("source first float above trackside label edge",()=>_mapScale=MathF.BitIncrement(250));
        waitFrames(2,"source first visible trackside labels");
        Check("UI74 source labels appear above zoom250",()=>_mapTracksideLabelCount>0,
            ()=>$"zoom={_mapScale}; labels={_mapTracksideLabelCount}");
        Check("UI74 admitted labels resolve exact source names",()=>_mapUnverifiedNames==0,
            ()=>$"labels={_mapLabelCount}; tracksideLabels={_mapTracksideLabelCount}; unverifiedNames={_mapUnverifiedNames}");
        Capture("map-labels-above-threshold");
        Step("source Trackside Labels option off",()=>ShellSyntheticClick("map-filter-5"));
        waitFrames(2,"source trackside label option");
        Check("UI74 Trackside Labels disables labels above threshold",()=>!MapOption(5)&&_mapTracksideLabelCount==0);
        Step("restore source Trackside Labels and initial map zoom",()=>{ShellSyntheticClick("map-filter-5");_mapScale=160;});
        bool originalSignals=false;
        Step("toggle source signal filter",()=>{originalSignals=MapOption(2);ShellSyntheticClick("map-filter-2");});
        Check("UI74 source signal filter toggles and persists",()=>MapOption(2)!=originalSignals&&
            ShellSettings.Load(_options.StateDir).MapDisplayOptions.GetValueOrDefault("Signals")==MapOption(2));
        Step("restore signal filter",()=>ShellSyntheticClick("map-filter-2"));
        float beforeScale=0;Vector2 beforeCentre=default;
        Step("drag map independently of the selected train",()=>
        {
            beforeScale=_mapScale;beforeCentre=_mapCentre;_mapOptionsOpen=false;
            var a=new Vector2(ShellUiW*.55f,ShellUiH*.45f);
            HandleDriverMapPointer(a,null,true,true);HandleDriverMapPointer(a+new Vector2(80,20),null,false,true);
            HandleDriverMapPointer(a+new Vector2(80,20),null,false,false);
        });
        Check("UI74 pan changes centre without moving native trains",()=>_mapCentre!=beforeCentre&&_mapScale==beforeScale);
        Step("open sound settings",()=>{SelectDriverCamera("Chase view");OpenNativeSettings();LayoutShellControls();ShellSyntheticClick("settings-tab-2");});
        waitFrames(2,"sound settings");Capture("sound-settings");
        Check("UI74 checkbox artwork is both original 32-pixel source states",()=>
            Art("hud_settings_checkbox_on.png") is {Width:32,Height:32}&&
            Art("hud_settings_checkbox_off.png") is {Width:32,Height:32});
        bool original3D=true;
        Step("toggle actual three-dimensional sound preference",()=>
        {original3D=_shellSettings.Sound3D;LayoutShellControls();ShellSyntheticClick("set-3d");});
        Check("UI74 checkbox applies and persists the opposite preference",()=>
            _shellSettings.Sound3D!=original3D&&ShellSettings.Load(_options.StateDir).Sound3D==_shellSettings.Sound3D);
        waitFrames(1,"opposite checkbox state");Capture("sound-settings-checkbox-opposite");
        Step("restore actual three-dimensional sound preference",()=>
        {LayoutShellControls();ShellSyntheticClick("set-3d");});
        Check("UI74 checkbox restores the original live and saved preference",()=>
            _shellSettings.Sound3D==original3D&&ShellSettings.Load(_options.StateDir).Sound3D==original3D);
        Step("drag sound slider through its live input handler",()=>
        {
            LayoutShellControls();var c=_shellControls.Single(c=>c.Id=="set-volume");
            var(x,_,s)=SettingsBounds(ShellUiW,ShellUiH);
            HandleSettingsSliderPointer(new(x+(SettingsSliderStart+SettingsSliderTravel*_shellSettings.SoundVolume)*s,c.Y+c.H/2),c,true,true);
            HandleSettingsSliderPointer(new(x+(SettingsSliderStart+SettingsSliderTravel*.3f)*s,c.Y+c.H/2),c,false,true);
            HandleSettingsSliderPointer(new(x+(SettingsSliderStart+SettingsSliderTravel*.3f)*s,c.Y+c.H/2),c,false,false);
        });
        Check("UI74 drag volume persists the applied value",()=>MathF.Abs(_shellSettings.SoundVolume-.3f)<.001f&&
            MathF.Abs(ShellSettings.Load(_options.StateDir).SoundVolume-.3f)<.001f);
        void PressVolumeArrow(bool more)
        {
            var(x,_,s)=SettingsBounds(ShellUiW,ShellUiH);var c=_shellControls.Single(c=>c.Id=="set-volume");
            var p=new Vector2(x+(SettingsSliderLeft+(more?196:4)*SettingsSliderDensity)*s,c.Y+c.H/2);
            HandleSettingsSliderPointer(p,c,true,true);HandleSettingsSliderPointer(p,c,false,false);
        }
        Step("press original less-arrow once",()=>PressVolumeArrow(false));
        Check("UI74 less arrow changes one native Sound step",()=>MathF.Abs(_shellSettings.SoundVolume-.2f)<.001f&&
            MathF.Abs(ShellSettings.Load(_options.StateDir).SoundVolume-.2f)<.001f);
        Step("press original more-arrow once",()=>PressVolumeArrow(true));
        Check("UI74 more arrow changes one native Sound step",()=>MathF.Abs(_shellSettings.SoundVolume-.3f)<.001f&&
            MathF.Abs(ShellSettings.Load(_options.StateDir).SoundVolume-.3f)<.001f);
        Step("profile copies three-dimensional sound",()=>
        {
            var profile=new ShellSettings{Sound3D=false,SoundVolume=.4f};var copy=new ShellSettings();copy.CopyPreferencesFrom(profile);
            RecordShellCheck("UI74 Sound3D profile copy",!copy.Sound3D&&copy.SoundVolume==.4f,"3D audio cannot silently reset on profile load");
        });
        Step("video settings source surface",()=>{LayoutShellControls();ShellSyntheticClick("settings-tab-3");});
        waitFrames(2,"video settings");Capture("video-settings");
        Step("cancel restores settings",()=>CloseNativeSettings(false));
    }
}
