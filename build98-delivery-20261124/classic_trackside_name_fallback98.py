"""Read legacy trackside names with the existing two-field metadata helper."""
edit("ClassicStaticScenery98.cs", '''                : FirstText(config, "username", "name", "asset-filename");
            string name = authoredName ?? key.ToString();''',
     '''                : FirstText(config, "username", "name") ?? Text(config, "asset-filename");
            string name = authoredName is { Length: > 0 } ? authoredName : key.ToString();''')
