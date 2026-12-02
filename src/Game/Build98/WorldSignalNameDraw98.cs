#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine
{
    internal readonly record struct WorldSignalNameDraw98(string Text, Vector4 Color, Matrix4 Model)
    {
        internal static void Append(List<WorldSignalNameDraw98> output, string text, TracksideWorldName98 style, Matrix4 body)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            string displayed = TracksideWorldName98.Display(text);
            foreach (var anchor in style.Anchors) output.Add(new(displayed, style.Color, style.Model(anchor, body)));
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
            _driverWorldSignalNames98 ??= DriverNames98().ToArray();
            foreach (var (name, style, placement) in _driverWorldSignalNames98)
                if (LightingPlacementVisible98(placement))
                    WorldSignalNameDraw98.Append(output, name, style, LightingPlacementTransform(placement));
        }

        private IEnumerable<(string Name, TracksideWorldName98 Style, int Placement)> DriverNames98()
        {
            var register = Assets.LocalAddons98.Trackside;
            if (!register.Values.Any(entry => entry.LocalSignal98?.WorldName98 is not null) ||
                Assets.NativeRemainingPlan93?.Scenery is not { } scenery) yield break;
            foreach (var occurrence in scenery.Actors.Values)
                if (!occurrence.Hidden && !occurrence.DormantTrackside98 && occurrence.PlacementIndices.Count > 0 &&
                    occurrence.Actor.Name is { Length: > 0 } name &&
                    register.GetValueOrDefault(occurrence.Actor.Resource)?.LocalSignal98?.WorldName98 is { } style)
                    yield return (name, style, occurrence.PlacementIndices[0]);
        }
    }

    public sealed partial class Renderer
    {
        private sealed record WorldSignalNameMesh98(Mesh Draw, Vector2 Min, Vector2 Max)
        {
            internal long Used;
        }

        private readonly Dictionary<string, WorldSignalNameMesh98> _worldSignalNameMeshes98 = new(StringComparer.Ordinal);
        private readonly List<WorldSignalNameDraw98> _worldSignalNameDraws98 = [];
        private long _worldSignalNameDrawNumber98;

        private void ClearWorldSignalNameMeshes98()
        {
            foreach (var mesh in _worldSignalNameMeshes98.Values) mesh.Draw.Dispose();
            _worldSignalNameMeshes98.Clear();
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
                if (!_worldSignalNameMeshes98.TryGetValue(label.Text, out var mesh))
                {
                    var geometry = TracksideWorldName98.Geometry(label.Text);
                    if (geometry.Indices.Length == 0 || !Visible(geometry.Min, geometry.Max, label.Model, frustum)) continue;
                    if (_worldSignalNameMeshes98.Count >= 32)
                    {
                        var expired = _worldSignalNameMeshes98.MinBy(pair => pair.Value.Used);
                        expired.Value.Draw.Dispose();
                        _worldSignalNameMeshes98.Remove(expired.Key);
                    }
                    mesh = new(Mesh.Create(geometry.Vertices, geometry.Indices, 6, PrimitiveType.Triangles), geometry.Min, geometry.Max);
                    _worldSignalNameMeshes98.Add(label.Text, mesh);
                }
                else if (!Visible(mesh.Min, mesh.Max, label.Model, frustum)) continue;
                mesh.Used = ++_worldSignalNameDrawNumber98;
                ApplyMaterial(new SceneMaterial { Id = 0, Name = TracksideWorldName98.Face,
                    BaseColor = label.Color, Unlit98 = true }, false, true);
                _shader.SetMatrix("uModel", label.Model);
                mesh.Draw.Draw();
                Count(mesh.Draw.IndexCount, 1);
            }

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

            void Append(IReadOnlyList<SurveyorSignalLamps98.Occurrence> occurrences)
            {
                foreach (var occurrence in occurrences)
                {
                    var batch = occurrence.Batch;
                    int slot = occurrence.Slot;
                    if (batch.HiddenSlots89?[slot] == true || batch.SurveyorReplacedSlots21?[slot] == true ||
                        batch.SurveyorOriginalHiddenSlots26?[slot] == true ||
                        register.GetValueOrDefault(occurrence.Resource)?.LocalSignal98?.WorldName98 is not { } style) continue;
                    var source = occurrence.Actor.Session ? _session : _route;
                    WorldSignalNameDraw98.Append(output, source.TracksideName98(occurrence.Actor.Id), style,
                        SurveyorTracksideDraw98.Resolve(batch, slot).Model);
                }
            }
        }
    }
}
#endif
