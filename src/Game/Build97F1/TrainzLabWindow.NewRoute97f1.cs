using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine;

/// <summary>build97-fix1 blank New Route. Every user-created route is published (user-overlay93) on the hidden generated
/// template map `new-route` (one flat 720 m Grid baseboard, no track/scenery/trains, the Free Drive rules). The Routes list
/// shows each one under its own name (the New Route dialog's name); its Sessions list shows its newest version of each
/// session. Create Route opens the Surveyor on a new blank route with the original New Route dialog; Edit Route reopens the
/// route's latest saved state; Delete Route retires every version (kept in deleted-user-sessions).</summary>
public sealed partial class TrainzLabWindow
{
    private sealed record BlankRoute97f1(string Name, string Session, string Region, string Scale, string Units);
    private sealed record UserRouteVersion97f1(UserSessionPublishedRow93 Row, string Envelope, string Stamp,
        BrowserAssetOrigin98 RouteOrigin);
    private sealed record UserRouteDiscovery98(IReadOnlyList<UserRouteVersion97f1> Rows, LocalRoutePackages98.Batch Imports);
    private Task<UserRouteDiscovery98>? _userRoutesTask97f1;
    private bool _userRouteDiscoveryInvalidated97f1;
    private IReadOnlyList<UserRouteVersion97f1> _userRouteVersions97f1 = [];
    private List<ShellRoute> _userRoutes97f1 = new();
    private bool _userRoutesStale97f1 = true;
    private ShellStateKind _userRoutesState97f1;
    private ShellRoute? _deleteUserRoute97f1;
    private BlankRoute97f1? _blankRoute97f1, _pendingBlankRoute97f1;
    private bool _blankRouteDialog97f1;
    private string? _userRouteNewSession97f1;

