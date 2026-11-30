using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    public int RailyardShedDrawCalls { get; private set; }
    public int RailyardVehicleDrawCalls { get; private set; }
    public void DrawRailyard(RailyardPreview preview,float aspect)
    {
        DrawCalls=TrianglesDrawn=InstancesDrawn=PlacementsCulled=0;
        GpuVisibilityBatches=GpuVisibilityCandidates=0;
        GpuTerrainDraws=0;
        GpuPoseDraws=0;
        RailyardShedDrawCalls=RailyardVehicleDrawCalls=0;
        _blendOn=true;SetBlend(false);
        GL.Enable(EnableCap.DepthTest);GL.DepthMask(true);
        GL.PolygonMode(TriangleFace.FrontAndBack,PolygonMode.Fill);
        GL.ClearColor(.08f,.09f,.09f,1);
        GL.Clear(ClearBufferMask.ColorBufferBit|ClearBufferMask.DepthBufferBit);
        PrepareSunShadows98(null,preview.Camera,false,false,preview);
        var shader=preview.Shader;shader.Use();
        BindSunShadowReceivers98(shader);
        Matrix4 viewProj = preview.Camera.ViewMatrix *
            NativeRailyardProjection.Create(aspect, preview.Camera.Near, preview.Camera.Far);
        shader.SetMatrix("uViewProj",viewProj);
        shader.SetVector3("uLightDir",NativeRailyardLighting.DirectionToLight);
        shader.SetVector3("uParallelAmbient",NativeRailyardLighting.ParallelAmbient);
        shader.SetVector3("uParallelDiffuse",NativeRailyardLighting.ParallelDiffuse);
        shader.SetInt("uTexture",0);
        shader.SetInt("uReflectionMap",4);
        StockBumpShader98.BindSamplers(shader);
        shader.SetVector3("uCameraPos",preview.Camera.Position);
        shader.SetVector3("uSunSpecular",NativeRailyardLighting.FirstPacket);
        void Material(RailyardPart part)
        {
            var material=part.Material;
            shader.SetMatrix("uModel",part.Model);
            shader.SetVector3("uMatAmbient",part.Lighting.Ambient);
            shader.SetVector3("uMatDiffuse",part.Lighting.Diffuse);
            shader.SetVector3("uMatEmissive",part.Lighting.Emissive);
            shader.SetFloat("uOpacity",part.Lighting.Opacity);
            shader.SetInt("uHasTexture",material.Texture is null?0:1);
            if (material.StockBump98 is { } bump)
                bump.Bind(shader, NativeRailyardLighting.ParallelAmbient, NativeRailyardLighting.ParallelDiffuse);
            else shader.SetInt("uBumpMode98", 0);
            var finish = material.Finish97f12;
            shader.SetInt("uFinishMode",finish is null ? 0 : (int)finish.Mode);
            shader.SetInt("uHasReflectionMap",material.FinishTexture97f12 is null ? 0 : 1);
            if (finish is not null)
            {
                shader.SetVector4("uSpecularAndPower",finish.SpecularAndPower);
                shader.SetFloat("uReflectAmount",finish.Amount);
                material.FinishTexture97f12?.Bind(TextureUnit.Texture4);
            }
            shader.SetInt("uTextureAlphaIsOpacity",material.TextureAlphaIsOpacity?1:0);
            shader.SetInt("uAlphaCut",material.AlphaCut?1:0);
            material.Texture?.Bind(TextureUnit.Texture0);
            SetBlend(material.Blend);
            if(material.DoubleSided)GL.Disable(EnableCap.CullFace);else GL.Enable(EnableCap.CullFace);
        }
        foreach (var part in preview.Shed)
        {
            if (part.Material.Blend) continue;
            Material(part);
            shader.SetVector3("uAmbient",NativeRailyardLighting.Ambient);
            part.Mesh.Draw();Count(part.Mesh.IndexCount,1);RailyardShedDrawCalls++;
        }
        DrawRailyardContactShadows98(preview, viewProj);
        foreach(bool blend in new[]{false,true})
        {
            if (blend)
                foreach (var part in preview.Shed)
                {
                    if (!part.Material.Blend) continue;
                    Material(part);
                    shader.SetVector3("uAmbient",NativeRailyardLighting.Ambient);
                    part.Mesh.Draw();Count(part.Mesh.IndexCount,1);RailyardShedDrawCalls++;
                }
            foreach(var part in preview.Vehicle.Where(p=>p.Material.Blend==blend))
            {
                Material(part);
                // Actual captured vehicle GLES state has a black device
                // ambient and one enabled parallel light. The CPU ambient
                // receiver exists separately and is not another GPU uniform.
                shader.SetVector3("uAmbient",Vector3.Zero);
                part.Mesh.Draw();Count(part.Mesh.IndexCount,1);RailyardVehicleDrawCalls++;
            }
        }
        DrawSignalLamps(preview.Headlights,preview.Camera.ViewMatrix*
            NativeRailyardProjection.Create(aspect,preview.Camera.Near,preview.Camera.Far),preview.Camera);
        SetBlend(false);GL.Enable(EnableCap.CullFace);
    }
}
