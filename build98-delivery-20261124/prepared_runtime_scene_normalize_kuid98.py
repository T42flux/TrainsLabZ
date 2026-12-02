"""Keep the legacy and exact spellings of the same stock route KUID from colliding."""

edit("PreparedRuntimeScenes98.cs", '''            if (doc.RootElement.TryGetProperty("sourceRoute", out var source) && source.ValueKind == JsonValueKind.Object &&
                source.TryGetProperty("kuid", out var kuid) && kuid.ValueKind == JsonValueKind.String)
                result.Add(kuid.GetString()!);''', '''            if (!doc.RootElement.TryGetProperty("sourceRoute", out var source)) continue;
            if (source.ValueKind == JsonValueKind.Object && source.TryGetProperty("kuid", out var kuid))
                source = kuid;
            if (source.ValueKind != JsonValueKind.String) continue;
            string text = source.GetString()!;
            if (!text.StartsWith('<') && text.Count(character => character == ':') == 1)
                text += ":0";
            if (PartitionedNativeProfileImports98.InstalledRouteIdentity(text) is { } exact)
                result.Add(exact);''')
