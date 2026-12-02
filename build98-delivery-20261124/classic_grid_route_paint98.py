"""Validate the explicit Classic Grid fallback in portable route paint."""

edit("AssetLoader.ExternalRouteGround98.cs", '''            string wire = entry.GetProperty("wireKuid").GetString()!;
            var image = entry.GetProperty("diffuse");''', '''            string wire = entry.GetProperty("wireKuid").GetString()!;
            string? binding = entry.TryGetProperty("bindingKuid", out var bound) && bound.ValueKind == JsonValueKind.String
                ? bound.GetString() : null;
            bool gridFallback = wire == "-25:1115:127" && binding == "-1:6270:127";
            bool hasReason = entry.TryGetProperty("bindingReason", out var reason);
            if (gridFallback != hasReason || (hasReason &&
                (reason.ValueKind != JsonValueKind.String || reason.GetString() != "classic-grid-stock-fallback")))
                throw new InvalidDataException("Invalid Classic Grid paint binding reason.");
            var image = entry.GetProperty("diffuse");''')

edit("AssetLoader.ExternalRouteGround98.cs", '''                if ((uint)material >= (uint)materials.Count || materials[material].Texture != texture ||
                    !textures.TryGetValue(texture, out var installed) ||''', '''                if ((uint)material >= (uint)materials.Count || materials[material].Texture != texture ||
                    (gridFallback && materials[material].Name != "ground.6270_grid") ||
                    !textures.TryGetValue(texture, out var installed) ||''')

edit("AssetLoader.ExternalRouteGround98.cs", '''            const string texturePrefix = "addons/textures/";
            if (!LocalTexturePath98(texture) ||''', '''            if (gridFallback)
                throw new InvalidDataException("Classic Grid fallback requires the installed stock material.");
            const string texturePrefix = "addons/textures/";
            if (!LocalTexturePath98(texture) ||''')
