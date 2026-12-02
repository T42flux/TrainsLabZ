using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool _localPlayerPage93,_browserRouteSaves93;
    private int _routeSavePage93;
    private List<BrowserSave> _routeSaves93=[];

    private void OpenPlaceholder93(bool localPlayer)
    {
        _localPlayerPage93=localPlayer;_browserExtraContent78=true;
        _browserSaved=_browserPopup=_browserRouteSaves93=false;_browserSave=null;_shellMessage="";
        if (!localPlayer) RefreshImportedContent98();
    }
    private bool LocalKuidImportAvailable98 => !_localPlayerPage93 &&
        (_options.PickLocalKuidPackage98 is not null || OperatingSystem.IsWindows());

    private bool WindowsLocalKuidPicker98 => OperatingSystem.IsWindows() && _options.PickLocalKuidPackage98 is null;

    private void OpenLocalKuidImport98()
    {
        if (_options.PickLocalKuidPackage98 is { } pick) { pick(); return; }
        StageWindowsLocalImport98(folder: false);
    }

    private void StageWindowsLocalImport98(bool folder)
    {
        if (!OperatingSystem.IsWindows() || _importedWindowsImport98 is not null) return;
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        _importedStatus98 = folder ? "Choose an asset or hash folder." : "Choose an asset file.";
        _importedWindowsImport98 = WindowsLocalImportSelection98.PickAndStage(
            _options.StateDir, process.MainWindowHandle, folder);
    }

    private void OpenLocalKuidStorage98(bool hashes)
    {
        try
        {
            if (hashes)
            {
                string workspace = PlayerDataLayout98.ClassicHashWorkspace98(_options.StateDir);
                using var browser = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(workspace) { UseShellExecute = true });
                _importedStatus98 = "Add your assets, then choose Import folder.";
                return;
            }
            string inbox = Path.Combine(PlayerDataLayout98.Editing(_options.StateDir), "kuid-inbox");
            Directory.CreateDirectory(Path.Combine(inbox, "prepared-scenes"));
            using var folder = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(inbox) { UseShellExecute = true });
            _importedStatus98 = "Copy Classic asset folders, CDP files or prepared content here, then restart TrainzLab.";
            DebugLog.Add(DebugSeverity.Info, "local-asset-import",
                "Use the inbox for .tlkuid packages and prepared maps or profiles. Put prepared runtime scene folders in prepared-scenes. " +
                global::TrainzLab.Assets.LocalKuidPackage98.PrepareClassicSource98);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            DebugLog.Add(DebugSeverity.Error, "local-asset-import", error.ToString());
            _importedStatus98 = "Could not open the local asset folders. " + error.Message;
        }
    }

    private void LayoutPlaceholder93(float w,float h)
    {
        if (ImportedPageActive98) { LayoutImportedContent98(w, h); return; }
        float d=2.4f*MobileUiMetricWidth87(w)/3020f;
        BrowserButton("placeholder93-back","Back to Menu","browser_exit.png",22*d,h-82*d,280*d,64*d,CloseExtraContent78);
        if (LocalKuidImportAvailable98)
        {
            string label = _options.PickLocalKuidPackage98 is not null ? "Import local assets" : "Open asset inbox";
            AddControl(new UiControl { Id = "extra98-local-import", Text = label, HitOnly = true,
                X = (w - 244 * d) / 2, Y = 164 * d, W = 244 * d, H = 48 * d, OnClick = OpenLocalKuidImport98 });
        }
    }
    private void DrawPlaceholder93(float w,float h,bool controls)
    {
        if (ImportedPageActive98) { DrawImportedContent98(w, h, controls); return; }
        float d=2.4f*MobileUiMetricWidth87(w)/3020f;
        string title=_localPlayerPage93?"LOCAL PLAYER":"IMPORTED CONTENT";
        DrawBrowserSourceTitle78(title,w,h,false);
        NativeWell(22*d,132*d,w-44*d,MathF.Max(0,h-272*d),d);
        if (!LocalKuidImportAvailable98) return;
        var button = _shellControls.FirstOrDefault(control => control.Id == "extra98-local-import");
        string label = _options.PickLocalKuidPackage98 is not null ? "Import local assets" : "Open asset inbox";
        NativePill((w - 244 * d) / 2, 164 * d, 244 * d, 48 * d, d, button is not null && UiDown(button) ? 2 : 1);
        float width = _ui!.AndroidTextWidth(label, d);
        _ui.AndroidText((w - width) / 2, 177 * d, label, Vector4.One, d);
        if (_options.PickLocalKuidPackage98 is null)
        {
            string hint = "Place .tlkuid packages in this folder, then open a route or session.";
            _ui.AndroidText((w - _ui.AndroidTextWidth(hint, d)) / 2, 223 * d, hint, Vector4.One, d);
        }
    }
    private static readonly string[] BrowserHelpLabels98=["How to play","Visit Auran website","Get help on..."];
    private void DrawBrowserHelp93(float w)
    {
        int count=BrowserPage?BrowserHelpLabels98.Length:2;
        float d=DriverToolbarScale;NativeMenu(w-242*d,48*d,238*d,42*count*d,d);
        for(int i=0;i<count;i++)
            _ui!.Text(w-234*d,(60+42*i)*d,BrowserHelpLabels98[i],Vector4.One,d);
    }
    private void OpenAuranWebsite93()=>OpenBrowserWebsite93("https://www.auran.com/","The Auran website could not be opened.");

    private void OpenBrowserWebsite93(string url,string failureMessage)
    {
        try
        {
#if TRAINZLAB_ANDROID
            // Process.Start/UseShellExecute is not an Android URL dispatcher.
            // Use the platform's normal external browser and preserve our task.
            using var intent=new global::Android.Content.Intent(global::Android.Content.Intent.ActionView,
                global::Android.Net.Uri.Parse(url));
            intent.AddFlags(global::Android.Content.ActivityFlags.NewTask);
            global::Android.App.Application.Context.StartActivity(intent);
#else
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url){UseShellExecute=true});
#endif
        }
