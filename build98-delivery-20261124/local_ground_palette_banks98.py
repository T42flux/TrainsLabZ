"""Draw additional authored terrain extents with the active GPU's native sampler capacity."""

add("GroundPaletteBankBindings98.cs")

edit("LocalKuidAddons98.cs", "    internal HashSet<(int Width, int Height)>? PaintExtents98;\n", "")
edit("LocalKuidAddons98.cs", '''            if (!startup)
            {
                if (ground is null || ground.Palette.Count == 0)
                    throw new InvalidDataException("The route has no ground palette.");
                // Every available local brush can be used on the same board. Reserve an
                // array extent on admission, before a later paint operation can need it.
                var extents = loaded.PaintExtents98 ??= ground.Palette
                    .Select(path => (textures[path].Width, textures[path].Height)).ToHashSet();
                var size = (image.Width, image.Height);
                if (extents.Count >= 2 && !extents.Contains(size))
                    throw new InvalidDataException($"The route already uses both terrain texture arrays at other sizes ({image.Width}x{image.Height} requested).");
                extents.Add(size);
            }''', '''            if (!startup && (ground is null || ground.Palette.Count == 0))
                throw new InvalidDataException("The route has no ground palette.");''')

edit("Texture.cs", '''    internal Texture2DArray? ExtraGroundPalette98 { get; set; }
    internal Texture2DArray? GroundPaletteRemap98 { get; set; }''', '''    internal IReadOnlyList<Texture2DArray>? AdditionalGroundPalettes98 { get; set; }
    internal Texture2DArray? ExtraGroundPalette98 => AdditionalGroundPalettes98?[0];
    internal Texture2DArray? GroundPaletteRemap98 { get; set; }''')
edit("Texture.cs", '''        ExtraGroundPalette98?.Dispose();
        ExtraGroundPalette98 = null;''', '''        var banks = AdditionalGroundPalettes98;
        AdditionalGroundPalettes98 = null;
        if (banks is not null)
            foreach (var bank in banks)
                bank.Dispose();''')

edit("Scene.GroundPaletteSizes98.cs", '''        var images = ground.Palette.Select(path => textures[path]).ToArray();
        var sizes = images.GroupBy(image => (image.Width, image.Height)).ToArray();
        if (sizes.Length is < 1 or > 2)
            throw new InvalidDataException("A ground palette needs one or two texture sizes.");

        Texture2DArray? primary = null, extra = null, remap = null;
        try
        {
            primary = UploadGroup(sizes[0]);
            if (sizes.Length == 1)
                return primary;

            extra = UploadGroup(sizes[1]);
            var lookup = new byte[checked(images.Length * 4)];
            int primaryLayer = 0, extraLayer = 0;
            for (int i = 0; i < images.Length; i++)
            {
                bool isExtra = (images[i].Width, images[i].Height) != sizes[0].Key;
                int index = isExtra ? extraLayer++ : primaryLayer++;
                lookup[i * 4] = checked((byte)(index & 255));
                lookup[i * 4 + 1] = checked((byte)(index >> 8));
                lookup[i * 4 + 2] = isExtra ? (byte)1 : (byte)0;
            }

            remap = new Texture2DArray(images.Length, 1, 1, TextureMinFilter.Nearest,
                TextureMagFilter.Nearest, mipmaps: false, repeat: false);
            remap.UploadLayer97f11(0, lookup, transferPixels: true, generateMipmaps: false);
            primary.ExtraGroundPalette98 = extra;
            primary.GroundPaletteRemap98 = remap;
            return primary;
        }
        catch
        {
            remap?.Dispose();
            extra?.Dispose();
            primary?.Dispose();
            throw;
        }
    }

    private static Texture2DArray UploadGroup(IGrouping<(int Width, int Height), TextureImage> size)
    {
        var sources = size.ToArray();
        var array = new Texture2DArray(size.Key.Width, size.Key.Height, sources.Length,''', '''        var sizes = ground.Palette.Select((path, palette) => (Image: textures[path], Palette: palette))
            .GroupBy(row => (row.Image.Width, row.Image.Height))
            .Select(group => (Extent: group.Key, Entries: group.ToArray())).ToArray();
        if (sizes.Length == 0)
            throw new InvalidDataException("The terrain has no texture palette.");
        if (sizes.Length == 1)
            return UploadGroup(sizes[0].Entries.Select(row => row.Image).ToArray());

        // Queue the limit check before queuing any of the allocations on a cold scene load.
        GpuUploadQueue.Run(() =>
        {
            GroundPaletteBankBindings98.RequireCapacity(sizes.Length, GroundPaletteBankBindings98.Capacity());
            int maximum = GL.GetInteger(GetPName.MaxTextureSize);
            if (ground.Palette.Count > maximum)
                throw new NotSupportedException($"The terrain palette needs {ground.Palette.Count} index texels; this graphics context supports {maximum} per row.");
            foreach (var size in sizes)
                if (size.Extent.Width > maximum || size.Extent.Height > maximum)
                    throw new NotSupportedException($"The terrain needs a {size.Extent.Width}x{size.Extent.Height} texture; this graphics context supports up to {maximum} pixels per side.");
        });

        // Each layer remains in a native-sized array. The lookup only maps render indices;
        // the route's authored references, blend weights and UVs are independent of the bank order.
        var banks = new List<Texture2DArray>(sizes.Length);
        Texture2DArray? remap = null;
        try
        {
            var lookup = new byte[checked(ground.Palette.Count * 4)];
            for (int bank = 0; bank < sizes.Length; bank++)
            {
                var rows = sizes[bank].Entries;
                for (int layer = 0; layer < rows.Length; layer++)
                {
                    int offset = rows[layer].Palette * 4;
                    lookup[offset] = checked((byte)(layer & 255));
                    lookup[offset + 1] = checked((byte)(layer >> 8));
                    lookup[offset + 2] = checked((byte)bank);
                }
                banks.Add(UploadGroup(rows.Select(row => row.Image).ToArray()));
            }

            remap = new Texture2DArray(ground.Palette.Count, 1, 1, TextureMinFilter.Nearest,
                TextureMagFilter.Nearest, mipmaps: false, repeat: false);
            remap.UploadLayer97f11(0, lookup, transferPixels: true, generateMipmaps: false);
            var primary = banks[0];
            primary.AdditionalGroundPalettes98 = banks.GetRange(1, banks.Count - 1);
            primary.GroundPaletteRemap98 = remap;
            return primary;
        }
        catch
        {
            remap?.Dispose();
            foreach (var bank in banks)
                bank.Dispose();
            throw;
        }
    }

    private static Texture2DArray UploadGroup(TextureImage[] sources)
    {
        var size = sources[0];
        var array = new Texture2DArray(size.Width, size.Height, sources.Length,''')

