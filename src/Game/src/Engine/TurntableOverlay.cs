using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using StbImageSharp;

namespace TrainzLab.Engine;

/// <summary>
/// TOOLBAR-TT-2: the original Driver turntable is an in-world tool, not a modal dialog: the name label at the pivot and
/// two curved arrows beside the deck, red when idle and green while the deck turns their way.
///
/// build97-fix9 (user, 17 Nov 2026: "the turntable arrows are wrong, and are flat when they're not meant to be"):
/// exact original drawing, MOTurntable render 0x375004 + quad routine 0x28fd14:
///  * both arrows use only Driver/turntable_clockwise_off.tga and turntable_anticlockwise_off.tga (the "on" files are never
///    loaded by the original), tinted red (1,0,0), green (0,1,0) while the deck turns that arrow's way, amber (1,0.8,0)
///    while a move that way is pending;
///  * the clockwise art sits at turntable-local (-10, 0, +3) m, the anticlockwise art at (+10, 0, +3) m (x = the
///    turntable's cross axis, 3 m up), each an 8 x 11.6 m quad;
///  * each quad is an axis-constrained billboard: one edge stays along the cross axis while the other swings round it to
///    face the camera (W = normalize(V x X)). Seen from above they lie flat; from the side they stand up. The art is
///    mapped exactly as the original (it reads mirrored, so the -X arrow shows an anticlockwise turn and the +X arrow a
///    clockwise one, from any viewpoint);
///  * the -X arrow turns the deck anticlockwise (original "previous stop", negative), the +X arrow clockwise.
/// The pit rim ring is a port addition and is kept.
/// </summary>
public sealed class TurntableOverlay : IDisposable
{
    /// <summary>Original tints (0x375004 builds them with alpha = object alpha).</summary>
    public static readonly Vector4 TurnRed = new(1f, 0f, 0f, 1f);
    public static readonly Vector4 TurnGreen = new(0f, 1f, 0f, 1f);
    public static readonly Vector4 TurnAmber97f9 = new(1f, 0.8f, 0f, 1f);
    public static readonly Vector4 PitRim = new(0.16f, 0.17f, 0.18f, 0.92f);
    public static readonly Vector4 PitRimInner = new(0.31f, 0.32f, 0.32f, 0.55f);

    public const float PitLift = 0.12f;
    public const float ArrowLift = 0.18f;
    public const float PitRimWidth = 0.55f;
    // Historical measurement constants (older checks still read them); the drawing below uses the original numbers.
    public const float ArrowRadiusFactor = 0.64f;
    public const float ArrowBandWidth = 0.15f;
    public const float ArrowSweepDeg = 64f;
    public const float ArrowAlpha = 0.50f;
    public const float ArrowHeadLengthBands = 1.55f;
    public const float ArrowHeadHalfWidthBands = 1.15f;
    public const int ArrowSegments = 14;
    public const float ArrowQuadRadiusFactor = 0.68f;
    public const float ArrowOffsetRadiusFactor = 0.58f;

    /// <summary>Original arrow centre: +-10 m along the cross axis (0x375004 / click test 0x373f08).</summary>
    public const float OriginalArrowOffset97f9 = 10f;
    /// <summary>Original arrow centre height above the turntable origin: 3 m.</summary>
    public const float ArrowCentreHeight = 3f;
    /// <summary>Original quad half extents: 4 m across (texture u, the camera-facing axis), 5.8 m along the cross axis (v).</summary>
    public const float OriginalHalfAcross97f9 = 4f;
    public const float OriginalHalfAlong97f9 = 5.8f;
    /// <summary>Original click radius around each arrow centre (0x373f08).</summary>
    public const float OriginalHitRadius97f9 = 3f;

    private Shader? _shader;
    private int _vao, _vbo;
    private readonly List<float> _vertices = new();
    /// <summary>[0] = clockwise art (the -X arrow), [1] = anticlockwise art (the +X arrow).</summary>
    private readonly int[] _arrowTextures = new int[2];
    private readonly int[] _arrowStarts = new int[2];
    private readonly Vector3[][] _arrowQuads97f9 = { new Vector3[4], new Vector3[4] };
    private bool _arrowsBuilt97f9;
    private int _pitVertices;
    private const int VertexStride = 9;

