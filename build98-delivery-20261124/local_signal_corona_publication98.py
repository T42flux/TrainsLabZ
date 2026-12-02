"""Publish the validated non-material images referenced by admitted local signals."""

edit("LocalKuidPackages98.cs",
     """            var textureMembers = previewMaterials.Select(material => material.Texture)
                .Where(LocalTexturePath98).Select(texture => texture!["addons/".Length..])""",
     """            var textureReferences = previewMaterials.Select(material => material.Texture);
#if TRAINZLAB_SURVEYOR_90S1
            textureReferences = textureReferences.Concat(preview.Trackside.Values
                .SelectMany(entry => entry.LocalSignal98?.Lamps ?? [])
                .Select(lamp => lamp.Texture));
#endif
            var textureMembers = textureReferences.Where(LocalTexturePath98)
                .Select(texture => texture!["addons/".Length..])""")
