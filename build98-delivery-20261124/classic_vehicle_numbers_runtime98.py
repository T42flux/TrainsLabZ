"""Bind verified Classic TrainCar number surfaces to the live running number."""

add("PreparedVehicleNumbers98.cs")
add("Scene.VehicleNumbers98.cs")

edit("ClassicSourceGroundTextures98.cs",
    '''    private static Image DecodeImage(string path, byte[] bytes)''',
    '''    internal static TextureImage ReadVehicleNumberGlyph98(string path, byte[] bytes)
    {
        var image = DecodeImage(path, bytes);
        return new() { Path = path, Width = image.Width, Height = image.Height, Rgba = image.Pixels,
            HasAlpha = image.HasAlpha };
    }

    private static Image DecodeImage(string path, byte[] bytes)''')

edit("ClassicSourceVehicleMaterials98.cs",
    '''    internal VehicleMaterial AddVehicle(ReadOnlySpan<byte> material, string meshPath)''',
    '''    internal static PreparedVehicleNumbers98.Surface? ReadNumberSurface98(ReadOnlySpan<byte> material,
        string meshPath, int fontCount)
    {
        var reader = new MaterialReader(material, meshPath);
        var (name, kind, version) = ReadName(ref reader);
        var terms = ReadTerms(ref reader, version);
        if (terms.Count > 32) throw reader.Invalid("invalid number surface material binding count for " + name);
        PreparedVehicleNumbers98.Surface? result = null;
        for (int i = 0; i < terms.Count; i++)
        {
            var binding = ReadBinding(ref reader);
            if (PreparedVehicleNumbers98.Match(binding.Reference, fontCount) is not { } surface) continue;
            if (kind != "onetex" || terms.Count != 1 || binding.Role != 1 || binding.Amount != 1)
                throw reader.Invalid("unsupported authored number surface material " + name);
            result = surface;
        }
        if (!reader.End) throw reader.Invalid("unexpected trailing number surface material bytes");
        return result;
    }

    internal VehicleMaterial AddVehicle(ReadOnlySpan<byte> material, string meshPath)''')

edit("PreparedLocalVehicles98.cs",
    '''    internal PreparedElectricAudio98? ElectricAudio { get; init; }''',
    '''    internal PreparedElectricAudio98? ElectricAudio { get; init; }
    internal PreparedVehicleNumbers98? AlphaNumbers98 { get; init; }''')

edit("PreparedLocalVehicles98.cs",
    '''        if (electric && !scriptedElectricLamps && fields.Any(field => field.Name is "fonts" or "fonts-path"))
            throw new InvalidDataException("Prepared electric requires an authored TrainCar alpha number receiver.");''',
    '''        var alphaNumbers = electric ? PreparedVehicleNumbers98.Read(directory, row, config, meshes, meshBase) : null;''')

edit("PreparedLocalVehicles98.cs",
    '''            ElectricAudio = electric ? PreparedElectricAudio98.Read(directory, row, config) : null,''',
    '''            AlphaNumbers98 = alphaNumbers,
            ElectricAudio = electric ? PreparedElectricAudio98.Read(directory, row, config) : null,''')

edit("Scene.cs",
    '''    public Texture? Texture { get; init; }
    public Vector4 BaseColor { get; init; } = Vector4.One;''',
    '''    private Texture? _texture;
    public Texture? Texture { get => _texture; init => _texture = value; }
    internal SceneMaterial WithNumberTexture98(Texture texture)
    {
        var material = (SceneMaterial)MemberwiseClone();
        material._texture = texture;
        material._alphaCut = TextureAlphaIsOpacity && texture.HasAlpha && BaseColor.W >= 1f;
        return material;
    }
    public Vector4 BaseColor { get; init; } = Vector4.One;''')