    private static bool IsUserRoute97f1(ShellRoute? route) => route?.UserRouteName97f1 is not null;
    /// <summary>Installed routes (the hidden template excluded) followed by the player's own routes.</summary>
    private List<ShellRoute> BrowserRoutes97f1
    {
        get
        {
            var installed = _shellMenu!.Routes.Where(r => !r.Hidden97f1).OrderBy(InstalledRouteName93).ToList();
            installed.AddRange(_userRoutes97f1.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase));
            return installed;
        }
    }

    // ---- discovery --------------------------------------------------------------------------------------------------
    private void PumpUserRoutes97f1()
    {
        if (_userRoutesState97f1 != _shellState) { if (_shellState is ShellStateKind.Routes or ShellStateKind.MainMenu) _userRoutesStale97f1 = true; _userRoutesState97f1 = _shellState; }
#if TRAINZLAB_SURVEYOR_90S1
        if (_pendingBlankRoute97f1 is { } pending)
        {
            if (_shellState == ShellStateKind.MainMenu && _shellLoad is null) { _pendingBlankRoute97f1 = null; BeginBlankRoute97f1(pending, false); }
            else if (_shellState == ShellStateKind.Surveyor && !_surveyorDiscard90) _pendingBlankRoute97f1 = null; // kept editing
        }
#endif
        if (_userRoutesTask97f1 is { IsCompleted: true } task)
        {
            _userRoutesTask97f1 = null;
            bool publishRows = !_userRouteDiscoveryInvalidated97f1;
            _userRouteDiscoveryInvalidated97f1 = false;
            try
            {
                var discovered = task.GetAwaiter().GetResult();
                if (publishRows)
                {
                    _userRouteVersions97f1 = discovered.Rows;
                    RebuildUserRoutes97f1();
                }
                if (discovered.Imports.Installed > 0 && ImportedPageActive98)
                    RefreshImportedContent98();
                if (_shellState is ShellStateKind.Routes or ShellStateKind.MainMenu)
                {
                    if (discovered.Imports.Refused > 0)
                        _shellMessage = $"Local routes installed: {discovered.Imports.Installed}. " +
                            $"Refused: {discovered.Imports.Refused}. {discovered.Imports.LastRefusal}";
                    else if (discovered.Imports.Installed > 0)
                        _shellMessage = $"Local routes installed: {discovered.Imports.Installed}.";
                }
            }
            catch (Exception error) { _shellMessage = "Your routes could not be listed; publications retained: " + error.Message; }
        }
        if (_userRoutesStale97f1 && _userRoutesTask97f1 is null && _shellMenu is not null && _shellMenu.Routes.Any(r => r.Id == NativeRouteContent111.NewRoute97f1))
        {
            _userRoutesStale97f1 = false;
            string state = UserSessionSourceCoordinator93.StateRoot(_options.StateDir), assets = _options.AssetsDir;
            _userRoutesTask97f1 = Task.Run(() =>
            {
                LocalRoutePackages98.Batch imports;
                try { imports = LocalRoutePackages98.AdmitPending(state, assets); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or
                    InvalidDataException or JsonException or ArgumentException or InvalidOperationException)
                {
                    imports = new(0, 1, error.Message);
                }
                return new UserRouteDiscovery98(DiscoverUserRoutes97f1(state, assets), imports);
            });
        }
    }
    private static IReadOnlyList<UserRouteVersion97f1> DiscoverUserRoutes97f1(string state, string assets)
    {
        var result = new List<UserRouteVersion97f1>();
        foreach (var row in UserSessionSourceCoordinator93.Discover(state, assets, NativeRouteContent111.NewRoute97f1))
        {
            string envelope = "";
            try
            {
                using var context = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(PlayerDataLayout98.UserSessions(state), "user-sessions", row.UserId, "editor-context.json")));
                envelope = PlayerDataLayout98.Relocate(state, context.RootElement.GetProperty("Path").GetString() ?? "");
            }
            catch (Exception error) when (error is IOException or JsonException or KeyNotFoundException or InvalidOperationException) { }
            bool imported = LocalRoutePackages98.IsImportedEnvelope98(state, envelope);
            row.Session.BrowserOrigin98 = BrowserAssetOrigins98.Publication(row.Base.NativeProfileKuid, imported);
            var origin = BrowserAssetOrigins98.Publication(row.Base.NativeRouteKuid, imported);
            result.Add(new(row, envelope, Path.GetFileName(Path.TrimEndingDirectorySeparator(envelope)), origin));
        }
        return result;
    }
    private void RebuildUserRoutes97f1()
    {
        var meta = ReadUserRouteMeta97f1();
        var old = _userRoutes97f1.ToDictionary(r => r.UserRouteName97f1!, StringComparer.Ordinal);
        _userRoutes97f1 = _userRouteVersions97f1.GroupBy(v => RouteNameOf97f1(v.Row), StringComparer.Ordinal).Select(g =>
        {
            var route = old.GetValueOrDefault(g.Key) ?? new ShellRoute();
            route.Id = "user-route:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(g.Key)))[..16].ToLowerInvariant();
            route.Name = g.Key; route.UserRouteName97f1 = g.Key; route.State = "playable";
            route.RegisteredPath = "maps/" + NativeRouteContent111.NewRoute97f1 + "/manifest.json";
            route.SourceIdentity = _shellMenu!.Routes.FirstOrDefault(r => r.Id == NativeRouteContent111.NewRoute97f1)?.SourceIdentity;
            route.SessionCount = UserRouteSessions97f1(g.Key).Count;
            var currentVersion = g.OrderByDescending(version => version.Stamp, StringComparer.Ordinal).First();
            route.BrowserOrigin98 = currentVersion.RouteOrigin;
            var authored = currentVersion.Row.Authoring;
            var defaults = meta.GetValueOrDefault(g.Key);
            var extras = authored.ToolExtras97f11;
            string? Property(string name)
            {
                if (extras is not { ValueKind: JsonValueKind.Object } values ||
                    !values.TryGetProperty("Names", out var names) || names.ValueKind != JsonValueKind.Object ||
                    !names.TryGetProperty("route:" + name, out var value) || value.ValueKind != JsonValueKind.String)
                    return null;
                return value.GetString();
            }
            route.Region97f1 = Property("region") ?? defaults?.Region ?? "Default Region";
            route.EditedDescription97f11 = authored.RouteProperties.Description;
            route.EditedScale97f11 = Property("scale") ?? defaults?.Scale;
            route.EditedUnits97f11 = Property("units") ?? defaults?.Units;
            route.EditedThumbnail97f11 = Property("thumbnail");
            route.Reason = null;
            return route;
        }).ToList();
        if (_shellRoute is { UserRouteName97f1: { } current })
        {
            var refreshed = _userRoutes97f1.FirstOrDefault(r => r.UserRouteName97f1 == current);
            if (refreshed is null && _shellState == ShellStateKind.Routes) _shellRoute = null;
            else if (_shellState == ShellStateKind.Sessions)
            {
                if (refreshed is not null)
                    PublishRefreshedSessionRows98(UserRouteSessions97f1(current));
                else
                {
                    CloseBrowserDelete93();
                    _uiPressedControl = _uiPressActivatedControl = null;
                    ResetUiArrowRepeat93();
                    OpenBrowserRoutes98();
                    _shellMessage = "The selected route is no longer available.";
                }
            }
        }
    }
    private static string RouteNameOf97f1(UserSessionPublishedRow93 row)
        => string.IsNullOrWhiteSpace(row.Authoring.RouteProperties.Name) ? "New Route" : row.Authoring.RouteProperties.Name.Trim();
    private IEnumerable<UserRouteVersion97f1> RouteVersions97f1(string routeName)
        => _userRouteVersions97f1.Where(v => RouteNameOf97f1(v.Row) == routeName).OrderByDescending(v => v.Stamp, StringComparer.Ordinal);
    /// <summary>The newest version of each session of a user route (a save publishes a new version).</summary>
    private List<ShellSession> UserRouteSessions97f1(string routeName)
        => RouteVersions97f1(routeName).GroupBy(v => v.Row.Session.Name, StringComparer.Ordinal).Select(g => g.First().Row.Session).ToList();

    // ---- browser actions ----------------------------------------------------------------------------------------------
    private void SelectUserRoute97f1(ShellRoute route)
    {
        _shellSessions = UserRouteSessions97f1(route.UserRouteName97f1!);_browserSession = _shellSessions.FirstOrDefault();
        route.SessionCount = _shellSessions.Count;
    }
    private void DriveUserRoute97f1(ShellRoute route)
    {
        var session = UserRouteSessions97f1(route.UserRouteName97f1!).FirstOrDefault();
        if (session is null) { _shellMessage = "This route has no saved session yet."; return; }
        BeginShellLoad(session);
    }
    private string? EnvelopeOf97f1(ShellSession session)
        => _userRouteVersions97f1.FirstOrDefault(v => v.Row.Session.Id == session.Id)?.Envelope is { Length: > 0 } path && Directory.Exists(path) ? path : null;
    private string UserRouteDescription97f1(ShellRoute route)
    {
        string description = string.IsNullOrWhiteSpace(route.EditedDescription97f11)
            ? "Your own route, built in the Surveyor from a blank baseboard."
            : route.EditedDescription97f11;
        return description + "\n\n" +
               "Region: " + (route.Region97f1 ?? "Default Region") +
               "\nScale: " + (route.EditedScale97f11 ?? "Real") +
               "\nUnits: " + (route.EditedUnits97f11 == "imperial" ? "Imperial" : "Metric") +
               "\nSessions: " + route.SessionCount;
    }
    private static string RegionCode97f1(string? region) => region switch
    {
        "Australia" => "AU", "Europe" => "EU", "Germany" => "DE", "North America" => "US", "United Kingdom" => "UK", _ => "--"
    };
    private void RetireUserRoute97f1(ShellRoute route)
    {
        var versions = RouteVersions97f1(route.UserRouteName97f1!).ToArray();
        int retired = 0;
        string? refusal = null;
        foreach (var version in versions)
        {
            if (RetireUserSessionRow93(version.Row.Session)) retired++;
            else refusal = _shellMessage;
        }
        if (retired != versions.Length)
        {
            route.SessionCount = UserRouteSessions97f1(route.UserRouteName97f1!).Count;
            _shellMessage = $"Route retained: moved {retired} of {versions.Length} saved versions. {refusal}";
            return;
        }
        if (ReferenceEquals(_shellRoute, route)) { _shellRoute = null; _shellSessions = new(); _browserSession = null; }
        _userRoutes97f1.Remove(route); _userRoutesStale97f1 = true;
        _shellMessage = "Route deleted: " + route.Name + " (" + retired + " saved versions kept in deleted-user-sessions).";
    }

    // ---- user route metadata (New Route dialog: region, scale, units) ----------------------------------------------
    private sealed record UserRouteMeta97f1(string Region, string Scale, string Units);
    private string UserRouteMetaPath97f1 => Path.Combine(PlayerDataLayout98.Settings(_options.StateDir), "user-routes97f1.json");
    private Dictionary<string, UserRouteMeta97f1> ReadUserRouteMeta97f1()
    {
        try
        {
            if (!File.Exists(UserRouteMetaPath97f1)) return new(StringComparer.Ordinal);
            return JsonSerializer.Deserialize<Dictionary<string, UserRouteMeta97f1>>(File.ReadAllBytes(UserRouteMetaPath97f1)) ?? new(StringComparer.Ordinal);
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException) { return new(StringComparer.Ordinal); }
    }

