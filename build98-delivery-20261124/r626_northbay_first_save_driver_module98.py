"""Apply the exact shared Driver Module restore to the admitted Northbay first save."""

highland = "GslHost.OlderHighlandFirstSaveRules98.cs"
northbay = "GslHost.NorthbayFirstSaveRules98.cs"

edit(highland, '''        RequireOlderHighlandDriverModule98(source.Libraries[2]);
        if (world.IdentityPool is null)
            throw new InvalidOperationException("Bind the older Highland native identity pool before its Driver Module.");
        ValidateInProcessServiceActor83(new(CameraLibraryKey98, "DriverModule", CameraLibrarySha98, 1), CommandSourceInProcess83());
        EnsureInProcessMiscTools83();
        bool alreadyAdmitted = inProcessServiceActors83.ContainsKey(CameraLibraryKey98);
        uint module = AdmitInProcessServiceActor83(CameraLibraryKey98, "DriverModule", CameraLibrarySha98);''',
'''        var savedModule = source.Libraries[2];
        PrepareFirstSaveDriverModule98(savedModule.Id, savedModule.Asset.ToString(), savedModule.Body, world);
        EnsureInProcessMiscTools83();
        uint module = BindFirstSaveDriverModule98(out ownsOlderHighlandDriverModule98);''')

edit(highland, '''        ownsOlderHighlandDriverModule98 = !alreadyAdmitted;
        return olderHighlandFirstSaveRules98''', '''        return olderHighlandFirstSaveRules98''')

edit(highland, '''    internal static void RequireOlderHighlandDriverModule98(PartitionedSaveFrame98 frame)
    {
        var bytes = frame.Body.Span;
        if (frame.Id != 10 || frame.Asset.ToString() != "-16:10240:127" || bytes.Length < 20 ||
            PartitionedFirstSaveWire98.Word(bytes, 0) != 0)
            throw new InvalidDataException("The saved older Highland Driver Module envelope differs.");''',
'''    private void PrepareFirstSaveDriverModule98(uint owner, string kuid, ReadOnlyMemory<byte> body, TrainSim world)
    {
        RequireFirstSaveDriverModule98(owner, kuid, body);
        if (world.IdentityPool is null)
            throw new InvalidOperationException("Bind the first-save native identity pool before its Driver Module.");
        ValidateInProcessServiceActor83(new(CameraLibraryKey98, "DriverModule", CameraLibrarySha98, 1), CommandSourceInProcess83());
    }

    private uint BindFirstSaveDriverModule98(out bool ownsEndpoint)
    {
        bool alreadyAdmitted = inProcessServiceActors83.ContainsKey(CameraLibraryKey98);
        uint identity = AdmitInProcessServiceActor83(CameraLibraryKey98, "DriverModule", CameraLibrarySha98);
        ownsEndpoint = !alreadyAdmitted;
        return identity;
    }

    private void ReleaseFirstSaveDriverModule98(uint identity, ref bool ownsEndpoint)
    {
        if (ownsEndpoint && inProcessServiceActors83.TryGetValue(CameraLibraryKey98, out var actor) && actor.Identity == identity)
            inProcessServiceActors83.Remove(CameraLibraryKey98);
        ownsEndpoint = false;
    }

    internal static void RequireFirstSaveDriverModule98(uint owner, string kuid, ReadOnlyMemory<byte> body)
    {
        var bytes = body.Span;
        if (owner != 10 || kuid != "-16:10240:127" || bytes.Length < 20 || PartitionedFirstSaveWire98.Word(bytes, 0) != 0)
            throw new InvalidDataException("The saved Driver Module envelope differs.");''')

edit(highland, '''        if (ownsOlderHighlandDriverModule98 && inProcessServiceActors83.TryGetValue(CameraLibraryKey98, out var actor) &&
            actor.Identity == previous.DriverModuleIdentity)
            inProcessServiceActors83.Remove(CameraLibraryKey98);
        ownsOlderHighlandDriverModule98 = false;''',
'''        ReleaseFirstSaveDriverModule98(previous.DriverModuleIdentity, ref ownsOlderHighlandDriverModule98);''')

edit(northbay, '''    int MiscToolsOwner, IReadOnlyList<string> PendingRules, IReadOnlyList<string> PendingLibraries);''',
'''    int MiscToolsOwner, uint DriverModuleIdentity, IReadOnlyList<string> PendingRules, IReadOnlyList<string> PendingLibraries);''')

edit(northbay, '''    private NorthbayFirstSaveRuleCheckpoint98? northbayFirstSaveRules98;''',
'''    private NorthbayFirstSaveRuleCheckpoint98? northbayFirstSaveRules98;
    private bool ownsNorthbayFirstSaveDriverModule98;''')

edit(northbay, '''        var checkpoint = new NorthbayFirstSaveRuleCheckpoint98(source.Setup, capturedSetup.Properties,
            source.Commands, cleanupDelay, miscTools.Id, Array.AsReadOnly(new[] { unresolved.Kuid }),
            Array.AsReadOnly(libraries.Take(3).Select(row => row.Kuid).ToArray()));

        EnsureInProcessMiscTools83();''',
'''        var savedModule = libraries[2];
        PrepareFirstSaveDriverModule98(checked((uint)savedModule.Id), savedModule.Kuid, savedModule.State, world);
        EnsureInProcessMiscTools83();
        uint module = BindFirstSaveDriverModule98(out ownsNorthbayFirstSaveDriverModule98);
        var checkpoint = new NorthbayFirstSaveRuleCheckpoint98(source.Setup, capturedSetup.Properties,
            source.Commands, cleanupDelay, miscTools.Id, module, Array.AsReadOnly(new[] { unresolved.Kuid }),
            Array.AsReadOnly(libraries.Take(2).Select(row => row.Kuid).ToArray()));''')

edit(northbay, '''        if (northbayFirstSaveRules98 is null) return;
        northbayFirstSaveRules98 = null;''',
'''        if (northbayFirstSaveRules98 is not { } previous) return;
        ReleaseFirstSaveDriverModule98(previous.DriverModuleIdentity, ref ownsNorthbayFirstSaveDriverModule98);
        northbayFirstSaveRules98 = null;''')
