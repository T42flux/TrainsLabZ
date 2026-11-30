using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using StbImageSharp;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private readonly List<float> _derailMarkerVertices=[];
    private Shader? _derailMarkerShader;
    private int _derailMarkerVao,_derailMarkerVbo,_derailMarkerTexture;
    internal int DerailMarkerCount {get;private set;}
    internal IReadOnlyList<float> DerailMarkerVertices=>_derailMarkerVertices;

    private void BuildDerailMarkers()
    {
        _derailMarkerVertices.Clear();DerailMarkerCount=0;
        if(_scene is null||_sim?.NativeWorld is not{}native)return;
        foreach(var car in native.Managers.SelectMany(m=>m.Members).Distinct())
        {
            if(!_sim.DerailState(car).Read()||car.SourceGeometry?.Motion.MotionBlockerWord is not 0||
                !TryTrainDirectionBody(car,out Matrix4 body))continue;
            // The native field0 is this object's vtable pointer interpreted as
            // a float. Use the immutable original TrainCar vtable identity in
            // the port's pointer domain; no native ASLR address enters a save.
            var quad=NativeDerailMarkerGeometry.Quad((float)_sim.FrameTime.Seconds,0xdea8a8);
            Vector2[] uv=[new(0,0),new(0,1),new(1,1),new(1,0)];
            foreach(int i in new[]{0,1,2,0,2,3})
            {
                var p=Vector4.TransformRow(new Vector4(NativeVehicleRenderPlacement.ToRender(quad[i]),1),body).Xyz;
                _derailMarkerVertices.AddRange(new[]{p.X,p.Y,p.Z,uv[i].X,uv[i].Y,1f,1f,1f,.6f});
            }
            DerailMarkerCount++;
        }
    }

    /// <summary>Original529ea0 derailed branch, with the exact source bitmap.</summary>
    private void DrawDerailMarkerWorld()
    {
        BuildDerailMarkers();
        if (!ShellActive || _shellState is not (ShellStateKind.Driver or ShellStateKind.Paused) ||
            _driverCameraMode == "Map view" || _camera is null ||
            ClientSize.X <= 0 || ClientSize.Y <= 0 || _derailMarkerVertices.Count == 0) return;
        bool depth = GL.IsEnabled(EnableCap.DepthTest), blend = GL.IsEnabled(EnableCap.Blend),
            cull = GL.IsEnabled(EnableCap.CullFace);
        GL.GetBoolean(GetPName.DepthWritemask, out bool depthWrite);
        GL.GetInteger(GetPName.CurrentProgram, out int program);
        GL.GetInteger(GetPName.VertexArrayBinding, out int vao);
        GL.GetInteger(GetPName.BlendSrcRgb, out int src);
        GL.GetInteger(GetPName.BlendDstRgb, out int dst);
        GL.GetInteger(GetPName.BlendSrcAlpha, out int srcAlpha);
        GL.GetInteger(GetPName.BlendDstAlpha, out int dstAlpha);
        GL.GetInteger(GetPName.ArrayBufferBinding, out int arrayBuffer);
        GL.GetInteger(GetPName.ActiveTexture, out int activeTexture);
        GL.ActiveTexture(TextureUnit.Texture0);
        GL.GetInteger(GetPName.TextureBinding2D, out int texture0);
        EnsureDerailMarkerGl();
        if (_derailMarkerTexture == 0 || _derailMarkerShader is null)
        {
            GL.ActiveTexture((TextureUnit)activeTexture);
            return;
        }
        GL.Enable(EnableCap.DepthTest); GL.DepthMask(false);
        GL.Disable(EnableCap.CullFace); GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _derailMarkerShader.Use();
        _derailMarkerShader.SetMatrix("uViewProj", _camera.ViewMatrix *
            _camera.ProjectionMatrix(ClientSize.X / (float)ClientSize.Y));
        _derailMarkerShader.SetInt("uTexture", 0);
        GL.ActiveTexture(TextureUnit.Texture0);
        GL.BindTexture(TextureTarget.Texture2D, _derailMarkerTexture);
        GL.BindVertexArray(_derailMarkerVao); GL.BindBuffer(BufferTarget.ArrayBuffer, _derailMarkerVbo);
        int count=_derailMarkerVertices.Count;
        if(_derailMarkerUpload83.Length<count)Array.Resize(ref _derailMarkerUpload83,Math.Max(count,_derailMarkerUpload83.Length*2));
        _derailMarkerVertices.CopyTo(_derailMarkerUpload83);
        GL.BufferData(BufferTarget.ArrayBuffer, count * sizeof(float), _derailMarkerUpload83, BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Triangles, 0, count / 9);
        GL.BindVertexArray(vao); GL.BindBuffer(BufferTarget.ArrayBuffer,arrayBuffer);
        GL.BindTexture(TextureTarget.Texture2D,texture0);
        GL.ActiveTexture((TextureUnit)activeTexture); GL.UseProgram(program);
        GL.DepthMask(depthWrite);
        if (!depth) GL.Disable(EnableCap.DepthTest);
        if (!blend) GL.Disable(EnableCap.Blend);
        if (cull) GL.Enable(EnableCap.CullFace);
        GL.BlendFuncSeparate((BlendingFactorSrc)src,(BlendingFactorDest)dst,
            (BlendingFactorSrc)srcAlpha,(BlendingFactorDest)dstAlpha);
    }

    private float[] _derailMarkerUpload83=Array.Empty<float>();
    private void EnsureDerailMarkerGl()
    {
        if (_derailMarkerShader is not null) return;
        string path = Path.Combine(AppContext.BaseDirectory, "ui", "hud_derailed_icon.png");
        if (!File.Exists(path)) return;
        using var stream = File.OpenRead(path);
        var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        _derailMarkerTexture = GL.GenTexture(); GL.BindTexture(TextureTarget.Texture2D, _derailMarkerTexture);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, image.Width, image.Height, 0,
            PixelFormat.Rgba, PixelType.UnsignedByte, image.Data);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        _derailMarkerShader = new Shader("""
            #version 430 core
            layout(location=0) in vec3 aPos;
            layout(location=1) in vec2 aUv;
            layout(location=2) in vec4 aColor;
            uniform mat4 uViewProj;
            out vec2 vUv; out vec4 vColor;
            void main(){gl_Position=uViewProj*vec4(aPos,1);vUv=aUv;vColor=aColor;}
            """, """
            #version 430 core
            in vec2 vUv; in vec4 vColor; uniform sampler2D uTexture;
            out vec4 fragColor;
            void main(){fragColor=texture(uTexture,vUv)*vColor;}
            """);
        _derailMarkerVao = GL.GenVertexArray(); _derailMarkerVbo = GL.GenBuffer();
        GL.BindVertexArray(_derailMarkerVao); GL.BindBuffer(BufferTarget.ArrayBuffer, _derailMarkerVbo);
        GL.EnableVertexAttribArray(0); GL.VertexAttribPointer(0,3,VertexAttribPointerType.Float,false,36,0);
        GL.EnableVertexAttribArray(1); GL.VertexAttribPointer(1,2,VertexAttribPointerType.Float,false,36,12);
        GL.EnableVertexAttribArray(2); GL.VertexAttribPointer(2,4,VertexAttribPointerType.Float,false,36,20);
        GL.BindVertexArray(0);
    }

    private void DisposeDerailMarkers()
    {
        _derailMarkerVertices.Clear();
        _derailMarkerShader?.Dispose(); _derailMarkerShader = null;
        if (_derailMarkerVbo != 0) GL.DeleteBuffer(_derailMarkerVbo);
        if (_derailMarkerVao != 0) GL.DeleteVertexArray(_derailMarkerVao);
        if (_derailMarkerTexture != 0) GL.DeleteTexture(_derailMarkerTexture);
        _derailMarkerVbo = _derailMarkerVao = _derailMarkerTexture = 0;
    }
}
