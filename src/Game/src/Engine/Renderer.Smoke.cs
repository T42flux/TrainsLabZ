using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using StbImageSharp;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    private Shader? _smokeShader;
    private int _smokeVao,_smokeQuadVbo,_smokeInstanceVbo;
    private Texture? _smokeTexture, _steamTexture;
    private const int SmokeInstanceFloats98 = 10;
    private IReadOnlyList<EngineSmokeParticle> _smokeParticles=Array.Empty<EngineSmokeParticle>();
    private long _smokeRevision,_smokeUploadedRevision=-1;
    private Vector3 _smokeSortedCamera;
    private float _smokeSortedLimit927=float.NaN;
    private int _smokeVisible927,_smokeCulled927;
    private readonly int[] _smokeOrder=new int[EngineSmokeSystem.MaximumParticles];
    private readonly float[] _smokeInstanceData=new float[EngineSmokeSystem.MaximumParticles * SmokeInstanceFloats98];
    public IReadOnlyList<EngineSmokeParticle> SmokeParticles
    {
        get=>_smokeParticles;
        set{if(value.Count>EngineSmokeSystem.MaximumParticles)throw new ArgumentOutOfRangeException(nameof(value));_smokeParticles=value;_smokeRevision++;}
    }
    public string? SmokeTexturePath {get;set;}
    public string? SteamTexturePath {get;set;}
    public int SmokeInstancesDrawn {get;private set;}
    public int SmokeDrawCalls {get;private set;}
    private const string SmokeVertex=@"#version 430 core
layout(location=0)in vec2 corner;
layout(location=1)in vec3 center;
layout(location=2)in float size;
layout(location=3)in vec4 color;
layout(location=4)in float angle;
layout(location=5)in float steamSprite;
uniform mat4 viewProj;
uniform vec3 cameraRight;
uniform vec3 cameraUp;
out vec2 uv;out vec4 tint;out vec3 world;flat out int smokeSprite;
void main(){vec2 q=mat2(cos(angle),sin(angle),-sin(angle),cos(angle))*corner;
world=center+(cameraRight*q.x+cameraUp*q.y)*size;
gl_Position=viewProj*vec4(world,1);uv=corner+vec2(.5);
if(steamSprite<0.0)uv.y=1.0-uv.y;
tint=color;smokeSprite=int(abs(steamSprite));}";
    private const string SmokeFragment=@"#version 430 core
