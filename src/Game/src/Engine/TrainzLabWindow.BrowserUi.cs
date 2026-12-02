using System.Text.Json;
using OpenTK.Mathematics;
namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool _browserSaved, _browserPopup;
    private sealed record BrowserMetadata(string Thumbnail,string Description,string? SessionDescription);
    private Dictionary<string,BrowserMetadata> _browserMetadata=new();
    private SessionPreviewCatalog83 _sessionPreviews83=new();
    private string? _browserPreviewDrawn83;
    private void LoadBrowserMetadata()
    {
        LoadSteamLoading93();
#if TRAINZLAB_SURVEYOR_90S1
        BindUiThumbstickProducer93();
#endif
        string path=Path.Combine(AppContext.BaseDirectory,"ui","browser_catalog.json");
        if(File.Exists(path))_browserMetadata=JsonSerializer.Deserialize<Dictionary<string,BrowserMetadata>>(File.ReadAllText(path))??new();
        _sessionPreviews83=SessionPreviewCatalog83.LoadOptional(Path.Combine(AppContext.BaseDirectory,"ui"));
        foreach(string image in _sessionPreviews83.Images)
            _shellArt[image]=_ui!.Load(Path.Combine(AppContext.BaseDirectory,"ui",image));
        LoadExtraContent78();
    }
    private ShellSession? _browserSession;
    private string? _browserPendingRestore, _browserSaveOverride;
    private sealed record BrowserSave(string Path,string Name,string Map,TimeSpan Played,DateTime Date,string? Error,string? UserId,string? SessionKuid,long IndexedLength98=-1);
    private sealed record BrowserRestorePage98(ShellStateKind State, bool RouteSaved, ShellRoute? Route, BrowserSave Selected);
    private BrowserRestorePage98 CaptureBrowserRestorePage98(BrowserSave save)
        => new(_shellState, _browserRouteSaves93, _shellRoute, save);
    private List<BrowserSave> _browserSaves=new();
    private BrowserSave? _browserSave,_deleteBrowserSave98;
    private bool _browserDeleteConfirm;
    private void RequestBrowserSaveDelete98()
    {
        if(_browserDeleteConfirm||_browserSave is not {} save)return;
        _deleteBrowserSave98=save;
        _browserDeleteConfirm=true;
    }
    private void CloseBrowserDelete93()
    {
        _deleteBrowserSave98=null;
        _deleteUserSession93=null;
        _deleteUserRoute97f1=null;
        _browserDeleteConfirm=false;
    }
    private readonly List<(string Id,bool Enabled,float Luma)> _browserTileDraws=new();
    private readonly List<(string Text,float X)> _browserHeaderDraws=new();
    private string? _browserVersionDrawn;
    private float _browserVersionRight,_browserVersionTop;
    private string? _browserSavedTimeDrawn,_browserSavedPlayedDrawn;
    private string? _browserDeletePromptDrawn,_browserDeleteConfirmDrawn,_browserDeleteTitleDrawn;
    private static (float X,float Y,float Scale) BrowserDeleteGeometry(float w,float h)
    {
        float s=MathF.Min(w/3020f,h/1440f);
        return ((w-1046*s)/2,(h-420*s)/2-s,s);
    }
    private bool BrowserPage=>_shellState is ShellStateKind.MainMenu or ShellStateKind.Routes or ShellStateKind.Sessions;
    // All five original Simulator asset owners have ordinary entry paths.
    internal static bool BrowserMenuTileEnabled(int index)=>index is >=0 and <=5;
    internal static Vector4 BrowserMenuTileTint(int index)=>BrowserMenuTileEnabled(index)?Vector4.One:new Vector4(.53f,.53f,.53f,1);

    // Original376494 owns the settled grid, rather than a measured screenshot
    // aspect. The desktop main header is below the source64-unit minimum.
    // Map through the same source viewport used by the other Browser owners;
    // native motion still consumes normalized rectangles during selection.
    internal static float MenuTileW(float w)=>w*225f/1024f;
    internal static (float X,float Y,float W,float H) MenuTileRect(int index,
        float w,float h)
    {
        // A minimized or transient resize viewport has no drawable grid.
        // Keep the native arithmetic strict; never feed its height divisor
        // a zero/NaN desktop extent or invent a one-pixel source viewport.
        if(!float.IsFinite(w)||!float.IsFinite(h)||w<=0||h<=0)return default;
        float density=2.4f*w/3020f;
        int nativeHeight=(int)MathF.Floor(h/density+.0001f);
        if(nativeHeight<=0)return default;
        var r=NativeGameplayMenuGrid83.Rectangle(index,0,nativeHeight,0);
        return(r.Left*w,r.Top*h,(r.Right-r.Left)*w,(r.Bottom-r.Top)*h);
    }

    /// <summary>UI-FIX-2 / F7: buttons whose icon sits on the right. The
    /// reference puts the "Resume Session" icon LEFT of its label, exactly like
    /// "Delete Session" and "Back to Menu" (Menus/Saved-Sessions/19-36-52).</summary>
    internal static bool BrowserButtonIconRight(string id)
        => id is "routes-sessions" or "routes-quick" or "sessions-drive";
    internal IReadOnlyList<(string Id,bool Enabled,float Luma)> BrowserTileDraws=>_browserTileDraws;
    internal IReadOnlyList<(string Text,float X)> BrowserHeaderDraws=>_browserHeaderDraws;
    internal string? BrowserVersionDrawn=>_browserVersionDrawn;
    internal float BrowserVersionRight=>_browserVersionRight;
    internal float BrowserVersionTop=>_browserVersionTop;
    internal string? BrowserSavedTimeDrawn=>_browserSavedTimeDrawn;
    internal string? BrowserSavedPlayedDrawn=>_browserSavedPlayedDrawn;
    internal string? BrowserDeletePromptDrawn=>_browserDeletePromptDrawn;
    internal string? BrowserDeleteConfirmDrawn=>_browserDeleteConfirmDrawn;
    internal string? BrowserDeleteTitleDrawn=>_browserDeleteTitleDrawn;
    internal string? BrowserSaveNameEntered=>_shellSaveName;
    internal string BrowserDeletePromptText=>_deleteUserRoute97f1 is{}route97f1?BrowserSessionsText.DeletePrompt(route97f1.Name):_deleteUserSession93 is{}user93?BrowserSessionsText.DeletePrompt(BrowserSessionName(user93)):
        _deleteBrowserSave98 is null?"":BrowserSessionsText.DeletePrompt(_deleteBrowserSave98.Name);
    private static IEnumerable<string> EnumerateBrowserSaveFiles98(string root)=>
        Directory.EnumerateFiles(root,"*.json",new EnumerationOptions
        {
            RecurseSubdirectories=true,
            IgnoreInaccessible=true,
            AttributesToSkip=FileAttributes.ReparsePoint
        });
    private void OpenBrowserSaves()
    {
        _shellMessage="";
        _browserRouteSaves93=false;
        _browserListScroll78["saves"]=0;_browserListGesture78=null;
        _browserTutorials121=false;_browserSaved=true;_browserPopup=false;_browserSave=null;
        _browserSaves=ReadBrowserSaveIndex98();
    }
    private List<BrowserSave> ReadBrowserSaveIndex98()
    {
        var saves=new List<BrowserSave>();
        string root=PlayerDataLayout98.Saves(_options.StateDir);
        if(!Directory.Exists(root))return saves;
        try
        {
            foreach(string path in EnumerateBrowserSaveFiles98(root))
            {
                var file=new FileInfo(path);
                if(!file.Exists)continue;
                DateTime written=file.LastWriteTimeUtc;
                long length;
                try { length=file.Length; }
                catch(Exception failure) when(failure is FileNotFoundException or DirectoryNotFoundException)
                { continue; }
                var doc=SnapshotStore.Load(path,out string error);
                TimeSpan played=TimeSpan.Zero;
                string? refusal=doc is null?error:BrowserSaveMetadataError98(doc,out played);
                string name=Build93UiPresentation.SnapshotTitle(doc?.Ui?.SaveName);
                saves.Add(new(path,name,doc?.Identity?.MapId??"Unknown route",played,written,refusal,doc?.UserSession93?.UserId,
                    doc?.UserSession93?.Base?.NativeProfileKuid??doc?.Identity?.SessionKuid,length));
            }
        }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException)
        {
            _shellMessage="Saved Sessions could not finish reading the save folder: "+error.Message;
        }
        return saves.OrderByDescending(s=>s.Date).ThenBy(s=>s.Path,StringComparer.Ordinal).ToList();
    }
    private static string? BrowserSaveMetadataError98(SessionSnapshotDoc doc,out TimeSpan played)
    {
        played=TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(doc.Identity?.MapId)) return "The saved session has no route identity.";
        if (!double.IsFinite(doc.SimClock) || doc.SimClock<0) return "The saved session has an invalid played time.";
        try { played=TimeSpan.FromSeconds(doc.SimClock); }
        catch (OverflowException) { return "The saved session has an invalid played time."; }
        if(doc.UserSession93 is { Base:null })return "The saved session has no source publication.";
        return null;
    }
    private static bool BrowserSaveMetadataChanged98(FileInfo file,BrowserSave save)
        => file.Exists&&(file.LastWriteTimeUtc!=save.Date.ToUniversalTime()||file.Length!=save.IndexedLength98);

    private static SessionSnapshotDoc? ReadSelectedBrowserSnapshot98(BrowserSave save,out string error)
    {
        SessionSnapshotDoc? snapshot;
        try
        {
            var file=new FileInfo(save.Path);
            if(save.IndexedLength98>=0&&BrowserSaveMetadataChanged98(file,save))
            {error="The saved session changed. Reopen its list to select it again.";return null;}
            snapshot=SnapshotStore.Load(save.Path,out error);
            file.Refresh();
            if(snapshot is not null&&(!file.Exists||save.IndexedLength98>=0&&BrowserSaveMetadataChanged98(file,save)))
            {error="The saved session changed. Reopen its list to select it again.";return null;}
        }
        catch(Exception failure) when(failure is IOException or UnauthorizedAccessException)
        {error="The saved session could not be read: "+failure.Message;return null;}
        if(snapshot is null)return null;
        if(BrowserSaveMetadataError98(snapshot,out _) is { } invalid)
        {error=invalid;return null;}
        string? profile=snapshot.UserSession93?.Base?.NativeProfileKuid??snapshot.Identity?.SessionKuid;
        if(snapshot.Identity?.MapId!=save.Map||snapshot.UserSession93?.UserId!=save.UserId||profile!=save.SessionKuid)
        {error="The saved session changed. Reopen its list to select it again.";return null;}
        return snapshot;
    }
    private void CloseBrowserSaves93()
    {
        _browserSaved=false;
        _browserSave=null;
        _shellMessage="";
    }
    private void OpenBrowserRoutes98()
    {
        _shellMessage="";
        _browserSaved = _browserRouteSaves93 = _browserTutorials121 = false;
        _browserSave = null;
        _shellRoute = null;
        _browserSession = null;
        _shellSessions.Clear();
        _routeSaves93.Clear();
        _browserListScroll78["routes"] = 0;
        _browserListGesture78 = null;
        SetShellState(ShellStateKind.Routes, "open-routes");
    }

    private void SelectBrowserRoute(ShellRoute route)
    {
        _browserRouteSaves93=false;_browserTutorials121=false;_shellRoute=route;
        _browserSave=null;_routeSaves93.Clear();
        if(IsUserRoute97f1(route)){SelectUserRoute97f1(route);return;}
        _shellSessions=_shellMenu!.Sessions(route.Id);
        _browserSession=_shellSessions.FirstOrDefault();
        RefreshUserSessionRows93(route.Id);
    }
    private void OpenSelectedRouteSessions98(string reason)
    {
        if(_shellRoute is null)return;
        _browserSession=_shellSessions.FirstOrDefault();
        RefreshInlineRouteSaves93();
        _browserListScroll78.Remove("sessions:"+_shellRoute.Id);
        SetShellState(ShellStateKind.Sessions,reason);
    }
    private static bool BrowserProfilePlayable98(ShellSession? session)=>session is { State:not "unavailable" };
    private void BeginPlayableBrowserSession98(ShellSession? session)
    {
        if (session is not { State: not "unavailable" }) return;
#if TRAINZLAB_SURVEYOR_90S1
        if (TryLaunchClassicLocalSession98(session)) return;
#endif
        BeginShellLoad(session);
    }
    private void BeginSelectedBrowserQuickDrive98()
    {
        if(_shellRoute is not { State:not "unavailable" } route)return;
        if(IsUserRoute97f1(route))DriveUserRoute97f1(route);
        else BeginRouteQuickDrive115(route);
    }
    private void BrowserButton(string id,string label,string image,float x,float y,float width,float size,Action? action,bool enabled=true,string? reason=null)
    {
        var c=new UiControl{Id=id,Text=label,Icon=Art(image),X=x,Y=y,W=width,H=size,OnClick=action,Enabled=enabled,DisabledReason=reason};
        if(UsesOriginalBrowserAction93(id))LayoutBrowserAction(c);
        AddControl(c);
    }
    private static bool UsesOriginalBrowserAction93(string id)=>id is
        "saved-back" or "saved-resume" or "saved-delete" or "routes-back" or "routes-sessions" or "routes-quick" or
        "sessions-back" or "sessions-drive" or "browser-create" or "browser-edit" or "browser-delete";
    private void LayoutBrowser(float w,float h)
    {
        _browserLayoutW=w;_browserLayoutH=h;_browserActions.Clear();
        float s=MobileUiMetricWidth87(w)/1932, size=85*s;
        float menuDensity=2.4f*MobileUiMetricWidth87(w)/3020f;
        BrowserButton("browser-menu","Main menu","",10*menuDensity,6*menuDensity,118*menuDensity,25*menuDensity,()=>{if(_simulatorMenuActivate83 is not null)CancelSimulatorMenuTransition83();_driverHelpOpen=false;_browserPopup=!_browserPopup;});
        // Actual DlgMenuBar Help6261: captured26-unit radio at top5 and
        // right gap21 (left offset47). The source frame0 also registers at
        // 2907,12/63px in the original3020 Mainmenu capture. Keep the existing
        // source HelpMode consumer opens its actual search editor.
        float helpDensity=2.4f*MobileUiMetricWidth87(w)/3020f;
        BrowserButton("browser-help","?","hud_native_help6261_frame0.png",
            w-47*helpDensity,5*helpDensity,26*helpDensity,26*helpDensity,
             ()=>{if(_simulatorMenuActivate83 is not null)CancelSimulatorMenuTransition83();_browserPopup=false;
                 if(_sourceHelpOpen78)SetSourceHelpMode78(false);
                 else _driverHelpOpen=!_driverHelpOpen;});
        _shellControls[^1].Selected=_driverHelpOpen;
        if(_shellState==ShellStateKind.MainMenu && _browserExtraContent78)
            LayoutPlaceholder93(w,h);
        else if(_shellState==ShellStateKind.Sessions&&_browserTutorials121)
            LayoutTutorialGrid93(w,h);
        else if(_shellState==ShellStateKind.Sessions&&_browserRouteSaves93)
            LayoutRouteSaves93(w,h);
        else if(_shellState==ShellStateKind.MainMenu && !_browserSaved)
        {
            PrepareSimulatorMenuGrid83(w,h);
            string[] ids={"main-tutorials","main-routes","main-saved","main-railyard","main-content","main-local-player"};
            string[] labels={"TUTORIALS","ROUTES","SAVED SESSIONS","RAILYARD","IMPORTED CONTENT","LOCAL PLAYER"};
            if(_simulatorMenuActivate83 is not null)
                AddControl(new UiControl{Id="simulator-menu-transition83",Text="",X=0,Y=36*menuDensity,W=w,H=MathF.Max(0,h-36*menuDensity),HitOnly=true});
            else for(int i=0;i<ids.Length;i++)
            {
                int item=i;var tile=SimulatorMenuTileRect83(i,w,h);float x=tile.X,y=tile.Y;
                AddControl(new UiControl{Id=ids[i],Text=labels[i],X=x,Y=y,W=tile.W,H=tile.H,
                    Enabled=BrowserMenuTileEnabled(i),
                    OnClick=()=>BeginSimulatorMenuSelection83(item,()=>{_browserPopup=false;if(item==0)OpenTutorialGrid93();else if(item==1)OpenBrowserRoutes98();else if(item==2)OpenBrowserSaves();else if(item==3)OpenRailyard();else OpenPlaceholder93(item==5);})});
            }
        }
        else if(_browserSaved && _shellState==ShellStateKind.MainMenu)
        {
            CompactBrowserSaves98(_browserSaves);
            LayoutBrowserList78(w,h);
            BrowserButton("saved-back",BrowserSessionsText.Back,"browser_exit.png",39*s,h-size-53*s,300*s,size,CloseBrowserSaves93);
            BrowserButton("saved-resume",BrowserSessionsText.Resume,"browser_play.png",w-350*s,h-size-53*s,300*s,size,()=>
            {
                if(_browserSave is not {} save)return;
                var snapshot=ReadSelectedBrowserSnapshot98(save,out string saveError);
                if(snapshot is null){_shellMessage=saveError;return;}
                if(TryBeginRouteOnlySavedResume98(save,snapshot) || TryBeginUserSavedResume93(save.Path,snapshot.UserSession93,save))return;
                var route=_shellMenu!.Routes.FirstOrDefault(r=>r.Id==save.Map);
                var session=route is null?null:_shellMenu.ForSavedSession(route.Id,snapshot.Identity?.SessionKuid,snapshot.Identity);
                if(session is null){_shellMessage="The saved session content is unavailable.";return;}
                var origin = CaptureBrowserRestorePage98(save);
                _browserPendingRestore=save.Path;_browserSaved=false;SelectBrowserRoute(route!);
                BeginShellLoad98(session, null, origin);
            },_browserSave is {Error:null},_browserSave?.Error??"Select a saved session.");
            BrowserButton("saved-delete",BrowserSessionsText.DeleteSession,"browser_delete.png",39*s,h*.6f,300*s,size,RequestBrowserSaveDelete98,_browserSave is not null,"Select a saved session.");
        }
        else
        {
            // build95 (user): the Routes page starts with no route selected (the preview shows a random original
            // route-layout drawing) until a route is picked; other pages still need a route.
            if(_shellState!=ShellStateKind.Routes)_shellRoute??=_shellMenu!.Routes.First();
            if(_shellState==ShellStateKind.Routes)
            {
                LayoutBrowserList78(w,h);
                BrowserButton("routes-back",BrowserSessionsText.Back,"browser_exit.png",39*s,h-size-53*s,300*s,size,()=>{_browserSaved=false;SetShellState(ShellStateKind.MainMenu,"back");});
                BrowserButton("routes-sessions","Sessions","browser_play.png",w-285*s,h-size-53*s,260*s,size,()=>OpenSelectedRouteSessions98("open-sessions"),_shellRoute is not null,"Select a route.");
                BrowserButton("routes-quick","Quick Drive","browser_quickdriveroute.png",w-330*s,h*.63f,300*s,size,BeginSelectedBrowserQuickDrive98,_shellRoute is{State:not "unavailable"},"Select a route.");
            }
            else
            {
                // Saved states are listed inline (build93); a deletion in either
                // browser is reflected from the same physical file.
                CompactBrowserSaves98(_routeSaves93);
                if(SelectedInlineSave93 is null)_browserSession??=_shellSessions.FirstOrDefault();
                LayoutBrowserList78(w,h);
                BrowserButton("sessions-back",_browserTutorials121?BrowserSessionsText.Back:BrowserSessionsText.Routes,"browser_exit.png",39*s,h-size-53*s,300*s,size,BackFromBrowserSessions121);
                if(SelectedInlineSave93 is{} inlineSave93)
                    BrowserButton("sessions-drive",BrowserSessionsText.Load,"browser_play.png",w-330*s,h-size-53*s,300*s,size,ResumeRouteSave93,inlineSave93.Error is null,inlineSave93.Error);
                else
                BrowserButton("sessions-drive",BrowserSessionsText.Load,"browser_play.png",w-330*s,h-size-53*s,300*s,size,()=>BeginPlayableBrowserSession98(_browserSession),BrowserProfilePlayable98(_browserSession));
            }
            bool routes=_shellState==ShellStateKind.Routes;
            LayoutBrowserDescription78(w,h);
#if TRAINZLAB_SURVEYOR_90S1
            bool publishedSession98 = !routes && !_browserTutorials121 && SelectedInlineSave93 is null &&
                UserSessionSourceCoordinator93.IsUser(_browserSession);
            bool userRoute97f1=IsUserRoute97f1(_shellRoute)&&!_browserTutorials121;
            bool retainedNativeProfile = !routes && _browserSession is
                { Kind: PartitionedNativeProfileImports98.SessionKind, State: "unavailable" };
            bool northbayFirstSave = !routes && NorthbayFirstSaveEditor98.Matches(_browserSession);
            bool canOpenPackaged93 = !userRoute97f1 && (!retainedNativeProfile || northbayFirstSave) && CanOpenSurveyor90(routes);
            bool localSession98 = !routes && !_browserTutorials121 && ClassicLocalSession98.IsLocal(_browserSession);
            bool canEdit93 = SelectedInlineSave93 is { } saveToEdit98
                ? CanEditInlineSavedSession98(saveToEdit98)
                : localSession98 || publishedSession98 || canOpenPackaged93 || (userRoute97f1 && routes);
            bool canCreateSession93 = userRoute97f1 ? _shellRoute is { SessionCount:>0 } : canOpenPackaged93 && !northbayFirstSave;
            bool canCreateFromRoute98 = !userRoute97f1 && !routes && _shellRoute is { } createRoute &&
                (HasPackagedFreshSession98(createRoute.Id) || ClassicSessionSourceForBrowser98(createRoute.Id) is not null);
            if(!routes)
                BrowserButton("browser-create","Create Session","browser_newsession.png",39*s,h*.192f,300*s,size,()=>QueueBrowserSurveyorEntry98("create-session", ()=>
                {if(userRoute97f1)EditUserRoute97f1(_shellRoute!,null,true);else BeginSurveyorCreateSession93();}),(canCreateFromRoute98||canCreateSession93)&&!_browserTutorials121,_surveyorIntakeMessage90);
            else
                BrowserButton("browser-create","Create Route","browser_newroute.png",39*s,h*.192f,300*s,size,()=>QueueBrowserSurveyorEntry98("create-route", ()=>BeginBlankRoute97f1(null,true)),_shellMenu!.Routes.Any(r=>r.Hidden97f1),"The blank route template is not installed."); /* build97-fix1: original Create Route = a new blank route */
            BrowserButton("browser-edit",routes?"Edit Route":"Edit Session","browser_edit.png",39*s,h*.414f,300*s,size,()=>QueueBrowserSurveyorEntry98(routes?"edit-route":"edit-session", ()=>
            {
                _surveyorCreateSession93=false;
                _surveyorCreateRoute94=false;
                if(!routes&&SelectedInlineSave93 is { } saved)
                {EditInlineSavedSession98(saved);return;}
                if (localSession98 && _browserSession is { } local) EditClassicLocalSession98(local);
                else if(!routes&&!_browserTutorials121&&_browserSession is { } published&&UserSessionSourceCoordinator93.IsUser(published))
                    EditPublishedSurveyorSession98(published);
                else if (userRoute97f1) EditUserRoute97f1(_shellRoute!, routes ? null : _browserSession, false);
                else BeginSurveyorSourceWithIntent98(routes, null, editSession: !routes);
            }),canEdit93,_surveyorIntakeMessage90);
#else
            BrowserButton("browser-create",routes?"Create Route":"Create Session",routes?"browser_newroute.png":"browser_newsession.png",39*s,h*.192f,300*s,size,null,false,"Surveyor is deferred.");
            BrowserButton("browser-edit",routes?"Edit Route":"Edit Session","browser_edit.png",39*s,h*.414f,300*s,size,null,false,"Surveyor is not included in build90.");
#endif
            if(!routes&&SelectedInlineSave93 is not null)
                BrowserButton("browser-delete",BrowserSessionsText.DeleteSession,"browser_delete.png",39*s,h*.635f,300*s,size,RequestBrowserSaveDelete98);
            else if(!routes&&!_browserTutorials121&&(UserSessionSourceCoordinator93.IsUser(_browserSession)
#if TRAINZLAB_SURVEYOR_90S1
                || localSession98
#endif
                ))
                BrowserButton("browser-delete",BrowserSessionsText.DeleteSession,"browser_delete.png",39*s,h*.635f,300*s,size,()=>{_deleteUserSession93=_browserSession;_browserDeleteConfirm=true;});
            else
            if(routes&&IsUserRoute97f1(_shellRoute))
                BrowserButton("browser-delete","Delete Route","browser_delete.png",39*s,h*.635f,300*s,size,()=>{_deleteUserSession93=null;_deleteUserRoute97f1=_shellRoute;_browserDeleteConfirm=true;});
            else
            BrowserButton("browser-delete",routes?"Delete Route":BrowserSessionsText.DeleteSession,"browser_delete.png",39*s,h*.635f,300*s,size,null,false,"Original installed content is protected.");
        }
        if(_browserPopup)
        {
            LayoutBrowserPopup78(w,h);
        }
        LayoutSourceAchievements78(w,h);
        LayoutMinimizedWindows98(w,h);
        LayoutSourceHelp78(w,h);
        if(_driverHelpOpen)LayoutReferenceHelp(w);
        if(_browserDeleteConfirm)
        {
            // Reference dialog (...58-872.jpg): no title, no-entry icon left, one-line
            // prompt and round check/X at bottom-right, round X close at top-right.
            // The modal replaces every page control, so a delete can only run after
            // this named confirmation. Cancelling leaves the file on disk.
            _shellControls.Clear();
            var(dx,dy,ds)=BrowserDeleteGeometry(w,h);
            AddControl(new UiControl{Id="saved-delete-confirm",Text="",Icon=Art("hud_ok_but_off.png"),
                X=dx+833*ds,Y=dy+305*ds,W=67*ds,H=67*ds,HitOnly=true,Enabled=_deleteBrowserSave98 is not null||_deleteUserSession93 is not null||_deleteUserRoute97f1 is not null,
                OnClick=()=>
            {
                if(_deleteUserRoute97f1 is{} route97f1)RetireUserRoute97f1(route97f1);
                else if(_deleteUserSession93 is{} user93)RetireUserSessionRow93(user93);
                else if(_deleteBrowserSave98 is {} save)DeleteBrowserSave93(save);
                CloseBrowserDelete93();
            }});
            AddControl(new UiControl{Id="saved-delete-cancel",Text="",Icon=Art("hud_cancel_but_off.png"),
                X=dx+924*ds,Y=dy+307*ds,W=67*ds,H=67*ds,HitOnly=true,OnClick=CloseBrowserDelete93});
            AddControl(new UiControl{Id="saved-delete-close",Text="",Icon=Art("hud_cancel_but_off.png"),
                 X=dx+956*ds,Y=dy+5*ds,W=59*ds,H=59*ds,HitOnly=true,OnClick=CloseBrowserDelete93});
            ApplyNativeDialogFooterHits926(NativeDialogFooter926.AtFrame(new(dx,dy,1046*ds,420*ds),2.4f*ds,true),"saved-delete-confirm","saved-delete-cancel");
        }
    }
    private void DeleteBrowserSave93(BrowserSave save)
    {
        try
        {
            var file=new FileInfo(save.Path);
            if(!file.Exists)
            {
                _shellMessage="The saved session no longer exists.";
                return;
            }
            if(BrowserSaveMetadataChanged98(file,save))
            {
                _shellMessage="The saved session changed. Reopen its list before deleting it.";
                return;
            }
            File.Delete(save.Path);
        }
        catch(Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _shellMessage="Saved session not deleted: "+error.Message;
            return;
        }
        _browserSaves.Remove(save);
        _routeSaves93.Remove(save);
        if(ReferenceEquals(_browserSave,save))_browserSave=null;
        _shellMessage="";
    }
    private void CompactBrowserSaves98(List<BrowserSave> saves)
    {
        if (saves.RemoveAll(save => !File.Exists(save.Path)) == 0) return;
        if (_browserSave is { } selected && !saves.Contains(selected)) _browserSave = null;
        _uiPressedControl = _uiPressActivatedControl = null;
        _browserListGesture78 = null;
        ResetUiArrowRepeat93();
    }

    private static string BrowserSessionName(ShellSession s)=>s.Name.Replace(" (free driving)","");
    private void DrawBrowser(float w,float h,bool controls=true)
    {
        if(_ui is null)return;
        float s=MobileUiMetricWidth87(w)/1932, fs=1.25f*s;
        _browserTileDraws.Clear();_browserHeaderDraws.Clear();_simulatorSourceDraws78.Clear();
        _browserVersionDrawn=null;_browserVersionRight=0;_browserVersionTop=0;
        _browserSavedTimeDrawn=null;_browserSavedPlayedDrawn=null;
        _browserDeletePromptDrawn=null;_browserDeleteConfirmDrawn=null;_browserDeleteTitleDrawn=null;
        DrawBrowserBackground78(w,h);
        float menuDensity=2.4f*MobileUiMetricWidth87(w)/3020f;
        NativeAuthoredMenuBar(w,menuDensity);
        var main=_shellControls.FirstOrDefault(c=>c.Id=="browser-menu");
        bool menuActive=controls&&main is not null&&(UiHover(main)||UiDown(main)||_browserPopup);
        NativeAuthoredMenuButton(menuDensity,menuActive);
        DrawBrowserMenuLabel(w,menuActive,menuDensity);
        if(controls && main is not null)RecordUiButtonPaint(main,UiButtonFeedback(main),"browser-menu");
        // DlgMenuBar constructs Help6261 under Main_Menu. Its original radio
        // uses properties_but off/on and additive buttonglow, shared with the
        // genuine Driver Help owner. A browser drawn behind Settings is passive:
        // paint only its idle frame, without querying or acquiring pointer state.
        UiControl? help=controls?_shellControls.FirstOrDefault(c=>c.Id=="browser-help"):null;
        DrawSourceHelpRadio78(help,w,h);
        if(_shellState==ShellStateKind.MainMenu && _browserExtraContent78)
            DrawPlaceholder93(w,h,controls);
        else if(_shellState==ShellStateKind.Sessions&&_browserTutorials121)
            DrawTutorialGrid93(w,h);
        else if(_shellState==ShellStateKind.Sessions&&_browserRouteSaves93)
            DrawRouteSaves93(w,h);
        else if(_shellState==ShellStateKind.MainMenu && !_browserSaved)
        {
            PrepareSimulatorMenuGrid83(w,h);
            AdvanceSimulatorMenuPaint83(controls);
            string[] ids={"main-tutorials","main-routes","main-saved","main-railyard","main-content","main-local-player"};
            // The independent MenuBar remains above the GameplayMenu windows.
            _ui.BeginClip(0,36*menuDensity,w,MathF.Max(0,h-36*menuDensity));
            // Keep the selected expanding window above its fading peers.
            foreach(int i in Enumerable.Range(0,ids.Length).OrderBy(i=>i==_simulatorMenuSelected83?1:0))
            {
                var c=_shellControls.FirstOrDefault(c=>c.Id==ids[i]);
                if(controls && c is not null)RecordUiButtonPaint(c,UiButtonFeedback(c),"browser-tile");
                bool enabled=BrowserMenuTileEnabled(i);
                Vector4 tint=BrowserMenuTileTint(i);
                float luma=.2126f*tint.X+.7152f*tint.Y+.0722f*tint.Z;
                _browserTileDraws.Add((ids[i],enabled,luma));
                DrawSimulatorMenuTile78(i,w,h,tint);
            }
            _ui.EndClip();
            // Exact Data.ja menu/arrow.tga: white arrow/ring, black interior.
            // Measured original disabled arrows retain the background inside
            // the ring. Additive opacity/registration is a raster adapter;
            // the native page-control blend-state producer remains separate.
            if(Art("browser_arrow.png") is {} arrow)
            {
                float k=w/3020f,ay=633*h/1440f;
                _ui.ImageAdditive(arrow,145*k,ay,190*k,115*h/1440f,new(.2f,.2f,.2f,1));
                _ui.ImageAdditive(arrow,w-335*k,ay,190*k,115*h/1440f,new(.2f,.2f,.2f,1),true);
            }
            // Original position/format, adapted to the port: the original said
            // "Trainz version 1.3.7 (build 57908)". TrainsLabZ substitutes its
            // own product name/version and the sequential build number.
            string version=GameBuild.MenuVersionLine;
            // Original footer has the same Android letterforms as the other
            // menu controls, with a short vertical projection: measured ink
            // y1403..1425 on3020x1440. The generic debug face was32px tall.
            // Keep the truthful product/version string and original dark ink.
            float footerDensity=2.4f*MobileUiMetricWidth87(w)/3020f;
            float footerYScale=.55f*(h/1440f)/(w/3020f);
            float versionWidth=_ui.AndroidTextWidth(version,footerDensity);
            float versionX=w-16f*(w/3020f)-versionWidth,versionY=h-36f*(h/1440f);
            _ui.AndroidText(versionX,versionY,version,new Vector4(0,0,0,1),
                footerDensity,1f,footerYScale);
            _browserVersionDrawn=version;_browserVersionRight=versionX+versionWidth;_browserVersionTop=versionY;
        }
        else
        {
            bool saved=_browserSaved && _shellState==ShellStateKind.MainMenu;
            string title=saved?"SAVED SESSIONS":_shellState==ShellStateKind.Routes?"ROUTES":_browserTutorials121?"TUTORIALS":_shellRoute?.Name??BrowserSessionsText.SessionsTitle;
            var sourceSpace=BrowserSourceSpace78(w,h);
            DrawBrowserSourceTitle78(title,w,h,saved);
            var list=BrowserListBounds78(w,h);
            BrowserSourceFrame78(BrowserSourceOuter78(w,h,saved),sourceSpace.Density);
            if(!saved)
            {
                float tx=w*.771f,ty=h*.163f,tw=w*.204f;
                _browserMetadata.TryGetValue(_shellRoute?.Id??"",out var metadata);
                string thumb=metadata?.Thumbnail??"";
                if(_shellRoute is not null)NoteRouteSelected95();
                if(thumb.Length==0||Art(thumb)is null)thumb=_shellRoute is null?BrowserLayoutThumb95():"browser_no_thumbnail93.png";
                if(_shellState==ShellStateKind.Sessions)
                    thumb=_sessionPreviews83.Resolve(SelectedInlineSave93 is { } save?save.SessionKuid:_browserSession?.SourceIdentity,thumb);
                if (ReadUserRoutePreview97f11(_shellRoute) is { } edited)
                {
                    _browserPreviewDrawn83 = edited.Path;
                    _ui.Image(edited, tx, ty, tw, tw, Vector4.One);
                }
                else
                {
                    _browserPreviewDrawn83 = thumb;
                    DriverImage(thumb, tx, ty, tw, tw);
                }
                var descriptionFrame=BrowserSourceOuter78(w,h,false,true);
                _ui.AndroidText(descriptionFrame.X,descriptionFrame.Y-24*sourceSpace.Density,
                    _shellState==ShellStateKind.Routes?"Route Info":"Session Info",Vector4.One,sourceSpace.Density,1,1,0x84u);
                BrowserSourceFrame78(descriptionFrame,sourceSpace.Density);
                DrawBrowserSourceDescription78(BrowserDescriptionText78(), w, h, controls);
            }
            // Passive pages behind Settings retain their rows, selection and
            // scroll position, without acquiring pointer feedback or controls.
            _ui.BeginClip(list.X,list.Y,list.W,list.H);
            IEnumerable<UiControl> rows=controls?_shellControls.Where(c=>c.Id.StartsWith("route-") || c.Id.StartsWith("session-") || c.Id.StartsWith("saved-row-")):
                BrowserListRows78(w,h);
            foreach(var c in rows)
            {
                if(controls)RecordUiButtonPaint(c,UiButtonFeedback(c),"browser-list-row");
                DrawBrowserSourceRow78(c,w,h,controls);
            }
            _ui.EndClip();
            DrawBrowserListScrollbar78(w,h,controls);
        }
        if(!controls)
        {
            DrawSourceAchievements78(w,h);
            DrawSourceHelp78(w,h,false);
            return;
        }
        foreach(var c in _shellControls.Where(c=>c.Icon is not null && !c.Id.StartsWith("route-") && !c.Id.StartsWith("session-") && !c.Id.StartsWith("tutorial93-",StringComparison.Ordinal) && c.Id!="browser-help"))
        {
            string file=Path.GetFileName(c.Icon!.Path),stem=file[..^4];
            var feedback=UiButtonFeedback(c);
            string state=feedback.BrowserSuffix;
            string chosen=Art(stem+state+".png") is not null?stem+state+".png":file;
            RecordUiButtonPaint(c,feedback,chosen);
            if(_browserActions.TryGetValue(c.Id,out var a))
            {
                DriverImage(chosen,a.IconX,a.IconY,a.Size,a.Size,c.Enabled || state=="-disabled" && chosen!=file?Vector4.One:new Vector4(.45f,.45f,.45f,.6f));
                _ui.AndroidText(a.TextX,a.TextY,c.Text,c.Enabled?Vector4.One:new Vector4(96/255f,96/255f,96/255f,1),a.TextScale,1,1,0x85u);
                continue;
            }
            bool right=BrowserButtonIconRight(c.Id);
            float iconX=right?c.X+c.W-c.H:c.X;
            DriverImage(chosen,iconX,c.Y,c.H,c.H,c.Enabled || state=="-disabled" && chosen!=file?Vector4.One:new Vector4(.45f,.45f,.45f,.6f));
            float textX=right?c.X:c.X+c.H+40*s;
            _ui.Text(textX,c.Y+c.H*.32f,c.Text,c.Enabled?ShellInk:new Vector4(.48f,.52f,.53f,1),fs);
        }
        if(_browserPopup)
        {
            DrawBrowserPopup78(w,h);
        }
        DrawSourceAchievements78(w,h);
        DrawMinimizedWindows98();
        DrawSourceHelp78(w,h);
        if(_driverHelpOpen)DrawBrowserHelp93(w);
        if(_browserDeleteConfirm)
        {
            // Draw the modal last; only its controls are active. Reference
            // ...58-872.jpg: standard frame with no title, no-entry icon on the
            // left, one-line "Delete saved session '...'?" prompt and round
            // check/X buttons; no generic "Are you sure?" line.
            _ui.Rect(0,0,w,h,new(0,0,0,.5f));
            var(dx,dy,ds)=BrowserDeleteGeometry(w,h);
            NativeInsetDialogFrame(dx,dy,1046*ds,420*ds,2.4f*ds);
            NativeNoEntryIcon(dx+86*ds,dy+136*ds,77*ds);
            string prompt=BrowserDeletePromptText;
            float density=2.4f*ds;
            _ui.BeginClip(dx+194*ds,dy+110*ds,780*ds,100*ds);
            _ui.AndroidText(dx+206.2f*ds,dy+148.2f*ds,prompt,Vector4.One,density);
            _ui.EndClip();
            _browserDeletePromptDrawn=prompt;_browserDeleteConfirmDrawn=null;_browserDeleteTitleDrawn="";
            DrawNativeDialogFooter926(NativeDialogFooter926.AtFrame(new(dx,dy,1046*ds,420*ds),2.4f*ds,true),"saved-delete-confirm","saved-delete-cancel");
            DrawUiAtlasButton("saved-delete-close",dx+956*ds,dy+5*ds,59*ds,100);
        }
        if(_shellMessage.Length>0)_ui.Text(24*s,h-30*s,Fit(_shellMessage,150),ShellAmber,fs*.8f);
    }
    private static string BrowserRouteDescription(ShellRoute r)=>r.Id switch
    {
        "british-midlands"=>"A simple yet elegant circular route based upon the rolling fields of the British Midlands. Try running several passenger services at once and co-ordinating traffic to avoid hold-ups on the long stretch of single track.",
        "outback-australia"=>"Explore Outback Australia. Choose a passenger or goods consist and drive through stations, yards and open country.",
        _=>"Explore City and Country USA. Choose your train and drive the available passenger and freight consists."
    };
    private void BrowserWrap(string text,float x,float y,float width,float scale,int maxLines)
    {
        // SESS-02: the source description stores CR/LF paragraphs
        // ("...drive today.\r\n\r\nAlternatively, ..."). Normalise CR/LF first,
        // drop control characters, and emit a real blank line between paragraphs
        // instead of drawing "????" and running the paragraphs together.
        string normalised=(text??"").Replace("\r\n","\n").Replace('\r','\n');
        int drawn=0;
        foreach(string raw in normalised.Split('\n'))
        {
            string paragraph=BrowserPrintable(raw);
            if(paragraph.Length==0)
            {
                y+=26*scale;
                if(++drawn>=maxLines)return;
                continue;
            }
            string line="";
            foreach(string word in paragraph.Split(' ',StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate=line.Length==0?word:line+" "+word;
                if(_ui!.TextWidth(candidate,scale)>width && line.Length>0)
                {
                    _ui.Text(x,y,line,ShellInk,scale);y+=26*scale;
                    if(++drawn>=maxLines)return;
                    line=word;
                }
                else line=candidate;
            }
            if(line.Length>0)
            {
                _ui!.Text(x,y,line,ShellInk,scale);y+=26*scale;
                if(++drawn>=maxLines)return;
            }
        }
    }
    private static string BrowserPrintable(string value)
    {
        var result=new System.Text.StringBuilder(value.Length);
        foreach(char c in value)
        {
            if(c=='\t')result.Append(' ');
            else if(c>=32 && c!=127)result.Append(c);
        }
        return result.ToString();
    }
}
