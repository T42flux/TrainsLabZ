using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed class HighlandProceduralTrackDraw98(HighlandProceduralTrackPlan98 plan, TerrainData terrain) : IDisposable
{
    internal sealed record Image(Texture Texture, string Tile)
    {
        internal void Bind(TextureUnit unit)
        {
            Texture.Bind(unit);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS,
                (int)(Tile.Contains('s') ? TextureWrapMode.Repeat : TextureWrapMode.ClampToEdge));
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT,
                (int)(Tile.Contains('t') ? TextureWrapMode.Repeat : TextureWrapMode.ClampToEdge));
        }
    }

    internal sealed record Surface(SceneMaterial Material, Image Albedo, Image Normal, Image Parameters);
    internal sealed record DrawPart(InstancedMesh Mesh, Surface Surface, Vector3 Min, Vector3 Max);
    private readonly Dictionary<HighlandProceduralTrackPlan98.VisualPart, DrawPart> _draws = new();
    private readonly Dictionary<HighlandProceduralMeshPart98, Surface> _surfaces = new();
    private readonly Dictionary<string, Texture> _textures = new(StringComparer.Ordinal);
    private readonly HighlandProceduralTrackPlan98.LodHistory _history = new();

    internal IEnumerable<DrawPart> Visible(ExternalSplineLodView98 view, float? snow, Func<Vector3, Vector3, bool> visible)
    {
        foreach (var part in plan.Select(view, snow, _history))
        {
            if (!_draws.TryGetValue(part, out var draw))
            {
                var (v, t, min, max) = plan.Stitch(part, terrain);
                if (!visible(min, max)) continue;
                var surface = FindSurface(part.Part);
                var mesh = InstancedMesh.CreateExternalSpline98(ExternalSplineLodDraw98.Interleave(v, t), part.Part.Indices, 1, true);
                mesh.Scratch[0] = Matrix4.Identity;
                draw = new(mesh, surface, min, max);
                _draws.Add(part, draw);
            }
            else if (!visible(draw.Min, draw.Max)) continue;
            yield return draw;
        }
    }

    private Surface FindSurface(HighlandProceduralMeshPart98 part)
    {
        if (_surfaces.TryGetValue(part, out var existing)) return existing;
        var albedo = Map("txAlbedo");
        bool mask = part.Material.GetProperty("shader").GetString() == "pbrmetalmasked";
        var tint = part.Material.GetProperty("tint");
        var material = new SceneMaterial { Id = _surfaces.Count, Name = part.Material.GetProperty("name").GetString()!,
            Texture = albedo.Texture, AlphaCut = mask, TextureAlphaIsOpacity = mask, Blend = false,
            BaseColor = new(tint[0].GetSingle(), tint[1].GetSingle(), tint[2].GetSingle(), tint[3].GetSingle()) };
        var surface = new Surface(material, albedo, Map("txNormal"), Map("txParameters"));
        _surfaces.Add(part, surface);
        return surface;

        Image Map(string role)
        {
            string path = part.MapFiles[role];
            if (!_textures.TryGetValue(path, out var texture))
            {
                texture = new Texture(AssetLoader.LoadExternalSplineLodTexture98(path), deferGpuUpload: true);
                _textures.Add(path, texture);
            }
            var settings = part.Material.GetProperty("images").GetProperty(role).GetProperty("settings");
            string wrapping = settings.GetProperty("Tile").GetString()!;
            if (wrapping is not ("" or "s" or "t" or "st")) throw new InvalidDataException("Unsupported authored Highland texture wrapping.");
            return new(texture, wrapping);
        }
    }

    public void Dispose()
    {
        foreach (var part in _draws.Values) part.Mesh.Dispose();
        foreach (var texture in _textures.Values) texture.Dispose();
        _draws.Clear();
        _textures.Clear();
        _surfaces.Clear();
    }
}

public sealed partial class Scene
{
    internal HighlandProceduralTrackDraw98? HighlandProceduralDraw98 { get; private set; }
}

