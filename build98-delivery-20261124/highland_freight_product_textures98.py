"""Bind exact Highland product pixels only on their authored animated load occurrences."""

add("HighlandFreightProductTextures98.cs")

edit("NativeVehicleAnimationModel.Cargo.cs",
    '''    private void AdmitCargoQueues()''',
    '''    internal NativeProductInventory.Queue? HighlandFreightLoadQueue98(int partOrdinal)
    {
        if (!Ready || Definition.Kuid is not ("-25:30" or "-25:64" or "44179:60006")) return null;
        foreach (var row in _cargoQueues)
            if (row.Name == "load0" && row.Slot.Definition.Name == "load" &&
                row.Slot.Definition.Parts.Contains(partOrdinal))
                return row.Queue;
        return null;
    }

    private void AdmitCargoQueues()''')

edit("Renderer.VehicleAnimation.cs",
    '''    private readonly record struct VehicleAlphaDraw(ConsistDraw Draw,Matrix4 Model,float Opacity,float Distance,int Order,bool Instance);''',
    '''    private readonly record struct VehicleAlphaDraw(ConsistDraw Draw,Matrix4 Model,float Opacity,float Distance,int Order,
        bool Instance,Texture? ProductTexture);''')
edit("Renderer.VehicleAnimation.cs",
    '''            DrawVehicleOccurrence(item.Draw,item.Model,item.Opacity,debugFlat,true,item.Instance,ref materialSubmission);''',
    '''            DrawVehicleOccurrence(item.Draw,item.Model,item.Opacity,debugFlat,true,item.Instance,ref materialSubmission,
                item.ProductTexture);''')
edit("Renderer.VehicleAnimation.cs",
    '''            if(!draw.Material.Blend&&ReferenceEquals(draw,original)&&_gpuPoses is not null&&_gpuPoses.TryGetRigid930(draw,out var rigid930))''',
    '''            Texture? productTexture = ReferenceEquals(draw, original)
                ? scene.ResolveHighlandFreightTexture98(ci, consist, partIndex, draw) : null;
            if(!draw.Material.Blend&&ReferenceEquals(draw,original)&&_gpuPoses is not null&&_gpuPoses.TryGetRigid930(draw,out var rigid930))''')
edit("Renderer.VehicleAnimation.cs",
    '''                Submit(draw,rigid930,1,false);return;''',
    '''                Submit(draw,rigid930,1,false,productTexture: productTexture);return;''')
edit("Renderer.VehicleAnimation.cs",
    '''                ApplyMaterialScoped89(draw.Material,debugFlat,forceOpaque:false,ref materialSubmission);SetBlend(false);GL.DepthMask(true);''',
    '''                ApplyMaterialScoped89(draw.Material,debugFlat,forceOpaque:false,ref materialSubmission);
                BindHighlandFreightProductTexture98(productTexture, ref materialSubmission);
                SetBlend(false);GL.DepthMask(true);''')
edit("Renderer.VehicleAnimation.cs",
    '''                    foreach(var instance in array)Submit(draw,instance.Model,instance.Opacity,true);''',
    '''                    foreach(var instance in array)Submit(draw,instance.Model,instance.Opacity,true,productTexture: productTexture);''')
edit("Renderer.VehicleAnimation.cs",
    '''                        materialSubmission=default;Submit(draw,instance.Model,instance.Opacity,true,false);''',
    '''                        materialSubmission=default;Submit(draw,instance.Model,instance.Opacity,true,false,productTexture);''')
edit("Renderer.VehicleAnimation.cs",
    '''                    foreach(var model in array)Submit(draw,model,1,true);''',
    '''                    foreach(var model in array)Submit(draw,model,1,true,productTexture: productTexture);''')
edit("Renderer.VehicleAnimation.cs",
    '''                    foreach(var model in instances){materialSubmission=default;Submit(draw,model,1,true,false);}''',
    '''                    foreach(var model in instances){materialSubmission=default;Submit(draw,model,1,true,false,productTexture);}''')
edit("Renderer.VehicleAnimation.cs",
    '''            else Submit(draw,draw.Model,1,false);''',
    '''            else Submit(draw,draw.Model,1,false,productTexture: productTexture);''')
edit("Renderer.VehicleAnimation.cs",
    '''        void Submit(ConsistDraw draw,Matrix4 model,float opacity,bool instance,bool batchSafe=true)''',
    '''        void Submit(ConsistDraw draw,Matrix4 model,float opacity,bool instance,bool batchSafe=true,Texture? productTexture=null)''')
edit("Renderer.VehicleAnimation.cs",
    '''                _vehicleAlphaDraws.Add(new(draw,model,opacity,(center-eye).LengthSquared,order++,instance));
            }
            else if(batchSafe&&QueueVehicleBatch930(draw,model,instance)){}
            else DrawVehicleOccurrence(draw,model,opacity,debugFlat,false,instance,ref materialSubmission);''',
    '''                _vehicleAlphaDraws.Add(new(draw,model,opacity,(center-eye).LengthSquared,order++,instance,productTexture));
            }
            else if(productTexture is null&&batchSafe&&QueueVehicleBatch930(draw,model,instance)){}
            else DrawVehicleOccurrence(draw,model,opacity,debugFlat,false,instance,ref materialSubmission,productTexture);''')
edit("Renderer.VehicleAnimation.cs",
    '''    private void DrawVehicleOccurrence(ConsistDraw draw,Matrix4 model,float opacity,bool debugFlat,bool blended,bool instance,ref MaterialSubmission89 submission)
    {
        var color=draw.Material.BaseColor;color.W*=opacity;
        ApplyMaterialScoped89(draw.Material,debugFlat,forceOpaque:false,ref submission,color);''',
    '''    private void BindHighlandFreightProductTexture98(Texture? texture, ref MaterialSubmission89 submission)
    {
        if (texture is null) return;
        MaterialInt89(ref submission,0,"uHasTexture",1);
        texture.Bind(TextureUnit.Texture0);
    }

    private void DrawVehicleOccurrence(ConsistDraw draw,Matrix4 model,float opacity,bool debugFlat,bool blended,bool instance,
        ref MaterialSubmission89 submission,Texture? productTexture=null)
    {
        var color=draw.Material.BaseColor;color.W*=opacity;
        ApplyMaterialScoped89(draw.Material,debugFlat,forceOpaque:false,ref submission,color);
        BindHighlandFreightProductTexture98(productTexture, ref submission);''')
