"""Admit the exact Pullman baggage car, its affine trucks and scoped draw resources."""

add("AssetLoader.HighlandBaggage98.cs")
edit("AssetLoader.cs",
    '''        preparedVehicles98 = LoadHighlandFreight98(mapDir, preparedVehicles98, meshes, materials, textures);
        preparedVehicles98 = LoadHighlandC4198''',
    '''        preparedVehicles98 = LoadHighlandFreight98(mapDir, preparedVehicles98, meshes, materials, textures);
        preparedVehicles98 = LoadHighlandBaggage98(mapDir, preparedVehicles98, meshes, materials, textures);
        preparedVehicles98 = LoadHighlandC4198''')
edit("PreparedLocalVehicles98.cs",
    '''    internal PreparedAttachmentLod98? AttachmentLod98 { get; init; }''',
    '''    internal PreparedAttachmentLod98? AttachmentLod98 { get; init; }
    internal PreparedBogieLod98[] BogieLod98 { get; init; } = [];''')
edit("AssetLoader.HighlandFreight98.cs",
    '''    Vector3 Ambient, Vector3 Diffuse, Vector3 Specular, Vector3 Emissive);''',
    '''    Vector3 Ambient, Vector3 Diffuse, Vector3 Specular, Vector3 Emissive)
{
    internal TextureImage? PullmanParameters98 { get; init; }
}''')
edit("Scene.VehicleLod97f9.cs",
    '''        internal LodAttachment? AttachmentLod98 { get; init; }
        public float[] Thresholds''',
    '''        internal LodAttachment? AttachmentLod98 { get; init; }
        internal ConsistDraw? RigidAnchor98 { get; init; }
        public float[] Thresholds''')
edit("Scene.VehicleLod97f9.cs",
    '''            if (car.Parts.Count != count) continue;
            foreach (var slot in slots)''',
    '''            if (car.Parts.Count != count) continue;
            if (id == "58422:100083")
            {
                var baggage = Assets.PreparedVehicles98.SingleOrDefault(vehicle => vehicle.Template.Kuid == id);
                foreach (var slot in baggage?.BogieLod98 ?? [])
                {
                    var high = slot.HighParts.Select(part => consist.Parts[start + part]).ToArray();
                    if (!car.Parts[slot.Anchor].IsBogey || car.Parts[slot.Anchor].BoneBinding is not null ||
                        !slot.HighParts.Select(part => car.Parts[part].MeshId).SequenceEqual(slot.Levels[^1].Meshes))
                        throw new InvalidDataException("A prepared baggage car lost a physical bogie LOD occurrence.");
                    var bogieLevels = slot.Levels.Select((level, index) => index == slot.Levels.Length - 1
                        ? new LodLevel(level.Threshold, high, [])
                        : new LodLevel(level.Threshold, [], level.Meshes)).ToArray();
                    result.Add(new(bogieLevels, high[0], (slot.Min + slot.Max) * .5f,
                        (slot.Max - slot.Min).Length * .5f + LodRadiusMargin)
                        { RigidAnchor98 = consist.Parts[start + slot.Anchor] });
                }
            }
            foreach (var slot in slots)''')
edit("Scene.VehicleLod97f9.cs",
    '''                float depth = Vector3.Dot(Vector3.TransformPosition(slot.Center, slot.Anchor.Model) - eye, forward);''',
    '''                var transform = slot.RigidAnchor98 ?? slot.Anchor;
                float depth = Vector3.Dot(Vector3.TransformPosition(slot.Center, transform.Model) - eye, forward);''')
edit("Scene.VehicleLod97f9.cs",
    '''                        draw.Model = slot.Anchor.Model;
                        draw.SourceInstanceModels = slot.Anchor.SourceInstanceModels;''',
    '''                        draw.Model = transform.Model;
                        draw.SourceInstanceModels = transform.SourceInstanceModels;''')
edit("StockBumpMaterials98.cs",
    '''    Vector3 Ambient, Vector3 Diffuse, Vector3 Specular, Vector3 Emissive, float Reflection)
{
    internal void Bind''',
    '''    Vector3 Ambient, Vector3 Diffuse, Vector3 Specular, Vector3 Emissive, float Reflection)
{
    internal Texture? PullmanParameters98 { get; init; }

    internal void Bind''')
