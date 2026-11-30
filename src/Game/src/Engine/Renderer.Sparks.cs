using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using StbImageSharp;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    public IReadOnlyList<NativeSparkDraw> NativeSparks {get;set;}=Array.Empty<NativeSparkDraw>();
    public string? NativeSparkTexturePath {get;set;}
    public int NativeSparkQuadsDrawn {get;private set;}
    private Shader? nativeSparkShader;
    private Texture? nativeSparkTexture;
    private int nativeSparkVao,nativeSparkVbo;
    private float[] nativeSparkUpload=[];
    private void DrawNativeSparks(Camera camera,Matrix4 viewProj)
    {
        NativeSparkQuadsDrawn=0;
        if(NativeSparks.Count==0||NativeSparkTexturePath is null)return;
        if(nativeSparkShader is null)
        {
            nativeSparkShader=new("""
                #version 430 core
                layout(location=0)in vec3 aPosition;layout(location=1)in vec2 aUv;layout(location=2)in float aAlpha;
                uniform mat4 uViewProj;out vec2 vUv;out float vAlpha;out vec3 vWorld;
                void main(){gl_Position=uViewProj*vec4(aPosition,1);vUv=aUv;vAlpha=aAlpha;vWorld=aPosition;}
                ""","""
                #version 430 core
                uniform sampler2D uTexture;uniform vec3 uFogColor,uCamera,uForward;uniform float uFogDensity;
                in vec2 vUv;in float vAlpha;in vec3 vWorld;out vec4 fragColor;
                void main(){vec4 s=texture(uTexture,vUv);float d=dot(vWorld-uCamera,uForward);
                float fog=clamp(1.0-exp(-uFogDensity*uFogDensity*d*d),0.0,1.0);
                fragColor=vec4(mix(2.0*s.rgb,uFogColor,fog),s.a*vAlpha);}
                """);
            nativeSparkVao=GL.GenVertexArray();nativeSparkVbo=GL.GenBuffer();
            GL.BindVertexArray(nativeSparkVao);GL.BindBuffer(BufferTarget.ArrayBuffer,nativeSparkVbo);
            GL.EnableVertexAttribArray(0);GL.VertexAttribPointer(0,3,VertexAttribPointerType.Float,false,24,0);
            GL.EnableVertexAttribArray(1);GL.VertexAttribPointer(1,2,VertexAttribPointerType.Float,false,24,12);
            GL.EnableVertexAttribArray(2);GL.VertexAttribPointer(2,1,VertexAttribPointerType.Float,false,24,20);
        }
        if(nativeSparkTexture?.Path!=NativeSparkTexturePath)
        {
            nativeSparkTexture?.Dispose();var p=ImageResult.FromMemory(File.ReadAllBytes(NativeSparkTexturePath),ColorComponents.RedGreenBlueAlpha);
            nativeSparkTexture=new(new TextureImage{Path=NativeSparkTexturePath,Width=p.Width,Height=p.Height,Rgba=p.Data,HasAlpha=true});
        }
        int count=checked(NativeSparks.Count*36);
        if(nativeSparkUpload.Length<count)Array.Resize(ref nativeSparkUpload,count);
        ReadOnlySpan<Vector2> uv=[new(0,0),new(1,0),new(1,1),new(0,1)];
        ReadOnlySpan<int> indices=[0,1,2,0,2,3];int k=0;
        foreach(var strike in NativeSparks)
        {
            var quad=NativeSparkGeometry.Quad(strike.Point.Position,strike.Direction);
            foreach(int i in indices)
            {
                Vector3 p=NativeNormalReadback.RenderPosition(new(strike.Point.Sector,quad[i]));
                nativeSparkUpload[k++]=p.X;nativeSparkUpload[k++]=p.Y;nativeSparkUpload[k++]=p.Z;
                nativeSparkUpload[k++]=uv[i].X;nativeSparkUpload[k++]=uv[i].Y;nativeSparkUpload[k++]=strike.Alpha/255f;
            }
        }
        nativeSparkShader.Use();nativeSparkShader.SetMatrix("uViewProj",viewProj);nativeSparkShader.SetInt("uTexture",0);
        nativeSparkShader.SetVector3("uFogColor",_fogColor);nativeSparkShader.SetVector3("uCamera",camera.Position);
        nativeSparkShader.SetVector3("uForward",camera.Forward);nativeSparkShader.SetFloat("uFogDensity",FogDensity);
        nativeSparkTexture.Bind(TextureUnit.Texture0);SetBlend(true,additive:true);GL.Disable(EnableCap.CullFace);
        GL.BindVertexArray(nativeSparkVao);GL.BindBuffer(BufferTarget.ArrayBuffer,nativeSparkVbo);
        GL.BufferData(BufferTarget.ArrayBuffer,k*sizeof(float),nativeSparkUpload,BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Triangles,0,k/6);Count(k/6,1);NativeSparkQuadsDrawn=NativeSparks.Count;
        GL.BindVertexArray(0);SetBlend(false);GL.Enable(EnableCap.CullFace);
    }
    private void DisposeNativeSparks()
    {
        nativeSparkShader?.Dispose();nativeSparkTexture?.Dispose();
        if(nativeSparkVao!=0)GL.DeleteVertexArray(nativeSparkVao);
        if(nativeSparkVbo!=0)GL.DeleteBuffer(nativeSparkVbo);
        NativeSparks=Array.Empty<NativeSparkDraw>();
    }
}