edit("Renderer.cs", '''uniform sampler2DArray uGroundExtraPalette98;
uniform sampler2DArray uGroundPaletteRemap98;''', '''uniform sampler2DArray uGroundExtraPalette98;
/* GROUND_EXTENT_BANK_DECLARATIONS_98 */
uniform sampler2DArray uGroundPaletteRemap98;''')
edit("Renderer.cs", '''    return entry.b == 0 ? textureGrad(uGroundArray, coords, dx, dy).rgb
                        : textureGrad(uGroundExtraPalette98, coords, dx, dy).rgb;''', '''    if (entry.b == 0) return textureGrad(uGroundArray, coords, dx, dy).rgb;
    if (entry.b == 1) return textureGrad(uGroundExtraPalette98, coords, dx, dy).rgb;
/* GROUND_EXTENT_BANK_CASES_98 */
    return vec3(0.0);''')
edit("Renderer.cs", '''        _shader = new Shader(StockBumpShader98.Vertex(VertexSource), StockBumpShader98.Fragment(FragmentSource));''', '''        int groundPaletteBanks = GroundPaletteBankBindings98.Capacity();
        string fragment = GroundPaletteBankBindings98.ExpandFragment(FragmentSource, groundPaletteBanks);
        _shader = new Shader(StockBumpShader98.Vertex(VertexSource), StockBumpShader98.Fragment(fragment));''')
edit("Renderer.cs", '''        _shader.SetInt("uGroundArray", 1);
        _shader.SetInt("uGroundExtraPalette98", 11);''', '''        for (int bank = 0; bank < groundPaletteBanks; bank++)
            _shader.SetInt(GroundPaletteBankBindings98.Sampler(bank),
                (int)GroundPaletteBankBindings98.Unit(bank) - (int)TextureUnit.Texture0);''')
edit("Renderer.cs", '''            scene.GroundArray!.Bind(TextureUnit.Texture1);
            scene.GroundWeights!.Bind(TextureUnit.Texture2);
            scene.GroundArray.ExtraGroundPalette98?.Bind(TextureUnit.Texture11);
            scene.GroundArray.GroundPaletteRemap98?.Bind(TextureUnit.Texture12);''', '''            scene.GroundArray!.Bind(GroundPaletteBankBindings98.Unit(0));
            scene.GroundWeights!.Bind(TextureUnit.Texture2);
            if (scene.GroundArray.AdditionalGroundPalettes98 is { } banks)
                for (int i = 0; i < banks.Count; i++)
                    banks[i].Bind(GroundPaletteBankBindings98.Unit(i + 1));
            scene.GroundArray.GroundPaletteRemap98?.Bind(TextureUnit.Texture12);''')