#if TRAINZLAB_SURVEYOR_90S1
    // ---- creating a blank route -------------------------------------------------------------------------------------
    /// <summary>New Route dialog OK (Surveyor menu): close the current route (save/discard prompt as usual), then open a new
    /// blank route with the dialog's values.</summary>
    private void CreateBlankRoute97f1(string name, string session, string region, string scale, string units)
    {
        var values = new BlankRoute97f1(name.Length == 0 ? "New Route" : name, session.Length == 0 ? "Default" : session, region, scale, units);
        if (_surveyorEditor90 is null) { BeginBlankRoute97f1(values, false); return; }
        _pendingBlankRoute97f1 = values; RequestCloseSurveyor90();
    }
    /// <summary>Routes page Create Route (and the Surveyor menu after closing): open the Surveyor on the hidden blank template.</summary>
    private void BeginBlankRoute97f1(BlankRoute97f1? values, bool showDialog)
    {
        try
        {
            var menu = _shellMenu ?? throw new InvalidOperationException("Routes are not loaded.");
            var route = menu.Routes.SingleOrDefault(r => r.Id == NativeRouteContent111.NewRoute97f1) ?? throw new InvalidDataException("The blank route template is not installed.");
            var session = menu.Sessions(route.Id).FirstOrDefault() ?? throw new InvalidDataException("The blank route template has no session.");
            if (_shellState is not (ShellStateKind.Routes or ShellStateKind.Sessions)) SetShellState(ShellStateKind.Routes, "new-route");
            _browserSaved = false; _browserRouteSaves93 = false; _browserTutorials121 = false;
            _shellRoute = route; _shellSessions = new() { session }; _browserSession = session;
            _blankRoute97f1 = values ?? new(global::TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorDialogs96.Strings.GetValueOrDefault("$nwmp_name_default", "New Route"), global::TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorDialogs96.Strings.GetValueOrDefault("$nwmp_profile_default", "Default"), "Default Region", SurveyorScales96[0], "metric");
            _blankRouteDialog97f1 = showDialog;
            _surveyorCreateSession93 = false; _surveyorCreateRoute94 = false; _userRouteNewSession97f1 = null;
            BeginSurveyor90(true);
            if (_surveyorPending90 is null) { _blankRoute97f1 = null; _blankRouteDialog97f1 = false; }
        }
        catch (Exception error) when (SurveyorInputFailure90(error)) { _blankRoute97f1 = null; _shellMessage = "New route refused: " + error.Message; }
    }
    /// <summary>Called once the Surveyor owns the loaded scene (after the build94 Create Route hook).</summary>
    private void ApplyBlankRoute97f1()
    {
        if (_surveyorEditor90 is not { } editor) return;
        if (_blankRoute97f1 is { } values)
        {
            _blankRoute97f1 = null;
            bool showDialog = _blankRouteDialog97f1;
            _blankRouteDialog97f1 = false;
            try { ApplyBlankRouteValues97f1(values); }
            catch (Exception error) when (SurveyorInputFailure90(error))
            {
                OpenBlankRouteDialog97f1(values, error.Message);
                return;
            }
            if (showDialog) OpenBlankRouteDialog97f1(values);
            return;
        }
        if (_userRouteNewSession97f1 is { } sessionName)
        {
            _userRouteNewSession97f1 = null;
            try
            {
                editor.Authoring93.SetProperties(global::TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorScope93.Session, new(sessionName, ""));
                _shellMessage = "New session started on this route; Save publishes it.";
            }
            catch (Exception error) when (error is InvalidOperationException or InvalidDataException or ArgumentException) { _shellMessage = "New session name not applied: " + error.Message; }
        }
    }
    private void ApplyBlankRouteValues97f1(BlankRoute97f1 values)
    {
        var desktop = _surveyorDesktop90 ?? throw new InvalidOperationException("The new route needs its editor.");
        desktop.CommitToolNames98(names =>
        {
            names["route:region"] = values.Region;
            names["route:scale"] = values.Scale;
            int scale = Math.Max(0, Array.IndexOf(SurveyorScales96, values.Scale));
            names["route:scaleIndex"] = scale.ToString(System.Globalization.CultureInfo.InvariantCulture);
            names["route:units"] = values.Units;
        }, new(values.Name, ""), new(values.Session, ""));
        _shellMessage = "New route \"" + values.Name + "\": one 720 m baseboard. Lay track, place a train, then Save.";
    }
    /// <summary>The original NewMap dialog on the freshly opened blank route: OK names this route.</summary>
    private void OpenBlankRouteDialog97f1(BlankRoute97f1 values, string status = "")
    {
        var d = NewSurveyorDialog96("NewMap");
        d.Status = status;
        SetText96(d, "NAME", values.Name); SetText96(d, "PROF", values.Session);
        d.Options["RSPC"] = NewRouteRegions96; d.Choice["RSPC"] = Math.Max(0, Array.IndexOf(NewRouteRegions96, values.Region));
        d.Dynamic["RDIS"] = () => RegionDescription96(NewRouteRegions96[Math.Clamp(d.Choice.GetValueOrDefault("RSPC", 0), 0, NewRouteRegions96.Length - 1)]);
        d.Options["SCAL"] = SurveyorScales96; d.Choice["SCAL"] = Math.Max(0, Array.IndexOf(SurveyorScales96, values.Scale));
        if (values.Units == "imperial") d.On.Add("EMPI"); else d.On.Add("METR");
        d.Ok = () =>
        {
            if (_surveyorEditor90 is null) return;
            string name = Text96(d, "NAME").Trim(), session = Text96(d, "PROF").Trim();
            try
            {
                ApplyBlankRouteValues97f1(new(name.Length == 0 ? values.Name : name, session.Length == 0 ? values.Session : session,
                    NewRouteRegions96[Math.Clamp(d.Choice.GetValueOrDefault("RSPC", 0), 0, NewRouteRegions96.Length - 1)],
                    SurveyorScales96[Math.Clamp(d.Choice.GetValueOrDefault("SCAL", 0), 0, SurveyorScales96.Length - 1)], d.On.Contains("EMPI") ? "imperial" : "metric"));
            }
            catch (Exception error) when (SurveyorInputFailure90(error))
            {
                d.Status = error.Message;
                ShowSurveyorDialog96(d);
            }
        };
        ShowSurveyorDialog96(d);
    }
    /// <summary>Edit Route / Edit Session / Create Session on a user route: reopen its latest saved state.</summary>
    private void EditUserRoute97f1(ShellRoute route, ShellSession? session, bool newSession)
    {
        try
        {
            var version = session is not null ? _userRouteVersions97f1.FirstOrDefault(v => v.Row.Session.Id == session.Id) : RouteVersions97f1(route.UserRouteName97f1!).FirstOrDefault();
            if (version is null || version.Envelope.Length == 0 || !Directory.Exists(version.Envelope)) throw new DirectoryNotFoundException("The route's saved Surveyor state is missing.");
            _userRouteNewSession97f1 = newSession ? "New Session" : null;
            _surveyorCreateSession93 = false; _surveyorCreateRoute94 = false;
            string envelope = UserSessionSourceCoordinator93.PublishedEditorEnvelope98(
                UserSessionSourceCoordinator93.StateRoot(_options.StateDir), _options.AssetsDir, version.Row.Session);
            ReopenSurveyorBundleScoped98(envelope, newSession || session is not null);
        }
        catch (Exception error) when (SurveyorInputFailure90(error)) { _userRouteNewSession97f1 = null; _shellMessage = "Editor entry refused: " + error.Message; }
    }
#endif
}