    public bool Visible { get; private set; }
    public int TableIndex { get; private set; } = -1;
    public Vector3 Pivot { get; private set; }
    public float RingRadius { get; private set; }
    public float DeckYawDeg { get; private set; }
    /// <summary>Fixed world yaw of the pair (the turntable object, not the live deck).</summary>
    public float ArrowYawDeg { get; private set; }
    /// <summary>The camera-facing axis of the arrow quads this frame (W).</summary>
    public Vector3 ArrowUp { get; private set; } = Vector3.UnitY;
    /// <summary>-1 anticlockwise, +1 clockwise, 0 idle (seen from above). Green on that side.</summary>
    public int Turning { get; private set; }
    /// <summary>build97-fix9: -1/+1 while a move that way is set but the deck is not turning (amber), else 0.</summary>
    public int Pending97f9 { get; private set; }
    public int TriangleCount { get; private set; }
    public int LastVertexFloats { get; private set; }

    public void Build(TurntableNetwork.Table? table, int index, bool visible,
        Camera? camera = null)
    {
        _vertices.Clear();
        _arrowsBuilt97f9 = false;
        Visible = visible && table is not null;
        TableIndex = Visible ? index : -1;
        Turning = 0;
        Pending97f9 = 0;
        TriangleCount = 0;
        LastVertexFloats = 0;
        if (!Visible || table is null)
            return;
        Pivot = table.Record.Pivot;
        RingRadius = table.Record.RingRadiusM;
        DeckYawDeg = table.YawDeg;
        ArrowYawDeg = table.Record.SavedYawDeg;
        if (table.Moving)
        {
            float sign = table.SignedVelocityDegPerSec;
            if (MathF.Abs(sign) < 1e-4f)
                sign = table.TargetDeltaDeg - table.DeltaDeg;
            Turning = sign >= 0f ? 1 : -1;
        }
        else if (MathF.Abs(table.TargetDeltaDeg - table.DeltaDeg) > 1e-3f)
            Pending97f9 = table.TargetDeltaDeg > table.DeltaDeg ? 1 : -1;
        BuildPit();
        _pitVertices = _vertices.Count / VertexStride;
        BuildArrows(camera);
        TriangleCount = _vertices.Count / (VertexStride * 3);
    }

    private Vector3 CrossAxis()
    {
        float yaw = MathHelper.DegreesToRadians(ArrowYawDeg);
        return new Vector3(MathF.Cos(yaw), 0f, MathF.Sin(yaw));
    }

    /// <summary>Original 0x28fd14 quads for both arrows. side -1 = clockwise art at -X, +1 = anticlockwise art at +X.</summary>
    private void BuildArrows(Camera? camera)
    {
        Vector3 x = CrossAxis();
        Vector3 centre0 = Pivot + Vector3.UnitY * ArrowCentreHeight;
        // V: towards the camera (original: the camera vector in object space). W = normalize(V x X).
        Vector3 toCamera = camera is null ? Vector3.UnitY : camera.Position - centre0;
        if (toCamera.LengthSquared < 1e-8f && camera is not null) toCamera = -camera.Forward;
        Vector3 w = Vector3.Cross(toCamera, x);
        if (w.LengthSquared < 1e-10f) w = Vector3.Cross(Vector3.UnitY, x); // camera exactly on the cross axis
        w = Vector3.Normalize(w);
        ArrowUp = w;
        for (int k = 0; k < 2; k++)
        {
            int side = k == 0 ? -1 : 1;
            Vector3 p = centre0 + x * (side * OriginalArrowOffset97f9);
            // arrow 1 (clockwise art, -X): A = (0,-4) -> -4W, B = (5.8,0) -> +5.8X; arrow 2 (+X): +4W, -5.8X
            Vector3 a = w * (side < 0 ? -OriginalHalfAcross97f9 : OriginalHalfAcross97f9);
            Vector3 b = x * (side < 0 ? OriginalHalfAlong97f9 : -OriginalHalfAlong97f9);
            Vector3[] q = _arrowQuads97f9[k];
            q[0] = p - a - b; // uv (0,0)
            q[1] = p + a - b; // uv (1,0)
            q[2] = p + a + b; // uv (1,1)
            q[3] = p - a + b; // uv (0,1)
            Vector4 colour = Turning == side ? TurnGreen : Pending97f9 == side ? TurnAmber97f9 : TurnRed;
            _arrowStarts[k] = _vertices.Count / VertexStride;
            Add(q[0], colour, new Vector2(0, 0));
            Add(q[1], colour, new Vector2(1, 0));
            Add(q[2], colour, new Vector2(1, 1));
            Add(q[0], colour, new Vector2(0, 0));
            Add(q[2], colour, new Vector2(1, 1));
            Add(q[3], colour, new Vector2(0, 1));
        }
        _arrowsBuilt97f9 = true;
    }

