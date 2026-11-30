using System.Runtime.InteropServices;
using OpenTK.Mathematics;
using D = OpenTK.Graphics.OpenGL4;
using E = OpenTK.Graphics.ES30;
using TrainzLab.Platform.Android;

namespace TrainzLab.Engine.Android;

/// <summary>Actual GLES dispatch for existing GL4-shaped engine call sites.
/// Only typed semantically shared APIs are forwarded. Desktop-only reads have
/// genuine ES alternatives below; unsupported debug/stage operations fail by name.</summary>
public static partial class GlesGateway
{
    [ThreadStatic] private static AndroidGraphicsSurface? _surface;
    [ThreadStatic] private static long _generation;
    [ThreadStatic] private static HashSet<string>? _extensions;
    [ThreadStatic] private static long _guardCalls136;
    [ThreadStatic] private static long _guardTicks136;
    [ThreadStatic] private static long _guardFull136;
    // fix2: surface epoch at the last full EGL check on this thread; 0 = check again.
    [ThreadStatic] private static long _validatedEpoch;
    // Interval totals, not GPU time. First sample also includes scene setup.
    public static object TakeGuardSample136()
    {
        // fix2: cpuMs now covers only the full EGL checks (fullChecks); the other calls are a cached compare.
        var sample=new { calls=_guardCalls136, cpuMs=_guardTicks136*1000.0/System.Diagnostics.Stopwatch.Frequency, fullChecks=_guardFull136 };
        _guardCalls136=0;_guardTicks136=0;_guardFull136=0;
        return sample;
    }
    public static float AnisotropyMaximum { get; private set; } = 1;
    public static void Attach(AndroidGraphicsSurface surface) { _surface = surface; _validatedEpoch = 0; }
    /// <summary>fix2: forces one full EGL check on the first GL call of the frame.</summary>
    public static void BeginFrameValidation() => _validatedEpoch = 0;
    internal static void RequireCurrent()
    {
        _guardCalls136++;
        // fix2: the EGL binding only changes through AndroidGraphicsSurface, which moves CurrentEpoch
        // whenever it may change it; until then the last full check still holds.
        var surface=_surface;
        if (surface is not null && _validatedEpoch != 0 && surface.CurrentEpoch == _validatedEpoch && surface.ContextGeneration == _generation)
            return;
        RequireCurrentFull();
    }
    private static void RequireCurrentFull()
    {
        long started=System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            _validatedEpoch=0;
            if (_surface is null || !_surface.IsCurrent || _surface.ContextGeneration != _generation)
                throw new InvalidOperationException("The real GLES engine context is absent or its generation changed.");
            _validatedEpoch=_surface.CurrentEpoch;
        }
        finally
        {
            _guardFull136++;
            _guardTicks136+=System.Diagnostics.Stopwatch.GetTimestamp()-started;
        }
    }
    public static void LoadAndroidBindings()
    {
        if (_surface is null || !_surface.IsCurrent) throw new InvalidOperationException("Current Android EGL context required.");
        E.GL.LoadBindings(new Resolver(_surface));
        _generation = _surface.ContextGeneration;
        _validatedEpoch = 0;
        E.GL.GetInteger(E.GetPName.MajorVersion,out int major);
        E.GL.GetInteger(E.GetPName.MinorVersion,out int minor);
        // GetTexLevelParameter, used by the actual engine's resource checks,
        // is ES3.1, not a silently emulated desktop query on an ES3.0 device.
        if (major < 3 || major == 3 && minor < 1)
            throw new NotSupportedException($"This engine gateway requires actual GLES3.1; driver reports {major}.{minor}.");
        E.GL.GetInteger(E.GetPName.NumExtensions,out int count);
        _extensions = new(StringComparer.Ordinal);
        for(int i=0;i<count;i++) _extensions.Add(E.GL.GetString(E.StringNameIndexed.Extensions,i));
        AnisotropyMaximum = 1;
        if (_extensions.Contains("GL_EXT_texture_filter_anisotropic") || _extensions.Contains("GL_ARB_texture_filter_anisotropic"))
        {
            E.GL.GetFloat((E.GetPName)0x84FF,out float maximum);
            AnisotropyMaximum = Math.Clamp(maximum,1,16);
        }
        var error=E.GL.GetError();
        if(error!=E.ErrorCode.NoError)throw new IOException("Actual GLES capability query failed: "+error);
    }
    public static void LoadBindings(OpenTK.IBindingsContext desktopContext)
        =>throw new NotSupportedException("Desktop GLFW binding initialization is not an Android path; use the source-ported shell's actual EGL binding loader.");
    private sealed class Resolver : OpenTK.IBindingsContext
    {
        private readonly AndroidGraphicsSurface _surface;
        public Resolver(AndroidGraphicsSurface surface)=>_surface=surface;
        public nint GetProcAddress(string name)=>_surface.GetProcAddress(name);
    }
    public static string GetString(D.StringName name)
    {
        RequireCurrent();
        if(name==D.StringName.Extensions)return string.Join(' ',_extensions??throw new InvalidOperationException("Extensions not queried."));
        return E.GL.GetString((E.StringName)(int)name);
    }
    public static int CreateShader(D.ShaderType type)
    {
        RequireCurrent();
        if(type is not (D.ShaderType.VertexShader or D.ShaderType.FragmentShader))
            throw new NotSupportedException("This source port only admits actual vertex/fragment shaders; reached "+type);
        return E.GL.CreateShader((E.ShaderType)(int)type);
    }
    public static void PolygonOffset(float factor,float units)
    {
        RequireCurrent();
        E.GL.PolygonOffset(factor,units);
    }

    public static void ShaderSource(int shader,string source)
    {
        RequireCurrent();
        E.GL.ShaderSource(shader,EsShaderSource.Translate(source));
        // The EXISTING Shader.Compile and link checks still consume actual
        // driver statuses/info logs. Translation is never reported as GPU success.
    }
    public static void PolygonMode(D.TriangleFace face,D.PolygonMode mode)
    {
        RequireCurrent();
        if(face!=D.TriangleFace.FrontAndBack || mode!=D.PolygonMode.Fill)
            throw new NotSupportedException("GLES has no polygon-mode wireframe. A real edge-index debug pass is required.");
        // ES rasterization IS filled triangles. This validates an exact fixed
        // raster invariant, not a missing draw or pretend GL operation.
    }
    public static void Enable(D.EnableCap cap)
    {
        RequireCurrent();
        // GL_LINE_SMOOTH is desktop-only. GLES line coverage follows the
        // actual multisample framebuffer; forwarding 0x0B20 sets INVALID_ENUM
        // and wrongly poisons the next deferred-mesh allocation error check.
        if(cap==D.EnableCap.LineSmooth)return;
        if(cap==D.EnableCap.Multisample)
        {
            // ES multisample rasterization is fixed by the ACTUAL framebuffer's
            // sample count, not a GL_MULTISAMPLE switch. SceneResolutionTarget
            // already queries/allocates the real sample count and resolve path.
            E.GL.GetInteger(E.GetPName.Samples,out int samples);
            if(samples<0)throw new IOException("Invalid actual GLES framebuffer sample count.");
            return;
        }
        E.GL.Enable((E.EnableCap)(int)cap);
    }
    public static void Disable(D.EnableCap cap)
    {
        RequireCurrent();
        // GL_LINE_SMOOTH is desktop-only. GLES line coverage follows the
        // actual multisample framebuffer; forwarding 0x0B20 sets INVALID_ENUM
        // and wrongly poisons the next deferred-mesh allocation error check.
        if(cap==D.EnableCap.LineSmooth)return;
        if(cap==D.EnableCap.Multisample)
            throw new NotSupportedException("ES cannot disable MSAA with a desktop switch; bind an actual single-sample framebuffer instead.");
        E.GL.Disable((E.EnableCap)(int)cap);
    }
    public static bool IsEnabled(D.EnableCap cap)
    {
        RequireCurrent();
        if(cap==D.EnableCap.Multisample)
            throw new NotSupportedException("ES has no desktop MULTISAMPLE enable-state query; inspect actual framebuffer Samples instead. No guessed boolean is returned.");
        return E.GL.IsEnabled((E.EnableCap)(int)cap);
    }
    public static void DrawElements(D.PrimitiveType mode,int count,D.DrawElementsType type,int byteOffset)
    { RequireCurrent();E.GL.DrawElements((E.PrimitiveType)(int)mode,count,(E.DrawElementsType)(int)type,(nint)byteOffset); }

    public static void GetBufferSubData<T>(D.BufferTarget target,nint offset,int bytes,T[] output) where T:unmanaged
    {
        RequireCurrent();
        if(bytes<0 || output.LongLength*Marshal.SizeOf<T>()<bytes)throw new ArgumentOutOfRangeException(nameof(bytes));
        nint mapped=E.GL.MapBufferRange((E.BufferTarget)(int)target,offset,bytes,E.MapBufferAccessMask.MapReadBit);
        if(mapped==0)throw new IOException("Actual GLES mapped-buffer read failed.");
        try
        {
            unsafe
            {
                fixed(T* destination=output)Buffer.MemoryCopy((void*)mapped,destination,output.LongLength*sizeof(T),bytes);
            }
        }
        finally { if(!E.GL.UnmapBuffer((E.BufferTarget)(int)target))throw new IOException("Actual GLES mapped-buffer contents became invalid."); }
    }
    public static void GetTexImage(D.TextureTarget target,int level,D.PixelFormat format,D.PixelType type,byte[] output)
    {
        RequireCurrent();
        if(target!=D.TextureTarget.Texture2D || type!=D.PixelType.UnsignedByte || format is not(D.PixelFormat.Rgb or D.PixelFormat.Rgba))
            throw new NotSupportedException("Reached unsupported texture readback layout; no CPU substitute is returned.");
        E.GL.GetInteger(E.GetPName.TextureBinding2D,out int texture);
        E.GL.GetTexLevelParameter(E.TextureTarget.Texture2D,level,E.GetTextureParameter.TextureWidth,out int width);
        E.GL.GetTexLevelParameter(E.TextureTarget.Texture2D,level,E.GetTextureParameter.TextureHeight,out int height);
        int components=format==D.PixelFormat.Rgb?3:4;
        if(width<=0||height<=0||output.LongLength<checked((long)width*height*components))throw new InvalidDataException("Texture readback output does not fit the actual image.");
        E.GL.GetInteger(E.GetPName.ReadFramebufferBinding,out int previous);
        E.GL.GetInteger(E.GetPName.PackAlignment,out int alignment);
        E.GL.GetInteger(E.GetPName.ReadBuffer,out int readBuffer);
        int framebuffer=E.GL.GenFramebuffer();
        try
        {
            E.GL.BindFramebuffer(E.FramebufferTarget.ReadFramebuffer,framebuffer);
            E.GL.FramebufferTexture2D(E.FramebufferTarget.ReadFramebuffer,E.FramebufferAttachment.ColorAttachment0,E.TextureTarget2d.Texture2D,texture,level);
            if(E.GL.CheckFramebufferStatus(E.FramebufferTarget.ReadFramebuffer)!=E.FramebufferErrorCode.FramebufferComplete)
                throw new NotSupportedException("Actual source texture is not color-renderable for GLES FBO readback.");
            E.GL.ReadBuffer(E.ReadBufferMode.ColorAttachment0);
            E.GL.PixelStore(E.PixelStoreParameter.PackAlignment,1);
            E.GL.ReadPixels(0,0,width,height,(E.PixelFormat)(int)format,E.PixelType.UnsignedByte,output);
            var error=E.GL.GetError();
            if(error!=E.ErrorCode.NoError)throw new IOException("Actual GLES texture readback failed: "+error);
        }
        finally
        {
            E.GL.BindFramebuffer(E.FramebufferTarget.ReadFramebuffer,previous);
            E.GL.ReadBuffer((E.ReadBufferMode)readBuffer);
            E.GL.PixelStore(E.PixelStoreParameter.PackAlignment,alignment);
            E.GL.DeleteFramebuffer(framebuffer);
        }
    }
}

