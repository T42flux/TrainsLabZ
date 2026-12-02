"""Carry an authenticated Northbay map-only mode through the native editor codec and save."""

add("SurveyorNorthbayRouteOnly98.cs")

edit("SurveyorNativeRoute.cs",
    "    public SurveyorNativeRoute(IReadOnlyDictionary<string,byte[]> files,SurveyorNativeCatalog catalog)",
    """    internal bool RouteOnly98 { get; }
    public SurveyorNativeRoute(IReadOnlyDictionary<string,byte[]> files,SurveyorNativeCatalog catalog)
        : this(files, catalog, false) { }
    internal SurveyorNativeRoute(IReadOnlyDictionary<string,byte[]> files,SurveyorNativeCatalog catalog,bool routeOnly98)""")
edit("SurveyorNativeRoute.cs",
    '        _=FileAt("session/profile.dat"); // Deliberately opaque, including all rule/type/ID bytes.',
    '''        RouteOnly98 = routeOnly98;
        if (routeOnly98)
        {
            if (RouteId != SurveyorNorthbayRouteOnly98.NativeMap || SessionId != SurveyorNorthbayRouteOnly98.WorkingSession ||
                _files.ContainsKey("session/profile.dat"))
                throw new InvalidDataException("Northbay route-only source requires its own map and no active profile DAT.");
        }
        else _=FileAt("session/profile.dat"); // Retain opaque rule/type/ID bytes.''')
edit("SurveyorNativeRoute.cs",
    "    public static SurveyorNativeRoute ImportDirectory(string source,SurveyorNativeCatalog catalog)",
    """    public static SurveyorNativeRoute ImportDirectory(string source,SurveyorNativeCatalog catalog)
        => ImportDirectory(source, catalog, false);
    internal static SurveyorNativeRoute ImportDirectory(string source,SurveyorNativeCatalog catalog,bool routeOnly98)""")
edit("SurveyorNativeRoute.cs", "return new(files,catalog);", "return new(files,catalog,routeOnly98);")

edit("SurveyorEditorContent.cs",
    "    public static (SurveyorNativeRoute Bundle,SurveyorNativeCatalog Catalog) LoadBundle(string actualBundleDirectory)",
    """    public static (SurveyorNativeRoute Bundle,SurveyorNativeCatalog Catalog) LoadBundle(string actualBundleDirectory)
        => LoadBundle(actualBundleDirectory, false);
    internal static (SurveyorNativeRoute Bundle,SurveyorNativeCatalog Catalog) LoadBundle(string actualBundleDirectory,bool routeOnly98)""")
edit("SurveyorEditorContent.cs", "SurveyorNativeRoute.ImportDirectory(root,catalog),catalog", "SurveyorNativeRoute.ImportDirectory(root,catalog,routeOnly98),catalog")

edit("SurveyorSaveComposition.cs", "    public SurveyorNativeKuid SessionId {get;}",
    """    public SurveyorNativeKuid SessionId {get;}
    internal bool RouteOnly98 { get; }""")
edit("SurveyorSaveComposition.cs", "SurveyorNativeKuid routeId,SurveyorNativeKuid sessionId)\n    {_files=",
    "SurveyorNativeKuid routeId,SurveyorNativeKuid sessionId,bool routeOnly98=false)\n    {_files=")
edit("SurveyorSaveComposition.cs", "RouteId=routeId;SessionId=sessionId;}", "RouteId=routeId;SessionId=sessionId;RouteOnly98=routeOnly98;}")
edit("SurveyorSaveComposition.cs", "return new(output,_edits,changes,CurrentRootFingerprint,RouteId,SessionId);",
    "return new(output,_edits,changes,CurrentRootFingerprint,RouteId,SessionId,RouteOnly98);")
edit("SurveyorSaveComposition.cs", "new SurveyorNativeRoute(_files,originalCatalog)", "new SurveyorNativeRoute(_files,originalCatalog,RouteOnly98)")
edit("SurveyorSaveComposition.cs", "        var validated=new SurveyorNativeRoute(merged,originalCatalog);",
    """        if (frozenOriginalBase.RouteOnly98 != currentRoot.RouteOnly98)
            throw new InvalidDataException("Native editor save scope changed during composition.");
        var validated=new SurveyorNativeRoute(merged,originalCatalog,currentRoot.RouteOnly98);""")
edit("SurveyorSaveComposition.cs", "validated.RouteId,validated.SessionId);", "validated.RouteId,validated.SessionId,validated.RouteOnly98);")
edit("SurveyorSaveExport.cs", "new SurveyorNativeRoute(actual,originalCatalog)", "new SurveyorNativeRoute(actual,originalCatalog,plan.RouteOnly98)")
edit("SurveyorSaveSession.cs", "_baseline=new(originalLoadedBundle.EncodeFiles(),originalCatalog);",
    "_baseline=new(originalLoadedBundle.EncodeFiles(),originalCatalog,originalLoadedBundle.RouteOnly98);")
edit("SurveyorSaveSession.cs", "new SurveyorNativeRoute(_currentRoot().EncodeFiles(),_catalog)",
    "new SurveyorNativeRoute(_currentRoot().EncodeFiles(),_catalog,_baseline.RouteOnly98)")
edit("SurveyorSaveSession.cs",
    '''        RegisterExact22("session/profile.dat",profileOwner,writeProfilePoints98?.Invoke(profile)??profile,
            profileRevision98??(()=>currentProfile().Revision),()=>Checked(true));''',
    '''        if (!_baseline.RouteOnly98)
            RegisterExact22("session/profile.dat",profileOwner,writeProfilePoints98?.Invoke(profile)??profile,
                profileRevision98??(()=>currentProfile().Revision),()=>Checked(true));''')