edit("StockBumpMaterials98.cs",
    '''        internal ReadOnlyMemory<byte> PreparedTangents { get; init; }''',
    '''        internal ReadOnlyMemory<byte> PreparedTangents { get; init; }
        internal TextureImage? PullmanParameters98 { get; init; }''')
edit("StockBumpMaterials98.cs",
    '''                { PreparedTangents = source.Tangents };''',
    '''                { PreparedTangents = source.Tangents, PullmanParameters98 = source.PullmanParameters98 };''')
edit("StockBumpMaterials98.cs",
    '''        return new StockBumpSurface98(upload(part.Normal), gloss, this, part.Ambient, part.Diffuse,
            part.Specular, part.Emissive, part.Reflection);''',
    '''        return new StockBumpSurface98(upload(part.Normal), gloss, this, part.Ambient, part.Diffuse,
            part.Specular, part.Emissive, part.Reflection)
            { PullmanParameters98 = part.PullmanParameters98 is { } parameters ? upload(parameters) : null };''')
edit("Scene.cs",
    '''            bool textureAlphaIsOpacity = !m.Name.EndsWith("m.gloss", StringComparison.OrdinalIgnoreCase) &&''',
    '''            var bump98 = _stockBump98?.Resolve(m.Id, uploadBumpTexture);
            bool textureAlphaIsOpacity = bump98?.PullmanParameters98 is null &&
                !m.Name.EndsWith("m.gloss", StringComparison.OrdinalIgnoreCase) &&''')
edit("Scene.cs",
    '''                StockBump98 = _stockBump98?.Resolve(m.Id, uploadBumpTexture),''',
    '''                StockBump98 = bump98,''')
edit("Renderer.VehicleAnimation.cs",
    '''            if(!draw.Material.Blend&&ReferenceEquals(draw,original)&&_gpuPoses is not null&&_gpuPoses.TryGetRigid930''',
    '''            bool pullman = draw.Material.StockBump98?.PullmanParameters98 is not null;
            if(!pullman&&!draw.Material.Blend&&ReferenceEquals(draw,original)&&_gpuPoses is not null&&_gpuPoses.TryGetRigid930''')
edit("Renderer.VehicleAnimation.cs",
    '''            if(!draw.Material.Blend&&ReferenceEquals(draw,original)&&_gpuPoses is not null&&_gpuPoses.TryGetDraw''',
    '''            if(!pullman&&!draw.Material.Blend&&ReferenceEquals(draw,original)&&_gpuPoses is not null&&_gpuPoses.TryGetDraw''')
edit("Renderer.VehicleAnimation.cs",
    '''            else if(productTexture is null&&batchSafe&&QueueVehicleBatch930(draw,model,instance)){}''',
    '''            else if(productTexture is null&&draw.Material.StockBump98?.PullmanParameters98 is null&&
                batchSafe&&QueueVehicleBatch930(draw,model,instance)){}''')
edit("Renderer.VehicleAnimation.cs",
    '''        _shader.SetMatrix("uModel",model);draw.Mesh.Draw();Count(draw.Mesh.IndexCount,1);
        if(instance)SourceInstanceDrawCalls++;''',
    '''        _shader.SetMatrix("uModel",model);
        if (!debugFlat && draw.Material.StockBump98 is { PullmanParameters98: { } parameters } pullman)
        {
            _shader.SetInt("uHighlandNormal98", 13);
            _shader.SetInt("uHighlandParameters98", 14);
            pullman.Normal.Bind(TextureUnit.Texture13);
            parameters.Bind(TextureUnit.Texture14);
            _shader.SetInt("uHighlandPbr98", 1);
            try { draw.Mesh.Draw(); }
            finally
            {
                _shader.SetInt("uHighlandPbr98", 0);
                GL.ActiveTexture(TextureUnit.Texture0);
            }
        }
        else draw.Mesh.Draw();
        Count(draw.Mesh.IndexCount,1);
        if(instance)SourceInstanceDrawCalls++;''')
