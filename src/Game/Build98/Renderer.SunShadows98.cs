using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    private const TextureUnit SunShadowUnit98 = TextureUnit.Texture10;
    private const string SunShadowVertex98 = """
        #version 430 core
        layout(location=0) in vec3 aPos;
        layout(location=3) in vec2 aUv;
        layout(location=4) in vec4 iM0;
        layout(location=5) in vec4 iM1;
        layout(location=6) in vec4 iM2;
        layout(location=7) in vec4 iM3;
        uniform mat4 uShadowModel98, uSunShadowView98;
        uniform int uShadowInstanced98;
        out vec2 shadowUv98;
        void main()
        {
            mat4 model = uShadowInstanced98 == 1 ? mat4(iM0,iM1,iM2,iM3) : uShadowModel98;
            gl_Position = uSunShadowView98 * model * vec4(aPos,1.0);
            shadowUv98 = aUv;
        }
        """;

    // ES 3.0 renderable formats. Encode depth into two RGBA8 channels so the
    // depth attachment can use a transient renderbuffer on tile-based GPUs.
    private const string SunShadowFragment98 = """
        #version 430 core
        in vec2 shadowUv98;
        uniform sampler2D uShadowCutTexture98;
        uniform int uShadowCutMode98;
        uniform float uShadowOpacity98;
        out vec4 color;
        void main()
        {
            float opacity = uShadowOpacity98;
            if (uShadowCutMode98 == 2) opacity *= texture(uShadowCutTexture98,shadowUv98).a;
            if (uShadowCutMode98 != 0 && opacity < 0.5) discard;
            float code = floor(gl_FragCoord.z * 65535.0 + 0.5);
            float high = floor(code / 256.0);
            color = vec4(high,code - high * 256.0,0.0,255.0) / 255.0;
        }
        """;

    internal const string SunShadowReceiver98 = """
        uniform sampler2D uSunShadowTexture98;
        uniform mat4 uSunShadowView98;
        uniform vec3 uSunShadowSampling98;
        float sunShadowCompare98(vec2 uv,float reference)
        {
            vec2 packedDepth = texture(uSunShadowTexture98,uv).rg;
            return step(reference,dot(packedDepth,vec2(65280.0,255.0) / 65535.0));
        }
        float sunShadowVisibility98(vec3 world,float incidence)
        {
            if (uSunShadowSampling98.z <= 0.0) return 1.0;
            vec3 box = (uSunShadowView98 * vec4(world,1.0)).xyz;
            // These derivatives describe the actual triangle in light space.
            // A neighbouring texel on the same sloping surface has a different
            // depth from the fragment, even though nothing occludes it.
            vec3 plane = cross(dFdx(box),dFdy(box));
            float edge = max(abs(box.x),abs(box.y));
            if (edge >= 1.0 || abs(box.z) >= 1.0) return 1.0;
            vec3 projected = box * 0.5 + 0.5;
            float bias = mix(0.28,0.09,clamp(incidence,0.0,1.0)) * uSunShadowSampling98.y;
            float reference = projected.z - bias;
            // Filter the comparisons, not the two-channel packed depths.
            float stepSize = uSunShadowSampling98.x;
            vec2 p = projected.xy / stepSize - 0.5;
            vec2 uv = (floor(p) + 0.5) * stepSize;
            vec2 blend = fract(p);
            // A horizontal receiver can exceed a slope of eight in shadow UV
            // space while the sun is still above the pass's horizon cutoff.
            // Keep the exact triangle plane for all nondegenerate projections.
            vec2 gradient = abs(plane.z) > length(plane) * 0.001
                ? -plane.xy / plane.z : vec2(0.0);
            float a = sunShadowCompare98(uv,reference + dot(gradient,uv-projected.xy));
            float b = sunShadowCompare98(uv + vec2(stepSize,0),
                reference + dot(gradient,uv + vec2(stepSize,0)-projected.xy));
            float c = sunShadowCompare98(uv + vec2(0,stepSize),
                reference + dot(gradient,uv + vec2(0,stepSize)-projected.xy));
            float d = sunShadowCompare98(uv + vec2(stepSize),
                reference + dot(gradient,uv + vec2(stepSize)-projected.xy));
            float lit = mix(mix(a,b,blend.x),mix(c,d,blend.x),blend.y);
            float fade = 1.0 - smoothstep(0.82,1.0,max(edge,abs(box.z)));
            return mix(1.0,lit,fade * uSunShadowSampling98.z);
        }
        """;

    private Shader? _sunDepth98;
    private int _sunShadowFramebuffer98, _sunShadowTexture98, _sunShadowDepth98, _sunShadowSize98;
    private bool _sunShadowUnavailable98;
    private readonly float[] _sunShadowClear98 = new float[4];
    private readonly int[] _sunShadowViewport98 = new int[4];
    private Matrix4 _sunShadowView98;
    private Vector3 _sunShadowSampling98;
    private int _sunShadowCasterCount98, _sunShadowVehicleCount98;

    internal static Matrix4 SunShadowView98(Vector3 center, Vector3 sun, float radius, int size)
    {
        sun.Normalize();
        var up = MathF.Abs(sun.Y) > .98f ? Vector3.UnitZ : Vector3.UnitY;
        var right = Vector3.Cross(up, sun).Normalized();
        var vertical = Vector3.Cross(sun, right);
        float texel = 2f * radius / size;
        float horizontal = Vector3.Dot(center, right), height = Vector3.Dot(center, vertical);
        center += right * (MathF.Round(horizontal / texel) * texel - horizontal) +
                  vertical * (MathF.Round(height / texel) * texel - height);
        var view = Matrix4.LookAt(center + sun * (radius * 3f), center, up);
        return view * Matrix4.CreateOrthographic(2f * radius, 2f * radius, 0f, radius * 6f);
    }

    private void PrepareSunShadows98(Scene? scene, Camera camera, bool wireframe, bool debugFlat,
        RailyardPreview? preview = null)
    {
        _sunShadowSampling98 = Vector3.Zero;
        _sunShadowCasterCount98 = _sunShadowVehicleCount98 = 0;
        ResetSunShadowAdmission98();
        Vector3 direction = preview is null ? _sunDir : NativeRailyardLighting.DirectionToLight;
        Vector3 light = preview is null ? _sunColor : NativeRailyardLighting.ParallelDiffuse;
        if (!Shadows98 || _sunShadowUnavailable98 || debugFlat || wireframe ||
            (preview is null && direction.Y <= .02f) || MathF.Max(light.X, MathF.Max(light.Y, light.Z)) <= .001f) return;

        bool mobile = OperatingSystem.IsAndroid();
        int size = mobile || preview is not null ? 1024 : 2048;
        float radius = preview is not null ? 34f : mobile ? 145f : 235f;
        if (LowEnd97f10.Enabled) radius *= .8f;
        Vector3 center = camera.Position + camera.Forward * (radius * .44f);
        _sunShadowView98 = SunShadowView98(center, direction, radius, size);
        var lightFrustum = Frustum.FromViewProj(_sunShadowView98);

        int framebuffer = GL.GetInteger(GetPName.DrawFramebufferBinding);
        int program = GL.GetInteger(GetPName.CurrentProgram);
        int vao = GL.GetInteger(GetPName.VertexArrayBinding);
        int arrayBuffer = GL.GetInteger(GetPName.ArrayBufferBinding);
        int activeTexture = GL.GetInteger(GetPName.ActiveTexture);
        var depthFunction = (DepthFunction)GL.GetInteger(GetPName.DepthFunc);
        bool depthWrite = GL.GetBoolean(GetPName.DepthWritemask);
        bool depth = GL.IsEnabled(EnableCap.DepthTest), blend = GL.IsEnabled(EnableCap.Blend);
        bool cull = GL.IsEnabled(EnableCap.CullFace), dither = GL.IsEnabled(EnableCap.Dither);
        bool scissor = GL.IsEnabled(EnableCap.ScissorTest);
        GL.GetInteger(GetPName.Viewport, _sunShadowViewport98);
        GL.GetFloat(GetPName.ColorClearValue, _sunShadowClear98);
        GL.ActiveTexture(TextureUnit.Texture0);
        int texture = GL.GetInteger(GetPName.TextureBinding2D);
        try
        {
            if (!EnsureSunShadowTarget98(size)) return;
            GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _sunShadowFramebuffer98);
            GL.Viewport(0, 0, size, size);
            GL.ClearColor(1, 1, 1, 1);
            GL.Disable(EnableCap.ScissorTest);
            GL.Disable(EnableCap.Blend);
            GL.Disable(EnableCap.Dither);
            GL.Enable(EnableCap.DepthTest);
            GL.DepthMask(true);
            GL.DepthFunc(DepthFunction.Less);
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
            _sunDepth98!.Use();
            _sunDepth98.SetMatrix("uSunShadowView98", _sunShadowView98);
            if (scene is not null)
            {
                DrawSunShadowWorld98(scene, lightFrustum);
                if (!StructuresOnly) DrawSunShadowVehicles98(scene, lightFrustum);
            }
            if (preview is not null)
            {
                foreach (var part in preview.Shed) DrawSunShadowMesh98(part.Mesh, part.Model, part.Material, part.Lighting.Opacity);
                foreach (var part in preview.Vehicle) DrawSunShadowMesh98(part.Mesh, part.Model, part.Material, part.Lighting.Opacity);
            }
            float sunAboveHorizon = preview is null ? Math.Clamp((direction.Y - .02f) / .12f, 0f, 1f) : 1f;
            _sunShadowSampling98 = new(1f / size, 1f / (radius * 6f), sunAboveHorizon);
        }
        finally
        {
            GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, framebuffer);
            GL.Viewport(_sunShadowViewport98[0], _sunShadowViewport98[1], _sunShadowViewport98[2], _sunShadowViewport98[3]);
            GL.ClearColor(_sunShadowClear98[0], _sunShadowClear98[1], _sunShadowClear98[2], _sunShadowClear98[3]);
            GL.DepthMask(depthWrite);
            GL.DepthFunc(depthFunction);
            RestoreSunShadowState98(EnableCap.DepthTest, depth);
            RestoreSunShadowState98(EnableCap.Blend, blend);
            RestoreSunShadowState98(EnableCap.CullFace, cull);
            RestoreSunShadowState98(EnableCap.Dither, dither);
            RestoreSunShadowState98(EnableCap.ScissorTest, scissor);
            GL.BindVertexArray(vao);
            GL.BindBuffer(BufferTarget.ArrayBuffer, arrayBuffer);
            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, texture);
            GL.ActiveTexture((TextureUnit)activeTexture);
            GL.UseProgram(program);
        }
    }

    private static void RestoreSunShadowState98(EnableCap capability, bool enabled)
    {
        if (enabled) GL.Enable(capability);
        else GL.Disable(capability);
    }

    private bool EnsureSunShadowTarget98(int size)
    {
        if (_sunShadowSize98 == size) return true;
        DisposeSunShadowTarget98();
        _sunShadowTexture98 = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, _sunShadowTexture98);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8,
            size, size, 0, PixelFormat.Rgba, PixelType.UnsignedByte, IntPtr.Zero);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        _sunShadowFramebuffer98 = GL.GenFramebuffer();
        GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _sunShadowFramebuffer98);
        GL.FramebufferTexture2D(FramebufferTarget.DrawFramebuffer, FramebufferAttachment.ColorAttachment0,
            TextureTarget.Texture2D, _sunShadowTexture98, 0);
        int renderbuffer = GL.GetInteger(GetPName.RenderbufferBinding);
        _sunShadowDepth98 = GL.GenRenderbuffer();
        GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _sunShadowDepth98);
        GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer, RenderbufferStorage.DepthComponent16, size, size);
        GL.FramebufferRenderbuffer(FramebufferTarget.DrawFramebuffer, FramebufferAttachment.DepthAttachment,
            RenderbufferTarget.Renderbuffer, _sunShadowDepth98);
        GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, renderbuffer);
        var status = GL.CheckFramebufferStatus(FramebufferTarget.DrawFramebuffer);
        if (status != FramebufferErrorCode.FramebufferComplete)
        {
            _sunShadowUnavailable98 = true;
            DisposeSunShadowTarget98();
            Console.WriteLine($"Sun shadows framebuffer: {status}");
            return false;
        }
        _sunDepth98 ??= new Shader(SunShadowVertex98, SunShadowFragment98);
        _sunDepth98.Use();
        _sunDepth98.SetInt("uShadowCutTexture98", 0);
        _sunShadowSize98 = size;
        return true;
    }

    private void BindSunShadowReceivers98(Shader shader)
    {
        shader.SetVector3("uSunShadowSampling98", _sunShadowSampling98);
        if (_sunShadowSampling98.Z <= 0f) return;
        shader.SetInt("uSunShadowTexture98", 10);
        shader.SetMatrix("uSunShadowView98", _sunShadowView98);
        GL.ActiveTexture(SunShadowUnit98);
        GL.BindTexture(TextureTarget.Texture2D, _sunShadowTexture98);
        GL.ActiveTexture(TextureUnit.Texture0);
    }

    private bool SelectSunShadowMaterial98(SceneMaterial? material, bool instanced, float? opacity = null)
    {
        if (material is { SuppressSunShadow98: true } or { AdditiveGlow: true } or
            { Blend: true, SunShadowAlphaCaster98: false }) return false;
        int cut = 0;
        if (material is { AlphaCut: true } or { SunShadowAlphaCaster98: true })
        {
            cut = 1;
            if (SunShadowAlphaTexture98(material) is { } alpha)
            {
                if (!alpha.IsGpuResident) return false;
                alpha.Bind(TextureUnit.Texture0);
                cut = 2;
            }
        }
        _sunDepth98!.SetInt("uShadowInstanced98", instanced ? 1 : 0);
        _sunDepth98.SetInt("uShadowCutMode98", cut);
        _sunDepth98.SetFloat("uShadowOpacity98", opacity ?? material?.BaseColor.W ?? 1f);
        RestoreSunShadowState98(EnableCap.CullFace, material?.DoubleSided != true);
        return true;
    }

    private void DrawSunShadowMesh98(Mesh mesh, Matrix4 model, SceneMaterial? material, float? opacity = null)
    {
        if (!mesh.SunShadowMeshResident98 || !SelectSunShadowMaterial98(material, false, opacity)) return;
        _sunDepth98!.SetMatrix("uShadowModel98", model);
        mesh.Draw();
        CountSunShadowCaster98(1);
    }

    private void CountSunShadowCaster98(int instances) => _sunShadowCasterCount98 += instances;

    private void DisposeSunShadowTarget98()
    {
        if (_sunShadowFramebuffer98 != 0) GL.DeleteFramebuffer(_sunShadowFramebuffer98);
        if (_sunShadowTexture98 != 0) GL.DeleteTexture(_sunShadowTexture98);
        if (_sunShadowDepth98 != 0) GL.DeleteRenderbuffer(_sunShadowDepth98);
        _sunShadowFramebuffer98 = _sunShadowTexture98 = _sunShadowDepth98 = _sunShadowSize98 = 0;
    }

    private void DisposeSunShadows98()
    {
        DisposeSunShadowTarget98();
        DisposeSunShadowWorld98();
        _sunDepth98?.Dispose();
    }
}
