"""Resolve sealed Windows runtime scenes from local content before opening the shell."""

add("PreparedRuntimeScenes98.cs")

edit("Program.cs", '''            if (shellMode)
                Assets.AssetLoader.ApplyDesktopLocalContentAtStartup98(assetsDir, stateDir);
            using var window = new TrainzLabWindow(new EngineOptions''', '''            if (shellMode)
            {
                Assets.AssetLoader.ApplyDesktopLocalContentAtStartup98(assetsDir, stateDir);
                assetsDir = PreparedRuntimeScenes98.Resolve(assetsDir, stateDir);
            }
            using var window = new TrainzLabWindow(new EngineOptions''')

edit("TrainzLabWindow.Browser93.cs", '''            _importedStatus98 = "Copy a .tlkuid package or a prepared map or profile ZIP or folder here. Restart TrainzLab.";''',
'''            _importedStatus98 = "Copy a .tlkuid package or prepared map or profile here. For a prepared runtime scene, place its folder in prepared-scenes. Restart TrainzLab to apply changes.";''')
edit("TrainzLabWindow.Browser93.cs", '''            Directory.CreateDirectory(inbox);
            using var folder''', '''            Directory.CreateDirectory(Path.Combine(inbox, "prepared-scenes"));
            using var folder''')

edit("SessionSnapshot.cs", '''    public string? AuthoredTerrainSha256 { get; set; }
}''', '''    public string? AuthoredTerrainSha256 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PreparedRuntimeSceneSha256 { get; set; }
}''')
edit("SessionSnapshot.cs", '''            AuthoredTerrainSha256 = assets.AuthoredTerrain?.Sha256,
        };''', '''            AuthoredTerrainSha256 = assets.AuthoredTerrain?.Sha256,
            PreparedRuntimeSceneSha256 = PreparedRuntimeScenes98.SceneDigest(assets.AssetsDir, assets.MapId),
        };''')
edit("SessionSnapshot.cs", '''        SnapshotIdentity got = doc.Identity;
        if(got.RouteQuickDrive115!=expected.RouteQuickDrive115)''', '''        SnapshotIdentity got = doc.Identity;
        if (got.PreparedRuntimeSceneSha256 != expected.PreparedRuntimeSceneSha256)
        {
            error = "Snapshot prepared runtime scene fingerprint mismatch";
            return false;
        }
        if(got.RouteQuickDrive115!=expected.RouteQuickDrive115)''')
