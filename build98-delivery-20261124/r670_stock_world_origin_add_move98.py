"""Wire World Origin Add/Move to the normal Surveyor scenery stroke and save owners."""

edit("SurveyorS1Source.cs", '''    internal IEnumerable<SurveyorNativeCoordinate?> WorldOriginMarkers98()
    {
        Ready();
        foreach (var row in _currentObsRows98)
        {
            // ANG1 startup 0x181f58 binds this exact stock scenery asset.
            if (row.Asset is not { Content: 60014, PackedUser: 44179 }) continue;
''', '''    // ANG1 startup 0x181f58 binds this exact stock scenery asset.
    internal static readonly SurveyorNativeKuid WorldOriginResource98 = new(60014, 44179);

    internal IEnumerable<(uint Id, SurveyorNativeCoordinate? Position)> WorldOriginMarkers98()
    {
        Ready();
        foreach (var row in _currentObsRows98)
        {
            if (row.Asset != WorldOriginResource98) continue;
''')

edit("SurveyorS1Source.cs", '''            yield return position;
        }
    }

    private SurveyorNativeActor ActorFromSnapshot04''', '''            yield return (row.Id, position);
        }
    }

    private SurveyorNativeActor ActorFromSnapshot04''')

edit("SurveyorEditorSession.Tools96.cs", '''        var markers = Source(false).WorldOriginMarkers98().Concat(Source(true).WorldOriginMarkers98()).Take(2).ToArray();
        return markers.Length == 1 ? markers[0] : null;
''', '''        var markers = WorldOriginActors98().Take(2).ToArray();
        return markers.Length == 1 ? markers[0].Position : null;
''')

edit("SurveyorEditorSession.cs", '''    public SurveyorEditorActor Create(bool session,SurveyorNativeKuid resource,SurveyorNativeCoordinate actualPosition,uint requestedYaw,byte layer)
    {
        Ready();
        Destination(session, layer);
''', '''    private IEnumerable<(SurveyorEditorActor Actor,SurveyorNativeCoordinate? Position)> WorldOriginActors98()
    {
        foreach (var row in _route.WorldOriginMarkers98()) yield return (new(false,row.Id),row.Position);
        foreach (var row in _session.WorldOriginMarkers98()) yield return (new(true,row.Id),row.Position);
    }

    private void RequireSingleWorldOrigin98(SurveyorNativeKuid asset)
    {
        if (asset == SurveyorS1Source.WorldOriginResource98 && WorldOriginActors98().Any())
            throw new InvalidOperationException("A World Origin marker already exists. Use Add/Move World Origin to move it.");
    }

    public SurveyorEditorActor Create(bool session,SurveyorNativeKuid resource,SurveyorNativeCoordinate actualPosition,uint requestedYaw,byte layer)
    {
        Ready();
        RequireSingleWorldOrigin98(resource);
        Destination(session, layer);
''')

edit("SurveyorEditorSession.cs", '''    public SurveyorEditorActor Duplicate(SurveyorEditorActor actor,SurveyorNativeCoordinate actualPosition,byte layer)
    {
        Ready();
        Editable(actor);
        var current = Source(actor.Session).Actor(actor.Id);
''', '''    public SurveyorEditorActor Duplicate(SurveyorEditorActor actor,SurveyorNativeCoordinate actualPosition,byte layer)
    {
        Ready();
        Editable(actor);
        var current = Source(actor.Session).Actor(actor.Id);
        RequireSingleWorldOrigin98(current.Asset);
''')