/// <summary>Explicit source dialect conversion for the engine's vertex/fragment
/// subset. Retains shader bodies and varying/matrix conventions, adds required ES
/// precision, rejects unsupported stages/features. Actual driver compile/link
/// remains mandatory and is never replaced by this syntax check.</summary>
public static class EsShaderSource
{
    public static string Translate(string source)
    {
        if(source.TrimStart().StartsWith("#version 310 es",StringComparison.Ordinal))return source;
        string normalized=source.Replace("\r\n","\n").TrimStart();
        const string header="#version 430 core";
        if(!normalized.StartsWith(header+"\n",StringComparison.Ordinal))
            throw new NotSupportedException("Unreviewed shader dialect: explicit GLSL430 vertex/fragment source required.");
        string body=normalized[(header.Length+1)..];
        // Reviewed ES type corrections, not global integer-token replacement:
        // desktop GLSL permits these mixed integer/float operations while ES
        // rejects them. Preserve integer array indices, loop counters and flags.
        if(body.Contains("uniform vec3 uViewport;",StringComparison.Ordinal))
            body=body.Replace("aPos.x/uViewport.x*2-1,1-aPos.y/uViewport.y*2,0,1",
                "aPos.x/uViewport.x*2.0-1.0,1.0-aPos.y/uViewport.y*2.0,0.0,1.0");
        if(body.Contains("uniform float uWeather,uNight;",StringComparison.Ordinal))
            body=body.Replace("uWeather>=1)","uWeather>=1.0)").Replace("uNight>=1)","uNight>=1.0)");
        if(body.Contains("uniform sampler2D smokeTexture;",StringComparison.Ordinal))
            body=body.Replace("float fog=1-exp(","float fog=1.0-exp(").Replace("clamp(fog,0,1)","clamp(fog,0.0,1.0)");
        if(body.Contains("uniform sampler2D uOpacityTexture;",StringComparison.Ordinal))
        {
            foreach(var pair in new (string From,string To)[]{
                ("f*f*f*(f*(f*6-15)+10)","f*f*f*(f*(f*6.0-15.0)+10.0)"),
                ("float v=0,weight=0.5;","float v=0.0,weight=0.5;"),
                ("/(2*e)","/(2.0*e)"),("if(view.y<0)","if(view.y<0.0)"),
                ("pow(1-max(dot(n,view),0),5)","pow(1.0-max(dot(n,view),0.0),5.0)"),
                ("pow(max(dot(reflect(-uLight,n),view),0),80)","pow(max(dot(reflect(-uLight,n),view),0.0),80.0)"),
                ("max(dot(n,uLight),0)","max(dot(n,uLight),0.0)"),("/20*uUv.xy","/20.0*uUv.xy"),
                ("mix(1,texture(","mix(1.0,texture("),("float fog=1-exp(","float fog=1.0-exp("),
                ("clamp(fog,0,1)","clamp(fog,0.0,1.0)")}) body=body.Replace(pair.From,pair.To);
        }
        foreach(string token in new[]{"gl_ClipDistance","gl_CullDistance","gl_PrimitiveID","gl_Layer","gl_ViewportIndex", "dvec", "dmat", "double", "samplerBuffer", "gl_FragData", "#extension"})
            if(System.Text.RegularExpressions.Regex.IsMatch(body,@"\b"+System.Text.RegularExpressions.Regex.Escape(token)+@"\b"))
                throw new NotSupportedException("Unported shader construct: "+token);
        return "#version 310 es\nprecision highp float;\nprecision highp int;\nprecision highp sampler2D;\nprecision highp sampler2DArray;\nprecision highp samplerCube;\n"+body;
    }
}
