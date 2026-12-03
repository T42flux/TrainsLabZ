"""Preserve the exact moving-Carz texture opacity in the world draw."""

edit("ClassicCarzWorldDraw98.cs", '''    private Dictionary<string, Texture>? _carzTextures98;
''', '''    private Dictionary<string, (Texture Texture, bool HasFractionalAlpha)>? _carzTextures98;
''')

edit("ClassicCarzWorldDraw98.cs", '''        if (!_carzTextures98.TryGetValue(row.Texture, out var texture))
        {
            var image = ImageResult.FromMemory(source.Texture.ToArray(), ColorComponents.RedGreenBlueAlpha);
            bool hasAlpha = false;
            for (int i = 3; i < image.Data.Length && !hasAlpha; i += 4)
                hasAlpha = image.Data[i] != byte.MaxValue;
            texture = new Texture(new TextureImage
            {
                Path = row.Texture, Width = image.Width, Height = image.Height, Rgba = image.Data, HasAlpha = hasAlpha
            }, deferGpuUpload: true);
            _carzTextures98.Add(row.Texture, texture);
            _textures.Add(texture);
        }
        var color = new Vector4(row.BaseColor[0], row.BaseColor[1], row.BaseColor[2], row.BaseColor[3]);
        material = new SceneMaterial
        {
            Id = row.Id, Name = row.Name, Texture = texture, BaseColor = color, DoubleSided = row.DoubleSided,
            Blend = color.W < 1f, AlphaCut = texture.HasAlpha && color.W >= 1f, AmbientOnly98 = ambientOnly
        };
''', '''        if (!_carzTextures98.TryGetValue(row.Texture, out var cached))
        {
            var image = ImageResult.FromMemory(source.Texture.ToArray(), ColorComponents.RedGreenBlueAlpha);
            bool hasAlpha = false, hasFractionalAlpha = false;
            for (int i = 3; i < image.Data.Length && !hasFractionalAlpha; i += 4)
            {
                byte alpha = image.Data[i];
                hasAlpha |= alpha != byte.MaxValue;
                hasFractionalAlpha = alpha is > 0 and < byte.MaxValue;
            }
            var texture = new Texture(new TextureImage
            {
                Path = row.Texture, Width = image.Width, Height = image.Height, Rgba = image.Data, HasAlpha = hasAlpha
            }, deferGpuUpload: true);
            cached = (texture, hasFractionalAlpha);
            _carzTextures98.Add(row.Texture, cached);
            _textures.Add(texture);
        }
        var color = new Vector4(row.BaseColor[0], row.BaseColor[1], row.BaseColor[2], row.BaseColor[3]);
        // The native material selects texture opacity independently of the mesh opacity.
        bool blend = color.W < 1f || cached.HasFractionalAlpha;
        material = new SceneMaterial
        {
            Id = row.Id, Name = row.Name, Texture = cached.Texture, BaseColor = color, DoubleSided = row.DoubleSided,
            Blend = blend, AlphaCut = cached.Texture.HasAlpha && !blend, AmbientOnly98 = ambientOnly
        };
''')

edit("ClassicCarzWorldDraw98.cs", '''                if (!debugFlat && part.Opacity < 1f) _carzBlendedParts98.Add(submission);
''', '''                if (!debugFlat && (material.Blend || part.Opacity < 1f)) _carzBlendedParts98.Add(submission);
''')
