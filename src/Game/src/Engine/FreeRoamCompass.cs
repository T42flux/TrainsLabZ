using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using StbImageSharp;

namespace TrainzLab.Engine;

/// <summary>
/// The original free-roam world-space compass tool, recovered from the shipped
/// Surveyor 3-D view icons.
///
/// <para><b>Original assets (verified, Data.ja):</b>
/// <c>Surveyor/GUI/3dcompass_icon.tga</c> is the 128x128 translucent yellow rose:
/// a circle, an axis crosshair and the N/E/S/W cardinal letters;
/// <c>Surveyor/GUI/3dcompass_z_icon.tga</c> is the 32x128 green "Z" arrow that
/// marks the native Z axis (vertical; the port's basis is native east/north/up).
/// The two files sit next to each other in the engine's Surveyor 3-D icon name
/// table, and the shipped Surveyor
/// settings describe exactly this tool: <c>show-compass/</c> "Show compass in 3D
/// view" (default on), <c>compass-speed/</c> (0..100, default 50) and
/// <c>compass-movement-style/</c> "Compass movement (keys, mouse.)".</para>
///
/// <para><b>What this class draws (matched to the user-provided original frame).</b>
/// The rose lies flat on the ground at the picked world point, its +V (the rose
/// top, marked N) toward world north (-Z) and its +U toward east (+X), so the
/// rose's N marks north and the rose never turns with the camera. The green
/// <c>Z</c> marker is the decoded <b>vertical Z-axis arrow</b>: a thin
/// camera-facing upright billboard standing on the rose centre, 6.5 metres
/// tall, with the Z at its top - exactly the upright green "Z" pointer in the
/// original free-roam frame. (The port's camera basis is native
/// east/north/up -&gt; renderer east/up/minus-north, so the native Z axis is the
/// vertical axis; the hotkey compass "north" is the rose's N, not the Z arrow.)
/// The rose quads are tessellated and every vertex is sampled against the rendered
/// terrain (<see cref="TerrainData.SampleSurfaceHeight(float,float)"/> semantics
/// via the caller's height delegate) plus a small lift, so the tool follows slopes
/// instead of floating on one plane.</para>
///
/// <para><b>Depth.</b> The pass runs after the scene with GL depth test on and
/// depth write off: terrain, scenery and rolling stock occlude the tool exactly
/// like any other 3-D geometry. <see cref="SightBlocked"/> additionally reports
/// the CPU line-of-sight predicate used by the acceptance and to skip the pass
/// when the tool anchor is completely behind terrain.</para>
/// </summary>
public sealed class FreeRoamCompass : IDisposable
{
    // Built output names of the two recovered originals (assets/ui/hud_provenance.json).
    public const string RingAssetFile = "hud_3dcompass_icon.png";
    public const string NorthArrowAssetFile = "hud_3dcompass_z_icon.png";
    public const int RingTextureSize = 128;
    public const int NorthArrowTextureWidth = 32;
    public const int NorthArrowTextureHeight = 128;

    // Both ANG1 draw paths pass a 7 m corner radius for the ground square,
    // then a 1 m half-width and 6.5 m height for the upright marker.
    public const float DefaultGroundDiameter = 9.899495f;
    public const float DefaultGroundLift = .1f;
    internal const float DefaultArrowWidth = 2f;
    internal const float DefaultArrowHeight = 6.5f;
    public const float ZArrowWidthFactor = DefaultArrowWidth / DefaultGroundDiameter;
    public const float ZArrowHeightFactor = DefaultArrowHeight / DefaultGroundDiameter;

    private const int RoseDivisions = 12;

    /// <summary>Whether the free-roam view owns the camera this frame.</summary>
    public bool Visible { get; set; }
    public float Opacity { get; set; } = 1f;
    /// <summary>Whether the tool has a world placement (it starts on open ground
    /// near the camera on entering free-roam and then only moves on input).</summary>
    public bool Placed { get; private set; }
    /// <summary>Anchor on the terrain: the rose centre, already lifted.</summary>
    public Vector3 Position { get; private set; }
    public float GroundDiameter { get; set; } = DefaultGroundDiameter;
    public float GroundLift { get; set; } = DefaultGroundLift;