public sealed partial class Renderer
{
    private void DrawHighlandProcedural98(HighlandProceduralTrackDraw98 draw, ExternalSplineLodView98 view,
        Frustum frustum, bool debugFlat, float? snow)
    {
        _shader.SetInt("uInstanced", 1);
        _shader.SetInt("uUseVertexColor", 0);
        _shader.SetInt("uHighlandNormal98", 13);
        _shader.SetInt("uHighlandParameters98", 14);
        _shader.SetInt("uHighlandPbr98", 1);
        MaterialSubmission89 submission = default;
        try
        {
            foreach (var part in draw.Visible(view, snow, (min, max) => !BeyondDrawDistance927(min,max) &&
                         !BeyondBatchLimit94(min,max) && frustum.IntersectsAabb(min,max)))
            {
                ApplyMaterialScoped89(part.Surface.Material, debugFlat, false, ref submission);
                part.Surface.Albedo.Bind(TextureUnit.Texture0);
                part.Surface.Normal.Bind(TextureUnit.Texture13);
                part.Surface.Parameters.Bind(TextureUnit.Texture14);
                part.Mesh.Upload(1);
                part.Mesh.Draw(1);
                Count(part.Mesh.IndexCount, 1);
            }
        }
        finally
        {
            _shader.SetInt("uHighlandPbr98", 0);
            GL.ActiveTexture(TextureUnit.Texture0);
            SetBlend(false);
        }
    }
}

internal static class HighlandTrackPbrShader98
{
    internal const string Vertex = """
        uniform int uHighlandPbr98;
        out vec3 vHighlandTangent98;
        """;

    // Original m.pbrmetal channels are sampled without packing or relabelling them.
    // The port's direct light, sky/ground ambient and shadow receiver supply scene illumination.
    internal const string Fragment = """
        uniform int uHighlandPbr98;
        uniform sampler2D uHighlandNormal98;
        uniform sampler2D uHighlandParameters98;
        in vec3 vHighlandTangent98;

        vec3 highlandSrgbToLinear98(vec3 x)
        {
            return mix(x / 12.92, pow((x + 0.055) / 1.055, vec3(2.4)), greaterThan(x, vec3(0.04045)));
        }
        vec3 highlandLinearToSrgb98(vec3 x)
        {
            x = max(x, vec3(0.0));
            return mix(x * 12.92, 1.055 * pow(x, vec3(1.0 / 2.4)) - 0.055, greaterThan(x, vec3(0.0031308)));
        }
        vec3 highlandPbrFragment98(vec3 color, float visibility)
        {
            vec3 n = normalize(vNormal);
            vec3 tangent = normalize(vHighlandTangent98 - n * dot(n, vHighlandTangent98));
            vec3 binormal = cross(tangent, n);
            n = normalize(mat3(tangent, binormal, n) * (texture(uHighlandNormal98, vUv).xyz * 2.0 - 1.0));
            vec4 parameters = texture(uHighlandParameters98, vUv);
            vec3 albedo = highlandSrgbToLinear98(color) * uBaseColor.rgb;
            vec3 light = normalize(uLightDir), observer = normalize(uCameraPos - vWorld);
            vec3 halfAngle = normalize(light + observer);
            float nl = max(dot(n, light), 0.0), nv = max(dot(n, observer), 0.0001);
            float nh = max(dot(n, halfAngle), 0.0), vh = max(dot(observer, halfAngle), 0.0);
            float roughness = max(parameters.g, 0.01), metal = parameters.a;
            float r2 = roughness * roughness, r4 = r2 * r2;
            float denom = nh * nh * (r4 - 1.0) + 1.0;
            const float pi = 3.14159265359;
            float distribution = r4 / max(pi * denom * denom, 0.000001);
            float k = (roughness + 1.0) * (roughness + 1.0) * 0.125;
            float masking = (nl / (nl * (1.0 - k) + k)) * (nv / (nv * (1.0 - k) + k));
            vec3 f0 = mix(vec3(0.04), albedo, metal);
            vec3 fresnel = f0 + (1.0 - f0) * pow(1.0 - vh, 5.0);
            vec3 diffuse = (1.0 - fresnel) * (1.0 - metal) * albedo / pi;
            vec3 specular = distribution * masking * fresnel / max(4.0 * nl * nv, 0.0001);
            vec3 ambient = mix(uAmbientGround, uAmbientSky, 0.5 + 0.5 * n.y);
            return highlandLinearToSrgb98((diffuse + specular) * uSunColor * nl * visibility +
                (1.0 - metal) * albedo * ambient * parameters.b + albedo * parameters.r);
        }
        """;
}
