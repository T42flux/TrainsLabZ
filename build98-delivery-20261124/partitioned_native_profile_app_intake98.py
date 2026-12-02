"""Stage exact original version 4 partitioned profiles through the existing app data, with explicit typed loading gates."""

add("PartitionedNativeProfileImports98.cs")

edit('ShellMenuModel.cs', r'''    public ShellMenuModel(string assetsDir)
    {''',
    r'''    public ShellMenuModel(string assetsDir) : this(assetsDir, null) { }

    internal ShellMenuModel(string assetsDir, string? state)
    {''')

edit('ShellMenuModel.cs', r'''            rosworth.State="playable";rosworth.SessionCount=1;
        }
    }''',
    r'''            rosworth.State="playable";rosworth.SessionCount=1;
        }
        if (state is not null)
            LoadPartitionedProfileCaptures98(state);
    }

    private void LoadPartitionedProfileCaptures98(string state)
    {
        var routes = Routes.Where(row => !row.Hidden97f1 && row.State != "unavailable")
            .Select(row => (Row: row, Key: PartitionedNativeProfileImports98.InstalledRouteIdentity(row.SourceIdentity)))
            .Where(row => row.Key is not null)
            .GroupBy(row => row.Key!, StringComparer.Ordinal)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single().Row, StringComparer.Ordinal);
        foreach (var profile in PartitionedNativeProfileImports98.InstallAndList(state, routes.Keys.ToHashSet(StringComparer.Ordinal)))
        {
            var route = routes[profile.Route];
            var sessions = _sessions[route.Id];
            if (sessions.Any(row => PartitionedNativeProfileImports98.InstalledRouteIdentity(row.SourceIdentity) == profile.Identity))
                continue;
            sessions.Add(new()
            {
                Id = "partitioned-profile:" + profile.Digest, RouteId = route.Id,
                SourceIdentity = profile.Identity, Name = profile.Name, Description = profile.Description,
                Kind = PartitionedNativeProfileImports98.SessionKind, State = "unavailable",
                Reason = "Original profile retained. Compatible editor and Driver loading are pending.",
                BrowserOrigin98 = BrowserAssetOrigins98.Publication(profile.Identity, imported: true),
            });
            route.SessionCount = sessions.Count;
        }
    }''')

edit('TrainzLabWindow.Shell.cs', r'''        _shellMenu = new ShellMenuModel(_options.AssetsDir);''',
    r'''        _shellMenu = new ShellMenuModel(_options.AssetsDir, UserSessionSourceCoordinator93.StateRoot(_options.StateDir));''')

edit('TrainzLabWindow.Shell.cs', r'''        BrowserRestorePage98? browserRestorePage,UserNativeEnvelopeResult93? f2Review)
    {
        if (_shellLoad is not null)''',
    r'''        BrowserRestorePage98? browserRestorePage,UserNativeEnvelopeResult93? f2Review)
    {
        if (session.Kind == PartitionedNativeProfileImports98.SessionKind && session.State == "unavailable")
        {
            _shellMessage = session.Reason;
            return;
        }
        if (_shellLoad is not null)''')

edit('TrainzLabWindow.BrowserUi.cs', r'''            bool canOpenPackaged93 = !userRoute97f1 && CanOpenSurveyor90(routes);''',
    r'''            bool retainedNativeProfile = !routes && _browserSession is
                { Kind: PartitionedNativeProfileImports98.SessionKind, State: "unavailable" };
            bool canOpenPackaged93 = !userRoute97f1 && !retainedNativeProfile && CanOpenSurveyor90(routes);''')
