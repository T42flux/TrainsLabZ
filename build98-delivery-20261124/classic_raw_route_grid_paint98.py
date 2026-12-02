"""Bind the original Classic Grid paint during raw route preparation."""

edit("ClassicRawRoutePaintProviders98.cs", '''    internal sealed record RoutePaint98(string Texture, byte[] Png, string Name, int? BaseMaterial, object? Source);
    private const string LocalPaintPrefix''', '''    internal sealed record RoutePaint98(string Texture, byte[] Png, string Name, int? BaseMaterial, object? Source,
        string? MaterialName = null);
    private const string ClassicGridWire98 = "-25:1115:127";
    private const string ClassicGridStock98 = "-1:6270:127";
    private const string ClassicGridRgbaSha256 = "d54da73fe0a38fd09d1dc310eaf8807117505a0eb61d10a137c28a77b29d41a8";
    private const string LocalPaintPrefix''')

edit("ClassicRawRoutePaintProviders98.cs", '''        var installed = InstalledPaint(stock);
        var missing = terrain.PaintResources.Keys.Where(key => !installed.ContainsKey(key) && !sources.ContainsKey(key)).ToArray();''', '''        var installed = InstalledPaint(stock);
        string Binding(string key) =>
            key == ClassicGridWire98 && !installed.ContainsKey(key) && !sources.ContainsKey(key) &&
            installed.TryGetValue(ClassicGridStock98, out var grid) && grid.BaseMaterial.HasValue
                ? ClassicGridStock98 : key;
        var missing = terrain.PaintResources.Keys.Where(key => !installed.ContainsKey(Binding(key)) && !sources.ContainsKey(key)).ToArray();''')

edit("ClassicRawRoutePaintProviders98.cs", '''            RoutePaint98 paint = installed.TryGetValue(key, out var stockEntry)''', '''            string binding = Binding(key);
            RoutePaint98 paint = installed.TryGetValue(binding, out var stockEntry)''')

edit("ClassicRawRoutePaintProviders98.cs", '''            rows.Add(paint.Source is null
                ? new { wireKuid = key, bindingKuid = key, name = paint.Name, diffuse = image, baseMaterialId = paint.BaseMaterial }
                : new { wireKuid = key, bindingKuid = key, name = paint.Name, diffuse = image, variants = new Dictionary<string, object>(),
                    selector = (object?)null, cdp = paint.Source, decodedTextures = new Dictionary<string, object> { [paint.Texture] = image } });''', '''            if (binding != key)
            {
                VerifyClassicGridPaint98(paint, size);
                rows.Add(new { wireKuid = key, bindingKuid = binding, bindingReason = "classic-grid-stock-fallback",
                    name = paint.MaterialName, diffuse = image, baseMaterialId = paint.BaseMaterial });
            }
            else
                rows.Add(paint.Source is null
                    ? new { wireKuid = key, bindingKuid = key, name = paint.Name, diffuse = image, baseMaterialId = paint.BaseMaterial }
                    : new { wireKuid = key, bindingKuid = key, name = paint.Name, diffuse = image, variants = new Dictionary<string, object>(),
                        selector = (object?)null, cdp = paint.Source, decodedTextures = new Dictionary<string, object> { [paint.Texture] = image } });''')

edit("ClassicRawRoutePaintProviders98.cs", '''            rows.Add(identity, new(texture, [], identity, id, null));''', '''            string? materialName = identity == ClassicGridStock98 &&
                catalogue[id].TryGetProperty("name", out var named) && named.ValueKind == JsonValueKind.String
                    ? named.GetString() : null;
            rows.Add(identity, new(texture, [], identity, id, null, materialName));''')

edit("ClassicRawRoutePaintProviders98.cs", '''    private static (int Width, int Height) ReadPaintDimensions(byte[] png)''', '''    private static void VerifyClassicGridPaint98(RoutePaint98 paint, (int Width, int Height) size)
    {
        if (paint.MaterialName != "ground.6270_grid" || size != (128, 128))
            throw new InvalidDataException("Installed Classic Grid differs from the verified stock paint.");
        var rgba = StbImageSharp.ImageResult.FromMemory(paint.Png, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        if ((rgba.Width, rgba.Height) != size || NativeBytes.Hash(rgba.Data) != ClassicGridRgbaSha256)
            throw new InvalidDataException("Installed Classic Grid pixels differ from the verified stock paint.");
    }

    private static (int Width, int Height) ReadPaintDimensions(byte[] png)''')