    internal float ArrowWidth => DefaultArrowWidth * (GroundDiameter / DefaultGroundDiameter);
    internal float ArrowHeight => DefaultArrowHeight * (GroundDiameter / DefaultGroundDiameter);

    // ---------------------------------------------------------- frame facts
    public bool Drawn { get; private set; }
    public bool Occluded { get; private set; }
    public bool DepthTestEnabled { get; private set; }
    public bool DepthWriteEnabled { get; private set; }
    public bool RingTextureBound { get; private set; }
    public bool ArrowTextureBound { get; private set; }
    public int TriangleCount { get; private set; }
    public int VertexCount { get; private set; }
    /// <summary>Largest |rose vertex height - (sampled terrain + lift)|; zero means
    /// every ground vertex sits on the terrain it was sampled from (the upright Z
    /// marker is deliberately above the ground and excluded).</summary>
    public float MaxGroundError { get; private set; }
    /// <summary>Height spread of the flat rose's vertices (proves the rose is not
    /// one flat quad on sloping ground).</summary>
    public float VertexHeightRange { get; private set; }
    /// <summary>Terrain height spread under the rose footprint for the same frame.</summary>
    public float TerrainHeightRange { get; private set; }
    /// <summary>Foot of the upright green Z marker: the rose centre on the ground.</summary>
    public Vector3 ArrowBase { get; private set; }
    /// <summary>Top of the upright green Z marker above its base.</summary>
    public Vector3 ArrowTop { get; private set; }
    /// <summary>World-space north edge (minimum Z) of the flat rose; the N label is
    /// on this edge, so it is the rose's compass north.</summary>
    public float RoseNorthZ { get; private set; }
    public float RoseSouthZ { get; private set; }
    public float RoseEastX { get; private set; }
    public float RoseWestX { get; private set; }
    /// <summary>Deterministic hash of the flat rose's world vertices only. The rose
    /// must be identical at every camera yaw (it is world-aligned); the upright Z
    /// marker is excluded because it is a camera-facing billboard.</summary>
    public int RoseVertexHash { get; private set; }

    private readonly List<float> _vertices = new(4096);
    private int _vao, _vbo, _textureRose, _textureArrow;
    private Shader? _shader;
    private bool _glFailed;

    private readonly record struct GroundVertex(Vector3 Position, Vector2 Uv);

    // ------------------------------------------------------------- placement
    /// <summary>Place the tool at a world point, snapping its anchor onto the
    /// sampled terrain. A point outside the loaded terrain keeps its own height.</summary>
    public void Place(Vector3 ground, Func<float, float, float?>? heightAt)
    {
        if (!float.IsFinite(ground.X) || !float.IsFinite(ground.Z))
            return;
        float y = heightAt?.Invoke(ground.X, ground.Z) ?? ground.Y;
        if (!float.IsFinite(y))
            return;
        Position = new Vector3(ground.X, y + GroundLift, ground.Z);
        Placed = true;
        Drawn = false;
        Occluded = false;
        MaxGroundError = 0f;
        VertexHeightRange = 0f;
        TerrainHeightRange = 0f;
        TriangleCount = 0;
        VertexCount = 0;
    }

    public void Clear()
    {
        Placed = false;
        Drawn = false;
        Occluded = false;
        _vertices.Clear();
        TriangleCount = 0;
        VertexCount = 0;
    }

    // ---------------------------------------------------------------- update
    /// <summary>Rebuild the ground-conforming geometry and the line-of-sight fact
    /// for this frame. Drawing is skipped when the anchor is completely hidden
    /// behind terrain (<see cref="Occluded"/>); partial occlusion is handled by the
    /// depth test inside <see cref="Draw"/>.</summary>
    public void Update(Camera? camera, Func<float, float, float?> heightAt)
    {
        Drawn = false;
        Occluded = false;
        MaxGroundError = 0f;
        VertexHeightRange = 0f;
        TerrainHeightRange = 0f;
        TriangleCount = 0;
        VertexCount = 0;
        if (!Visible || !Placed || camera is null)
            return;
        BuildGeometry(heightAt, camera);
        Occluded = SightBlocked(camera.Position, Position + Vector3.UnitY * GroundLift,
            heightAt, GroundDiameter * .5f);
    }