edit("Scene.cs",
    '''    public bool AlphaCut { get; init; }    // texture carries meaningful alpha''',
    '''    private bool _alphaCut;
    public bool AlphaCut { get => _alphaCut; init => _alphaCut = value; }    // texture carries meaningful alpha''')

edit("Scene.cs",
    '''    public required SceneMaterial Material { get; init; }
    public required Matrix4 Model { get; set; }
    public required string Name { get; init; }
    public required bool IsBogey { get; init; }''',
    '''    internal SceneMaterial OriginalMaterial98 { get; private init; } = null!;
    internal SceneMaterial? NumberMaterial98 { get; set; }
    public required SceneMaterial Material { get => NumberMaterial98 ?? OriginalMaterial98; init => OriginalMaterial98 = value; }
    public required Matrix4 Model { get; set; }
    public required string Name { get; init; }
    public required bool IsBogey { get; init; }''')

edit("Renderer.cs",
    '''        bool trace = TraceWorldDraw97f11 && scene.Assets.MapId == NativeRouteContent111.Rosworth &&''',
    '''        scene.UpdateVehicleNumbers98();
        bool trace = TraceWorldDraw97f11 && scene.Assets.MapId == NativeRouteContent111.Rosworth &&''')

edit("Scene.VehicleAnimation.cs",
    '''                    ready=draw.Mesh.IsGpuResident;
                    if(spec.Texture is {} required)
                        ready&=Assets.Textures.ContainsKey(required)&&draw.Material.Texture is {IsGpuResident:true};''',
    '''                    ready=draw.Mesh.IsGpuResident;
                    if(spec.Texture is {} required)
                        ready&=Assets.Textures.ContainsKey(required)&&draw.OriginalMaterial98.Texture is {IsGpuResident:true};''')

edit("RailyardPreview.cs",
    '''    private RailyardPart Part(int id,Matrix4 model)=>new(_meshes[id],_materials[Catalog.Visuals.Meshes[id].MaterialId],model,
        _lighting.TryGetValue(id,out var terms)?terms:throw new InvalidDataException("Original Railyard material missing for mesh "+id));''',
    '''    private readonly Dictionary<int, SceneMaterial> _numberMaterials98 = [];
    private RailyardPart Part(int id, Matrix4 model, PreparedVehicleNumbers98? numbers = null)
    {
        var material = _materials[Catalog.Visuals.Meshes[id].MaterialId];
        if (numbers is not null && numbers.Surfaces.TryGetValue(id, out var surface))
        {
            if (!_numberMaterials98.TryGetValue(id, out var numbered))
            {
                var image = numbers.TextureFor(surface, "");
                if (!_textures.TryGetValue(image.Path, out var texture))
                    _textures.Add(image.Path, texture = new Texture(image));
                _numberMaterials98.Add(id, numbered = material.WithNumberTexture98(texture));
            }
            material = numbered;
        }
        var terms = _lighting.TryGetValue(id, out var authored) ? authored :
            throw new InvalidDataException("Original Railyard material missing for mesh " + id);
        return new(_meshes[id], material, model, terms);
    }''')

edit("RailyardPreview.cs",
    '''        parts.Clear();
        for(int i=0;i<entry.Template.Parts.Count;i++)''',
    '''        parts.Clear();
        var numbers = Catalog.PreparedVehicles98.FirstOrDefault(vehicle => vehicle.Template.Kuid == entry.Kuid)?.AlphaNumbers98;
        for(int i=0;i<entry.Template.Parts.Count;i++)''')

edit("RailyardPreview.cs",
    '''                foreach(var pose in instances)parts.Add(Part(p.MeshId,pose*parent));
            else parts.Add(Part(p.MeshId,(animation?.PartPose(i)??p.BoneMatrix)*parent));''',
    '''                foreach(var pose in instances)parts.Add(Part(p.MeshId,pose*parent,numbers));
            else parts.Add(Part(p.MeshId,(animation?.PartPose(i)??p.BoneMatrix)*parent,numbers));''')
