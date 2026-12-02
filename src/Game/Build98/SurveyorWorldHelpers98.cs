#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

internal sealed class SurveyorWorldHelpers98 : IDisposable
{
    private sealed record CameraMesh(int Variant,Mesh Mesh,Texture Texture,bool TwoSided);
    private readonly List<CameraMesh> _cameras=[];
    private readonly List<Texture> _textures=[];
    private readonly Shader _shader;
    private Mesh? _rulerBody,_rulerHandles;
    private Texture? _rulerRadius,_rulerArrow;
    private SurveyorExtras96? _rulerSource;
    private long _extrasRevision=-1,_terrainRevision=-1,_rulerDraftRevision=-1;
    private static readonly VertexAttribute[] Layout=[new(0,3,0),new(1,2,3),new(2,1,5)];
    internal int CameraMeshesDrawn { get; private set; }
    internal int RulerTriangles { get; private set; }

    internal SurveyorWorldHelpers98(string folder)
    {
        _shader=new Shader("""
            #version 430 core
            layout(location=0) in vec3 aPos;
            layout(location=1) in vec2 aUv;
            layout(location=2) in float aPhase;
            uniform mat4 uViewProj, uModel;
            uniform float uTime;
            uniform int uRuler;
            out vec2 vUv;
            out vec3 vColor;
            void main()
            {
                gl_Position=uViewProj*uModel*vec4(aPos,1.0);
                vUv=aUv;
                vColor=uRuler==0?vec3(1.0):0.5+0.5*cos(vec3(
                    0.5*(aPhase+uTime),aPhase+uTime,1.5*(aPhase-uTime)));
            }
            ""","""
            #version 430 core
            in vec2 vUv;
            in vec3 vColor;
            uniform sampler2D uTexture;
            out vec4 FragColor;
            void main()
            {
                vec4 t=texture(uTexture,vUv);
                if(t.a==0.0)discard;
                FragColor=vec4(vColor*t.rgb,t.a);
            }
            """);
        try
        {
            _rulerRadius=LoadTexture(folder,"surveyor-ruler98-radius.png");
            _rulerArrow=LoadTexture(folder,"surveyor-ruler98-arrow.png");
            using var reader=new BinaryReader(File.OpenRead(Path.Combine(folder,"surveyor-camera98.bin")));
            if(reader.ReadUInt32()!=0x38394353||reader.ReadInt32()!=4)
                throw new InvalidDataException("Unexpected Surveyor camera helper geometry.");
            var cameraTextures=new Dictionary<int,Texture>();
            for(int i=0;i<4;i++)
            {
                int variant=reader.ReadInt32(),material=reader.ReadInt32(),sides=reader.ReadInt32();
                int vertices=reader.ReadInt32(),indices=reader.ReadInt32();
                if(variant is <0 or >1||material is <0 or >3||sides is <0 or >1||
                    vertices is <3 or >1024||indices is <3 or >3072||indices%3!=0)
                    throw new InvalidDataException("Invalid Surveyor camera helper mesh.");
                var positions=new float[vertices*6];
                for(int j=0;j<positions.Length;j++)
                {
                    positions[j]=reader.ReadSingle();
                    if(!float.IsFinite(positions[j]))throw new InvalidDataException("Invalid Surveyor camera vertex.");
                }
                var topology=new uint[indices];
                for(int j=0;j<topology.Length;j++)
                {
                    topology[j]=reader.ReadUInt32();
                    if(topology[j]>=vertices)throw new InvalidDataException("Invalid Surveyor camera index.");
                }
                if(!cameraTextures.TryGetValue(material,out var texture))
                    cameraTextures.Add(material,texture=LoadTexture(folder,$"surveyor-camera98-{material}.png"));
                _cameras.Add(new(variant,Create(positions,topology),texture,sides==1));
            }
            if(reader.BaseStream.Position!=reader.BaseStream.Length)
                throw new InvalidDataException("Unexpected Surveyor camera geometry tail.");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private Texture LoadTexture(string folder,string name)
    {
        using var file=File.OpenRead(Path.Combine(folder,name));
        var image=StbImageSharp.ImageResult.FromStream(file,StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        var texture=new Texture(new TextureImage
        {
            Path=name,Width=image.Width,Height=image.Height,Rgba=image.Data,HasAlpha=true
        });
        _textures.Add(texture);
        return texture;
    }

    private static Mesh Create(float[] vertices,uint[] indices)
        => Mesh.CreateAttributed(vertices,indices,6,PrimitiveType.Triangles,Layout);

    internal static Matrix4 CameraModel(Vector3 position,float yaw,float pitch)
    {
        // The editor record stores the look angle rather than the native target.
        // Map the authored IM local +Y look axis to that direction.
        var forward=new Vector3(MathF.Cos(yaw)*MathF.Cos(pitch),MathF.Sin(pitch),MathF.Sin(yaw)*MathF.Cos(pitch));
        if(forward.X*forward.X+forward.Z*forward.Z<.0001f)forward=Vector3.UnitX;
        var right=Vector3.Cross(forward,Vector3.UnitY).Normalized();
        var up=Vector3.Cross(right,forward).Normalized();
        return new(new Vector4(right,0),new Vector4(up,0),new Vector4(-forward,0),new Vector4(position,1));
    }

    internal void Draw(SurveyorEditorDesktop desktop,long terrainRevision,Func<float,float,float?> ground,Matrix4 view,float seconds)
    {
        var extras=desktop.Extras96;
        long rulerDraftRevision=desktop.RulerDraftRevision96;
        CameraMeshesDrawn=0;
        RulerTriangles=0;
        if(!ReferenceEquals(_rulerSource,extras)||_extrasRevision!=extras.Revision||_terrainRevision!=terrainRevision||
            _rulerDraftRevision!=rulerDraftRevision)
        {
            PrepareRulers(desktop.DisplayRulers96(),ground);
            _rulerSource=extras;
            _extrasRevision=extras.Revision;
            _terrainRevision=terrainRevision;
            _rulerDraftRevision=rulerDraftRevision;
        }
        _shader.Use();
        _shader.SetMatrix("uViewProj",view);
        _shader.SetInt("uTexture",0);
        _shader.SetInt("uRuler",0);
        for(int i=0;i<desktop.CameraPoints98.Count;i++)
        {
            var camera = desktop.CameraPoints98[i];
            var position=SurveyorExtras96.V(desktop.DisplayCameraPosition96(i));
            _shader.SetMatrix("uModel",CameraModel(position,camera.Yaw,camera.Pitch));
            foreach(var part in _cameras)
            {
                if(part.Variant!=(camera.Type==0?0:1)||!part.Mesh.IsGpuResident||!part.Texture.IsGpuResident)continue;
                if(part.TwoSided)GL.Disable(EnableCap.CullFace);else GL.Enable(EnableCap.CullFace);
                GL.DepthMask(!part.TwoSided);
                part.Texture.Bind(TextureUnit.Texture0);
                part.Mesh.Draw();
                CameraMeshesDrawn++;
            }
        }
        GL.Disable(EnableCap.CullFace);
        GL.DepthMask(false);
        _shader.SetInt("uRuler",1);
        _shader.SetMatrix("uModel",Matrix4.Identity);
        _shader.SetFloat("uTime",seconds);
        DrawRulerPart(_rulerBody,_rulerRadius);
        DrawRulerPart(_rulerHandles,_rulerArrow);
    }

    private void DrawRulerPart(Mesh? mesh,Texture? texture)
    {
        if(mesh is not { IsGpuResident:true }||texture is not { IsGpuResident:true })return;
        texture.Bind(TextureUnit.Texture0);
        mesh.Draw();
        RulerTriangles+=mesh.IndexCount/3;
    }

    private void PrepareRulers(IEnumerable<SurveyorExtras96.Ruler> rulers,Func<float,float,float?> ground)
    {
        var body=new RulerMesh();
        var handles=new RulerMesh();
        foreach(var ruler in rulers)
        {
            var start=SurveyorExtras96.V(ruler.A);
            var end=SurveyorExtras96.V(ruler.B);
            var direction=SurveyorExtras96.RulerRun96(start,end);
            if(direction.Length<.01f)
            {
                end+=.005f*Vector3.UnitX;
                direction=SurveyorExtras96.RulerRun96(start,end);
            }
            float length=direction.Length;
            if(!(length>0)||!float.IsFinite(length))continue;
            var side=new Vector3(direction.Z,0,-direction.X)/length;
            int segments=(int)(length/5)+1;
            for(int i=0;i<segments;i++)
            {
                bool first=segments>1&&i==0;
                bool last=segments>1&&i==segments-1;
                var offset=side*(segments==1?1f/length:first||last?2.5f:.5f);
                Cut(i,out var a,out var b);
                Cut(i+1,out var d,out var c);
                if(first)handles.Quad(a,b,c,d,new(0,0),new(1,0),new(1,1),new(0,1),i);
                else if(last)handles.Quad(a,b,c,d,new(1,1),new(0,1),new(0,0),new(1,0),i);
                else
                {
                    float endU=segments==1?.5f:1;
                    body.Quad(a,b,c,d,new(0,.24f),new(0,.01f),new(endU,.01f),new(endU,.24f),i);
                }

                void Cut(int index,out Vector3 right,out Vector3 left)
                {
                    var centre=Vector3.Lerp(start,end,(float)index/segments);
                    float floor=ground(centre.X,centre.Z)??centre.Y;
                    right=Lift(centre-offset,floor);
                    left=Lift(centre+offset,floor);
                }
            }
        }

        _rulerBody?.Dispose();
        _rulerHandles?.Dispose();
        _rulerBody=body.Build();
        _rulerHandles=handles.Build();

        Vector3 Lift(Vector3 point,float floor)
        {
            point.Y=MathF.Max(floor,ground(point.X,point.Z)??floor)+1f;
            return point;
        }
    }

    private sealed class RulerMesh
    {
        private readonly List<float> _vertices=[];
        private readonly List<uint> _indices=[];

        internal void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector2 uvA,Vector2 uvB,Vector2 uvC,Vector2 uvD,int phase)
        {
            uint index=(uint)(_vertices.Count/6);
            Vertex(a,uvA,phase);
            Vertex(b,uvB,phase);
            Vertex(c,uvC,phase+1);
            Vertex(d,uvD,phase+1);
            _indices.AddRange([index,index+1,index+2,index,index+2,index+3]);
        }

        private void Vertex(Vector3 point,Vector2 uv,int phase)
        {
            _vertices.Add(point.X);_vertices.Add(point.Y);_vertices.Add(point.Z);
            _vertices.Add(uv.X);_vertices.Add(uv.Y);_vertices.Add(phase);
        }

        internal Mesh? Build()=>_indices.Count==0?null:Create(_vertices.ToArray(),_indices.ToArray());
    }

    public void Dispose()
    {
        _rulerBody?.Dispose();
        _rulerHandles?.Dispose();
        foreach(var item in _cameras)item.Mesh.Dispose();
        foreach(var item in _textures)item.Dispose();
        _shader.Dispose();
    }
}

public sealed partial class TrainzLabWindow
{
    private SurveyorWorldHelpers98? _surveyorWorldHelpers98;
    private bool _surveyorWorldHelpersUnavailable98;

    private void ClearSurveyorWorldHelpers98()
    {
        _surveyorWorldHelpers98?.Dispose();
        _surveyorWorldHelpers98=null;
        _surveyorWorldHelpersUnavailable98=false;
    }

    private void DrawSurveyorWorldHelpers98(float aspect)
    {
        if(_surveyorWorldHelpersUnavailable98||_camera is null||_surveyorDesktop90 is not { } desktop||
            _surveyorEditor90 is not { } editor)return;
        var extras=desktop.Extras96;
        if(extras.Rulers.Count==0&&desktop.CameraPoints98.Count==0&&desktop.RulerDraftRevision96<0)return;

        int program=GL.GetInteger(GetPName.CurrentProgram),vao=GL.GetInteger(GetPName.VertexArrayBinding);
        int activeTexture=GL.GetInteger(GetPName.ActiveTexture);
        GL.ActiveTexture(TextureUnit.Texture0);
        int texture=GL.GetInteger(GetPName.TextureBinding2D);
        bool depth=GL.IsEnabled(EnableCap.DepthTest),depthWrite=GL.GetBoolean(GetPName.DepthWritemask);
        bool cull=GL.IsEnabled(EnableCap.CullFace),blend=GL.IsEnabled(EnableCap.Blend);
        var sourceRgb=(BlendingFactorSrc)GL.GetInteger(GetPName.BlendSrcRgb);
        var destinationRgb=(BlendingFactorDest)GL.GetInteger(GetPName.BlendDstRgb);
        var sourceAlpha=(BlendingFactorSrc)GL.GetInteger(GetPName.BlendSrcAlpha);
        var destinationAlpha=(BlendingFactorDest)GL.GetInteger(GetPName.BlendDstAlpha);
        try
        {
            _surveyorWorldHelpers98??=new(Path.Combine(_options.AssetsDir,"ui","profile-rules"));
            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha,BlendingFactor.OneMinusSrcAlpha);
            _surveyorWorldHelpers98.Draw(desktop,editor.TerrainForDesktop.Revision,TerrainHeightAt,
                _camera.ViewMatrix*_camera.ProjectionMatrix(aspect),(float)_shellWall.Elapsed.TotalSeconds);
        }
        catch(Exception error) when(SurveyorInputFailure90(error))
        {
            ClearSurveyorWorldHelpers98();
            _surveyorWorldHelpersUnavailable98=true;
            DebugLog.Add(DebugSeverity.Warning,"surveyor98","World helper fallback: "+error.Message);
        }
        finally
        {
            Toggle96(EnableCap.DepthTest,depth);
            Toggle96(EnableCap.CullFace,cull);
            Toggle96(EnableCap.Blend,blend);
            GL.DepthMask(depthWrite);
            GL.BlendFuncSeparate(sourceRgb,destinationRgb,sourceAlpha,destinationAlpha);
            GL.UseProgram(program);
            GL.BindVertexArray(vao);
            GL.BindTexture(TextureTarget.Texture2D,texture);
            GL.ActiveTexture((TextureUnit)activeTexture);
        }
    }
}
#endif