    private void BuildGeometry(Func<float, float, float?> heightAt, Camera camera)
    {
        _vertices.Clear();
        Vector3 centre = Position;
        float zWidth = ArrowWidth;
        float zHeight = ArrowHeight;
        float terrainMin = float.MaxValue, terrainMax = float.MinValue;

        void Emit(Vector3 position, Vector2 uv)
        {
            _vertices.Add(position.X);
            _vertices.Add(position.Y);
            _vertices.Add(position.Z);
            _vertices.Add(uv.X);
            _vertices.Add(uv.Y);
            _vertices.Add(1f); _vertices.Add(1f); _vertices.Add(1f); _vertices.Add(1f);
        }

        // Ground point for a ground rectangle. The PNG's first row is its top
        // (north) row, so the texture coordinate is (u, 1 - v).
        Vector3 Ground(float x, float z)
        {
            float y = heightAt(x, z) is float h ? h + GroundLift : centre.Y;
            return new Vector3(x, y, z);
        }

        void Quad(GroundVertex a, GroundVertex b, GroundVertex c, GroundVertex d)
        {
            Emit(a.Position, a.Uv); Emit(b.Position, b.Uv); Emit(c.Position, c.Uv);
            Emit(a.Position, a.Uv); Emit(c.Position, c.Uv); Emit(d.Position, d.Uv);
        }

        // 1. Rose flat on the terrain, centred on the anchor: N is the -Z side
        //    (the rose top, uv v = 1) and E is the +X side. Emitted first.
        int roseVertexCount = RoseDivisions * RoseDivisions * 6;
        for (int row = 0; row < RoseDivisions; row++)
        {
            float v0 = row / (float)RoseDivisions, v1 = (row + 1) / (float)RoseDivisions;
            for (int col = 0; col < RoseDivisions; col++)
            {
                float u0 = col / (float)RoseDivisions, u1 = (col + 1) / (float)RoseDivisions;
                Vector3 p00 = Ground(centre.X + (u0 - .5f) * GroundDiameter, centre.Z - (v0 - .5f) * GroundDiameter);
                Vector3 p10 = Ground(centre.X + (u1 - .5f) * GroundDiameter, centre.Z - (v0 - .5f) * GroundDiameter);
                Vector3 p11 = Ground(centre.X + (u1 - .5f) * GroundDiameter, centre.Z - (v1 - .5f) * GroundDiameter);
                Vector3 p01 = Ground(centre.X + (u0 - .5f) * GroundDiameter, centre.Z - (v1 - .5f) * GroundDiameter);
                foreach (Vector3 p in new[] { p00, p10, p11, p01 })
                {
                    float h = heightAt(p.X, p.Z) ?? p.Y;
                    terrainMin = MathF.Min(terrainMin, h);
                    terrainMax = MathF.Max(terrainMax, h);
                }
                Quad(new(p00, new(u0, 1f - v0)), new(p10, new(u1, 1f - v0)),
                     new(p11, new(u1, 1f - v1)), new(p01, new(u0, 1f - v1)));
            }
        }

        // 2. Upright green Z marker: the decoded vertical Z-axis arrow. A thin
        //    camera-facing billboard standing on the rose centre with the
        //    Z label at the top.
        Vector3 right = camera.Right;
        right = new Vector3(right.X, 0f, right.Z);
        right = right.LengthSquared > 1e-6f && float.IsFinite(right.X) && float.IsFinite(right.Z)
            ? Vector3.Normalize(right) : Vector3.UnitX;
        ArrowBase = centre;
        ArrowTop = centre + Vector3.UnitY * zHeight;
        Vector3 b0 = ArrowBase - right * (zWidth * .5f);
        Vector3 b1 = ArrowBase + right * (zWidth * .5f);
        Vector3 t0 = b0 + Vector3.UnitY * zHeight;
        Vector3 t1 = b1 + Vector3.UnitY * zHeight;
        Quad(new(b0, new(0f, 1f)), new(b1, new(1f, 1f)),
             new(t1, new(1f, 0f)), new(t0, new(0f, 0f)));

        VertexCount = _vertices.Count / 9;
        TriangleCount = VertexCount / 3;
        // Conformity is a property of the ground rose; the upright Z billboard is
        // deliberately above the ground and must not enter the terrain error.
        float minVertex = float.MaxValue, maxVertex = float.MinValue;
        float maxError = 0f;
        for (int i = 0; i + 8 < roseVertexCount * 9; i += 9)
        {
            float x = _vertices[i], y = _vertices[i + 1], z = _vertices[i + 2];
            minVertex = MathF.Min(minVertex, y);
            maxVertex = MathF.Max(maxVertex, y);
            if (heightAt(x, z) is float ground)
                maxError = MathF.Max(maxError, MathF.Abs(y - (ground + GroundLift)));
        }
        VertexHeightRange = roseVertexCount > 0 ? maxVertex - minVertex : 0f;
        TerrainHeightRange = terrainMax >= terrainMin ? terrainMax - terrainMin : 0f;
        MaxGroundError = maxError;

        // Fact about the flat rose only: world extents and a camera-independent
        // vertex hash (proves the rose never turns with the view).
        float minZ = float.MaxValue, maxZ = float.MinValue;
        float minX = float.MaxValue, maxX = float.MinValue;
        uint hash = 2166136261u;
        for (int i = 0; i < roseVertexCount * 9; i += 9)
        {
            float x = _vertices[i], y = _vertices[i + 1], z = _vertices[i + 2];
            minX = MathF.Min(minX, x); maxX = MathF.Max(maxX, x);
            minZ = MathF.Min(minZ, z); maxZ = MathF.Max(maxZ, z);
            foreach (float value in new[] { x, y, z })
                hash = (hash ^ (uint)BitConverter.SingleToInt32Bits(value)) * 16777619u;
        }
        RoseNorthZ = minZ; RoseSouthZ = maxZ; RoseEastX = maxX; RoseWestX = minX;
        RoseVertexHash = (int)hash;
    }

