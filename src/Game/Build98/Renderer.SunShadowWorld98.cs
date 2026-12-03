using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Renderer
{
    // One bounded stream for all caster batches. Source geometry remains in
    // the ordinary mesh owner's VBO/EBO, including current animation poses.
    private readonly Matrix4[] _sunWorldInstances98 = new Matrix4[256];
    private bool[] _sunWorldCells98 = [];
    private int _sunWorldVao98, _sunWorldMatrixBuffer98;

    private void DrawSunShadowWorld98(Scene scene, Frustum lightFrustum)
    {
        var cells = _cells927 is { } cached && ReferenceEquals(cached.Scene,scene) ? cached : null;
        if (cells is not null)
        {
            if (_sunWorldCells98.Length < cells.Min.Count) _sunWorldCells98 = new bool[cells.Min.Count];
            for (int i = 0; i < cells.Min.Count; i++)
                _sunWorldCells98[i] = lightFrustum.IntersectsAabb(cells.Min[i],cells.Max[i]);
        }
        try { DrawSunShadowWorldCore98(scene,lightFrustum,cells); }
        finally { ReleaseSunShadowGeometry98(); }
    }

    private void ReleaseSunShadowGeometry98()
    {
        if (_sunWorldVao98 == 0) return;
        // Release the shared geometry references between passes.
        GL.BindVertexArray(_sunWorldVao98);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer,0);
        GL.BindBuffer(BufferTarget.ArrayBuffer,_sunWorldMatrixBuffer98);
        GL.VertexAttribPointer(0,3,VertexAttribPointerType.Float,false,16*sizeof(float),0);
        GL.VertexAttribPointer(3,2,VertexAttribPointerType.Float,false,16*sizeof(float),0);
    }

    private void DrawSunShadowWorldCore98(Scene scene, Frustum lightFrustum, CellWorld927? cells)
    {
        if (!StructuresOnly)
            DrawSunShadowTerrain98(scene,lightFrustum);
        DrawSunShadowScenery98(scene,scene.SplineBatches,lightFrustum,cells);
        DrawSunShadowLegacy98(scene.BridgeStoneMesh,scene.BridgeStoneMaterial);
        DrawSunShadowLegacy98(scene.BridgeSteelMesh,scene.BridgeSteelMaterial);

        IReadOnlyList<(Mesh Mesh, SceneMaterial Material)> structures = scene.SplineStructureMeshes;
#if TRAINZLAB_SURVEYOR_90S1
        structures = SurveyorPlacementWorld98 ?? structures;
#endif
        foreach (var (mesh, material) in structures)
        {
            if (!SunShadowMaterialEligible98(material)) continue;
            bool ready = mesh.Resident927 && SunShadowMaterialReady98(material);
            if (!ready && !CanOfferSunShadowAdmission98) continue;
            if (mesh.DeferredWorld922)
            {
                if (!lightFrustum.IntersectsAabb(mesh.WorldMin922,mesh.WorldMax922)) continue;
            }
            else if (scene.TryStructureBounds94(mesh,out var lo,out var hi) &&
                     !lightFrustum.IntersectsAabb(lo,hi)) continue;
            if (!ready)
            {
                if (mesh.DeferredWorld922)
                    OfferSunShadowStructure98(mesh,material);
                continue;
            }
            DrawSunShadowMesh98(mesh,_identity,material);
        }

        DrawSunShadowLegacy98(scene.PortalMesh,scene.PortalMaterial);
        if (StructuresOnly) return;
        DrawSunShadowScenery98(scene,scene.SceneryBatches,lightFrustum,cells);
        if (Environment.NightFactor > NightMeshThreshold)
            DrawSunShadowScenery98(scene,scene.NightSceneryBatches,lightFrustum,cells);
    }

    private static bool SunShadowMaterialEligible98(SceneMaterial material)
        => !material.SuppressSunShadow98 && (!material.Blend || material.SunShadowAlphaCaster98) && !material.AdditiveGlow;

    private static Texture? SunShadowAlphaTexture98(SceneMaterial? material)
        => material is { TextureAlphaIsOpacity: true } &&
            (material.AlphaCut || material.SunShadowAlphaCaster98) ? material.Texture : null;

    private static bool SunShadowMaterialReady98(SceneMaterial material)
        => SunShadowMaterialEligible98(material) &&
            SunShadowAlphaTexture98(material) is not { UploadPending97f11: true };

    private void DrawSunShadowLegacy98(Mesh? mesh, SceneMaterial? material)
    {
        if (mesh is { Resident927: true } && material is not null && SunShadowMaterialReady98(material))
            DrawSunShadowMesh98(mesh,_identity,material);
    }

    private void DrawSunShadowTerrain98(Scene scene, Frustum lightFrustum)
    {
        if (!SelectSunShadowMaterial98(null,instanced:false)) return;
        _sunDepth98!.SetMatrix("uShadowModel98",_identity);
        if (scene.Boards97f1 is { } boards)
        {
            foreach (var board in boards.Boards)
            {
                if (!lightFrustum.IntersectsAabb(board.Min,board.Max)) continue;
                var mesh = board.Gpu;
                int start = -1, end = -1;
                foreach (var block in board.Blocks)
                {
                    if (!lightFrustum.IntersectsAabb(block.Min,block.Max)) continue;
                    if (mesh is not { Resident927: true })
                    {
                        OfferSunShadowTerrain98(boards,board);
                        break;
                    }
                    if (start < 0 && board.Pending.HasValue)
                    {
                        // This is the already-resident edited row upload the
                        // color pass would perform. The next draw sees Pending cleared.
                        boards.Upload(board);
                        SunShadowTerrainRowUploads98++;
                    }
                    SubmitSunTerrainRange98(mesh,block.First,block.Count,ref start,ref end);
                }
                if (mesh is { Resident927: true }) FlushSunTerrainRange98(mesh,start,end);
            }
            return;
        }
        if (scene.TerrainMesh is not { Resident927: true } legacy) return;
        var chunks = scene.TerrainChunks136;
        if (chunks is null || chunks.Count == 0)
        {
            legacy.Draw();
            CountSunShadowCaster98(1);
            return;
        }
        int first = -1, last = -1;
        foreach (var chunk in chunks)
            if (lightFrustum.IntersectsAabb(chunk.Min,chunk.Max))
                SubmitSunTerrainRange98(legacy,chunk.FirstIndex,chunk.IndexCount,ref first,ref last);
        FlushSunTerrainRange98(legacy,first,last);
    }

    private void SubmitSunTerrainRange98(Mesh mesh, int first, int count, ref int start, ref int end)
    {
        if (first != end)
        {
            FlushSunTerrainRange98(mesh,start,end);
            start = first;
        }
        end = first + count;
    }

    private void FlushSunTerrainRange98(Mesh mesh, int start, int end)
    {
        if (start < 0 || end <= start) return;
        mesh.DrawRange136(start,end-start);
        CountSunShadowCaster98(1);
    }

    private void DrawSunShadowScenery98(Scene scene, IReadOnlyList<SceneryBatch> batches, Frustum lightFrustum, CellWorld927? cells)
    {
        var surveyor = scene.SurveyorScenery;
        foreach (var batch in batches)
        {
            if (!SunShadowMaterialEligible98(batch.Material) || Scene.IsEditorMarker94(batch)) continue;
            bool casterReady = batch.Mesh.SunShadowResident98 && SunShadowMaterialReady98(batch.Material);
            if (!casterReady && !CanOfferSunShadowAdmission98) continue;
            bool offered = false;
            int count = 0;
            bool selected = false;
            bool canUseCells = cells is not null && surveyor is null && IsStaticBatch927(batch);
#if TRAINZLAB_SURVEYOR_90S1
            canUseCells &= !batch.SurveyorTracksideTransformed98 && batch.SurveyorReplacedSlots21 is null &&
                batch.SurveyorOriginalHiddenSlots26 is null;
#endif
            if (canUseCells)
            {
                var index = _batchCells927[batch];
                for (int span = 0; span < index.EntryCell.Length; span++)
                {
                    if (!_sunWorldCells98[index.EntryCell[span]]) continue;
                    int end = index.EntryStart[span] + index.EntryCount[span];
                    for (int offset = index.EntryStart[span]; offset < end; offset++)
                        Visit(index.Order[offset]);
                }
            }
            else
                for (int slot = 0; slot < batch.Count; slot++) Visit(slot);
            if (count != 0) SubmitSunShadowInstances98(batch.Mesh,count);

            void Visit(int slot)
            {
                if (offered) return;
                if (batch.HiddenSlots89 is { } hidden && hidden[slot]) return;
#if TRAINZLAB_SURVEYOR_90S1
                if (batch.ClassicDetailSlots98?[slot] is { IsVisible: false }) return;
                if (batch.SurveyorReplacedSlots21 is { } replaced && replaced[slot]) return;
                if (batch.SurveyorOriginalHiddenSlots26 is { } original && original[slot]) return;
#endif
                if (surveyor is not null && !surveyor.IsVisible(batch,slot)) return;
                var (model,min,max) = (batch.Models[slot],batch.WorldMin[slot],batch.WorldMax[slot]);
#if TRAINZLAB_SURVEYOR_90S1
                if (batch.SurveyorTracksideTransformed98)
                    (model,min,max) = Surveyor.EditorIntegration.SurveyorTracksideDraw98.Resolve(batch,slot);
#endif
                if (!lightFrustum.IntersectsAabb(min,max)) return;
                if (!casterReady)
                {
                    OfferSunShadowScenery98(batch,NearestDistance927(min,max));
                    offered = true;
                    return;
                }
                if (!selected)
                {
                    if (!SelectSunShadowMaterial98(batch.Material,instanced:true)) return;
                    EnsureSunShadowWorldInstances98();
                    _sunDepth98!.SetMatrix("uShadowModel98",_identity);
                    batch.Mesh.BindSunShadowGeometry98(_sunWorldVao98);
                    GL.BindBuffer(BufferTarget.ArrayBuffer,_sunWorldMatrixBuffer98);
                    selected = true;
                }
                _sunWorldInstances98[count++] = model;
                if (count == _sunWorldInstances98.Length)
                {
                    SubmitSunShadowInstances98(batch.Mesh,count);
                    count = 0;
                }
            }
        }
    }

    private void SubmitSunShadowInstances98(InstancedMesh mesh, int count)
    {
        GL.BufferSubData(BufferTarget.ArrayBuffer,IntPtr.Zero,count*16*sizeof(float),_sunWorldInstances98);
        GL.DrawElementsInstanced(PrimitiveType.Triangles,mesh.IndexCount,DrawElementsType.UnsignedInt,IntPtr.Zero,count);
        CountSunShadowCaster98(count);
    }

    private void EnsureSunShadowWorldInstances98()
    {
        if (_sunWorldVao98 != 0) return;
        _sunWorldVao98 = GL.GenVertexArray();
        _sunWorldMatrixBuffer98 = GL.GenBuffer();
        GL.BindVertexArray(_sunWorldVao98);
        GL.EnableVertexAttribArray(0);
        GL.EnableVertexAttribArray(3);
        GL.BindBuffer(BufferTarget.ArrayBuffer,_sunWorldMatrixBuffer98);
        GL.BufferData(BufferTarget.ArrayBuffer,_sunWorldInstances98.Length*16*sizeof(float),IntPtr.Zero,BufferUsageHint.DynamicDraw);
        for (int column = 0; column < 4; column++)
        {
            int location = 4+column;
            GL.EnableVertexAttribArray(location);
            GL.VertexAttribPointer(location,4,VertexAttribPointerType.Float,false,16*sizeof(float),column*4*sizeof(float));
            GL.VertexAttribDivisor(location,1);
        }
    }

    private void DisposeSunShadowWorld98()
    {
        if (_sunWorldVao98 != 0) GL.DeleteVertexArray(_sunWorldVao98);
        if (_sunWorldMatrixBuffer98 != 0) GL.DeleteBuffer(_sunWorldMatrixBuffer98);
        _sunWorldVao98 = _sunWorldMatrixBuffer98 = 0;
    }
}
