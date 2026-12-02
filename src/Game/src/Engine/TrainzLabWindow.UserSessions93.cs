using System.Globalization;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed class UserLoadTicket93
    {
        internal required ShellLoad Load;
        internal required ShellSession Requested;
        internal required string State,Assets,StockProgress;
        internal required ShellStateKind PreviousState;
        internal ShellSession? PreviousSession;
        internal Scene? PreviousScene;
        internal string? RestorePath;
        internal UserSessionSaveIdentity93? PublishedIdentity;
        internal UserNativeEnvelopeResult93? F2Review;
        internal readonly UserSessionLoadBarrier93 Barrier=new();
        internal UserSessionLoadPlan93? Plan;
    }
    private UserLoadTicket93? _userLoadTicket93;
    private UserSessionLoadPlan93? _activeUserSession93;
    private ShellLoad? _activeUserLoadOwner93;
    private bool _userEnvironmentApplied93;
    private SessionNavigationDocument93? _userObjectiveDefinitions93;
    private Task<(IReadOnlyList<UserSessionPublishedRow93> Published, IReadOnlyList<ShellSession> Local)>? _userRowsTask93;
    private string? _userRowsRoute93;
    private Task<UserSessionPublishedRow93>? _userResumeRowTask93;
    private string? _userResumePath93;
    private (ShellStateKind State,bool Saved,bool RouteSaved,Scene? Scene,BrowserSave? Selected)? _userResumeOrigin93;
    private sealed record SurveyorPublicationJob98(string Envelope,Scene Scene,string State,string Assets,string ManifestSha256);
    private readonly Queue<SurveyorPublicationJob98> _userPublishQueue93=new();
    private SurveyorPublicationJob98? _userPublishJob93;
    private Task<(UserNativeEnvelopeResult93 Native,SurveyorAuthoringDocument93 Authoring,UserSessionBase93 Base)>? _userPublishReview93;
    private sealed record ReviewedPublication98(UserSessionPublishedRow93 Row,UserNativeEnvelopeResult93? F2Review);
    private Task<ReviewedPublication98>? _userPublishTask93;
    private string DriverSourceAssetsRoot93=>_activeUserSession93?.SourceAssetsRoot??_options.AssetsDir;

    // Sole editor owner calls only AFTER successful manual SaveNewDirectory.
    private void OnManualSurveyorEnvelopeSaved93(string actualDestination,string manifestSha256)
    {
        if(_scene is null)throw new InvalidOperationException("Saved envelope retained; no actual source scene remains for canonical target publication.");
        _userPublishQueue93.Enqueue(new(actualDestination,_scene,UserSessionSourceCoordinator93.StateRoot(_options.StateDir),_options.AssetsDir,manifestSha256));
        _shellMessage="Editor bundle saved; checking Driver publication.";
    }
    private void RefreshUserSessionRows93(string routeId)
    {
        string state=UserSessionSourceCoordinator93.StateRoot(_options.StateDir),assets=_options.AssetsDir;
#if TRAINZLAB_SURVEYOR_90S1
        var classic = ClassicSessionSourceForBrowser98(routeId);
#endif
        _userRowsRoute93=routeId;
        _userRowsTask93=Task.Run(() =>
        {
            IReadOnlyList<ShellSession> local = [];
#if TRAINZLAB_SURVEYOR_90S1
            if (classic is not null) local = ClassicLocalSession98.Discover(state, classic);
#endif
            return (UserSessionSourceCoordinator93.Discover(state,assets,routeId), local);
        });
    }
    // Saved-browser owner passes its already decoded optional member. No stock
    // selection/launch occurs while the user GUID row is being resolved.
    private bool TryBeginUserSavedResume93(string path,UserSessionSaveIdentity93? identity,BrowserSave? selected=null)
    {
        if(identity is null)return false;
        if(_shellLoad is not null||_userResumeRowTask93 is not null)
        {
            _shellMessage="A session load is already pending.";
            return true;
        }
        string state=UserSessionSourceCoordinator93.StateRoot(_options.StateDir),assets=_options.AssetsDir;
        _userResumePath93=path;_userResumeOrigin93=(_shellState,_browserSaved,_browserRouteSaves93,_scene,selected);
        _userResumeRowTask93=Task.Run(()=>UserSessionSourceCoordinator93.ReadForSavedIdentity(state,assets,identity));return true;
    }
    private UserLoadTicket93? BeginUserLoadTicket93(ShellLoad load,ShellSession session,UserSessionSaveIdentity93? publishedIdentity,
        UserNativeEnvelopeResult93? f2Review)
    {
        if(!UserSessionSourceCoordinator93.IsUser(session))return null;
        RequireUserSessionBackend93(session);
        if(_userLoadTicket93 is not null)throw new InvalidOperationException("User load ticket already owns the boundary.");
        return _userLoadTicket93=new(){Load=load,Requested=session,State=UserSessionSourceCoordinator93.StateRoot(_options.StateDir),Assets=_options.AssetsDir,
            StockProgress=GameplayAchievementStorePath83,PreviousState=_shellState,PreviousSession=_shellSession,PreviousScene=_scene,RestorePath=_browserPendingRestore,
            PublishedIdentity=publishedIdentity,F2Review=f2Review};
    }
    private void RequireUserSessionBackend93(ShellSession session)
    {
        if(UserSessionSourceCoordinator93.IsUser(session)&&(!_options.Vm||!CompiledGameplayBackend83.Requested))
            throw new InvalidOperationException("User sessions require the actual C# source host; no empty-signal or legacy-host fallback is allowed.");
    }
    // Called INSIDE the existing ShellLoad.Task, before AssetLoader.Load/Scene.
    private UserSessionLoadPlan93? PrepareUserLoadOnWorker93(UserLoadTicket93? ticket,CancellationToken cancel)
    {
        if(ticket is null)return null;
        UserSessionLoadPlan93 plan;
        var f2Review=ticket.F2Review;
        ticket.F2Review=null;
        using (new LoadTiming("user session preflight"))
            plan = UserSessionSourceCoordinator93.PrepareLoadFromPublication98(ticket.State, ticket.Assets, ticket.Requested,
                ticket.RestorePath, cancel, ticket.PublishedIdentity, f2Review);
        ticket.Plan=plan;ticket.Barrier.PublishPreflight(plan);ticket.Barrier.WaitForCommit(cancel);cancel.ThrowIfCancellationRequested();return plan;
    }
    private void FinishUserSceneOnWorker93(UserLoadTicket93? ticket,Scene actualScene,CancellationToken cancel)
    {
        if(ticket is null)return;
        ticket.Plan!.RequireSceneConversionBound(actualScene);
        ticket.Plan.FinishAfterActualScene(actualScene.Assets,actualScene.ViewerSim,ticket.StockProgress,cancel);
    }

    // Invoke before UpdateShellLoad's !Task.IsCompleted return. Only verified
    // file identities/native pins cross this boundary; no global builders ran yet.
    private void PumpUserLoadBoundary93()
    {
        if(_userLoadTicket93 is not{}ticket||!ReferenceEquals(_shellLoad,ticket.Load)||ticket.Barrier.Committed||!ticket.Barrier.Ready.IsCompletedSuccessfully)return;
        if(ticket.Load.Cancel.IsCancellationRequested){ticket.Barrier.Cancel();return;}
        var plan=ticket.Barrier.Ready.Result;
        try
        {
            if(_scene is not null)ShellUnloadWorld();
            // The old scene could be recovered only before disposing it. Drop
            // the ticket's final reference before the large user build starts.
            ticket.PreviousScene=null;
            if (OperatingSystem.IsWindows() && ticket.PreviousState == ShellStateKind.Surveyor &&
                plan.Row.Session.RouteId == NativeRouteContent111.Rosworth)
                GpuUploadQueue.CollectCompletedBuildPhase();
            _clock=0;_shellSimClock=0;_shellRuleTimer=0;_simulationCadence.Reset();
            _shellSession=plan.Row.Session;ticket.Load.Session=plan.Row.Session;
            _shellMessage="";_messageWindowVisible=false;_playerMessages.Clear();ResetDriverMessageIndicator();
            if (RoutePreparation926.Workers > 1)
                ticket.Load.PrepareAudioOnWorker98(_options.AssetsDir);
            ticket.Barrier.CommitOnOwnerThread();
        }
        catch(Exception error){ticket.Load.Error=error.Message;ticket.Load.Cancel.Cancel();ticket.Barrier.Cancel();}
    }
    // Called on the owner thread when the actual existing Scene task succeeds,
    // before GL drain/startup phase0. The worker already captured real targets.
    private void AdoptPreparedUserScene93(ShellLoad load,Scene actualScene)
    {
        if(_userLoadTicket93 is not{}ticket)
        {
            if(UserSessionSourceCoordinator93.IsUser(load.Session)&&(!ReferenceEquals(_activeUserLoadOwner93,load)||_activeUserSession93?.Opened is null))
                throw new InvalidOperationException("User scene lost its unique loading ticket/adopted plan.");
            return;
        }
        if(!ReferenceEquals(ticket.Load,load))throw new InvalidOperationException("Another load owns the user admission ticket.");
        try
        {
            var plan=ticket.Plan??throw new InvalidOperationException("Missing user load plan.");
            if(!ticket.Barrier.Committed||plan.Opened is null||plan.Launch is null||actualScene.Assets.AuthoredSession?.Id!=plan.Row.Base.RuntimeSessionId)
                throw new InvalidDataException("User scene has not completed actual base/source/target admission.");
            var definitions=plan.Opened.Prepared.Navigation();
            _activeUserSession93=plan;_activeUserLoadOwner93=load;_userEnvironmentApplied93=false;_userObjectiveDefinitions93=definitions;_shellSession=plan.Row.Session;_userLoadTicket93=null;
            // The worker has finished with its decode and admission scratch.
            // Reclaim it before the same-process Rosworth handoff starts GPU uploads.
            if (OperatingSystem.IsWindows() && ticket.PreviousState == ShellStateKind.Surveyor &&
                plan.Row.Session.RouteId == NativeRouteContent111.Rosworth)
                GpuUploadQueue.CollectCompletedBuildPhase();
        }
        catch { AbandonUserLoad93(load);throw; }
    }
    private void ClearOwnedUserRestoreRequest93(string? path)
    {if(path is not null&&string.Equals(_browserPendingRestore,path,StringComparison.Ordinal))_browserPendingRestore=null;}
    // Root calls in its main startup catch BEFORE clearing _shellLoad. Does not
    // dispose scenes or erase an editor refusal; it only retires this load's data.
    private void AbandonUserLoad93(ShellLoad load)
    {
        if(_userLoadTicket93 is{}ticket&&ReferenceEquals(ticket.Load,load))
        {_userLoadTicket93=null;ticket.Barrier.Cancel();ClearOwnedUserRestoreRequest93(ticket.RestorePath);}
        if(ReferenceEquals(_activeUserLoadOwner93,load))ClearOwnedUserRestoreRequest93(_activeUserSession93?.RestorePath);
    }
    // Error/cancel BEFORE commit must not drain the old world or reset its clock.
    private bool ReturnFromUncommittedUserLoad93(string reason,ShellLoad? failedLoad=null)
    {
        var ticket=_userLoadTicket93;failedLoad??=ticket?.Load??_activeUserLoadOwner93;
        if(failedLoad is not null)AbandonUserLoad93(failedLoad);
        if(ticket is null||!ReferenceEquals(ticket.Load,failedLoad)||ticket.Barrier.Committed||_scene is null||!ReferenceEquals(_scene,ticket.PreviousScene))return false;
        string refusal=ticket.Load.Error??reason;
        _shellSession=ticket.PreviousSession;_shellMessage=refusal;
        SetShellState(ticket.PreviousState==ShellStateKind.Surveyor?ShellStateKind.Surveyor:ShellStateKind.Paused,refusal);return true;
    }
    private bool RequireCurrentUserPlan93(UserSessionSaveIdentity93? saved=null)
        =>UserSessionCoordinatorGuards93.RequirePlan(_shellSession?.Id,_shellLoad?.Session?.Id,_activeUserSession93?.Row.Session.Id,
            saved?.RuntimeSessionId,_gslHost?.UserAchievementNamespace93,
            saved is not null||_shellSession?.Kind=="user-overlay93"||_shellLoad?.Session?.Kind=="user-overlay93");
    private GslHost? StartCoordinatedUserHost93(string mapDir,string bridge,float frameRate,string logPath,SourceDriverUiContext83? ui)
    {
        if(!RequireCurrentUserPlan93())return null;
        var plan=_activeUserSession93!;
        if(_sim is null||plan.Launch is null)throw new InvalidOperationException("User phase3 lacks its actual ViewerSim/launch context.");
        plan.RequireNativeSceneConsumed();
        return GslHost.BeginUserSessionInProcess93(mapDir,bridge,frameRate,logPath,plan.Launch,_sim,ui);
    }
    // Insert after the ordinary profile registration/startup returns. This sets
    // actual initial user environment without advancing goals or simulation.
    // Saved state, rather than initial authoring defaults, owns restoration.
    private void ApplyUserOverlayAfterRegistration93()
    {
        if(_activeUserSession93 is not{}plan||_userEnvironmentApplied93||plan.RestorePath is not null)return;
        if(_sim is null||_gslHost?.CurrentSession?.Id!=plan.Row.Session.Id)throw new InvalidOperationException("User overlay has no correctly registered runtime.");
        _shellSession=plan.Row.Session;
        _sim.WorldSettings.AuthoredWorldOrigin98 = plan.AuthoredWorldOrigin98;
        UserSessionSourceCoordinator93.ApplyEnvironment(plan.Row.Authoring,_environment,_sim.WorldSettings,plan.Row.Session.Id);
        SetEnvironmentTimeOfDay(_environment.TimeOfDayHours,_environment.Source);_userEnvironmentApplied93=true;
    }
    private UserSessionSaveIdentity93? CaptureUserSaveIdentity93()
    {
        if(!RequireCurrentUserPlan93())return null;
        var plan=_activeUserSession93!;
        if(plan.Opened is null||_sim?.NativeWorld is null||_gslHost?.CurrentSession?.Id!=plan.Opened.Prepared.RuntimeSessionId)
            throw new InvalidOperationException("Cannot save an unbound user session identity.");
        return plan.Opened.SaveIdentity;
    }
    private string? UserQuickSavePath93()=>RequireCurrentUserPlan93()
        ?Path.Combine(PlayerDataLayout98.Saves(_options.StateDir),_activeUserSession93!.Row.Base.RuntimeRouteId,"user-sessions",_activeUserSession93.Row.UserId,"quick.json"):null;
    // Warm user Load is routed through the same background/cold admission path.
    // The one already-prevalidated cold call proceeds into the ordinary restore.
    private bool RouteUserHotRestoreThroughLoading93(string path)
    {
        if(_activeUserSession93 is not{}plan)return false;
        if(plan.RestorePath is not null&&plan.RestoreLaunch is not null&&Path.GetFullPath(path)==Path.GetFullPath(plan.RestorePath))
        {
            try{plan.RestoreLaunch.RequireFreshLease93();return false;}
            catch(InvalidOperationException){/* consumed lease: a fresh cold load is required */}
        }
        var identity=UserSessionSourceCoordinator93.ReadSaveIdentity(path);
        UserSessionSaveIdentity93.RequireMatches(identity,plan.Opened?.SaveIdentity);
        return TryBeginUserSavedResume93(path,identity);
    }
    // FIRST operation in the LoadShellSession try block, before ReclaimColdSource,
    // source/VM synchronization, Poll, command application or candidate creation.
    private OpenedUserSession93? RequireUserSnapshotBeforeRestore93(UserSessionSaveIdentity93? saved,string path)
    {
        var plan=_activeUserSession93;
        UserSessionSaveIdentity93.RequireMatches(saved,plan?.Opened?.SaveIdentity);
        if(plan is null)return null;
        if(plan.RestorePath is null||plan.RestoreLaunch is null||Path.GetFullPath(path)!=Path.GetFullPath(plan.RestorePath)||
            UserSessionSourceCoordinator93.HashFile(path,256*1024*1024)!=plan.RestoreSha256)
            throw new InvalidOperationException("User restore must use the prevalidated cold Loading route; reopen this save through Saved Sessions before restoring.");
        plan.RestoreLaunch.RequireFreshLease93();
        return plan.Opened;
    }
    private void BindUserRestoredWorld93(UserSessionSaveIdentity93? saved,TrainSim restored)
    {
        if(!RequireCurrentUserPlan93(saved)){_gslHost?.BindNativeWorld(restored);return;}
        var plan=_activeUserSession93!;
        if(saved is null||plan.Opened is null||plan.RestoreLaunch is null||_gslHost is null)throw new InvalidOperationException("Missing verified user restore context.");
        restored.WorldSettings.AuthoredWorldOrigin98 = plan.AuthoredWorldOrigin98;
        UserSessionSourceCoordinator93.ApplyEnvironmentAppearance10(plan.Row.Authoring, restored.WorldSettings);
        _gslHost.BeginRestoredUserWorld93(plan.Opened,saved,plan.RestoreLaunch,restored);
    }
    private void RefreshUserObjectiveSnapshot93()
    {
        var members=ActiveUiMembers();
        string? origin=UserSessionCoordinatorGuards93.SelectedOrigin(_sim is not null&&ReferenceEquals(_activeSelectionSim,_sim),members,_activeSelectedVehicleKey);
        if(_activeUserSession93?.Opened is not null)PublishObjectiveNavigation93(_userObjectiveDefinitions93,origin);
        else PublishStockObjectiveNavigation93(origin);
        PublishAuthoredNavigation98(origin);
    }
    private void DrawUserSessionObjectives93(float width,float height)
    {
        if(_camera is null||DriverMapVisible||width<=1||height<=1)return;
        Matrix4 viewProjection=_camera.ViewMatrix*_camera.ProjectionMatrix(width/MathF.Max(1,height));
        Vector2? Project(Vector3 point)=>JunctionOverlay.TryProject(viewProjection,point,(int)width,(int)height,out Vector2 screen,out float depth)&&depth>0
            &&screen.X>=0&&screen.X<=width&&screen.Y>=0&&screen.Y<=height?screen:null;
        DrawPublishedObjectiveNavigation93(Project);
        DrawAuthoredNavigation98(Project);
    }
    private void RetireActiveUserSession93()
    {_activeUserSession93=null;_activeUserLoadOwner93=null;_userEnvironmentApplied93=false;_userObjectiveDefinitions93=null;PublishObjectiveNavigation93(null,null);PublishAuthoredNavigation98(null);}

    private bool UserResumeOriginCurrent98()
        => _userResumeOrigin93 is { } origin && origin.State==_shellState && origin.Saved==_browserSaved &&
            origin.RouteSaved==_browserRouteSaves93 && ReferenceEquals(origin.Scene,_scene) &&
            !_shellSettingsOpen && !_driverSettingsOpen && !_browserDeleteConfirm &&
            !DriverConfirmOpen && !_driverSaveNameOpen && !_sourceHelpOpen78 &&
            !_browserPopup && !_driverHelpOpen && !AchievementsOwnsInput98 &&
            (origin.Selected is null || ReferenceEquals(origin.Selected,_browserSave));

    private void PublishRefreshedSessionRows98(List<ShellSession> rows)
    {
        string? selected=_browserSession?.Id;
        _shellSessions=rows;
        _browserSession=rows.FirstOrDefault(row=>row.Id==selected)??rows.FirstOrDefault();
        // The shared action controls keep their IDs even when the selected profile changes.
        if (_browserSession?.Id != selected)
        {
            _uiPressedControl = _uiPressActivatedControl = null;
            _browserListGesture78 = null;
            ResetUiArrowRepeat93();
        }
    }

    // Main-thread pump after existing world-publication fence. No worker writes UI.
    private void PumpUserSessionCoordinator93()
    {
        PumpUserRoutes97f1(); // build97-fix1
        if(_userRowsTask93 is{IsCompleted:true} rows)
        {
            _userRowsTask93=null;
            _initialInlineRosterPending98=false;
            try
            {
                var (values, local) = rows.GetAwaiter().GetResult();
                // Route selection starts this scan before the player opens Sessions.
                if (_shellState is ShellStateKind.Routes or ShellStateKind.Sessions &&
                    !_browserTutorials121 && _shellRoute is { } currentRoute && currentRoute.Id == _userRowsRoute93)
                {
                    var installed = _shellSessions.Where(s => !UserSessionSourceCoordinator93.IsUser(s)
#if TRAINZLAB_SURVEYOR_90S1
                        && !ClassicLocalSession98.IsLocal(s)
#endif
                    ).ToList();
                    foreach (var publication in values)
                    {
                        // F2 and Save publish settings/edits over the selected source.
                        // A publication using the original profile and title still
                        // represents that stock session in the browser.
                        if (installed.Any(source =>
                            source.BrowserOrigin98 == BrowserAssetOrigin98.BuiltInOrPayware &&
                            (source.AuthoredProfileId == publication.Base.RuntimeSessionId &&
                             BrowserAssetOrigins98.SameIdentity(source.SourceIdentity, publication.Base.NativeProfileKuid) &&
                             string.Equals(BrowserSessionName(source), BrowserSessionName(publication.Session), StringComparison.Ordinal) ||
                             // The packaged Rosworth Free Drive opens the exact Default editor profile.
                             source.RouteQuickDrive115 && source.Id == RosworthFreeDrive922.SessionId &&
                             publication.Base.RuntimeSessionId == "970000-3" &&
                             BrowserAssetOrigins98.SameIdentity(publication.Base.NativeProfileKuid, "970000:3") &&
                             BrowserAssetOrigins98.SameIdentity(source.SourceIdentity, publication.Base.NativeRouteKuid) &&
                             publication.Session.Name == "Default")))
                            publication.Session.BrowserOrigin98 = BrowserAssetOrigin98.BuiltInOrPayware;
                    }
                    PublishRefreshedSessionRows98(installed.Concat(values.Select(publication => publication.Session)).Concat(local).ToList());
                    currentRoute.SessionCount=_shellSessions.Count;
                }
            }
            catch(Exception error){_shellMessage="User session listing refused; publications retained: "+error.Message;}
        }
        if(_userResumeRowTask93 is{IsCompleted:true} resume)
        {
            _userResumeRowTask93=null;
            bool armed=false;
            try
            {
                if(_shellLoad is not null||!UserResumeOriginCurrent98())
                {
                    _ = resume.Exception;
                }
                else
                {
                    var row=resume.GetAwaiter().GetResult();
                    if (_userResumePath93 is not { } path || !File.Exists(path))
                        throw new FileNotFoundException("The saved session file is no longer available.");
                    if (_userResumeOrigin93?.Selected is { IndexedLength98: >= 0 } selectedSave &&
                        BrowserSaveMetadataChanged98(new FileInfo(path), selectedSave))
                        throw new InvalidDataException("The saved session changed. Reopen its list to select it again.");
                    var route = _shellMenu!.Routes.Single(r=>r.Id==row.Session.RouteId);
                    var origin = _userResumeOrigin93?.Selected is { } selected ? CaptureBrowserRestorePage98(selected) : null;
                    _browserPendingRestore=path;armed=true;_browserSaved=false;_browserRouteSaves93=false;
                    _shellRoute=route;
                    BeginShellLoad98(row.Session, null, origin);
                }
            }
            catch(Exception error){if(armed&&_browserPendingRestore==_userResumePath93)_browserPendingRestore=null;_shellMessage="Saved user session refused: "+error.Message;}
            _userResumePath93=null;_userResumeOrigin93=null;
        }
        if(_userPublishReview93 is null&&_userPublishTask93 is null&&_userPublishQueue93.Count>0)
        {
            var job=_userPublishQueue93.Dequeue();_userPublishJob93=job;
            _userPublishReview93 = Task.Run(() =>
            {
                using var timing = new LoadTiming("Surveyor native envelope review");
                return UserSessionSourceCoordinator93.ReviewManualEnvelope(job.Assets,job.Envelope,job.State,job.ManifestSha256);
            });
        }
        if(_userPublishReview93 is{IsCompleted:true} review)
        {
            _userPublishReview93=null;var job=_userPublishJob93!;
            try
            {
                var ready=review.GetAwaiter().GetResult();
                Console.WriteLine("surveyor-driver: native envelope review complete.");
                if(!ReferenceEquals(_scene,job.Scene))throw new InvalidOperationException("Saved bundle retained; reopen it to publish against its actual source scene.");
                var actual=CanonicalSessionTargets93.Capture(job.Scene.Assets,job.Scene.ViewerSim,ready.Native);
                var keys=actual.Targets.Keys.ToHashSet(StringComparer.Ordinal);
                _userPublishTask93 = Task.Run(() =>
                {
                    using var timing = new LoadTiming("Surveyor native publication");
                    var opened = UserSessionSourceCoordinator93.PublishManualEnvelopePinned98(job.State,job.Envelope,ready.Native,ready.Base,keys,job.ManifestSha256);
                    return new ReviewedPublication98(UserSessionSourceCoordinator93.DescribePublication98(opened.SaveIdentity, ready.Authoring),
                        ready.Native.RosworthF2Manifest98 is null ? null : ready.Native);
                });
            }
            catch(Exception error)
            {
                _userPublishJob93=null;
                if(_svLatestManualSave98?.Envelope==job.Envelope)_svLatestManualSave98=null;
                if(job.Envelope==_svDriverEnvelope98)ClearSurveyorDriverRequest98();
                if(job.Envelope==_svExitEnvelope98)ClearSurveyorExitSave98();
                ReportSurveyorDriverError98("Editor envelope retained; Driver publication refused: ",error);
            }
        }
        if(_userPublishTask93 is{IsCompleted:true} published)
        {
            string? envelope=_userPublishJob93?.Envelope;
            _userPublishTask93=null;_userPublishJob93=null;
            try
            {
                var reviewed=published.GetAwaiter().GetResult();
                var result=reviewed.Row;
                if (_svLatestManualSave98 is { } latest && latest.Envelope==envelope)
                    _svLatestManualSave98=latest with
                    {
                        Published=result,
                        Review=reviewed.F2Review is { } native && _surveyorEditor90?.Revision==latest.EditorRevision
                            ? new ManualReviewOffer98(native,System.Diagnostics.Stopwatch.GetTimestamp()) : null
                    };
                if (_svDriverPending96 && envelope == _svDriverEnvelope98)
                {
                    _svPublished96 = result;
                    _svPublishedReview98 = reviewed.F2Review;
                }
                _userRoutesStale97f1 = true;
                _shellMessage = "User session published: " + result.Session.Id;
                Console.WriteLine("surveyor-driver: published verified user session.");
                if (_shellState == ShellStateKind.Sessions && _shellRoute?.Id == result.Session.RouteId)
                    RefreshUserSessionRows93(result.Session.RouteId);
                if(envelope is not null && envelope==_svExitEnvelope98)
                {
                    var exit=_svExitAfterSave98;
                    ClearSurveyorExitSave98();
                    exit?.Invoke();
                }
            }
            catch(Exception error)
            {
                if(_svLatestManualSave98?.Envelope==envelope)_svLatestManualSave98=null;
                if(envelope==_svDriverEnvelope98)ClearSurveyorDriverRequest98();
                if(envelope==_svExitEnvelope98)ClearSurveyorExitSave98();
                ReportSurveyorDriverError98("Editor envelope/stage retained; publication refused: ",error);
            }
        }
    }
}
