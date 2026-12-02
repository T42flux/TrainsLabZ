"""Use the config identity of the actual installed emitter bank on Classic maps."""

edit("Scene.Lighting.cs", """        Load(doc.RootElement,"signals",signals,scene.Assets.AssetsDir);""", """        string? supplementalDefinitions98 = null;
        Load(doc.RootElement,"signals",signals,scene.Assets.AssetsDir);""")
edit("Scene.Lighting.cs", """            Load(source98.RootElement,"signals",signals,Path.GetDirectoryName(catalogue98)!);""", """            Load(source98.RootElement,"signals",signals,Path.GetDirectoryName(catalogue98)!);
            supplementalDefinitions98 = Path.Combine(Path.GetDirectoryName(supplemental98)!, "signal-defaults.json");""")
edit("Scene.Lighting.cs", """LoadClassicMounts98(doc.RootElement.GetProperty("signals"))""",
    """LoadClassicMounts98(doc.RootElement.GetProperty("signals"), supplementalDefinitions98)""")
edit("SceneLightingSystem.ClassicMounts98.cs", """private void LoadClassicMounts98(JsonElement signalAssets)""",
    """private void LoadClassicMounts98(JsonElement signalAssets, string? supplement)""")
edit("SceneLightingSystem.ClassicMounts98.cs", """        foreach (var property in joins.EnumerateObject())""",
    """        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in signalAssets.EnumerateObject())
            if (row.Value.TryGetProperty("configSha256", out var pin) && pin.GetString() is string digest)
                hashes[row.Name] = digest;
        if (supplement != null && File.Exists(supplement))
        {
            using var bank = JsonDocument.Parse(File.ReadAllBytes(supplement));
            foreach (var row in bank.RootElement.GetProperty("assets").EnumerateObject())
                if (signals.ContainsKey(row.Name))
                    hashes[row.Name] = row.Value.GetProperty("config").GetProperty("sha256").GetString()!;
        }
        foreach (var property in joins.EnumerateObject())""")
edit("SceneLightingSystem.ClassicMounts98.cs", """            if (!legacy && signalAssets.TryGetProperty(kuid, out var definition))
                expected = definition.GetProperty("configSha256").GetString();""", """            if (!legacy) hashes.TryGetValue(kuid, out expected);""")