    /// <summary>CPU line of sight against the rendered terrain: true when the
    /// ground rises above the straight eye-to-target line by more than
    /// <paramref name="clearance"/> on the way. Samples inside the tool's own
    /// footprint are ignored (the tool lies on that ground).</summary>
    public static bool SightBlocked(Vector3 eye, Vector3 target,
        Func<float, float, float?> heightAt, float keepOutRadius = 0f,
        float clearance = .4f)
    {
        Vector3 delta = target - eye;
        float length = delta.Length;
        if (length < 2f || !float.IsFinite(length))
            return false;
        Vector3 direction = delta / length;
        int steps = Math.Clamp((int)(length / 2f), 6, 128);
        for (int i = 1; i < steps; i++)
        {
            float t = length * i / steps;
            if (t > length - 1f)
                break;
            Vector3 p = eye + direction * t;
            if (heightAt(p.X, p.Z) is not float ground)
                continue;
            if (keepOutRadius > 0f)
            {
                float dx = p.X - target.X, dz = p.Z - target.Z;
                if (dx * dx + dz * dz <= keepOutRadius * keepOutRadius)
                    continue;
            }
            if (ground > p.Y + clearance)
                return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ draw
    public void Draw(Camera? camera, int width, int height)
    {
        Drawn = false;
        DepthTestEnabled = false;
        DepthWriteEnabled = true;
        if (!Visible || !Placed || Occluded || !(Opacity>0f) || camera is null ||
            width <= 0 || height <= 0 || _vertices.Count == 0)
            return;
        EnsureGl();
        if (_glFailed || _shader is null || _textureRose == 0 || _textureArrow == 0)
            return;
        Matrix4 viewProj = camera.ViewMatrix *
            camera.ProjectionMatrix(width / (float)height);
        _shader.Use();
        _shader.SetMatrix("uViewProj", viewProj);
        _shader.SetInt("uTex", 0);
        _shader.SetFloat("uOpacity",Math.Clamp(Opacity,0f,1f));
        GL.Enable(EnableCap.DepthTest);
        var previousDepth=(DepthFunction)GL.GetInteger(GetPName.DepthFunc);
        GL.DepthFunc(DepthFunction.Lequal);
        GL.DepthMask(false);
        GL.Disable(EnableCap.CullFace);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        var data = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_vertices); // build97-fix10: no per-frame copy
        GL.BufferData(BufferTarget.ArrayBuffer, data.Length * sizeof(float),
            ref data[0], BufferUsageHint.StreamDraw);
        // The buffer is the flat rose followed by the upright Z marker: the
        // ground rose is laid down first and the thin green Z billboard stands on
        // its centre, exactly as the two shipped icons compose in the original.
        GL.ActiveTexture(TextureUnit.Texture0);
        GL.BindTexture(TextureTarget.Texture2D, _textureRose);
        GL.DrawArrays(PrimitiveType.Triangles, 0, RoseVertexCount());
        GL.BindTexture(TextureTarget.Texture2D, _textureArrow);
        GL.DrawArrays(PrimitiveType.Triangles, RoseVertexCount(), VertexCount - RoseVertexCount());
        GL.BindVertexArray(0);
        DepthTestEnabled = GL.IsEnabled(EnableCap.DepthTest);
        GL.GetBoolean(GetPName.DepthWritemask, out bool depthWrite);
        DepthWriteEnabled = depthWrite;
        GL.Disable(EnableCap.Blend);
        GL.Enable(EnableCap.CullFace);
        GL.DepthMask(true);
        GL.DepthFunc(previousDepth);
        Drawn = true;
    }

    private int RoseVertexCount()
        => RoseDivisions * RoseDivisions * 6;

    private void EnsureGl()
    {
        if (_shader is not null || _glFailed)
            return;
        try
        {
            _shader = new Shader("""
                #version 430 core
                layout(location=0) in vec3 aPos;
                layout(location=1) in vec2 aUv;
                layout(location=2) in vec4 aColor;
                uniform mat4 uViewProj;
                out vec2 vUv; out vec4 vColor;
                void main()
                {
                    gl_Position = uViewProj * vec4(aPos, 1.0);
                    vUv = aUv; vColor = aColor;
                }
                """, """
                #version 430 core
                in vec2 vUv; in vec4 vColor;
                uniform sampler2D uTex;
                uniform float uOpacity;
                out vec4 FragColor;
                void main()
                {
                    vec4 t = texture(uTex, vUv);
                    FragColor = vec4(vColor.rgb * t.rgb, vColor.a * t.a * uOpacity);
                }
                """);
            _vao = GL.GenVertexArray();
            _vbo = GL.GenBuffer();
            GL.BindVertexArray(_vao);
            GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false,
                9 * sizeof(float), 0);
            GL.EnableVertexAttribArray(1);
            GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false,
                9 * sizeof(float), 3 * sizeof(float));
            GL.EnableVertexAttribArray(2);
            GL.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false,
                9 * sizeof(float), 5 * sizeof(float));
            GL.BindVertexArray(0);
            string dir = Path.Combine(AppContext.BaseDirectory, "ui");
            _textureRose = LoadTexture(Path.Combine(dir, RingAssetFile));
            _textureArrow = LoadTexture(Path.Combine(dir, NorthArrowAssetFile));
            RingTextureBound = _textureRose != 0;
            ArrowTextureBound = _textureArrow != 0;
            if (!RingTextureBound || !ArrowTextureBound)
            {
                DebugLog.Add(DebugSeverity.Warning, "free-camera",
                    "free-roam compass textures missing (rose=" + RingTextureBound +
                    ", Z arrow=" + ArrowTextureBound + "); no compass drawn");
                _glFailed = true;
            }
        }
        catch (Exception e)
        {
            _glFailed = true;
            DebugLog.Add(DebugSeverity.Warning, "free-camera",
                "free-roam compass renderer unavailable: " + e.Message);
        }
    }

    private static int LoadTexture(string path)
    {
        if (!File.Exists(path))
            return 0;
        using FileStream fs = File.OpenRead(path);
        ImageResult image = ImageResult.FromStream(fs, ColorComponents.RedGreenBlueAlpha);
        int handle = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, handle);
        GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8,
            image.Width, image.Height, 0, PixelFormat.Rgba,
            PixelType.UnsignedByte, image.Data);
        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter,
            (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter,
            (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS,
            (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT,
            (int)TextureWrapMode.ClampToEdge);
        return handle;
    }

    public void Dispose()
    {
        if (_textureRose != 0) GL.DeleteTexture(_textureRose);
        if (_textureArrow != 0) GL.DeleteTexture(_textureArrow);
        _shader?.Dispose();
        _shader = null;
        if (_vbo != 0) GL.DeleteBuffer(_vbo);
        if (_vao != 0) GL.DeleteVertexArray(_vao);
        _vbo = _vao = 0;
        _textureRose = _textureArrow = 0;
    }
}
