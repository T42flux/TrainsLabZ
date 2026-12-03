using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using StbImageSharp;
using TrainzLab.Assets;
using Carz = TrainzLab.Assets.ClassicSourceGroundTextures98.ClassicCarzAssetBinding98;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    internal sealed class ClassicCarzSurface98(Carz.Part source)
    {
        internal readonly (Vector3 Min, Vector3 Max) Bounds = ReadBounds(source.Geometry.Vertices);
        internal Mesh? Mesh;

        private static (Vector3 Min, Vector3 Max) ReadBounds(float[] vertices)
        {
            Vector3 min = new(vertices[0], vertices[1], vertices[2]), max = min;
            for (int i = ClassicStaticIm98.VertexWidth; i < vertices.Length; i += ClassicStaticIm98.VertexWidth)
            {
                Vector3 point = new(vertices[i], vertices[i + 1], vertices[i + 2]);
                min = Vector3.ComponentMin(min, point);
                max = Vector3.ComponentMax(max, point);
            }
            return (min, max);
        }
    }

    private Dictionary<Carz.Part, ClassicCarzSurface98>? _carzSurfaces98;
    private Dictionary<string, (Texture Texture, bool HasFractionalAlpha)>? _carzTextures98;
    private Dictionary<(ClassicSourceSceneryMaterials98.Row, bool), SceneMaterial>? _carzMaterials98;

    internal ClassicCarzSurface98 ClassicCarzSurface(Carz.Part source)
    {
        _carzSurfaces98 ??= new(ReferenceEqualityComparer.Instance);
        if (!_carzSurfaces98.TryGetValue(source, out var surface))
            _carzSurfaces98.Add(source, surface = new(source));
        return surface;
    }

    internal SceneMaterial ClassicCarzMaterial(Carz.Part source, bool ambientOnly)
    {
        _carzMaterials98 ??= [];
        var row = source.Material;
        var key = (row, ambientOnly);
        if (_carzMaterials98.TryGetValue(key, out var material)) return material;
        _carzTextures98 ??= new(StringComparer.Ordinal);
        if (!_carzTextures98.TryGetValue(row.Texture, out var cached))
        {
            var image = ImageResult.FromMemory(source.Texture.ToArray(), ColorComponents.RedGreenBlueAlpha);
            bool hasAlpha = false, hasFractionalAlpha = false;
            for (int i = 3; i < image.Data.Length && !hasFractionalAlpha; i += 4)
            {
                byte alpha = image.Data[i];
                hasAlpha |= alpha != byte.MaxValue;
                hasFractionalAlpha = alpha is > 0 and < byte.MaxValue;
            }
            var texture = new Texture(new TextureImage
            {
                Path = row.Texture, Width = image.Width, Height = image.Height, Rgba = image.Data, HasAlpha = hasAlpha
            }, deferGpuUpload: true);
            cached = (texture, hasFractionalAlpha);
            _carzTextures98.Add(row.Texture, cached);
            _textures.Add(texture);
        }
        var color = new Vector4(row.BaseColor[0], row.BaseColor[1], row.BaseColor[2], row.BaseColor[3]);
        // The native material selects texture opacity independently of the mesh opacity.
        bool blend = color.W < 1f || cached.HasFractionalAlpha;
        material = new SceneMaterial
        {
            Id = row.Id, Name = row.Name, Texture = cached.Texture, BaseColor = color, DoubleSided = row.DoubleSided,
            Blend = blend, AlphaCut = cached.Texture.HasAlpha && !blend, AmbientOnly98 = ambientOnly
        };
        _carzMaterials98.Add(key, material);
        return material;
    }

    private void DisposeClassicCarzSurfaces98()
    {
        if (_carzSurfaces98 is null) return;
        foreach (var surface in _carzSurfaces98.Values) surface.Mesh?.Dispose();
        _carzSurfaces98 = null;
        _carzTextures98 = null;
        _carzMaterials98 = null;
    }
}

public sealed partial class Renderer
{
    private readonly record struct CarzPresentation(bool Active, bool Target, float From, double Started, uint Seen);
    private readonly record struct CarzPartDraw(ClassicCarzRenderFrame98.Part Part, bool Night);
    private readonly record struct CarzSurfaceDraw(CarzPartDraw Draw, Mesh Mesh, SceneMaterial Material, float Distance);

    private ClassicRoadTrafficDriver98? _carzVisualFrame98;
    private Dictionary<long, CarzPresentation>? _carzPresentation98;
    private uint _carzPresentationFrame98;
    private readonly List<long> _retiredCarz98 = [];
    private readonly List<ClassicCarzRenderFrame98.Part> _carzOccurrence98 = [];
    private readonly List<CarzPartDraw> _carzWorldParts98 = [];
    private readonly List<CarzSurfaceDraw> _carzBlendedParts98 = [];
    internal int ClassicCarzDayPartsDrawn98 { get; private set; }
    internal int ClassicCarzNightPartsDrawn98 { get; private set; }