#if TRAINZLAB_ANDROID
        catch(global::Android.Content.ActivityNotFoundException){_shellMessage=failureMessage;}
        catch(global::Java.Lang.SecurityException){_shellMessage=failureMessage;}
#endif
        catch(Exception error)when(error is System.ComponentModel.Win32Exception or InvalidOperationException or PlatformNotSupportedException)
        {_shellMessage=failureMessage;}
    }
    private const string InlineSaveRowPrefix93="session-save93-";
    private bool _surveyorCreateSession93;
    private ShellSession? _deleteUserSession93;
    /// <summary>Removes one of the player's own Surveyor-published sessions from the
    /// list by moving its folder to user-content93/deleted-user-sessions (recoverable;
    /// original installed content is never touched).</summary>
    private bool RetireUserSessionRow93(ShellSession row)
    {
#if TRAINZLAB_SURVEYOR_90S1
        if (ClassicLocalSession98.IsLocal(row)) return RetireClassicLocalSession98(row);
#endif
        try
        {
            if(!UserSessionSourceCoordinator93.IsUser(row))throw new InvalidOperationException("Only your own sessions can be deleted.");
            string id=row.Id["user-session:".Length..];
            if(!Guid.TryParseExact(id,"N",out var parsed)||parsed.ToString("N")!=id)throw new InvalidDataException("User session ID is not canonical.");
            string root=PlayerDataLayout98.UserSessions(_options.StateDir);
            string source=Path.Combine(root,"user-sessions",id),bin=Path.Combine(root,"deleted-user-sessions");
            if(!File.Exists(Path.Combine(root,"registry93.json"))||!Directory.Exists(source))throw new DirectoryNotFoundException("The session's published folder is missing.");
            if((File.GetAttributes(source)&FileAttributes.ReparsePoint)!=0)throw new IOException("User session folder is a link.");
            Directory.CreateDirectory(bin);
            Directory.Move(source,Path.Combine(bin,id+"-"+DateTime.UtcNow.ToString("yyyyMMddHHmmss",System.Globalization.CultureInfo.InvariantCulture)));
            // The running discovery may already have read this publication.
            if (row.RouteId == NativeRouteContent111.NewRoute97f1 && _userRoutesTask97f1 is not null)
                _userRouteDiscoveryInvalidated97f1 = true;
            _shellSessions.RemoveAll(s=>s.Id==row.Id);
            if(_browserSession?.Id==row.Id)_browserSession=_shellSessions.FirstOrDefault();
            _userRouteVersions97f1=_userRouteVersions97f1.Where(version=>version.Row.UserId!=id).ToArray();
            _userRoutesStale97f1=true;
            if(_shellRoute is { } route)
            {
                route.SessionCount=_shellSessions.Count;
                if(!IsUserRoute97f1(route))RefreshUserSessionRows93(route.Id);
            }
            _shellMessage="Session deleted (kept in deleted-user-sessions).";
            return true;
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException)
        {_shellMessage="Session not deleted: "+error.Message;return false;}
    }
