#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json.Nodes;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.ManagedS1;

namespace TrainzLab.Engine;

public sealed partial class NativeObsSceneProjection93
{
    private static HashSet<NativeDomainKey93> ResolveManualPointOwners98(NativeObsPopulation93 population,
        NativeAuthoredRouteBinding binding)
    {
        var occupied = new HashSet<uint>();
        var manual = new HashSet<NativeDomainKey93>();
        foreach (var actor in NativeJunctionBank93.OwnershipOrder98(population))
        {
            if (actor.Coordinate is not { Edge: >= 0 } coordinate ||
                !binding.Route.TryLength(coordinate.Edge,out float length) ||
                !NativeJunctionDisplay.TryResolveKnot(binding.Source,(uint)coordinate.Edge,coordinate.Distance,
                    coordinate.Flipped,length,out uint knot) ||
                binding.Source.Knots[knot].Handles.Count(handle => handle != uint.MaxValue) < 3 ||
                !occupied.Add(knot)) continue;
            if (!actor.HasPrimaryWindow && !population.TryOriginalLayerMergeActor98(actor,out _))
                manual.Add(actor.Key);
        }
        return manual;
    }

    private static NativeObsProjected93 ProjectManualJunction98(NativeObsActor93 actor,
        NativeAuthoredTrackRoute route, bool hidden, bool controlsPoint, SceneAssets? assets,
        List<SceneryPlacementData> placements, JsonArray records, JsonArray attachments)
    {
        var wire = SurveyorJunctionWire25.Read(actor.Record.Capture());
        if (!SurveyorManualJunctionWire98.IsManual(wire, actor.Key.Member == "session/profile.obs") ||
            assets is null || !SurveyorManualJunctionTracksideCatalogue98.TryGet98(assets,actor.Resource,out var resource) ||
            actor.Coordinate is not { } coordinate ||
            !route.TryLength(coordinate.Edge,out float length) || coordinate.Distance > length)
            throw new InvalidDataException("Manual MOJunction has no authored resource or valid current rail coordinate.");

        var position = World(actor.Position);
        float yaw = Degrees(NativeTracksideHeading98.FromTangent(route.Tangent(coordinate)));
        string bank = Bank(actor.Key);
        string kuid = NativeDomainBytes93.Kuid(actor.Resource);
        int[] meshes = resource.LocalModeParts98?[controlsPoint ? 0 : 1] ??
            [controlsPoint ? resource.PreviewMeshId : resource.PassiveMeshId];
        int[] indices = Enumerable.Range(placements.Count, meshes.Length).ToArray();
        foreach (int mesh in meshes)
            placements.Add(new() { MeshId = mesh, Position = position, YawDeg = yaw,
                Scale = 1, Name = $"native-junction:{bank}:{actor.Key.Id}", SourceAttached = true });
        var row = new JsonObject { ["bank"] = bank, ["recordOffset"] = actor.IdOffset + 4,
            ["recordId"] = actor.Key.Id, ["tag"] = "bOnj", ["kuid"] = kuid, ["placementIndices"] = Array(indices),
            ["manualModeMeshes98"] = new JsonArray(controlsPoint && resource.LocalModeParts98 is null && resource.ModeMeshIds.Count > 1
                ? resource.ModeMeshIds.Select(mesh => (JsonNode?)JsonValue.Create(mesh)).ToArray() : []) };
        if (controlsPoint && resource.LocalModeParts98 is { } modes)
            row.Add("manualModePartMeshes98", new JsonArray(modes.Select(mode => (JsonNode?)Array(mode)).ToArray()));
        records.Add(row);
        attachments.Add(new JsonObject { ["bank"] = bank, ["recordOffset"] = actor.IdOffset + 4,
            ["tag"] = "bOnj", ["kuid"] = kuid, ["position"] = Position(actor.Position),
            ["resolvedPosition"] = Vector(position), ["resolvedHandle"] = coordinate.Edge,
            ["resolvedDistance"] = coordinate.Distance, ["resolvedForward"] = coordinate.Flipped,
            ["yaw"] = yaw, ["placementIndices"] = Array(indices) });
        return new(actor,position,yaw,coordinate,indices,hidden);
    }
}
#endif