    internal void PrepareClassicCarzDraws98(ClassicRoadTrafficDriver98? frame, double hours, double time)
    {
        ClassicCarzDayPartsDrawn98 = 0;
        ClassicCarzNightPartsDrawn98 = 0;
        _carzWorldParts98.Clear();
        if (!ReferenceEquals(frame, _carzVisualFrame98))
        {
            _carzVisualFrame98 = frame;
            _carzPresentation98?.Clear();
        }
        if (frame is null) return;

        uint seen = ++_carzPresentationFrame98;
        foreach (var occurrence in frame.Draws())
        {
            _carzPresentation98 ??= [];
            long id = occurrence.Pose.Id;
            _carzPresentation98.TryGetValue(id, out var previous);
            float opacity = Carz.NightOpacity(previous.From, (float)(time - previous.Started), previous.Target);
            // The admitted Carz has a visible auto-created day base while the occurrence exists.
            var selection = Carz.SelectNight(hours, previous.Active, dayVisible: true);
            _carzPresentation98[id] = selection.TransferTarget is { } target
                ? new(selection.Active, target, opacity, time, seen)
                : previous with { Active = selection.Active, Seen = seen };

            _carzOccurrence98.Clear();
            if (!ClassicCarzRenderFrame98.TryAppend(occurrence, opacity, _carzOccurrence98)) continue;
            for (int i = 0; i < _carzOccurrence98.Count; i++)
                _carzWorldParts98.Add(new(_carzOccurrence98[i], i >= occurrence.Model.Day.Parts.Count));
        }

        if (_carzPresentation98 is null) return;
        _retiredCarz98.Clear();
        foreach (var (id, state) in _carzPresentation98)
            if (state.Seen != seen) _retiredCarz98.Add(id);
        foreach (long id in _retiredCarz98) _carzPresentation98.Remove(id);
    }

    private void DrawClassicCarz98(Scene scene, Camera camera, Frustum frustum, bool debugFlat)
    {
        if (_carzWorldParts98.Count == 0) return;
        MaterialSubmission89 materialState = default;
        _carzBlendedParts98.Clear();
        _shader.SetInt("uInstanced", 0);
        _shader.SetInt("uUseVertexColor", 0);
        try
        {
            foreach (var draw in _carzWorldParts98)
            {
                var part = draw.Part;
                if (part.Opacity <= 0f) continue;
                var surface = scene.ClassicCarzSurface(part.Source);
                var (min, max) = Scene.TransformAabb(surface.Bounds.Min, surface.Bounds.Max, part.Model);
                if (BeyondDrawDistance927(min, max) || !frustum.IntersectsAabb(min, max)) continue;
                var geometry = part.Source.Geometry;
                var mesh = surface.Mesh ??= Mesh.Create(geometry.Vertices, geometry.Indices,
                    ClassicStaticIm98.VertexWidth, PrimitiveType.Triangles);
                var material = scene.ClassicCarzMaterial(part.Source, part.AmbientOnly);
                float distance = (camera.Position - (min + max) * .5f).LengthSquared;
                var submission = new CarzSurfaceDraw(draw, mesh, material, distance);
                if (!debugFlat && (material.Blend || part.Opacity < 1f)) _carzBlendedParts98.Add(submission);
                else DrawPart(submission, blended: false);
            }
            _carzBlendedParts98.Sort(static (left, right) => right.Distance.CompareTo(left.Distance));
            foreach (var part in _carzBlendedParts98) DrawPart(part, blended: true);
        }
        finally
        {
            _carzBlendedParts98.Clear();
            SetBlend(false);
            GL.DepthMask(true);
            GL.Enable(EnableCap.CullFace);
        }

        void DrawPart(CarzSurfaceDraw entry, bool blended)
        {
            var color = entry.Material.BaseColor;
            color.W = entry.Draw.Part.Opacity;
            ApplyMaterialScoped89(entry.Material, debugFlat, forceOpaque: false, ref materialState, color);
            if (blended) MaterialInt89(ref materialState, 5, "uAlphaCut", 0);
            SetBlend(blended);
            GL.DepthMask(!blended);
            _shader.SetMatrix("uModel", entry.Draw.Part.Model);
            entry.Mesh.Draw();
            Count(entry.Mesh.IndexCount, 1);
            if (entry.Draw.Night) ClassicCarzNightPartsDrawn98++;
            else ClassicCarzDayPartsDrawn98++;
        }
    }
}
