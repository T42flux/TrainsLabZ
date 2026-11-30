using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

internal enum SceneSurfacePrecision { DesktopRgba8, OriginalEglRgb565 }

/// <summary>
/// The mobile resolution preference scales the whole game surface, including UI.
/// Original Simulator scaleView582 uses SurfaceHolder.setFixedSize; captured
/// DisplayOpenGLES/UI destination is1258x600 before the system enlarges it.
/// Resolve multisampling at the same dimensions before sampling at the window
/// dimensions: OpenGL cannot resize a multisampled blit. OriginalEglRgb565 follows
/// the live chosen EGL component depths5/6/5/0+24/8, without decoding vendor115
/// bytes. Destination sample count/pattern remains a separate desktop adapter.
/// </summary>
internal sealed class SceneResolutionTarget : IDisposable
{
    private int _world, _resolve, _colour, _depth, _texture, _vao;
    private Shader? _composite;
    private int _samples;
    private Vector2i _window;
    private Vector2i _allocatedSize;
    private int _destination;
    private SceneSurfacePrecision _allocatedPrecision;
    public Vector2i Size { get; private set; }
    public bool Active { get; private set; }
    public bool IsResampled { get; private set; }
    public SceneSurfacePrecision Precision { get; private set; }
    public int AllocationCount { get; private set; }
    public int Samples => Active ? _samples : 0;
    public int CompositeTexture => _texture;
    public int ResolveFramebuffer => _resolve;

    public static Vector2i ScaledSize(int width, int height, float factor) => new(
        Math.Max(1, (int)(width * Math.Clamp(factor, 0.01f, 1f))),
        Math.Max(1, (int)(height * Math.Clamp(factor, 0.01f, 1f))));

    public void Begin(int width, int height, float factor, int destinationFramebuffer = 0,
        SceneSurfacePrecision precision = SceneSurfacePrecision.DesktopRgba8)
    {
        _window = new(width, height);
        _destination = destinationFramebuffer;
        Precision=precision;
        var size = ScaledSize(width, height, factor);
        IsResampled = size != _window;
        // Off retains original EGL colour/depth precision at native1:1 too.
        Active = IsResampled || precision==SceneSurfacePrecision.OriginalEglRgb565;
        if (!Active)
        {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, _destination);
            GL.Viewport(0, 0, width, height);
            Size = _window;
            return;
        }
        // Query the actual destination, including a reference-capture FBO.
        // A previous native target must never feed its sample state back here.
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _destination);
        int samples = Math.Max(0, GL.GetInteger(GetPName.Samples));
        if (_world == 0 || size != _allocatedSize || samples != _samples || precision!=_allocatedPrecision)
            Allocate(size, samples,precision);
        Size = size;
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _world);
        GL.Viewport(0, 0, Size.X, Size.Y);
    }

    private void Allocate(Vector2i size, int samples,SceneSurfacePrecision precision)
    {
        DeleteTargets();
        Size = _allocatedSize = size; _samples = samples;
        _allocatedPrecision=precision;
        bool original=precision==SceneSurfacePrecision.OriginalEglRgb565;
        _world = GL.GenFramebuffer();
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _world);
        _colour = GL.GenRenderbuffer();
        GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _colour);
        var colourFormat=original?(RenderbufferStorage)SizedInternalFormat.Rgb565:RenderbufferStorage.Rgba8;
        if(samples==0)GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer,colourFormat,size.X,size.Y);
        else GL.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer,samples,colourFormat,size.X,size.Y);
        GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
            RenderbufferTarget.Renderbuffer, _colour);
        _depth = GL.GenRenderbuffer();
        GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _depth);
        var depthFormat=original?RenderbufferStorage.Depth24Stencil8:RenderbufferStorage.DepthComponent24;
        if(samples==0)GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer,depthFormat,size.X,size.Y);
        else GL.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer,samples,depthFormat,size.X,size.Y);
        GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer,
            original?FramebufferAttachment.DepthStencilAttachment:FramebufferAttachment.DepthAttachment,
            RenderbufferTarget.Renderbuffer, _depth);
        RequireComplete("world");

        _resolve = GL.GenFramebuffer();
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _resolve);
        _texture = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, _texture);
        GL.TexImage2D(TextureTarget.Texture2D, 0, original?(PixelInternalFormat)SizedInternalFormat.Rgb565:PixelInternalFormat.Rgba8,
            size.X, size.Y, 0, original?PixelFormat.Rgb:PixelFormat.Rgba,
            original?PixelType.UnsignedShort565:PixelType.UnsignedByte, IntPtr.Zero);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
            TextureTarget.Texture2D, _texture, 0);
        RequireComplete("resolve");
        AllocationCount++;
    }

    private static void RequireComplete(string name)
    {
        var status = GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        if (status != FramebufferErrorCode.FramebufferComplete)
            throw new InvalidOperationException($"resolution scaling {name} framebuffer: {status}");
    }

    public void Composite()
    {
        if (!Active) return;
        bool scissor = GL.IsEnabled(EnableCap.ScissorTest);
        GL.Disable(EnableCap.ScissorTest);
        GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _world);
        GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _resolve);
        GL.BlitFramebuffer(0, 0, Size.X, Size.Y, 0, 0, Size.X, Size.Y,
            ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _destination);
        GL.Viewport(0, 0, _window.X, _window.Y);
        GL.Clear(ClearBufferMask.DepthBufferBit);
        _composite ??= new Shader("""
            #version 430 core
            out vec2 uv;
            void main() {
                vec2 p = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2);
                uv = p;
                gl_Position = vec4(p * 2.0 - 1.0, 0.0, 1.0);
            }
            """, """
            #version 430 core
            in vec2 uv;
            uniform sampler2D worldColour;
            uniform int resampleWorld;
            out vec4 colour;
            void main() {
                if (resampleWorld != 0) colour = texture(worldColour, uv);
                else colour = texelFetch(worldColour, ivec2(gl_FragCoord.xy), 0);
            }
            """);
        if (_vao == 0) _vao = GL.GenVertexArray();
        bool depth = GL.IsEnabled(EnableCap.DepthTest);
        bool blend = GL.IsEnabled(EnableCap.Blend);
        bool cull = GL.IsEnabled(EnableCap.CullFace);
        GL.Disable(EnableCap.DepthTest); GL.Disable(EnableCap.Blend); GL.Disable(EnableCap.CullFace);
        _composite.Use(); _composite.SetInt("worldColour", 0);
        _composite.SetInt("resampleWorld", IsResampled ? 1 : 0);
        GL.ActiveTexture(TextureUnit.Texture0); GL.BindTexture(TextureTarget.Texture2D, _texture);
        GL.BindVertexArray(_vao);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 3);
        if (depth) GL.Enable(EnableCap.DepthTest);
        if (blend) GL.Enable(EnableCap.Blend);
        if (cull) GL.Enable(EnableCap.CullFace);
        if (scissor) GL.Enable(EnableCap.ScissorTest);
    }

    private void DeleteTargets()
    {
        if (_world != 0) GL.DeleteFramebuffer(_world);
        if (_resolve != 0) GL.DeleteFramebuffer(_resolve);
        if (_colour != 0) GL.DeleteRenderbuffer(_colour);
        if (_depth != 0) GL.DeleteRenderbuffer(_depth);
        if (_texture != 0) GL.DeleteTexture(_texture);
        _world = _resolve = _colour = _depth = _texture = 0;
    }

    public void Dispose()
    {
        DeleteTargets();
        if (_vao != 0) GL.DeleteVertexArray(_vao);
        _vao = 0; _composite?.Dispose(); _composite = null;
    }
}