#if TRAINZLAB_SURVEYOR_90S1
    /// <summary>Create Session: opens the Surveyor on the selected session as a new
    /// "New Session"; Save publishes it as the player's own session (originals stay
    /// protected). A blank-from-route session is not available yet.</summary>
    private static bool CanEditInlineSavedSession98(BrowserSave save)
        =>save.Error is null&&(!string.IsNullOrEmpty(save.UserId)||!string.IsNullOrEmpty(save.SessionKuid));
    private void EditInlineSavedSession98(BrowserSave save)
    {
        try
        {
            if(!CanEditInlineSavedSession98(save))
                throw new InvalidDataException(save.Error??"The saved session has no editable source profile.");
            var snapshot=ReadSelectedBrowserSnapshot98(save,out string error)??throw new InvalidDataException(error);
            if(snapshot.UserSession93 is { } user)
            {
                var published=UserSessionSourceCoordinator93.ReadForSavedIdentity(
                    UserSessionSourceCoordinator93.StateRoot(_options.StateDir),_options.AssetsDir,user);
                UserSessionSaveIdentity93.RequireMatches(user,published.ContentIdentity);
                EditPublishedSurveyorSession98(published.Session);
                return;
            }
            var session=_shellMenu!.ForSavedSession(save.Map,save.SessionKuid,snapshot.Identity)
                ??throw new InvalidDataException("The saved session's source profile is unavailable.");
            BeginSurveyorSource98(false,ResolveSurveyorBrowserSession98(session));
        }
        catch(Exception failure)when(failure is UnauthorizedAccessException||SurveyorInputFailure90(failure))
        {_shellMessage="Editor entry refused: "+failure.Message;}
    }
    private bool HasPackagedFreshSession98(string map) => File.Exists(Path.Combine(_options.AssetsDir,
        "maps", map, NativeRouteContent111.FreshSessionDescriptor98));

    private ShellSession? PackagedFreshSession98(string map)
    {
        if (!HasPackagedFreshSession98(map)) return null;
        string descriptor = SurveyorMember90(_options.AssetsDir, "maps/" + map + "/" + NativeRouteContent111.FreshSessionDescriptor98);
        if (new FileInfo(descriptor).Length > 8 * 1024 * 1024)
            throw new InvalidDataException("Fresh Session descriptor exceeds its bounded extent.");
        using var document = JsonDocument.Parse(File.ReadAllBytes(descriptor));
        var root = document.RootElement;
        if (root.GetProperty("schema").GetString() != "trainslabz-surveyor-content/1" ||
            root.GetProperty("mapId").GetString() != map)
            throw new InvalidDataException("Fresh Session descriptor belongs to another route.");
        var profile = root.GetProperty("profiles").EnumerateArray().Single();
        string runtime = NativeRouteContent111.FreshSessionId98(map);
        if (profile.GetProperty("runtimeSessionId").GetString() != runtime)
            throw new InvalidDataException("Fresh Session descriptor has a foreign runtime identity.");
        return new ShellSession
        {
            Id=runtime, RouteId=map, AuthoredProfileId=runtime,
            SourceIdentity=profile.GetProperty("sourceIdentity").GetString() ?? throw new InvalidDataException("Missing fresh native profile identity."),
            Name="New Session", Kind="authored", State="playable"
        };
    }

    private void BeginSurveyorCreateSession93()
    {
        try
        {
            if (_shellRoute is { } route && PackagedFreshSession98(route.Id) is { } source)
            {
                _surveyorCreateSession93 = false;
                BeginSurveyorSource98(false, source);
                return;
            }
            if (_shellRoute is { } classicRoute && BeginClassicLocalSession98(classicRoute.Id)) return;
        }
        catch (Exception error) when (SurveyorInputFailure90(error))
        {
            _shellMessage = "Fresh Session source refused: " + error.Message;
            return;
        }
        _surveyorCreateSession93=true;BeginSurveyor90(false);
        if(_surveyorPending90 is null)_surveyorCreateSession93=false;
    }
    private void ApplySurveyorCreateSession93()
    {
        if(!_surveyorCreateSession93||_surveyorEditor90 is not{}editor)return;
        _surveyorCreateSession93=false;
        try
        {
            editor.Authoring93.SetProperties(global::TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorScope93.Session,new("New Session",""));
            editor.ForgetCreateSessionNaming98(); // Build 98: the original opens a new session with Undo disabled
            _shellMessage="New session started from the selected session; Save publishes it as your own session.";
        }
        catch(Exception error)when(error is InvalidOperationException or InvalidDataException or ArgumentException)
        {_shellMessage="New session name not applied: "+error.Message;}
    }
