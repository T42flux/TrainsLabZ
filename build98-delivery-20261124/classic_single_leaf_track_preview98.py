"""Admit a rigid Classic track leaf with a verified identical preview alias."""

edit("ClassicSourceSplines98.cs", '''
            if (config.GetValueOrDefault("track") is not Dictionary<string, object> { Count: 2 } track ||
                track.GetValueOrDefault("track-lod-tree") is not Dictionary<string, object> { Count: 1 } tree ||
                !track.TryGetValue("mesh-length", out var length) || Text(tree, "mesh") is not { Length: > 0 } slot ||
                config.GetValueOrDefault("mesh-table") is not Dictionary<string, object> { Count: 1 } table ||
                table.GetValueOrDefault(slot.ToLowerInvariant()) is not Dictionary<string, object> mesh ||
                mesh.Keys.Any(field => field is not ("mesh" or "auto-create")) ||
                Reference(mesh, "mesh") is not { } reference)
                throw new InvalidDataException("Classic track needs a single track-lod-tree mesh leaf and one rigid mesh-table slot.");
            if (mesh.ContainsKey("auto-create")) _ = Integer(mesh, "auto-create");
''', '''
            const string crossSection = "adjust-cross-section-to-ground";
            const string previewSlot = "preview-mesh";
            if (config.GetValueOrDefault("track") is not Dictionary<string, object> track ||
                track.Keys.Any(field => field is not ("mesh-length" or "track-lod-tree" or crossSection)) ||
                track.GetValueOrDefault("track-lod-tree") is not Dictionary<string, object> { Count: 1 } tree ||
                !track.TryGetValue("mesh-length", out var length) || Text(tree, "mesh") is not { Length: > 0 } slot ||
                config.GetValueOrDefault("mesh-table") is not Dictionary<string, object> table ||
                table.GetValueOrDefault(slot.ToLowerInvariant()) is not Dictionary<string, object> mesh ||
                mesh.Keys.Any(field => field is not ("mesh" or "auto-create")) ||
                Reference(mesh, "mesh") is not { } reference)
                throw new InvalidDataException("Classic track needs a single track-lod-tree mesh leaf and one rigid mesh-table slot.");
            if (track.TryGetValue(crossSection, out var deformation) && Number(deformation, "track/" + crossSection) != 0f)
                throw new InvalidDataException("Classic track cross-section ground deformation requires its own runtime support.");
            int? autoCreate = mesh.ContainsKey("auto-create") ? Integer(mesh, "auto-create") : null;
            if (table.Count != 1 &&
                (table.Count != 2 || slot.Equals(previewSlot, StringComparison.OrdinalIgnoreCase) ||
                 table.GetValueOrDefault(previewSlot) is not Dictionary<string, object> preview ||
                 preview.Keys.Any(field => field is not ("mesh" or "auto-create")) ||
                 Reference(preview, "mesh") != reference ||
                 (preview.ContainsKey("auto-create") ? Integer(preview, "auto-create") : (int?)null) != autoCreate))
                throw new InvalidDataException("Classic track's extra mesh slot must be an identical preview mesh.");
''')
