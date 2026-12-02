"""Keep an unsupported Surveyor palette out of the native source and its undo journal."""

edit("GroundPaletteBankBindings98.cs", '''    internal static TextureUnit Unit(int bank) => bank switch''', '''    internal static int MaximumExtent() => GL.GetInteger(GetPName.MaxTextureSize);

    internal static void RequireTextureExtent(int width, int height, int maximum)
    {
        if (width > maximum || height > maximum)
            throw new NotSupportedException($"The terrain needs a {width}x{height} texture; this graphics context supports up to {maximum} pixels per side.");
    }

    internal static TextureUnit Unit(int bank) => bank switch''')
edit("Scene.GroundPaletteSizes98.cs", '''        if (sizes.Length == 1)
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
        });''', '''        // Queue the limit check before queuing any of the allocations on a cold scene load.
        GpuUploadQueue.Run(() =>
        {
            int maximum = GroundPaletteBankBindings98.MaximumExtent();
            if (sizes.Length > 1)
            {
                GroundPaletteBankBindings98.RequireCapacity(sizes.Length, GroundPaletteBankBindings98.Capacity());
                if (ground.Palette.Count > maximum)
                    throw new NotSupportedException($"The terrain palette needs {ground.Palette.Count} index texels; this graphics context supports {maximum} per row.");
            }
            foreach (var size in sizes)
                GroundPaletteBankBindings98.RequireTextureExtent(size.Extent.Width, size.Extent.Height, maximum);
        });
        if (sizes.Length == 1)
            return UploadGroup(sizes[0].Entries.Select(row => row.Image).ToArray());''')

edit("SurveyorGroundTextures18.cs", '''    public string? TexturePath94(SurveyorNativeKuid key)''', '''    private (int Banks, int MaxSide)? _groundCapacity98;

    internal void BindGroundCapacity98(int banks, int maxSide)
    {
        var available = (_available97f1 ?? _sharedTextures98).Values.Select(row => row.Texture);
        var extents = PaintExtents98(_assets.Ground!.Palette.Concat(available));
        _groundCapacity98 = FitsGroundExtents98(extents, banks, maxSide) ? null : (banks, maxSide);
    }

    internal void RequireGroundCapacity98(SurveyorNativeGround candidate, TerrainData terrain)
    {
        if (_groundCapacity98 is not { } limit) return;

        // A board palette can keep unused slots. Only the resolved candidate can
        // rule out a full replacement that removes an old extent from use.
        IEnumerable<string?> paths = candidate.Sections.SelectMany(section => candidate.PaletteAt(section.X, section.Y))
            .Where(key => key.HasValue).Select(key => TexturePath94(key.GetValueOrDefault()));
        var original = _assets.Ground!.Palette;
        var possible = PaintExtents98(paths.Concat(_available97f1 is null ? original : original.Take(1)));
        if (FitsGroundExtents98(possible, limit.Banks, limit.MaxSide)) return;

        var required = PaintExtents98(Build(candidate, terrain).Palette);
        GroundPaletteBankBindings98.RequireCapacity(required.Count, limit.Banks);
        foreach (var (width, height) in required)
            GroundPaletteBankBindings98.RequireTextureExtent(width, height, limit.MaxSide);
    }

    private HashSet<(int Width, int Height)> PaintExtents98(IEnumerable<string?> paths) => paths
        .OfType<string>().Distinct(StringComparer.Ordinal)
        .Select(path => _assets.Textures.GetValueOrDefault(path)).OfType<TextureImage>()
        .Select(image => (image.Width, image.Height)).ToHashSet();

    private static bool FitsGroundExtents98(HashSet<(int Width, int Height)> extents, int banks, int maxSide) =>
        extents.Count <= banks && extents.All(size => size.Width <= maxSide && size.Height <= maxSide);

    public string? TexturePath94(SurveyorNativeKuid key)''')

edit("SurveyorTerrainController.cs", '''            _scene.Publish(snapshot,revision);_ground=candidate;''', '''            _materials18?.RequireGroundCapacity98(candidate, snapshot.Terrain);
            _scene.Publish(snapshot,revision);_ground=candidate;''')

edit("SurveyorEditorSession.cs", '''    _groundTextures18=new(new SurveyorNativeGround(originalGround),actualScene.Assets);_terrain.BindMaterialOwner18(_groundTextures18);_groundPublication18=_owners21.Own(new SurveyorGroundPublication21(actualScene,_groundTextures18));''', '''    _groundTextures18 = new(new SurveyorNativeGround(originalGround), actualScene.Assets);
    if (actualScene.GroundArray is not null)
        _groundTextures18.BindGroundCapacity98(GroundPaletteBankBindings98.Capacity(),
            GroundPaletteBankBindings98.MaximumExtent());
    _terrain.BindMaterialOwner18(_groundTextures18);
    _groundPublication18 = _owners21.Own(new SurveyorGroundPublication21(actualScene, _groundTextures18));''')
