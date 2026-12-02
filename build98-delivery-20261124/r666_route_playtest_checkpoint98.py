"""Pin Driver saves to the exact saved editor route loaded by map-only F2."""

edit("SessionSnapshot.cs", '''public sealed class SessionSnapshotDoc
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public UserSessionSaveIdentity93? UserSession93 {get;set;}''', '''public sealed record RouteOnlyPlaytestSave98(string Folder, string ManifestSha256);

public sealed class SessionSnapshotDoc
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public RouteOnlyPlaytestSave98? RoutePlaytest98 {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public UserSessionSaveIdentity93? UserSession93 {get;set;}''')

edit("SceneAssets.EditedDomains93.cs", '''    public NativeRemainingScenePlan93? NativeRemainingPlan93 {get;private set;}
''', '''    public NativeRemainingScenePlan93? NativeRemainingPlan93 {get;private set;}
    internal RouteOnlyPlaytestSave98? RoutePlaytest98 {get;set;}
''')

edit("NorthbayRouteEditorResume98.cs", '''        string folder = Path.Combine(root, values[0]);
        UserSessionRegistry93.NoLinks(folder);
        return (folder, values[1]);
    }
''', '''        return (Resolve(stateDirectory, new(values[0], values[1])), values[1]);
    }

    internal static string Resolve(string? stateDirectory, RouteOnlyPlaytestSave98 identity)
    {
        if (!IsSaveName(identity.Folder) || !IsHash(identity.ManifestSha256))
            throw new InvalidDataException("The edited route checkpoint has an invalid envelope name or manifest.");
        string root = Path.Combine(PlayerDataLayout98.LocalRoutes(stateDirectory), "surveyor");
        string folder = Path.Combine(root, identity.Folder);
        UserSessionRegistry93.NoLinks(folder);
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("The edited route checkpoint is no longer installed.");
        return folder;
    }
''')

edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", '''        var original = ReadSurveyorContent90(source, true, out var originalBundle);''', '''        var identity = new RouteOnlyPlaytestSave98(Path.GetFileName(saved.Path), saved.ManifestSha256);
        var prepare = PrepareRouteOnlyLaunch98(source, identity);
        _surveyorDiscardAuthorized90 = true;
        BeginShellLoadWithReview98(source, null, null, null, prepare);
    }

    private Func<SceneAssets, SceneAssets> PrepareRouteOnlyLaunch98(ShellSession source, RouteOnlyPlaytestSave98 identity)
    {
        if (!SurveyorNorthbayRouteOnly98.Matches(source))
            throw new InvalidDataException("An edited route checkpoint requires its matching map-only descriptor.");
        string envelope = NorthbayRouteEditorResume98.Resolve(_options.StateDir, identity);
        var original = ReadSurveyorContent90(source, true, out var originalBundle);''')
edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", '''        var (document, currentPath) = SurveyorAuthoringStore93.OpenEnvelope98(saved.Path, saved.ManifestSha256);''',
    '''        var (document, currentPath) = SurveyorAuthoringStore93.OpenEnvelope98(envelope, identity.ManifestSha256);''')
edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", '''        _surveyorDiscardAuthorized90 = true;
        BeginShellLoadWithReview98(source, null, null, null, assets =>
        {
            RequireRouteOnlyBoardSource98(assets, native, baseline, current, document.SourceSha256);''', '''        return assets =>
        {
            RequireRouteOnlyBoardSource98(assets, native, baseline, current, document.SourceSha256);
            SceneAssets prepared;''')
edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", '''                return remaining.PrepareScene93(assets, assets, binding, sound);
            }
            return new NativeTopologySceneConsumer93(native).Prepare(assets);
        });
    }
''', '''                prepared = remaining.PrepareScene93(assets, assets, binding, sound);
            }
            else prepared = new NativeTopologySceneConsumer93(native).Prepare(assets);
            prepared.RoutePlaytest98 = identity;
            return prepared;
        };
    }

    private bool TryBeginRouteOnlySavedResume98(BrowserSave save, SessionSnapshotDoc snapshot)
    {
        if (snapshot.RoutePlaytest98 is not { } identity) return false;
        try
        {
            if (snapshot.UserSession93 is not null || save.Map != SurveyorNorthbayRouteOnly98.Map ||
                _shellMenu?.Routes.Any(route => route.Id == save.Map) != true)
                throw new InvalidDataException("The edited Driver save belongs to a different map or session source.");
            var source = SurveyorNorthbayRouteOnly98.Create();
            var prepare = PrepareRouteOnlyLaunch98(source, identity);
            var origin = CaptureBrowserRestorePage98(save);
            _browserPendingRestore = save.Path;
            _browserSaved = false;
            _browserRouteSaves93 = false;
            BeginShellLoadWithReview98(source, null, origin, null, prepare);
        }
        catch (Exception error) when (PreparedLocalVehicleStore98.DataError(error))
        {
            _browserPendingRestore = null;
            _shellMessage = "Edited route save refused: " + error.Message;
        }
        return true;
    }
''')

edit("TrainzLabWindow.Save.cs", '''    private string ShellSavePath => _browserSaveOverride ?? UserQuickSavePath93() ?? Path.Combine(PlayerDataLayout98.Saves(_options.StateDir), _scene!.Assets.MapId, "quick.json");''', '''    private string ShellSavePath => _browserSaveOverride ?? UserQuickSavePath93() ?? Path.Combine(PlayerDataLayout98.Saves(_options.StateDir), _scene!.Assets.MapId,
        _scene.Assets.RoutePlaytest98 is null ? "quick.json" : "route-playtest-quick.json");''')
edit("TrainzLabWindow.Save.cs", '''            var doc=new SessionSnapshotDoc {DynamicMembership=true,Identity=SnapshotIdentityBuilder.Capture(_scene.Assets),UserSession93=userIdentity93,SimClock=_clock,''', '''            var doc=new SessionSnapshotDoc {DynamicMembership=true,Identity=SnapshotIdentityBuilder.Capture(_scene.Assets),UserSession93=userIdentity93,
                RoutePlaytest98=_scene.Assets.RoutePlaytest98,SimClock=_clock,''')
edit("TrainzLabWindow.Save.cs", '''            RequireUserSnapshotBeforeRestore93(doc.UserSession93,ShellSavePath);
            var continuousAdmission93''', '''            RequireUserSnapshotBeforeRestore93(doc.UserSession93,ShellSavePath);
            if (doc.RoutePlaytest98 != _scene?.Assets.RoutePlaytest98)
                throw new InvalidDataException("Saved Driver state requires its exact edited route envelope.");
            var continuousAdmission93''')

edit("TrainzLabWindow.Browser93.cs", '''        if(TryBeginUserSavedResume93(save.Path,snapshot.UserSession93,save))return;''',
    '''        if(TryBeginRouteOnlySavedResume98(save,snapshot) || TryBeginUserSavedResume93(save.Path,snapshot.UserSession93,save))return;''')
edit("TrainzLabWindow.BrowserUi.cs", '''                if(TryBeginUserSavedResume93(save.Path,snapshot.UserSession93,save))return;''',
    '''                if(TryBeginRouteOnlySavedResume98(save,snapshot) || TryBeginUserSavedResume93(save.Path,snapshot.UserSession93,save))return;''')