in vec2 uv;in vec4 tint;in vec3 world;flat in int smokeSprite;out vec4 frag;
uniform sampler2D smokeTexture;uniform sampler2D steamTexture;uniform vec3 fogColor;uniform vec3 cameraPosition;uniform vec3 cameraForward;uniform float fogDensity;uniform float drawDistance927;
void main(){vec2 dx=dFdx(uv),dy=dFdy(uv);
vec4 sampled=smokeSprite==0?textureGrad(smokeTexture,uv,dx,dy):textureGrad(steamTexture,uv,dx,dy);
float a=sampled.a*tint.a;
if(drawDistance927>0.0){float edge=length(world-cameraPosition);if(edge>drawDistance927)discard;a*=1.0-smoothstep(drawDistance927*0.85,drawDistance927,edge);}
if(a<.003)discard;float depth=dot(world-cameraPosition,cameraForward);
float fog=1-exp(-fogDensity*fogDensity*depth*depth);
frag=vec4(mix(sampled.rgb*tint.rgb,fogColor,clamp(fog,0,1)),a);}";
    private void DrawEngineSmoke(Camera camera,Matrix4 viewProj)
    {
        SmokeInstancesDrawn=SmokeDrawCalls=0;
        if(SmokeParticles.Count==0||SmokeTexturePath is null)return;
        if(_smokeShader is null)
        {
            _smokeShader=new(SmokeVertex,SmokeFragment);
            _smokeVao=GL.GenVertexArray();_smokeQuadVbo=GL.GenBuffer();_smokeInstanceVbo=GL.GenBuffer();
            GL.BindVertexArray(_smokeVao);GL.BindBuffer(BufferTarget.ArrayBuffer,_smokeQuadVbo);
            float[] quad={-.5f,-.5f,.5f,-.5f,.5f,.5f,-.5f,-.5f,.5f,.5f,-.5f,.5f};
            GL.BufferData(BufferTarget.ArrayBuffer,quad.Length*sizeof(float),quad,BufferUsageHint.StaticDraw);
            GL.EnableVertexAttribArray(0);GL.VertexAttribPointer(0,2,VertexAttribPointerType.Float,false,2*sizeof(float),0);
            GL.BindBuffer(BufferTarget.ArrayBuffer,_smokeInstanceVbo);
            GL.BufferData(BufferTarget.ArrayBuffer,_smokeInstanceData.Length*sizeof(float),IntPtr.Zero,BufferUsageHint.StreamDraw);
            foreach(var a in new[]{(1,3,0),(2,1,3),(3,4,4),(4,1,8),(5,1,9)})
            {
                GL.EnableVertexAttribArray(a.Item1);GL.VertexAttribPointer(a.Item1,a.Item2,VertexAttribPointerType.Float,false,SmokeInstanceFloats98*sizeof(float),a.Item3*sizeof(float));
                GL.VertexAttribDivisor(a.Item1,1);
            }
        }
        RefreshSmokeTexture98(ref _smokeTexture, SmokeTexturePath);
        string? steam = SteamTexturePath == SmokeTexturePath ? null : SteamTexturePath;
        RefreshSmokeTexture98(ref _steamTexture, steam);
        // fix6: particles beyond the draw distance are skipped with their trains/industries.
        float limit927=_drawDistance927;
        if(_smokeUploadedRevision!=_smokeRevision||_smokeSortedCamera!=camera.Position||_smokeSortedLimit927!=limit927)
        {
            var cameraPosition=camera.Position;int count=0;
            double limitSquared=limit927>0?(double)(limit927+30)*(limit927+30):double.PositiveInfinity;
            for(int i=0;i<SmokeParticles.Count;i++)
                if((SmokeParticles[i].Position-cameraPosition).LengthSquared<=limitSquared)_smokeOrder[count++]=i;
            Array.Sort(_smokeOrder,0,count,Comparer<int>.Create((a,b)=>
            {
                int order=(SmokeParticles[b].Position-cameraPosition).LengthSquared.CompareTo((SmokeParticles[a].Position-cameraPosition).LengthSquared);
                return order==0?a.CompareTo(b):order;
            }));
            for(int i=0;i<count;i++)
            {
                var p=SmokeParticles[_smokeOrder[i]];int k=i*SmokeInstanceFloats98;
                _smokeInstanceData[k]=p.Position.X;_smokeInstanceData[k+1]=p.Position.Y;_smokeInstanceData[k+2]=p.Position.Z;_smokeInstanceData[k+3]=p.Size;
                _smokeInstanceData[k+4]=p.Color.X;_smokeInstanceData[k+5]=p.Color.Y;_smokeInstanceData[k+6]=p.Color.Z;_smokeInstanceData[k+7]=p.Color.W;_smokeInstanceData[k+8]=p.Rotation;
                // Sign carries the original file-backed V mirror without growing each GPU row.
                _smokeInstanceData[k+9]=p.MirrorV98 ? -1f : p.SteamTexture ? 1f : 0f;
            }
            GL.BindBuffer(BufferTarget.ArrayBuffer,_smokeInstanceVbo);
            if(count>0)GL.BufferSubData(BufferTarget.ArrayBuffer,IntPtr.Zero,count*SmokeInstanceFloats98*sizeof(float),_smokeInstanceData);
            _smokeUploadedRevision=_smokeRevision;_smokeSortedCamera=cameraPosition;_smokeSortedLimit927=limit927;_smokeVisible927=count;
            _smokeCulled927=SmokeParticles.Count-count;
        }
        int visible927=_smokeVisible927;SmokeParticlesCulled927+=_smokeCulled927;
        if(visible927==0)return;
        _smokeShader.Use();_smokeShader.SetMatrix("viewProj",viewProj);
        _smokeShader.SetVector3("cameraRight",camera.Right);_smokeShader.SetVector3("cameraUp",Vector3.Normalize(Vector3.Cross(camera.Right,camera.Forward)));
        _smokeShader.SetVector3("cameraPosition",camera.Position);
        _smokeShader.SetVector3("cameraForward",camera.Forward);_smokeShader.SetVector3("fogColor",_fogColor);_smokeShader.SetFloat("fogDensity",FogDensity);_smokeShader.SetFloat("drawDistance927",_drawDistance927);
        // Select per instance so mixed plumes keep the original alpha order.
        _smokeShader.SetInt("smokeTexture",0);
        _smokeShader.SetInt("steamTexture",_steamTexture is null ? 0 : 1);
        _steamTexture?.Bind(TextureUnit.Texture1);
        _smokeTexture!.Bind(TextureUnit.Texture0);
        SetBlend(true);GL.DepthMask(false);GL.Disable(EnableCap.CullFace);GL.BindVertexArray(_smokeVao);
        GL.DrawArraysInstanced(PrimitiveType.Triangles,0,6,visible927);Count(6,visible927);
        SmokeInstancesDrawn=visible927;SmokeDrawCalls=1;
        GL.BindVertexArray(0);SetBlend(false);GL.DepthMask(true);GL.Enable(EnableCap.CullFace);
    }
    private static void RefreshSmokeTexture98(ref Texture? texture, string? path)
    {
        if (texture?.Path == path) return;
        Texture? next = null;
        if (path is not null)
        {
            var pixels = ImageResult.FromMemory(File.ReadAllBytes(path), ColorComponents.RedGreenBlueAlpha);
            next = new(new TextureImage
            {
                Path = path, Width = pixels.Width, Height = pixels.Height, Rgba = pixels.Data, HasAlpha = true
            });
        }
        texture?.Dispose();
        texture = next;
    }

    private void DisposeEngineSmoke()
    {
        _smokeShader?.Dispose();_smokeTexture?.Dispose();_steamTexture?.Dispose();
        if(_smokeVao!=0)GL.DeleteVertexArray(_smokeVao);
        if(_smokeQuadVbo!=0)GL.DeleteBuffer(_smokeQuadVbo);
        if(_smokeInstanceVbo!=0)GL.DeleteBuffer(_smokeInstanceVbo);
    }
}
