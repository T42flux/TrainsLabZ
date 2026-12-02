"""Read verified imported signal mounts and integrate the stock input fixes."""

import json

edit("Scene.Lighting.cs", "public sealed class SceneLightingSystem", "public sealed partial class SceneLightingSystem")
add("SceneLightingSystem.ClassicMounts98.cs")
edit("Scene.Lighting.cs", "        if(edited is not null)\n        {", """        if(edited is null) LoadClassicMounts98(doc.RootElement.GetProperty("signals"));
        if(edited is not null)
        {""")
edit("Scene.Lighting.cs", """                    scene.Assets.MapId, scene.Assets.NativeRemainingPlan93?.Scenery, info);""",
    """                    scene.Assets.MapId, scene.Assets.NativeRemainingPlan93?.Scenery, info);
                if(placement < 0 && scene.Assets.NativeRemainingPlan93?.Scenery is null)
                    foreach(string alias in info.RecordIds)
                        if(instances.TryGetValue(alias,out var mount) && mount.Kuid == info.Kuid)
                        { placement=mount.Placement; break; }""")

# The built-in legacy emitter definitions correspond to these original configs.
# Keep the version check with their existing shared data, outside route code.
evidence = json.loads((patch_path.parent / "driver-mode0-signal-source-r479.json").read_bytes())
hashes = "\n".join('        ["%s"] = "%s",' % (key, row["configSha256"])
                   for key, row in sorted(evidence["assets"].items()))
edit("SceneLightingSystem.ClassicMounts98.cs", "        // Original mode-0 emitter config identities.", hashes)
exec(compile((patch_path.parent / "r667_stock_bug_sweep98.py").read_bytes(), "r667_stock_bug_sweep98.py", "exec"))