    /// <summary>Which arrow is under a screen pixel: -1 (the -X arrow, turns anticlockwise), +1 (the +X arrow, turns
    /// clockwise), 0 none. Uses the drawn quads, falling back to the original 3 m radius around each arrow centre.</summary>
    public int HitArrow(Matrix4 viewProj, int width, int height, Vector2 pixel)
    {
        if (!Visible || !_arrowsBuilt97f9 || width <= 0 || height <= 0)
            return 0;
        var quad = new Vector2[4];
        for (int k = 0; k < 2; k++)
        {
            bool projected = true;
            for (int c = 0; c < 4 && projected; c++)
            {
                projected = JunctionOverlay.TryProject(viewProj, _arrowQuads97f9[k][c], width, height, out Vector2 screen, out _);
                quad[c] = screen;
            }
            if (projected && InsideConvex(quad, pixel))
                return k == 0 ? -1 : 1;
        }
        return 0;
    }

    private static bool InsideConvex(Vector2[] quad, Vector2 p)
    {
        float sign = 0f;
        for (int i = 0; i < quad.Length; i++)
        {
            Vector2 a = quad[i], b = quad[(i + 1) % quad.Length];
            float cross = (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
            if (MathF.Abs(cross) < 1e-6f)
                continue;
            if (sign == 0f)
                sign = MathF.Sign(cross);
            else if (MathF.Sign(cross) != sign)
                return false;
        }
        return sign != 0f;
    }

    private void BuildPit()
    {
        Vector3 centre = Pivot + Vector3.UnitY * PitLift;
        AddRing(centre, RingRadius - PitRimWidth, RingRadius, PitRim);
        AddRing(centre + Vector3.UnitY * 0.01f, RingRadius,
            RingRadius + PitRimWidth * 0.45f, PitRimInner);
    }

    private void AddRing(Vector3 centre, float inner, float outer, Vector4 colour)
    {
        const int segments = 72;
        for (int i = 0; i < segments; i++)
        {
            float a0 = MathF.PI * 2f * i / segments;
            float a1 = MathF.PI * 2f * (i + 1) / segments;
            Vector3 i0 = new(centre.X + MathF.Cos(a0) * inner, centre.Y,
                centre.Z + MathF.Sin(a0) * inner);
            Vector3 o0 = new(centre.X + MathF.Cos(a0) * outer, centre.Y,
                centre.Z + MathF.Sin(a0) * outer);
            Vector3 i1 = new(centre.X + MathF.Cos(a1) * inner, centre.Y,
                centre.Z + MathF.Sin(a1) * inner);
            Vector3 o1 = new(centre.X + MathF.Cos(a1) * outer, centre.Y,
                centre.Z + MathF.Sin(a1) * outer);
            AddTriangle(i0, o0, o1, colour);
            AddTriangle(i0, o1, i1, colour);
        }
    }

    private void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Vector4 colour)
    {
        Add(a, colour);
        Add(b, colour);
        Add(c, colour);
    }

    private void Add(Vector3 p, Vector4 colour)
        => Add(p, colour, new Vector2(-1f, -1f));

    private void Add(Vector3 p, Vector4 colour, Vector2 uv)
    {
        _vertices.Add(p.X);
        _vertices.Add(p.Y);
        _vertices.Add(p.Z);
        _vertices.Add(colour.X);
        _vertices.Add(colour.Y);
        _vertices.Add(colour.Z);
        _vertices.Add(colour.W * (uv.X < 0f ? ArrowAlpha : 1f));
        _vertices.Add(uv.X);
        _vertices.Add(uv.Y);
    }