edit("SurveyorEditorSession.cs", '''        var domain = actor.Session ? Domain.Session : Domain.Route;
        Source(domain).BeginStroke();
        _strokeBefore = _expected;
        _strokeSelection = Selection;
        Selection = actor;
        _strokeDomain = domain;
    }
    public void PreviewPose''', '''        BeginSceneryStroke98(actor.Session);
        Selection = actor;
    }

    private void BeginSceneryStroke98(bool session)
    {
        var domain = session ? Domain.Session : Domain.Route;
        Source(domain).BeginStroke();
        _strokeBefore = _expected;
        _strokeSelection = Selection;
        _strokeDomain = domain;
    }

    internal void BeginWorldOriginStroke98(bool session,byte layer,SurveyorNativeCoordinate position)
    {
        Ready();
        Destination(session,layer);
        LoadedPosition(position);
        var markers = WorldOriginActors98().Take(2).ToArray();
        if (markers.Length > 1 || markers.Length == 1 && markers[0].Position is null)
            throw new NotSupportedException("The saved World Origin marker is ambiguous or unsupported.");
        _ = _resources.Resolve(SurveyorS1Source.WorldOriginResource98);
        if (markers.Length == 1)
        {
            BeginPoseStroke(markers[0].Actor);
            PreviewPose(position);
            return;
        }

        // Use the same native constructor and owner as normal scenery. Keep the
        // new marker and any held movement in a single undoable OBS stroke.
        BeginSceneryStroke98(session);
        var source = Source(session);
        Selection = new SurveyorEditorActor(session,source.Create(SurveyorS1Source.WorldOriginResource98,position,0,layer));
        Observe(Capture());
        Publish();
    }

    public void PreviewPose''')

edit("SurveyorEditorDesktop.Tools96.cs", '''    private void SelectTool96(string com) { Cancel(); ClearTrackDraft90(); _tool96 = com; Status = ""; }
''', '''    private void SelectTool96(string com) { Cancel(); ClearTrackDraft90(); _tool96 = com; Status = ""; }

    internal bool WorldOriginToolArmed98 => _tool96 == "WOAD";
    internal void ArmWorldOriginTool98()
    {
        SelectTool96("WOAD");
        Status = "Point at the terrain to position World Origin.";
    }
''')

edit("SurveyorEditorDesktop.Tools96.cs", '''        "SPRO" => "Spline properties", "TPRO" => "Track properties", "TMPR" => "Define name", "TOGJ" => "Junction direction", "GECU" => "Show curve radius",
''', '''        "SPRO" => "Spline properties", "TPRO" => "Track properties", "TMPR" => "Define name", "TOGJ" => "Junction direction", "GECU" => "Show curve radius",
        "WOAD" => "Add/Move World Origin",
''')

edit("SurveyorEditorDesktop.Tools96.cs", '''            case "TPLC": PlaceTrackside97Tool(ray); return true; // build97
''', '''            case "TPLC": PlaceTrackside97Tool(ray); return true; // build97
            case "WOAD":
                if (Ground(ray) is not { } origin) { Status = "No current terrain triangle under pointer."; return true; }
                _pointer96 = _stroke96Pose = true;
                try { _editor.BeginWorldOriginStroke98(SessionScope,ActiveLayer,origin); }
                catch (Exception error) when (InputError(error)) { CancelPointer96(); throw; }
                return true;
''')

edit("SurveyorEditorDesktop.Tools96.cs", '''            case "XMOV": PreviewTrainMove98(ray); return;
''', '''            case "XMOV": PreviewTrainMove98(ray); return;
            case "WOAD":
                if (moved && Ground(ray) is { } origin) _editor.PreviewPose(origin);
                return;
''')

edit("TrainzLabWindow.SurveyorDialogs96.cs", '''        d.Commands["WOAD"] = () => { CloseSurveyorDialog96(false); OpenSurveyorDialog96("Origin", null); };
''', '''        d.Commands["WOAD"] = () => { CloseSurveyorDialog96(false); desktop.ArmWorldOriginTool98(); };
''')

edit("TrainzLabWindow.Surveyor96.cs", '''        bool singleTouchCamera = desktop.OriginalMode93 && (!desktop.PanelOpen96 || !desktop.WorldToolArmed98);
''', '''        bool singleTouchCamera = desktop.OriginalMode93 && !desktop.WorldOriginToolArmed98 &&
            (!desktop.PanelOpen96 || !desktop.WorldToolArmed98);
''')
