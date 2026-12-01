using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    private readonly record struct VehicleAlphaDraw(ConsistDraw Draw,Matrix4 Model,float Opacity,float Distance,int Order,
        bool Instance,Texture? ProductTexture);
    private readonly List<VehicleAlphaDraw> _vehicleAlphaDraws=[];
    public int VehiclePartialOpacityInstancesDrawn {get;private set;}
    public int VehicleOpacityTransparentDraws {get;private set;}
    /// <summary>Consumes source slot alpha on each real occurrence, without
    /// mutating a shared material. Distance sorting is the same explicit PC
    /// policy used by the cab adapter, not recovered native cache-key parity.</summary>
    private void DrawVehicleAnimationConsists(Scene scene,Frustum frustum,bool debugFlat,Camera camera,
        Matrix4 viewProj,CabInterior? hostCab=null)
    {
        Vector3 eye = camera.Position;
        float vehicleDistance = LowEnd97f10.Enabled && _trackLimit94 > 0 ? _trackLimit94 : _drawDistance927;
        if (Shadows98 && !debugFlat)
            DrawTrainContactShadows98(scene, frustum, camera, viewProj, vehicleDistance, hostCab);
        BeginVehicleBatches930(scene);
        float vehicleVisibilitySquared = (vehicleDistance + VehicleCullMargin927) * (vehicleDistance + VehicleCullMargin927);
        _vehicleAlphaDraws.Clear();VehiclePartialOpacityInstancesDrawn=VehicleOpacityTransparentDraws=0;int order=0;
        MaterialSubmission89 materialSubmission=default;bool gpuInstanced18=false;
        for(int ci=0;ci<scene.Consists.Count;ci++)
        {
            var consist=scene.Consists[ci];if(consist.Hidden)continue;
            bool host=hostCab is {Visible:true}&&hostCab.HostConsistIndex==ci;
            if(!host&&VehicleConsistOutOfView97f13(consist,frustum,eye,vehicleDistance))continue; // build97-fix13
            int partIndex=-1;
            foreach(var draw in consist.Parts)
            {
                partIndex++;
#if TRAINZLAB_SURVEYOR_90S1
                if(!scene.IsSurveyorVehicleVisible90(ci,consist.VehicleIndexForPart(partIndex)))continue;
#endif
                if(!draw.LodHidden) DrawPart(draw,draw,host,ci,partIndex,consist);
                if(draw.LodAlternates is {} alternatives)
                    foreach(var alternate in alternatives)
                        DrawPart(alternate,draw,host,ci,partIndex,consist);
                if(scene.TryClass47LightHousing98(draw,out var housing))
                    DrawPart(housing,housing,host,ci,partIndex,consist);
            }
        }
        if(gpuInstanced18)MaterialInt89(ref materialSubmission,6,"uInstanced",0);
        FlushVehicleBatches930(debugFlat,ref materialSubmission);
        _vehicleAlphaDraws.Sort(static(a,b)=>
        {
            int depth=b.Distance.CompareTo(a.Distance);return depth!=0?depth:a.Order.CompareTo(b.Order);
        });
        foreach(var item in _vehicleAlphaDraws)
        {
            DrawVehicleOccurrence(item.Draw,item.Model,item.Opacity,debugFlat,true,item.Instance,ref materialSubmission,
                item.ProductTexture);
            VehicleOpacityTransparentDraws++;
        }
        SetBlend(false);GL.DepthMask(true);
        void DrawPart(ConsistDraw draw,ConsistDraw original,bool host,int ci,int partIndex,ConsistInstance consist)
        {
            if(original.Hidden||host&&CabExteriorViewPolicy89.Exclude(hostCab,ci,consist.VehicleIndexForPart(partIndex),original))return;
            // fix6: trains beyond the draw distance are not drawn (they used to float past the culled terrain).
            // The part's own world position plus a vehicle-length margin; GPU-posed bounds are not forced.
            if(vehicleDistance>0&&!host&&(draw.Model.ExtractTranslation()-eye).LengthSquared>vehicleVisibilitySquared){PlacementsCulled++;VehiclePartsCulled927++;return;}
            Texture? productTexture = ReferenceEquals(draw, original)
                ? scene.ResolveHighlandFreightTexture98(ci, consist, partIndex, draw) : null;
            bool pullman = draw.Material.StockBump98?.PullmanParameters98 is not null;
            if(!pullman&&!draw.Material.Blend&&ReferenceEquals(draw,original)&&_gpuPoses is not null&&_gpuPoses.TryGetRigid930(draw,out var rigid930))
            {
                if(!frustum.IntersectsAabb(draw.WorldMin,draw.WorldMax)){PlacementsCulled++;return;}
                Submit(draw,rigid930,1,false,productTexture: productTexture);return;
            }
            if(!pullman&&!draw.Material.Blend&&ReferenceEquals(draw,original)&&_gpuPoses is not null&&_gpuPoses.TryGetDraw(draw,out var gpuView,out int gpuOffset))
            {
                ApplyMaterialScoped89(draw.Material,debugFlat,forceOpaque:false,ref materialSubmission);
                BindHighlandFreightProductTexture98(productTexture, ref materialSubmission);
                SetBlend(false);GL.DepthMask(true);
                MaterialInt89(ref materialSubmission,6,"uInstanced",1);gpuInstanced18=true;
                gpuView!.Draw(_gpuPoses.CommandBuffer,gpuOffset);
                DrawCalls++;GpuPoseDraws++;SourceInstanceDrawCalls++;return;
            }
            // Restore the original state before any CPU/custom occurrence
            // producer can observe or reenter graphics submission.
            if(gpuInstanced18){MaterialInt89(ref materialSubmission,6,"uInstanced",0);gpuInstanced18=false;}
            if(!frustum.IntersectsAabb(draw.WorldMin,draw.WorldMax)){PlacementsCulled++;return;}
            if(scene.VehicleAnimationDrawInstances(original) is {} source)
            {
                if(source is NativeVehicleRenderInstance[] array)
                {
                    foreach(var instance in array)Submit(draw,instance.Model,instance.Opacity,true,productTexture: productTexture);
                }
                else
                {
                    foreach(var instance in source)
                    {
                        // Custom enumerators may reenter/change graphics state.
                        materialSubmission=default;Submit(draw,instance.Model,instance.Opacity,true,false,productTexture);
                    }
                    materialSubmission=default;
                }
            }
            else if(draw.SourceInstanceModels is {} instances)
            {
                if(instances is Matrix4[] array)
                    foreach(var model in array)Submit(draw,model,1,true,productTexture: productTexture);
                else
                {
                    foreach(var model in instances){materialSubmission=default;Submit(draw,model,1,true,false,productTexture);}
                    materialSubmission=default;
                }
            }
            else if (TrySubmitCustomWheels98(draw, original, ci, partIndex, consist)) return;
            else Submit(draw,draw.Model,1,false,productTexture: productTexture);
        }

        bool TrySubmitCustomWheels98(ConsistDraw draw, ConsistDraw original, int consistIndex,
            int partIndex, ConsistInstance consist)
        {
            if (!draw.IsBogey || !ReferenceEquals(draw, original) || !CustomBogieWheels98.Contains(draw.StockMeshId98))
                return false;
            int vehicle = consist.VehicleIndexForPart(partIndex);
            if (vehicle < 0 || scene.VehicleAnimationState(consistIndex, vehicle) is not { } state ||
                state.CustomWheelTravel98 == 0) return false;
            int ordinal = partIndex - consist.VehiclePartStarts[vehicle];
            var part = state.Definition.Parts[ordinal];
            if (part.Parent is not null || state.Bogies[part.BogieOrdinal].Animation is not null ||
                scene.CustomBogieDraws(draw) is not { } wheels) return false;
            double travel = draw.LocalModel.M33 < 0 ? -state.CustomWheelTravel98 : state.CustomWheelTravel98;
            foreach (var wheel in wheels) Submit(wheel.Draw, wheel.Piece.Pose(travel) * draw.Model, 1, false);
            return true;
        }

        void Submit(ConsistDraw draw,Matrix4 model,float opacity,bool instance,bool batchSafe=true,Texture? productTexture=null)
        {
            if(!(opacity>0))return;
            if(draw.Material.Blend||opacity<1)
            {
                Vector3 center=Vector3.TransformPosition((draw.LocalMin+draw.LocalMax)*.5f,model);
                _vehicleAlphaDraws.Add(new(draw,model,opacity,(center-eye).LengthSquared,order++,instance,productTexture));
            }
            else if(productTexture is null&&draw.Material.StockBump98?.PullmanParameters98 is null&&
                batchSafe&&QueueVehicleBatch930(draw,model,instance)){}
            else DrawVehicleOccurrence(draw,model,opacity,debugFlat,false,instance,ref materialSubmission,productTexture);
        }
    }
    private void BindHighlandFreightProductTexture98(Texture? texture, ref MaterialSubmission89 submission)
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
        BindHighlandFreightProductTexture98(productTexture, ref submission);
        MaterialInt89(ref submission,6,"uInstanced",0);
        if(opacity<1){MaterialInt89(ref submission,5,"uAlphaCut",0);VehiclePartialOpacityInstancesDrawn++;}
        SetBlend(blended&&!debugFlat,draw.Material.AdditiveGlow);GL.DepthMask(!blended||debugFlat);
        _shader.SetMatrix("uModel",model);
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
        if(instance)SourceInstanceDrawCalls++;
    }
}
