#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using TrainzLab.Engine.Surveyor.Backend20;

namespace TrainzLab.Engine.Surveyor.Backend21;

public sealed partial class SurveyorSourcePublication21
{
    internal int PackedMovePublications98 { get; private set; }
    internal int PackedMoveReplacedMeshes98 { get; private set; }

    internal bool TryPublishPackedMove98(SurveyorSourcePacket20 packet,IReadOnlySet<byte> visibleLayers)
    {
        if (_scene.Assets.MapId != NativeRouteContent111.Rosworth ||
            _publishedPacket is not { } prior || packet.SameLinkRowsBeforeMove98 != prior.TrkSha256 ||
            prior.GndSha256 != packet.GndSha256 || prior.Meshes.Count != packet.Meshes.Count ||
            _publishedLayers is null || _publishedVisibility is not { } visible || !visible.SetEquals(visibleLayers) ||
            _packedSlots98 is not { } packedSlots || packedSlots.Length != prior.Meshes.Count ||
            _packedHandleSlots98 is not { } handleSlots ||
            !prior.ExternallyRendered.SetEquals(packet.ExternallyRendered) ||
            prior.CarriedRenderOwners.Count != packet.CarriedRenderOwners.Count ||
            !prior.CarriedRenderOwners.All(pair => packet.CarriedRenderOwners.TryGetValue(pair.Key,out var owners) &&
                pair.Value.AsSpan().SequenceEqual(owners)))
            return false;

        Context();
        if (!_scene.SplineStructureMeshes.SequenceEqual(_active) || _scene.SplineBatches.Count != 0)
            throw new InvalidOperationException("Another owner changed the actual current spline namespace.");

        var changed = new List<(SurveyorSourceMesh20 Old, SurveyorSourceMesh20 Next, Mesh Prior, int Slot)>();
        var nextMeshes = new HashSet<SurveyorSourceMesh20>(ReferenceEqualityComparer.Instance);
        for (int i = 0; i < prior.Meshes.Count; i++)
        {
            var old = prior.Meshes[i];
            var next = packet.Meshes[i];
            if (ReferenceEquals(old,next)) continue;
            // The ordinary publisher emits visible packed records in source
            // order, followed by the merged cells. Unchanged cells retain
            // their exact slots and GPU owners.
            if (old.Packed97f11 is null || next.Packed97f11 is null)
            {
                if (old.Packed97f11 is not null || next.Packed97f11 is not null ||
                    old.Handle != next.Handle || old.Material != next.Material ||
                    !MemoryMarshal.AsBytes(old.Vertices.AsSpan()).SequenceEqual(MemoryMarshal.AsBytes(next.Vertices.AsSpan())) ||
                    !old.Indices.AsSpan().SequenceEqual(next.Indices)) return false;
                continue;
            }
            if (old.Handle is null || old.Handle != next.Handle || old.Material != next.Material) return false;
            int slot = packedSlots[i] - 1;
            if (slot < 0) continue;
            if ((uint)slot >= (uint)_active.Count || !_packedSources98.TryGetValue(old,out var mesh) ||
                !ReferenceEquals(_active[slot].Mesh,mesh) ||
                _packedSources98.ContainsKey(next) || !nextMeshes.Add(next)) return false;
            changed.Add((old,next,mesh,slot));
        }

        var resident = new HashSet<uint>();
        foreach (uint handle in changed.Select(row => row.Next.Handle!.Value).Distinct())
        {
            if (!handleSlots.TryGetValue(handle,out var span)) return false;
            for (int slot = span.Start; slot < span.Start + span.Count; slot++)
                if (_active[slot].Mesh.Resident927)
                {
                    resident.Add(handle);
                    break;
                }
        }
        using var staged = new SurveyorOwnedResources21();
        var meshes = new Mesh[changed.Count];
        for (int i = 0; i < changed.Count; i++)
        {
            var item = changed[i];
            var packed = item.Next.Packed97f11!;
            meshes[i] = staged.Own(resident.Contains(item.Next.Handle!.Value)
                ? packed.ShareResidentWorldReplacement98()
                : packed.ShareDeferredWorld97f11());
        }

        int replacements = 0;
        for (int i = 0; i < changed.Count; i++)
        {
            var item = changed[i];
            var gpu = meshes[i];
            var entry = (gpu,_active[item.Slot].Material);
            _packedSources98.Remove(item.Old);
            _packedSources98.Add(item.Next,gpu);
            _active[item.Slot] = entry;
            _scene.SplineStructureMeshes[item.Slot] = entry;
            if (gpu.Resident927) replacements++;
        }
        _publishedPacket = packet;
        TrkSha256 = packet.TrkSha256;
        GndSha256 = packet.GndSha256;
        TerrainSha256 = packet.TerrainSha256;
        MeshPublications97f11++;
        ResidentSplineReplacements98 += replacements;
        PackedMovePublications98++;
        PackedMoveReplacedMeshes98 += changed.Count;
        staged.TransferAll();
        using var retired = new SurveyorOwnedResources21();
        foreach (var item in changed) retired.Own(item.Prior);
        return true;
    }
}
#endif
