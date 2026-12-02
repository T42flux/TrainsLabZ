"""Admit sealed route companion archives through the existing local content installer."""

add("PreparedRuntimeSceneCompanions98.cs")

edit("PreparedRuntimeScenes98.cs", "Dictionary<string, string> Files, string[] Editors, string? SourceRegistry);",
     "Dictionary<string, string> Files, string[] Editors, string? SourceRegistry, HashSet<string> Companions);")
edit("PreparedRuntimeScenes98.cs", "return new(folder, map, kuid, Hash(receipt), files, editors, sourceRegistry);",
     "return new(folder, map, kuid, Hash(receipt), files, editors, sourceRegistry, CompanionMembers98(row, prefix, files));")
edit("PreparedRuntimeScenes98.cs", "if (!File.Exists(Member(stock, file.Key)) && !descriptors.ContainsKey(file.Key))",
     "if (!package.Companions.Contains(file.Key) && !File.Exists(Member(stock, file.Key)) && !descriptors.ContainsKey(file.Key))")
edit("PreparedRuntimeScenes98.cs", 'throw new InvalidDataException("The prepared scene view differs from its release inputs.");\n        return target;',
     'throw new InvalidDataException("The prepared scene view differs from its release inputs.");\n        QueueCompanions98(inbox, packages);\n        return target;')
edit("Program.cs", """                Assets.AssetLoader.ApplyDesktopLocalContentAtStartup98(assetsDir, stateDir);
                assetsDir = PreparedRuntimeScenes98.Resolve(assetsDir, stateDir);""",
     """                assetsDir = PreparedRuntimeScenes98.Resolve(assetsDir, stateDir);
                Assets.AssetLoader.ApplyDesktopLocalContentAtStartup98(assetsDir, stateDir);""")