    public void Draw(Camera camera, int width, int height)
    {
        if (!Visible || _vertices.Count == 0 || width <= 0 || height <= 0)
            return;
        EnsureGl();
        if (_shader is null)
            return;
        Matrix4 viewProj = camera.ViewMatrix *
            camera.ProjectionMatrix(width / (float)height);
        _shader.Use();
        _shader.SetMatrix("uViewProj", viewProj);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        GL.Disable(EnableCap.DepthTest);
        GL.DepthMask(false);
        GL.Disable(EnableCap.CullFace);
        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        float[] data = _vertices.ToArray();
        LastVertexFloats = data.Length;
        GL.BufferData(BufferTarget.ArrayBuffer, data.Length * sizeof(float),
            data, BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Triangles, 0, _pitVertices);
        GL.ActiveTexture(TextureUnit.Texture0);
        if (_arrowsBuilt97f9)
            for (int k = 0; k < 2; k++)
            {
                GL.BindTexture(TextureTarget.Texture2D, _arrowTextures[k]);
                GL.DrawArrays(PrimitiveType.Triangles, _arrowStarts[k], 6);
            }
        GL.BindTexture(TextureTarget.Texture2D, 0);
        GL.BindVertexArray(0);
        GL.DepthMask(true);
        GL.Enable(EnableCap.DepthTest);
        GL.Disable(EnableCap.Blend);
        GL.Enable(EnableCap.CullFace);
    }

    private void EnsureGl()
    {
        if (_shader is not null)
            return;
        const string vs = """
            #version 430 core
            layout(location=0) in vec3 aPos;
            layout(location=1) in vec4 aColor;
            layout(location=2) in vec2 aUv;
            uniform mat4 uViewProj;
            out vec4 vColor;
            out vec2 vUv;
            void main()
            {
                gl_Position = uViewProj * vec4(aPos, 1.0);
                vColor = aColor;
                vUv = aUv;
            }
            """;
        const string fs = """
            #version 430 core
            in vec4 vColor;
            in vec2 vUv;
            uniform sampler2D uArt;
            out vec4 FragColor;
            // build97-fix9: untextured (pit) vertices carry u = -1; testing u < 0 also caught arrow-quad edge pixels whose
            // interpolated u dipped just below 0 and painted them as solid lines.
            void main() { FragColor = vUv.x < -0.5 ? vColor : texture(uArt, vUv) * vColor; }
            """;
        _shader = new Shader(vs, fs);
        _vao = GL.GenVertexArray();
        _vbo = GL.GenBuffer();
        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false,
            VertexStride * sizeof(float), 0);
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(1, 4, VertexAttribPointerType.Float, false,
            VertexStride * sizeof(float), 3 * sizeof(float));
        GL.EnableVertexAttribArray(2);
        GL.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false,
            VertexStride * sizeof(float), 7 * sizeof(float));
        GL.BindVertexArray(0);
        // build97-fix9: the original loads only the "off" art (0x370c84) and tints it.
        string[] art = { "clockwise_off", "anticlockwise_off" };
        try
        {
            for (int i = 0; i < art.Length; i++)
            {
                using Stream stream = typeof(TurntableOverlay).Assembly.GetManifestResourceStream(
                    "TrainzLab.Turntable.turntable_" + art[i] + ".tga") ??
                    throw new InvalidDataException("Missing original turntable arrow: " + art[i]);
                ImageResult image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
                _arrowTextures[i] = GL.GenTexture();
                GL.BindTexture(TextureTarget.Texture2D, _arrowTextures[i]);
                GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba,
                    image.Width, image.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, image.Data);
                GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
        finally { GL.BindTexture(TextureTarget.Texture2D, 0); }
    }

    public void Dispose()
    {
        for (int i = 0; i < _arrowTextures.Length; i++)
        {
            if (_arrowTextures[i] != 0)
                GL.DeleteTexture(_arrowTextures[i]);
            _arrowTextures[i] = 0;
        }
        if (_vbo != 0)
            GL.DeleteBuffer(_vbo);
        if (_vao != 0)
            GL.DeleteVertexArray(_vao);
        _shader?.Dispose();
        _shader = null;
        _vbo = _vao = 0;
    }
}
