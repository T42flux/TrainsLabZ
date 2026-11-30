using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    private readonly Dictionary<(Mesh, SceneMaterial), List<Matrix4>> _sunVehicleBatches98 = new();
    private readonly Stack<List<Matrix4>> _sunVehicleLists98 = new();

    private void DrawSunShadowVehicles98(Scene scene, Frustum lightFrustum)
    {
        for (int ci = 0; ci < scene.Consists.Count; ci++)
        {
            var consist = scene.Consists[ci];
            if (consist.Hidden) continue;
            for (int partIndex = 0; partIndex < consist.Parts.Count; partIndex++)
            {
                var original = consist.Parts[partIndex];
                int vehicle = consist.VehicleIndexForPart(partIndex);
                if (original.Hidden) continue;
#if TRAINZLAB_SURVEYOR_90S1
                if (!scene.IsSurveyorVehicleVisible90(ci, vehicle)) continue;
#endif
                if (!original.LodHidden) Visit(original, original, ci, vehicle, partIndex, consist);
                if (original.LodAlternates is { } alternates)
                    foreach (var alternate in alternates)
                        Visit(alternate, original, ci, vehicle, partIndex, consist);
            }
        }

        int before = _sunShadowCasterCount98;
        try
        {
            foreach (var ((mesh, material), models) in _sunVehicleBatches98)
            {
                if (models.Count == 1)
                {
                    DrawSunShadowMesh98(mesh, models[0], material);
                    continue;
                }
                if (!SelectSunShadowMaterial98(material, instanced: true)) continue;
                EnsureSunShadowWorldInstances98();
                mesh.BindSunShadowVehicleGeometry98(_sunWorldVao98);
                GL.BindBuffer(BufferTarget.ArrayBuffer, _sunWorldMatrixBuffer98);
                for (int first = 0; first < models.Count; first += _sunWorldInstances98.Length)
                {
                    int count = Math.Min(_sunWorldInstances98.Length, models.Count - first);
                    models.CopyTo(first, _sunWorldInstances98, 0, count);
                    GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, count * 16 * sizeof(float), _sunWorldInstances98);
                    GL.DrawElementsInstanced(PrimitiveType.Triangles, mesh.IndexCount, DrawElementsType.UnsignedInt, IntPtr.Zero, count);
                    CountSunShadowCaster98(count);
                }
            }
            _sunShadowVehicleCount98 = _sunShadowCasterCount98 - before;
        }
        finally
        {
            foreach (var models in _sunVehicleBatches98.Values)
            {
                models.Clear();
                _sunVehicleLists98.Push(models);
            }
            _sunVehicleBatches98.Clear();
            ReleaseSunShadowGeometry98();
        }

        void Visit(ConsistDraw draw, ConsistDraw original, int ci, int vehicle, int partIndex, ConsistInstance consist)
        {
            if (!draw.Mesh.SunShadowMeshResident98 || !SunShadowMaterialReady98(draw.Material) ||
                !lightFrustum.IntersectsAabb(draw.WorldMin, draw.WorldMax)) return;

            // Use the same live mesh-table poses and opacity as the color pass.
            if (scene.VehicleAnimationDrawInstances(original) is { } source)
            {
                for (int i = 0; i < source.Count; i++)
                    if (source[i] is { Opacity: >= 1f } instance) Queue(draw, instance.Model);
                return;
            }
            if (draw.SourceInstanceModels is { } models)
            {
                for (int i = 0; i < models.Count; i++) Queue(draw, models[i]);
                return;
            }
            if (draw.IsBogey && ReferenceEquals(draw, original) && CustomBogieWheels98.Contains(draw.StockMeshId98) &&
                vehicle >= 0 && scene.VehicleAnimationState(ci, vehicle) is { CustomWheelTravel98: not 0 } state)
            {
                var part = state.Definition.Parts[partIndex - consist.VehiclePartStarts[vehicle]];
                if (part.Parent is null && state.Bogies[part.BogieOrdinal].Animation is null && scene.CustomBogieDraws(draw) is { } wheels)
                {
                    double travel = draw.LocalModel.M33 < 0 ? -state.CustomWheelTravel98 : state.CustomWheelTravel98;
                    foreach (var wheel in wheels)
                        if (wheel.Draw.Mesh.SunShadowMeshResident98 && SunShadowMaterialReady98(wheel.Draw.Material))
                            Queue(wheel.Draw, wheel.Piece.Pose(travel) * draw.Model);
                    return;
                }
            }
            Queue(draw, draw.Model);
        }

        void Queue(ConsistDraw draw, Matrix4 model)
        {
            var key = (draw.Mesh, draw.Material);
            if (!_sunVehicleBatches98.TryGetValue(key, out var models))
            {
                if (!_sunVehicleLists98.TryPop(out models)) models = new();
                _sunVehicleBatches98.Add(key, models);
            }
            models.Add(model);
        }
    }
}
