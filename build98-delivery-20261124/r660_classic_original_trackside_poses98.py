"""Retain verified Classic source-only Trackside actors and admit authored untextured materials."""

materials = patch_path.with_name("r659_classic_untextured_material98.py")
exec(compile(materials.read_text(encoding="utf-8"), str(materials), "exec"))

edit("NativeObsSceneProjection93.cs", '''            bool originalModePose = actor.Tag == 0x6a6e4f62 && poseSource == "original-saved-rail-and-mode-config";
            bool retainedLegacyPose = existing && attachment is not null &&
                (originalModePose || poseSource == "original serialized scenery pose; native coordinate retained independently")''',
    '''            bool originalModePose = actor.Tag == 0x6a6e4f62 && poseSource == "original-saved-rail-and-mode-config";
            bool originalClassicAttachment = actor.Tag == 0x74734f32 && poseSource == "original OBS8 attachment";
            bool retainedLegacyPose = existing && attachment is not null &&
                (originalModePose || originalClassicAttachment || poseSource == "original serialized scenery pose; native coordinate retained independently")''')

edit("SceneAssets.EditedDomains93.cs", '''        view._nativeVehicleInitialInputs=null;
        if (AuthoredObjects.Count''', '''        view._nativeVehicleInitialInputs=null;
        if (view.RouteQuickDrive115 is not null)
            view.RouteQuickDrive115 = NativeRouteQuickDriveIdentity115.Create(view);
        if (AuthoredObjects.Count''')
