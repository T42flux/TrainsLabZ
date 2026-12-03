#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using StbImageSharp;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine
{
    internal readonly record struct WorldSignalNameDraw98(string Text, Vector4 Color, Matrix4 Model)
    {
        internal string Alias { get; init; } = TracksideWorldName98.Face;

        internal static void Append(List<WorldSignalNameDraw98> output, string text, TracksideWorldName98 style, Matrix4 body)
        {
            bool classic = style.Alias is TracksideWorldName98.ClassicSwiss or TracksideWorldName98.ClassicArial;
            if (text.Length == 0 || (!classic && string.IsNullOrWhiteSpace(text))) return;
            string displayed = classic ? TracksideWorldName98.ClassicDisplay(text) : TracksideWorldName98.Display(text);
            foreach (var anchor in style.Anchors)
                output.Add(new(displayed, style.Color, style.Model(anchor, body)) { Alias = style.Alias });
        }
    }

    public sealed partial class Scene
    {
        internal Action<List<WorldSignalNameDraw98>>? SurveyorWorldSignalNames98;
        private (string Name, TracksideWorldName98 Style, int Placement)[]? _driverWorldSignalNames98;

        internal void AppendWorldSignalNames98(List<WorldSignalNameDraw98> output)
        {
            if (SurveyorWorldSignalNames98 is { } edit)
            {
                edit(output);
                return;
            }
            _driverWorldSignalNames98 ??= DriverNames98().Concat(DriverSceneryNames98()).ToArray();
            foreach (var (name, style, placement) in _driverWorldSignalNames98)
                if (LightingPlacementVisible98(placement))
                    WorldSignalNameDraw98.Append(output, name, style, LightingPlacementTransform(placement));
        }

        private IEnumerable<(string Name, TracksideWorldName98 Style, int Placement)> DriverSceneryNames98()
        {
            var styles = Assets.LocalAddons98.SceneryNames98;
            if (styles.Count == 0 || Assets.NativeRemainingPlan93?.Scenery is not { } scenery) yield break;
            foreach (var occurrence in scenery.Actors.Values)
                if (!occurrence.Hidden && occurrence.Actor.Tag == ClassicSceneryActorNames98.MapObject &&
                    occurrence.Actor.Name.Length > 0 && occurrence.PlacementIndices.Count > 0 &&
                    styles.TryGetValue(occurrence.Actor.Resource, out var style))
                {
                    int placement = ClassicNamePlacement98(occurrence.PlacementIndices);
                    if (placement >= 0) yield return (occurrence.Actor.Name, style, placement);
                }
        }

        private IEnumerable<(string Name, TracksideWorldName98 Style, int Placement)> DriverNames98()
        {
            var register = Assets.LocalAddons98.Trackside;
            if (!register.Values.Any(entry => entry.WorldName98 is not null && !entry.SurveyorOnly98) ||
                Assets.NativeRemainingPlan93?.Scenery is not { } scenery) yield break;
            foreach (var occurrence in scenery.Actors.Values)
                if (!occurrence.Hidden && !occurrence.DormantTrackside98 && occurrence.PlacementIndices.Count > 0 &&
                    occurrence.Actor.Name is { Length: > 0 } name &&
                    register.GetValueOrDefault(occurrence.Actor.Resource) is { SurveyorOnly98: false, WorldName98: { } style })
                    yield return (name, style, occurrence.PlacementIndices[0]);
        }
    }

    public sealed partial class Renderer
    {
        private sealed record WorldSignalNameMesh98(Mesh Draw, Vector2 Min, Vector2 Max)
        {
            internal long Used;
        }

        private readonly Dictionary<(string Alias, string Text), WorldSignalNameMesh98> _worldSignalNameMeshes98 = new();
        private readonly List<WorldSignalNameDraw98> _worldSignalNameDraws98 = [];
        private long _worldSignalNameDrawNumber98;
        private ClassicWorldGlyphAtlas98? _classicWorldGlyphs98;
        private bool _classicWorldGlyphsResolved98;

        private void ClearWorldSignalNameMeshes98()
        {
            foreach (var mesh in _worldSignalNameMeshes98.Values) mesh.Draw.Dispose();
            _worldSignalNameMeshes98.Clear();
            _classicWorldGlyphs98?.Texture.Dispose();
            _classicWorldGlyphs98 = null;
            _classicWorldGlyphsResolved98 = false;
        }

        private void DrawWorldSignalNames98(Scene scene, Matrix4 viewProj, Frustum frustum)
        {
            _worldSignalNameDraws98.Clear();
            scene.AppendWorldSignalNames98(_worldSignalNameDraws98);
            if (_worldSignalNameDraws98.Count == 0) return;

            _shader.Use();
            _shader.SetMatrix("uViewProj", viewProj);
            _shader.SetInt("uInstanced", 0);
            _shader.SetInt("uUseVertexColor", 0);
            _shader.SetInt("uDebugFlat", 0);
            foreach (var label in _worldSignalNameDraws98)
            {
                ClassicWorldGlyphAtlas98? atlas = null;
                // The mobile Arial and Swiss styles share the same Android glyph callback and printable metrics.
                if (label.Alias is TracksideWorldName98.ClassicSwiss or TracksideWorldName98.ClassicArial)
                {
                    if (!_classicWorldGlyphsResolved98)
                    {
                        _classicWorldGlyphs98 = ClassicWorldGlyphAtlas98.Load(scene.Assets.AssetsDir);
                        _classicWorldGlyphsResolved98 = true;
                    }
                    atlas = _classicWorldGlyphs98;
                    if (atlas is null) continue;
                }
                var key = (label.Alias, label.Text);
                if (!_worldSignalNameMeshes98.TryGetValue(key, out var mesh))
                {
                    var geometry = atlas is null ? TracksideWorldName98.Geometry(label.Text) : atlas.Geometry(label.Text);
                    if (geometry.Indices.Length == 0 || !Visible(geometry.Min, geometry.Max, label.Model, frustum)) continue;
                    if (_worldSignalNameMeshes98.Count >= 32)
                    {
                        var expired = _worldSignalNameMeshes98.MinBy(pair => pair.Value.Used);
                        expired.Value.Draw.Dispose();
                        _worldSignalNameMeshes98.Remove(expired.Key);
                    }
                    int stride = atlas is null ? 6 : 8;
                    mesh = new(Mesh.Create(geometry.Vertices, geometry.Indices, stride, PrimitiveType.Triangles), geometry.Min, geometry.Max);
                    _worldSignalNameMeshes98.Add(key, mesh);
                }
                else if (!Visible(mesh.Min, mesh.Max, label.Model, frustum)) continue;
                mesh.Used = ++_worldSignalNameDrawNumber98;
                bool textured = atlas is not null;
                ApplyMaterial(new SceneMaterial
                {
                    Id = 0, Name = label.Alias, BaseColor = label.Color, Unlit98 = true,
                    Texture = atlas?.Texture, TextureAlphaIsOpacity = textured, Blend = textured,
                }, false, true);
                _shader.SetMatrix("uModel", label.Model);
                if (textured) GL.DepthMask(false);
                mesh.Draw.Draw();
                if (textured) GL.DepthMask(true);
                Count(mesh.Draw.IndexCount, 1);
            }
            SetBlend(false);

            static bool Visible(Vector2 min, Vector2 max, Matrix4 model, Frustum frustum)
            {
                Vector3 bottom = Vector3.TransformPosition(new(min.X, min.Y, 0), model);
                Vector3 up = Vector3.TransformPosition(new(min.X, max.Y, 0), model);
                Vector3 right = Vector3.TransformPosition(new(max.X, min.Y, 0), model);
                Vector3 top = Vector3.TransformPosition(new(max.X, max.Y, 0), model);
                return frustum.IntersectsAabb(Vector3.ComponentMin(Vector3.ComponentMin(bottom, up), Vector3.ComponentMin(right, top)),
                    Vector3.ComponentMax(Vector3.ComponentMax(bottom, up), Vector3.ComponentMax(right, top)));
            }
        }
    }

    internal sealed record ClassicWorldGlyphAtlas98(Texture Texture, int[] Advances)
    {
        private const int AtlasWidth = 256, AtlasHeight = 192;
        private const int CellWidth = 16, CellHeight = 24;
        private const int GlyphHeight = 16, LayoutScale = 3;

        internal static ClassicWorldGlyphAtlas98? Load(string assetsDirectory)
        {
            var font = NativeGlyphFiles98.Find(assetsDirectory, AppContext.BaseDirectory);
            if (!font.Native || font.Atlas is not { } atlas || font.Metrics is not { } metrics)
            {
                Console.Error.WriteLine("Classic world names need the native Swiss glyph atlas and metrics.");
                return null;
            }

            int[]? advances = JsonSerializer.Deserialize<int[]>(File.ReadAllText(metrics));
            if (advances is not { Length: 128 } ||
                advances.Skip(' ').Take('~' - ' ' + 1).Any(value => value is < 1 or > CellWidth - 2))
                throw new InvalidDataException("Classic world glyph advances differ from the staged cell layout.");

            using var stream = File.OpenRead(atlas);
            var decoded = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
            if (decoded.Width != AtlasWidth || decoded.Height != AtlasHeight)
                throw new InvalidDataException("Classic world glyph atlas has a different cell layout.");
            var texture = new Texture(new TextureImage
            {
                Path = atlas, Width = decoded.Width, Height = decoded.Height, HasAlpha = true, Rgba = decoded.Data,
            });
            return new(texture, advances);
        }

        internal (float[] Vertices, uint[] Indices, Vector2 Min, Vector2 Max) Geometry(string text)
        {
            var glyphs = new List<int>(text.Length);
            foreach (var rune in text.EnumerateRunes())
            {
                // Use the native apostrophe alias and the existing atlas's missing-glyph policy.
                int glyph = rune.Value is >= ' ' and <= '~' ? rune.Value : rune.Value == 0x2019 ? '\'' : '?';
                glyphs.Add(glyph);
            }
            float width = glyphs.Sum(glyph => Advances[glyph]) * LayoutScale;
            float cursor = -width * .5f;
            const float halfHeight = GlyphHeight * LayoutScale * .5f;
            var vertices = new List<float>();
            var indices = new List<uint>();
            foreach (int glyph in glyphs)
            {
                int advance = Advances[glyph];
                if (glyph != ' ')
                {
                    int pixelX = glyph % CellWidth * CellWidth + 1;
                    int pixelY = glyph / CellWidth * CellHeight + 1;
                    int glyphWidth = advance + 1;
                    float left = (float)pixelX / AtlasWidth;
                    float right = (float)(pixelX + glyphWidth) / AtlasWidth;
                    float top = (float)pixelY / AtlasHeight;
                    float bottom = (float)(pixelY + GlyphHeight) / AtlasHeight;
                    float end = cursor + glyphWidth * LayoutScale;
                    uint first = (uint)(vertices.Count / 8);
                    vertices.AddRange([cursor,-halfHeight,0,0,0,1,left,top, end,-halfHeight,0,0,0,1,right,top,
                        end,halfHeight,0,0,0,1,right,bottom, cursor,halfHeight,0,0,0,1,left,bottom]);
                    indices.AddRange([first,first+1,first+2, first,first+2,first+3]);
                }
                cursor += advance * LayoutScale;
            }
            return (vertices.ToArray(), indices.ToArray(), new(-width * .5f, -halfHeight), new(width * .5f + LayoutScale, halfHeight));
        }
    }
}

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    internal sealed partial class SurveyorEditorScene
    {
        private void AppendWorldSignalNames98(List<WorldSignalNameDraw98> output)
        {
            var register = _scene.Assets.LocalAddons98.Trackside;
            Append(_signalSlots98);
            Append(_originalLayers26.SignalLampSlots98);
            AppendSceneryActorNames98(output);

            void Append(IReadOnlyList<SurveyorSignalLamps98.Occurrence> occurrences)
            {
                foreach (var occurrence in occurrences)
                {
                    var batch = occurrence.Batch;
                    int slot = occurrence.Slot;
                    if (batch.HiddenSlots89?[slot] == true || batch.SurveyorReplacedSlots21?[slot] == true ||
                        batch.SurveyorOriginalHiddenSlots26?[slot] == true ||
                        register.GetValueOrDefault(occurrence.Resource)?.WorldName98 is not { } style) continue;
                    var source = occurrence.Actor.Session ? _session : _route;
                    WorldSignalNameDraw98.Append(output, source.TracksideName98(occurrence.Actor.Id), style,
                        SurveyorTracksideDraw98.Resolve(batch, slot).Model);
                }
            }
        }
    }
}
#endif
