using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using StbImageSharp;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    public WeatherPrecipitation113 Weather113 { get; } = new();
    public int SkyTriangles113 { get; private set; }
    public int StarQuads113 { get; private set; }
    public int WeatherInstances113 { get; private set; }
    public int WeatherDrawCalls113 { get; private set; }
    public int SourceSunDraws113 { get; private set; }
    public bool SkyWeatherAssetsLoaded113 => _skyWeatherAssetsComplete113;
    private bool _skyWeatherAssetsComplete113;
    private NativeWorldSettings? _weatherSettingsOwner113;
    private string? _weatherMapOwner113;
    private Scene? _weatherScene113;
    private readonly Dictionary<string, Texture> _weatherTextures113 = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string Normal, string Storm, string Night)> _skyRoutes113 = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _weatherArt113 = new(StringComparer.Ordinal);
    private SkyMesh113? _skyDome113, _skySkirt113;
    private Vector3[] _sourceStarCenters113 = [];
    private Shader? _starShader113, _weatherShader113;
    private int _starVao113, _starVbo113, _weatherVao113, _weatherQuad113, _weatherInstances113;
    private readonly float[] _sourceStarVertices113 = new float[36 * 6 * 5];
    private readonly NativeCoronaState _sourceSunCorona113 = new()
        { Directional = false, DistanceFade = false, Growth = 2, DistanceScale = 60 };
    private float[] _weatherInstanceData113 = new float[20000 * 10];
    private readonly float[] _boltVertices113 = new float[128 * 6 * 5];

    private static Vector3 CameraRight113(Camera camera) => Vector3.Normalize(Vector3.Cross(camera.Forward, camera.Up));

    private void BindWeatherScene113(Scene scene)
    {
        if (ReferenceEquals(_weatherScene113, scene)) return;
        _weatherScene113 = scene;
        Weather113.GroundHeight113 = scene.Assets.Terrain.SampleSurfaceHeight;
    }

    private sealed class SkyMesh113 : IDisposable
    {
        private readonly int _vao, _vbo, _ebo;
        public int IndexCount { get; }
        public SkyMesh113(JsonElement root)
        {
            float[] vertices = root.GetProperty("vertices").EnumerateArray().SelectMany(row =>
                new[] { row[0].GetSingle(), row[2].GetSingle(), -row[1].GetSingle(),
                    row[3].GetSingle(), row[4].GetSingle(), row[5].GetSingle() }).ToArray();
            uint[] indices = root.GetProperty("indices").EnumerateArray().Select(x => x.GetUInt32()).ToArray();
            IndexCount = indices.Length;
            _vao = GL.GenVertexArray(); _vbo = GL.GenBuffer(); _ebo = GL.GenBuffer();
            GL.BindVertexArray(_vao); GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
            GL.BufferData(BufferTarget.ArrayBuffer, vertices.Length * sizeof(float), vertices, BufferUsageHint.StaticDraw);
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, _ebo);
            GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * sizeof(uint), indices, BufferUsageHint.StaticDraw);
            GL.EnableVertexAttribArray(0); GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 24, 0);
            GL.EnableVertexAttribArray(1); GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 24, 12);
            GL.EnableVertexAttribArray(2); GL.VertexAttribPointer(2, 1, VertexAttribPointerType.Float, false, 24, 20);
            GL.BindVertexArray(0);
        }
        public void Draw() { GL.BindVertexArray(_vao); GL.DrawElements(PrimitiveType.Triangles, IndexCount, DrawElementsType.UnsignedInt, IntPtr.Zero); }
        public void Dispose() { GL.DeleteVertexArray(_vao); GL.DeleteBuffer(_vbo); GL.DeleteBuffer(_ebo); }
    }

    /// <summary>Called once by the fixed-world update before audio. Drawing is
    /// read-only, including while paused or while a capture repeats a frame.</summary>
    public void AdvanceWeather113(double simulationSeconds, Camera? camera)
    {
        if (camera is null || _worldEnvironmentMap111 is null) return;
        if (_weatherMapOwner113 != _worldEnvironmentMap111 || _weatherSettingsOwner113 != _worldEnvironmentSettings111)
        {
            Weather113.Reset(); _weatherMapOwner113 = _worldEnvironmentMap111;
            _weatherSettingsOwner113 = _worldEnvironmentSettings111;
        }
        AdvanceWaterClock97f11(simulationSeconds);
        Weather113.Update(simulationSeconds, camera.Position, _worldEnvironmentSettings111?.RainValue ?? 0,
            _worldEnvironmentSettings111?.SnowValue ?? 0);
    }

    private void LoadSkyWeatherAssets113(string assetsDir)
    {
        if (SkyWeatherAssetsLoaded113) return;
        _environmentSourceRoot97f11 = assetsDir;
        using var catalog = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assetsDir, "effects", "weather113", "catalog.json")));
        var root = catalog.RootElement;
        if (root.GetProperty("schema").GetString() != "trainzlab-original-sky-weather113/1" ||
            root.GetProperty("nativeSha256").GetString() != "c4f0d3215ef3c10fd2ee817b425ff8403793fe24b59e8b764091ba8d14527a66")
            throw new InvalidDataException("Unknown original sky/weather source catalog.");
        var paths = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in root.GetProperty("files").EnumerateObject())
        {
            string relative = row.Value.GetProperty("file").GetString()!;
            if (relative.Split('/').Any(p => p is "" or "." or "..") || Path.IsPathRooted(relative))
                throw new InvalidDataException("Invalid original weather artifact path.");
            string path = Path.Combine(assetsDir, relative.Replace('/', Path.DirectorySeparatorChar));
            byte[] bytes = File.ReadAllBytes(path);
            if (Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() != row.Value.GetProperty("sha256").GetString())
                throw new InvalidDataException("Original sky/weather source identity differs: " + relative);
            paths[row.Name] = path;
            if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                var image = ImageResult.FromMemory(bytes, ColorComponents.RedGreenBlueAlpha);
                _weatherTextures113[row.Name] = new Texture(new TextureImage { Path = path, Width = image.Width,
                    Height = image.Height, Rgba = image.Data, HasAlpha = true });
            }
        }
        foreach (var row in root.GetProperty("routes").EnumerateObject())
        {
            _defaultSkyIds97f11[row.Name] = row.Value.GetProperty("kuid").GetString()!;
            _skyRoutes113[row.Name] = (row.Value.GetProperty("normal").GetString()!,
                row.Value.GetProperty("storm").GetString()!, row.Value.GetProperty("night").GetString()!);
        }
        foreach (var row in root.GetProperty("art").EnumerateObject()) _weatherArt113[row.Name] = row.Value.GetString()!;
        using var dome = JsonDocument.Parse(File.ReadAllBytes(paths[root.GetProperty("geometry").GetProperty("dome").GetString()!]));
        using var skirt = JsonDocument.Parse(File.ReadAllBytes(paths[root.GetProperty("geometry").GetProperty("skirt").GetString()!]));
        _skyDome113 = new(dome.RootElement); _skySkirt113 = new(skirt.RootElement);
        using var stars = JsonDocument.Parse(File.ReadAllBytes(paths[root.GetProperty("geometry").GetProperty("stars").GetString()!]));
        _sourceStarCenters113 = stars.RootElement.GetProperty("centers").EnumerateArray()
            .Select(p => new Vector3(p[0].GetSingle(), p[2].GetSingle(), -p[1].GetSingle())).ToArray();
        if (_sourceStarCenters113.Length != 36 || _skyDome113.IndexCount != 120 || _skySkirt113.IndexCount != 66)
            throw new InvalidDataException("Original sky geometry identities differ.");
        if (_skyRoutes113.Count == 0)
            throw new InvalidDataException("Original sky catalogue contains no routes.");
        foreach (var route in _skyRoutes113)
            foreach (string texture in new[] { route.Value.Normal, route.Value.Storm, route.Value.Night })
                if (!_weatherTextures113.ContainsKey(texture))
                    throw new InvalidDataException("Missing original sky texture for " + route.Key + ": " + texture);
        foreach (string name in new[] { "black", "sun", "nightsky_stars_a", "nightsky_stars_b", "rain_far", "snow_group", "snow_flake", "lightning_cloud_a", "lightning" })
            if (!_weatherArt113.TryGetValue(name, out string? texture) || !_weatherTextures113.ContainsKey(texture))
                throw new InvalidDataException("Missing original weather art: " + name);
        // Source identities, geometry and every binding are now checked. The
        // number of admitted routes is not a render switch: Rosworth legitimately
        // adds a fifth entry, which the old exact-four test disabled globally.
        _skyWeatherAssetsComplete113 = true;
    }

    private NativeSkyWeatherFrame113 CurrentSkyWeather113(Camera camera)
    {
        string map = _worldEnvironmentMap111 ?? throw new InvalidOperationException("No source sky route.");
        float rain = _worldEnvironmentSettings111?.RainValue ?? 0, snow = _worldEnvironmentSettings111?.SnowValue ?? 0;
        var source = NativeWorldEnvironment111.SampleLighting97f11(map, Environment.TimeOfDayHours, rain, snow,
            lightingKeys: _worldEnvironmentSettings111?.LightingKeys97f11 ?? PreparedWorldEnvironment98?.Keys,
            latitude: _worldEnvironmentSettings111?.AuthoredWorldOrigin98?.Latitude ?? PreparedWorldEnvironment98?.Latitude);
        return NativeSkyWeather113.SampleWithCamera113(source, rain, snow, Weather113.CloudTextureOffsetV113, camera.Position.X);
    }

    private void DrawOriginalSkyWeather113(Camera camera, float aspect)
    {
        if (!SkyWeatherAssetsLoaded113 || ResolveSkyTextures97f11() is not { } textures) return;
        var frame = CurrentSkyWeather113(camera);
        Matrix4 view = Matrix4.LookAt(Vector3.Zero, camera.Forward, camera.Up);
        Matrix4 projection = view * camera.ProjectionMatrix(aspect);
        SkyTriangles113 = StarQuads113 = SourceSunDraws113 = 0;
        SetBlend(false); GL.Disable(EnableCap.DepthTest); GL.DepthMask(false); GL.Disable(EnableCap.CullFace);
        PrepareSkyDome113(frame, textures);
        DrawSkyDome113(projection);
        SkyTriangles113 = (_skyDome113!.IndexCount + _skySkirt113!.IndexCount) / 3;
        DrawOriginalStars113(camera, projection, frame.StarsAlpha);
        DrawOriginalSun113(camera, projection, frame);
        GL.BindVertexArray(0); SetBlend(false); GL.Enable(EnableCap.CullFace); GL.DepthMask(true); GL.Enable(EnableCap.DepthTest);
        GL.ActiveTexture(TextureUnit.Texture0);
    }

    private void PrepareSkyDome113(NativeSkyWeatherFrame113 frame, (string Normal, string Storm, string Night) textures)
    {
        _skyShader.Use();
        _skyShader.SetVector4("uSkyColor[0]", new(frame.UpperSky, 1));
        _skyShader.SetVector4("uSkyColor[1]", new(frame.MiddleSky, 1));
        _skyShader.SetVector4("uSkyColor[2]", Vector4.Zero);
        _skyShader.SetVector4("uFogColor[0]", new(0, 0, 0, 1));
        _skyShader.SetVector4("uFogColor[1]", new(frame.FogColor * .3f, .3f));
        _skyShader.SetVector4("uFogColor[2]", new(frame.FogColor, 1));
        _skyShader.SetVector4("uTexOffset", new(frame.TextureOffset.X, frame.TextureOffset.Y, 0, 0));
        _skyShader.SetFloat("uWeather", frame.WeatherBlend); _skyShader.SetFloat("uNight", frame.NightBlend);
        string[] names = [textures.Normal, textures.Storm, _weatherArt113["black"], textures.Night];
        for (int i = 0; i < names.Length; i++)
        { _weatherTextures113[names[i]].Bind((TextureUnit)((int)TextureUnit.Texture0 + i)); _skyShader.SetInt("uSkyTexture" + i, i); }
    }

    private void DrawSkyDome113(Matrix4 projection)
    {
        _skyShader.SetMatrix("uViewProj", projection);
        _skyShader.SetInt("uFogOnly", 0); _skyDome113!.Draw(); Count(_skyDome113.IndexCount, 1);
        _skyShader.SetInt("uFogOnly", 1); _skySkirt113!.Draw(); Count(_skySkirt113.IndexCount, 1);
    }

    private const string SpriteVertex113 = """
        #version 430 core
        layout(location=0)in vec3 position;layout(location=1)in vec2 uv;
        uniform mat4 uViewProj;out vec2 tex;
        void main(){gl_Position=uViewProj*vec4(position,1);tex=uv;}
        """;
    private const string SpriteFragment113 = """
        #version 430 core
        in vec2 tex;uniform sampler2D uTexture;uniform float uAlpha;out vec4 color;
        void main(){vec4 c=texture(uTexture,tex);color=vec4(c.rgb,c.a*uAlpha);}
        """;

    private void EnsureStars113()
    {
        if (_starShader113 is not null) return;
        _starShader113 = new(SpriteVertex113, SpriteFragment113);
        _starVao113 = GL.GenVertexArray(); _starVbo113 = GL.GenBuffer();
        GL.BindVertexArray(_starVao113); GL.BindBuffer(BufferTarget.ArrayBuffer, _starVbo113);
        GL.BufferData(BufferTarget.ArrayBuffer, _sourceStarVertices113.Length * sizeof(float), IntPtr.Zero, BufferUsageHint.DynamicDraw);
        GL.EnableVertexAttribArray(0); GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 20, 0);
        GL.EnableVertexAttribArray(1); GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 20, 12);
    }

    private void FillSprite113(int firstVertex, Vector3 center, Vector3 right, Vector3 up, float halfSize)
    {
        ReadOnlySpan<Vector2> corners = [new(-1,-1), new(1,-1), new(1,1), new(-1,-1), new(1,1), new(-1,1)];
        for (int i = 0; i < 6; i++)
        {
            var corner = corners[i]; Vector3 p = center + (right * corner.X + up * corner.Y) * halfSize;
            int k = (firstVertex + i) * 5; _sourceStarVertices113[k] = p.X; _sourceStarVertices113[k + 1] = p.Y;
            _sourceStarVertices113[k + 2] = p.Z; _sourceStarVertices113[k + 3] = (corner.X + 1) * .5f;
            _sourceStarVertices113[k + 4] = (corner.Y + 1) * .5f;
        }
    }

    private void DrawOriginalStars113(Camera camera, Matrix4 projection, float alpha)
    {
        if (alpha <= 0) return; EnsureStars113();
        Vector3 up = Vector3.Normalize(Vector3.Cross(CameraRight113(camera), camera.Forward));
        for (int i = 0; i < 36; i++) FillSprite113(i * 6, _sourceStarCenters113[i], CameraRight113(camera), up, 35);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _starVbo113);
        GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, _sourceStarVertices113.Length * sizeof(float), _sourceStarVertices113);
        SetBlend(true, true); _starShader113!.Use(); _starShader113.SetMatrix("uViewProj", projection);
        _starShader113.SetFloat("uAlpha", alpha); _starShader113.SetInt("uTexture", 0); GL.BindVertexArray(_starVao113);
        _weatherTextures113[_weatherArt113["nightsky_stars_a"]].Bind(TextureUnit.Texture0); GL.DrawArrays(PrimitiveType.Triangles, 0, 108); Count(108, 1);
        _weatherTextures113[_weatherArt113["nightsky_stars_b"]].Bind(TextureUnit.Texture0); GL.DrawArrays(PrimitiveType.Triangles, 108, 108); Count(108, 1);
        StarQuads113 = 36;
    }

    private void DrawOriginalSun113(Camera camera, Matrix4 projection, NativeSkyWeatherFrame113 frame)
    {
        _sourceSunCorona113.Alpha = NativeLighting.AdvanceAlpha(_sourceSunCorona113.Alpha,
            frame.SunVisibility, frame.SunVisibility > 0);
        if (frame.SunVisibility <= 0 || frame.SunBaseSize <= 0 || _sourceSunCorona113.Alpha <= 0) return;
        EnsureStars113(); Vector3 up = Vector3.Normalize(Vector3.Cross(CameraRight113(camera), camera.Forward));
        // Source sun Corona:6000m direction,100m base, growth2, distance scale60.
        // Occlusion/query and separate lens-flare chain remain explicit adapters.
        float size = NativeLighting.Radius(frame.SunBaseSize, 6000, 60, 2);
        FillSprite113(0, Environment.SunDirection * 6000, CameraRight113(camera), up, size);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _starVbo113); GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, 30 * sizeof(float), _sourceStarVertices113);
        SetBlend(true, true); _starShader113!.Use(); _starShader113.SetMatrix("uViewProj", projection);
        _starShader113.SetFloat("uAlpha", Math.Clamp((int)(_sourceSunCorona113.Alpha * 255), 0, 255) / 255f); _starShader113.SetInt("uTexture", 0);
        _weatherTextures113[_weatherArt113["sun"]].Bind(TextureUnit.Texture0); GL.BindVertexArray(_starVao113);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 6); Count(6, 1); SourceSunDraws113 = 1;
    }

    private const string WeatherVertex113 = """
        #version 430 core
        layout(location=0)in vec2 corner;layout(location=1)in vec3 center;
        layout(location=2)in vec2 halfSize;layout(location=3)in vec4 color;layout(location=4)in float angle;
        uniform mat4 uViewProj;uniform vec3 uRight,uUp,uForward;uniform int uProfile;
        out vec2 uv;out vec4 tint;out vec3 world;
        void main(){vec3 right=uRight,up=uUp;vec2 q=corner;
        if(uProfile==0){up=normalize(vec3(-5,70,3));right=cross(up,uForward);}
        else if(uProfile==3){right=vec3(-1,0,0);up=vec3(0,0,-1);}
        else q=mat2(cos(angle),sin(angle),-sin(angle),cos(angle))*q;
        world=center+right*q.x*halfSize.x+up*q.y*halfSize.y;
        gl_Position=uViewProj*vec4(world,1);uv=corner*.5+.5;tint=color;}
        """;
    private const string WeatherFragment113 = """
        #version 430 core
        in vec2 uv;in vec4 tint;in vec3 world;uniform sampler2D uTexture;
        uniform vec3 uCamera,uForward,uFog;uniform float uDensity;out vec4 color;
        void main(){vec4 texel=texture(uTexture,uv);float depth=dot(world-uCamera,uForward);
        float clear=exp(-uDensity*uDensity*depth*depth);
        // These are source SRC_ALPHA,ONE materials. Fade additive light to
        // black instead of adding a fog-coloured rectangle over the world.
        color=vec4(texel.rgb*tint.rgb*clear,texel.a*tint.a);}
        """;

    private void EnsurePrecipitation113()
    {
        if (_weatherShader113 is not null) return; _weatherShader113 = new(WeatherVertex113, WeatherFragment113);
        _weatherVao113 = GL.GenVertexArray(); _weatherQuad113 = GL.GenBuffer(); _weatherInstances113 = GL.GenBuffer();
        GL.BindVertexArray(_weatherVao113); GL.BindBuffer(BufferTarget.ArrayBuffer, _weatherQuad113);
        float[] quad = [-1,-1, 1,-1, 1,1, -1,-1, 1,1, -1,1];
        GL.BufferData(BufferTarget.ArrayBuffer, quad.Length * sizeof(float), quad, BufferUsageHint.StaticDraw);
        GL.EnableVertexAttribArray(0); GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 8, 0);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _weatherInstances113);
        GL.BufferData(BufferTarget.ArrayBuffer, _weatherInstanceData113.Length * sizeof(float), IntPtr.Zero, BufferUsageHint.DynamicDraw);
        int[] sizes = [3,2,4,1]; int[] offsets = [0,12,20,36];
        for (int i = 0; i < 4; i++) { GL.EnableVertexAttribArray(i + 1); GL.VertexAttribPointer(i + 1, sizes[i], VertexAttribPointerType.Float, false, 40, offsets[i]); GL.VertexAttribDivisor(i + 1, 1); }
    }

    private void DrawPrecipitation113(Camera camera, Matrix4 projection)
    {
        WeatherInstances113 = WeatherDrawCalls113 = 0;
        if (!SkyWeatherAssetsLoaded113 || (Weather113.Particles.Count == 0 && Weather113.LightningBolts.Count == 0)) return;
        EnsurePrecipitation113(); _weatherShader113!.Use(); _weatherShader113.SetMatrix("uViewProj", projection);
        _weatherShader113.SetVector3("uRight", CameraRight113(camera)); _weatherShader113.SetVector3("uUp", Vector3.Normalize(Vector3.Cross(CameraRight113(camera), camera.Forward)));
        _weatherShader113.SetVector3("uForward", camera.Forward); _weatherShader113.SetVector3("uCamera", camera.Position);
        _weatherShader113.SetVector3("uFog", _fogColor); _weatherShader113.SetFloat("uDensity", FogDensity); _weatherShader113.SetInt("uTexture", 0);
        SetBlend(true, true); GL.Disable(EnableCap.CullFace); GL.BindVertexArray(_weatherVao113);
        string[] art = ["rain_far", "snow_group", "snow_flake", "lightning_cloud_a"];
        for (int kind = 0; kind < 4; kind++)
        {
            int count = 0;
            foreach (var p in Weather113.Particles)
            {
                if ((int)p.Kind != kind) continue; int k = count++ * 10;
                if (k + 10 > _weatherInstanceData113.Length) Array.Resize(ref _weatherInstanceData113, _weatherInstanceData113.Length * 2);
                _weatherInstanceData113[k] = p.Position.X; _weatherInstanceData113[k + 1] = p.Position.Y; _weatherInstanceData113[k + 2] = p.Position.Z;
                _weatherInstanceData113[k + 3] = p.Size.X; _weatherInstanceData113[k + 4] = p.Size.Y;
                _weatherInstanceData113[k + 5] = p.Color.X; _weatherInstanceData113[k + 6] = p.Color.Y; _weatherInstanceData113[k + 7] = p.Color.Z;
                _weatherInstanceData113[k + 8] = p.Color.W; _weatherInstanceData113[k + 9] = p.Angle;
            }
            if (count == 0) continue;
            GL.BindBuffer(BufferTarget.ArrayBuffer, _weatherInstances113);
            GL.BufferData(BufferTarget.ArrayBuffer, count * 40, _weatherInstanceData113, BufferUsageHint.DynamicDraw);
            _weatherTextures113[_weatherArt113[art[kind]]].Bind(TextureUnit.Texture0); _weatherShader113.SetInt("uProfile", kind);
            GL.DrawArraysInstanced(PrimitiveType.Triangles, 0, 6, count); Count(6, count); WeatherInstances113 += count; WeatherDrawCalls113++;
        }
        DrawLightningBolts113(camera, projection);
        GL.BindVertexArray(0); SetBlend(false); GL.Enable(EnableCap.CullFace);
    }

    private void DrawLightningBolts113(Camera camera, Matrix4 projection)
    {
        if (Weather113.LightningBolts.Count == 0) return;
        EnsureStars113(); _starShader113!.Use(); _starShader113.SetMatrix("uViewProj", projection);
        _starShader113.SetInt("uTexture", 0); _weatherTextures113[_weatherArt113["lightning"]].Bind(TextureUnit.Texture0);
        GL.BindVertexArray(_starVao113);
        Span<Vector3> p = stackalloc Vector3[6];
        ReadOnlySpan<Vector2> uv = [new(0,0), new(1,0), new(1,1), new(0,0), new(1,1), new(0,1)];
        foreach (var bolt in Weather113.LightningBolts)
        {
            float alpha = bolt.Alpha(Weather113.ClockSeconds); if (alpha <= 0) continue;
            int k = 0;
            for (int segment = 0; segment < 128; segment++)
            {
                NativeWeatherGeometry116.WriteLightningSegment116(p, bolt.Points[segment],
                    bolt.Points[segment + 1], CameraRight113(camera));
                for (int i = 0; i < 6; i++) { _boltVertices113[k++] = p[i].X; _boltVertices113[k++] = p[i].Y;
                    _boltVertices113[k++] = p[i].Z; _boltVertices113[k++] = uv[i].X; _boltVertices113[k++] = uv[i].Y; }
            }
            GL.BindBuffer(BufferTarget.ArrayBuffer, _starVbo113);
            GL.BufferData(BufferTarget.ArrayBuffer, _boltVertices113.Length * sizeof(float), _boltVertices113, BufferUsageHint.DynamicDraw);
            _starShader113.SetFloat("uAlpha", alpha); GL.DrawArrays(PrimitiveType.Triangles, 0, 128 * 6);
            Count(128 * 6, 1); WeatherDrawCalls113++;
        }
    }

    private void DisposeSkyWeather113()
    {
        _skyWeatherAssetsComplete113 = false;
        _skyDome113?.Dispose(); _skySkirt113?.Dispose(); _starShader113?.Dispose(); _weatherShader113?.Dispose();
        foreach (var texture in _weatherTextures113.Values) texture.Dispose(); _weatherTextures113.Clear();
        _skyRoutes113.Clear(); _weatherArt113.Clear();
        if (_starVao113 != 0) GL.DeleteVertexArray(_starVao113); if (_starVbo113 != 0) GL.DeleteBuffer(_starVbo113);
        if (_weatherVao113 != 0) GL.DeleteVertexArray(_weatherVao113); if (_weatherQuad113 != 0) GL.DeleteBuffer(_weatherQuad113);
        if (_weatherInstances113 != 0) GL.DeleteBuffer(_weatherInstances113);
    }
}