#endif
    private bool _initialInlineRosterPending98;
    private IReadOnlyList<BrowserSave> InlineRouteSaves93=>_browserTutorials121||_shellState!=ShellStateKind.Sessions||
        _initialInlineRosterPending98 ? Array.Empty<BrowserSave>() : _routeSaves93;
    private BrowserSave? SelectedInlineSave93=>_browserSave is{} save&&!_browserRouteSaves93&&
        InlineRouteSaves93.Contains(save)?save:null;
    /// <summary>Reads the same physical saves as the global Saved browser and
    /// keeps this route's states for the inline session rows.</summary>
    private List<BrowserSave> BrowserSavesForRoute98(ShellRoute? route)
        =>FilterBrowserSavesForRoute98(route,_browserSaves);
    private List<BrowserSave> FilterBrowserSavesForRoute98(ShellRoute? route,IReadOnlyList<BrowserSave> saves)
    {
        if(route is null)return [];
        if(route.UserRouteName97f1 is not { } name)
            return saves.Where(s=>s.Map==route.Id).ToList();
        var publications=RouteVersions97f1(name).Select(version=>version.Row.UserId).ToHashSet(StringComparer.Ordinal);
        return saves.Where(s=>s.Map==NativeRouteContent111.NewRoute97f1 &&
            s.UserId is { } id && publications.Contains(id)).ToList();
    }
    private void RefreshInlineRouteSaves93()
    {
        _browserRouteSaves93=false;_browserPopup=false;_browserListGesture78=null;
        _initialInlineRosterPending98=_userRowsTask93 is not null && _shellRoute is { } route &&
            route.Id==_userRowsRoute93;
        _routeSaves93=FilterBrowserSavesForRoute98(_shellRoute,ReadBrowserSaveIndex98());_browserSave=null;
    }
    private string InlineSaveDescription93(BrowserSave save)
    {
        string route=_shellRoute?.Name??_shellMenu?.Routes.FirstOrDefault(r=>r.Id==save.Map)?.Name??save.Map;
        string text="Saved session: "+save.Name+"\nRoute: "+route+"\nSaved: "+BrowserSessionsText.FormatSavedTime(save.Date)+
            "\nPlayed: "+BrowserSessionsText.FormatPlayed(save.Played);
        return save.Error is null?text:text+"\n"+save.Error;
    }
    private void OpenRouteSaves93()
    {
        var route=_shellRoute;bool tutorials=_browserTutorials121;
        // Reuse the exact global inventory and its original file paths. No
        // duplicate saves and no inferred/session-name based route association.
        OpenBrowserSaves();_browserSaved=false;_browserTutorials121=tutorials;_shellRoute=route;
        _routeSaves93=BrowserSavesForRoute98(route);
        _browserRouteSaves93=true;_routeSavePage93=0;_browserSave=_routeSaves93.FirstOrDefault();
    }
    private void ResumeRouteSave93()
    {
        if(_browserSave is not {} save)return;
        var snapshot=ReadSelectedBrowserSnapshot98(save,out string error);
        if(snapshot is null){_shellMessage=error;return;}
        if(TryBeginRouteOnlySavedResume98(save,snapshot) || TryBeginUserSavedResume93(save.Path,snapshot.UserSession93,save))return;
        var session=_shellMenu!.ForSavedSession(save.Map,snapshot.Identity?.SessionKuid,snapshot.Identity);
        if(session is null){_shellMessage="The saved session content is unavailable.";return;}
        var origin = CaptureBrowserRestorePage98(save);
        _browserPendingRestore=save.Path;_browserRouteSaves93=false;
        BeginShellLoad98(session, null, origin);
    }
    private void LayoutRouteSaves93(float w,float h)
    {
        float d=MathF.Min(w/1600,h/763),left=390*d,top=145*d,width=w-left-50*d,row=48*d;
        // A deletion in either browser is reflected from the same file on the
        // next layout. Never remove another save with the same display title.
        CompactBrowserSaves98(_routeSaves93);
        int count=Math.Max(1,(int)((h-top-170*d)/row));
        _routeSavePage93=Math.Clamp(_routeSavePage93,0,Math.Max(0,_routeSaves93.Count-count));
        for(int i=0;i<count&&i+_routeSavePage93<_routeSaves93.Count;i++)
        {
            var save=_routeSaves93[i+_routeSavePage93];
            DriverButton("route-save93-"+(i+_routeSavePage93),save.Name,left,top+i*row,width,row,()=>_browserSave=save);
        }
        BrowserButton("snapshot93-back","Sessions","browser_exit.png",30*d,h-105*d,270*d,70*d,()=>{_browserRouteSaves93=false;_browserSave=null;});
        BrowserButton("snapshot93-resume","Resume Session","browser_play.png",w-310*d,h-105*d,280*d,70*d,ResumeRouteSave93,_browserSave is {Error:null});
        BrowserButton("snapshot93-delete","Delete Session","browser_delete.png",30*d,h*.60f,280*d,70*d,RequestBrowserSaveDelete98,_browserSave is not null);
        DriverButton("route-save93-up","Up",w-90*d,top-40*d,40*d,32*d,()=>_routeSavePage93=Math.Max(0,_routeSavePage93-1));
        DriverButton("route-save93-down","Down",w-90*d,h-155*d,40*d,32*d,()=>_routeSavePage93=Math.Min(Math.Max(0,_routeSaves93.Count-count),_routeSavePage93+1));
    }
    private void DrawRouteSaves93(float w,float h)
    {
        float d=MathF.Min(w/1600,h/763),left=390*d,top=145*d,width=w-left-50*d,row=48*d;
        DrawBrowserSourceTitle78((_shellRoute?.Name??"")+" — SAVED SESSIONS",w,h,true);
        int count=Math.Max(1,(int)((h-top-170*d)/row));
        NativeWell(left,top,width,count*row,d);
        _ui!.BeginClip(left,top,width,count*row);
        for(int i=0;i<count&&i+_routeSavePage93<_routeSaves93.Count;i++)
        {
            var save=_routeSaves93[i+_routeSavePage93];float y=top+i*row;
            if(ReferenceEquals(save,_browserSave))_ui.Rect(left,y,width,row,new(.33f,.53f,.62f,1));
            _ui.AndroidText(left+10*d,y+3*d,save.Name,Vector4.One,d);
            // File modification date is real file metadata, not a fabricated
            // session start/elapsed timestamp. Explicitly label its meaning.
            _ui.AndroidText(left+10*d,y+25*d,"Saved file: "+save.Date.ToString("g"),Vector4.One,.72f*d);
        }
        if(_routeSaves93.Count==0)_ui.AndroidText(left+12*d,top+12*d,"No saved sessions for this route.",Vector4.One,d);
        _ui.EndClip();
        DriverImage("hud_native_arrowup_off.png",w-90*d,top-40*d,32*d,32*d);
        DriverImage("hud_native_arrowdown_off.png",w-90*d,h-155*d,32*d,32*d);
    }
}
