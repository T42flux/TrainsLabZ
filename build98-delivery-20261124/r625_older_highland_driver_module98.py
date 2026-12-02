"""Bind the exact empty Driver Module first-save state to its stock sender."""

owner = "GslHost.OlderHighlandFirstSaveRules98.cs"
edit(owner,
     "    IReadOnlyList<OlderHighlandCommand98> Commands, double CleanupDelay, uint MiscToolsOwner,",
     "    IReadOnlyList<OlderHighlandCommand98> Commands, double CleanupDelay, uint MiscToolsOwner, uint DriverModuleIdentity,")
edit(owner,
     "    private OlderHighlandFirstSaveRuleCheckpoint98? olderHighlandFirstSaveRules98;",
     "    private OlderHighlandFirstSaveRuleCheckpoint98? olderHighlandFirstSaveRules98;\n    private bool ownsOlderHighlandDriverModule98;")
edit(owner,
     '''        EnsureInProcessMiscTools83();
        if (!ApplyCompiledSessionDomain83(commands).Applied || !ApplyCompiledSessionNativeEffect83(cleanup).Applied)
            throw new InvalidDataException("An older Highland first-save receiver refused the captured effect.");

        return olderHighlandFirstSaveRules98 = new(setup, source.Commands, delay, misc.Id,
            Array.AsReadOnly(new[] { source.Rules[3].Asset.ToString() }),
            Array.AsReadOnly(source.Libraries.Take(3).Select(row => row.Asset.ToString()).ToArray()));''',
     '''        RequireOlderHighlandDriverModule98(source.Libraries[2]);
        if (world.IdentityPool is null)
            throw new InvalidOperationException("Bind the older Highland native identity pool before its Driver Module.");
        ValidateInProcessServiceActor83(new(CameraLibraryKey98, "DriverModule", CameraLibrarySha98, 1), CommandSourceInProcess83());
        EnsureInProcessMiscTools83();
        bool alreadyAdmitted = inProcessServiceActors83.ContainsKey(CameraLibraryKey98);
        uint module = AdmitInProcessServiceActor83(CameraLibraryKey98, "DriverModule", CameraLibrarySha98);
        if (!ApplyCompiledSessionDomain83(commands).Applied || !ApplyCompiledSessionNativeEffect83(cleanup).Applied)
            throw new InvalidDataException("An older Highland first-save receiver refused the captured effect.");

        ownsOlderHighlandDriverModule98 = !alreadyAdmitted;
        return olderHighlandFirstSaveRules98 = new(setup, source.Commands, delay, misc.Id, module,
            Array.AsReadOnly(new[] { source.Rules[3].Asset.ToString() }),
            Array.AsReadOnly(source.Libraries.Take(2).Select(row => row.Asset.ToString()).ToArray()));''')
edit(owner,
     "    private void ResetOlderHighlandFirstSaveRules98()",
     '''    internal static void RequireOlderHighlandDriverModule98(PartitionedSaveFrame98 frame)
    {
        var bytes = frame.Body.Span;
        if (frame.Id != 10 || frame.Asset.ToString() != "-16:10240:127" || bytes.Length < 20 ||
            PartitionedFirstSaveWire98.Word(bytes, 0) != 0)
            throw new InvalidDataException("The saved older Highland Driver Module envelope differs.");
        var properties = new TrainzLab.Engine.Surveyor.Native.SurveyorNativeConfig(bytes[4..].ToArray());
        if (properties.Fields.Count != 1 || PartitionedFirstSaveWire98.Nested(properties, "preferred-hud-order").Fields.Count != 0)
            throw new InvalidDataException("Only the captured empty Driver Module HUD order is admitted.");
    }

    private void ResetOlderHighlandFirstSaveRules98()''')
edit(owner,
     '''        if (olderHighlandFirstSaveRules98 is null) return;
        olderHighlandFirstSaveRules98 = null;''',
     '''        if (olderHighlandFirstSaveRules98 is not { } previous) return;
        if (ownsOlderHighlandDriverModule98 && inProcessServiceActors83.TryGetValue(CameraLibraryKey98, out var actor) &&
            actor.Identity == previous.DriverModuleIdentity)
            inProcessServiceActors83.Remove(CameraLibraryKey98);
        ownsOlderHighlandDriverModule98 = false;
        olderHighlandFirstSaveRules98 = null;''')
