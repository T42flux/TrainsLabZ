"""Retain Classic point stands with exact native rails and source mode poses."""

component = patch_path.with_name("r657_classic_steam_component98.py")
exec(compile(component.read_text(encoding="utf-8"), str(component), "exec"))

edit("NativeObsSceneProjection93.cs", '''            bool retainedLegacyPose = existing &&
                attachment?["positionSource"]?.GetValue<string>() == "original serialized scenery pose; native coordinate retained independently" &&
                attachment["trackside"] is null''', '''            string? poseSource = attachment?["positionSource"]?.GetValue<string>();
            bool originalModePose = actor.Tag == 0x6a6e4f62 && poseSource == "original-saved-rail-and-mode-config";
            bool retainedLegacyPose = existing && attachment is not null &&
                (originalModePose || poseSource == "original serialized scenery pose; native coordinate retained independently") &&
                attachment["trackside"] is null''')
