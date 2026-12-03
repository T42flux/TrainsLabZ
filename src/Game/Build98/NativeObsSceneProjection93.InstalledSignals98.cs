#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json.Nodes;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.ManagedS1;

namespace TrainzLab.Engine;

public sealed partial class NativeObsSceneProjection93
{
    private static NativeObsProjected93 ProjectInstalledSignal98(NativeObsActor93 actor,
        InstalledSignals98.Entry installed, JsonNode? assembly, SceneAssets assets, NativeAuthoredTrackRoute route,
        List<SceneryPlacementData> placements, bool hidden, JsonArray rows, JsonArray attachedRows,
        List<JsonObject> scriptRows, List<JsonObject> speedboardRows,
        Dictionary<int, SurveyorSceneryPart97f11> installedParts)
    {
        if (!SurveyorTrackside97.IsInstance(installed.Template,actor.Record.Capture()) ||
            actor.Coordinate is not { Edge: >= 0 } coordinate)
            throw new InvalidDataException("Saved signal lacks its installed native constructor: " + actor.Key);
        var normalized = NativeTrackTraversal.Advance(route,coordinate,0);
        if (!normalized.Completed) throw new InvalidDataException("Saved signal no longer has a track coordinate: " + actor.Key);
        var resolved = normalized.Coordinate;
        var center = route.Position(resolved);
        var tangent = route.Tangent(resolved);
        var direction = new Vector3(tangent.X,tangent.Z,-tangent.Y);
        var right = new Vector3(-direction.Z,0,direction.X);
        if (right.LengthSquared <= 1e-16f) throw new InvalidDataException("Saved signal has no planar track tangent: " + actor.Key);
        right.Normalize();
        float offset = installed.Template.InstalledOffset98!.Value;
        var position = center + right * offset;
        float yaw = MathHelper.RadiansToDegrees(MathF.Atan2(-direction.X,-direction.Z));
        Quaternion? gradedOrientation = installed.Template.FollowGradient98
            ? NativeTracksideHeading98.GradedOrientation(route.Tangent(resolved, true))
            : null;
        string kuid = SurveyorTrackside97.Wire(actor.Resource);
        var indices = new List<int>();
        IEnumerable<int> meshes = installed.Template.InstalledMeshes98 ??
            (assembly?[kuid]?["meshes"]?.AsArray() ?? throw new InvalidDataException("Installed Track Object mesh assembly missing: " + kuid))
                .Where(mesh => mesh is not null && !mesh["nightMesh"]!.GetValue<bool>() && mesh["parent"] is null)
                .Select(mesh => mesh!["meshId"]!.GetValue<int>()).ToArray();
        foreach (int id in meshes)
        {
            if ((uint)id >= (uint)assets.Meshes.Count) continue;
            if (installed.Template.InstalledNightMeshes98?.Contains(id) == true)
                installedParts.Add(placements.Count, new(true, Matrix4.Identity, null, 0, false));
            indices.Add(placements.Count);
            placements.Add(new SceneryPlacementData
            {
                MeshId = id, Position = position, YawDeg = yaw, Scale = 1f,
                Name = installed.Template.Name, SourceAttached = true,
                SurveyorOnly98 = installed.SurveyorOnly98,
                NativeSceneryOrientation98 = gradedOrientation
            });
        }
        if (indices.Count == 0) throw new InvalidDataException("Installed signal has no admitted day mesh: " + kuid);

        string bank = Bank(actor.Key);
        string tag = System.Text.Encoding.ASCII.GetString(BitConverter.GetBytes(actor.Tag));
        rows.Add(new JsonObject
        {
            ["bank"] = bank, ["recordOffset"] = actor.IdOffset + 4, ["recordId"] = actor.Key.Id,
            ["tag"] = tag, ["kuid"] = kuid, ["placementIndices"] = Array(indices)
        });
        var attachment = installed.Attachment.DeepClone().AsObject();
        attachment["bank"] = bank;
        attachment["recordOffset"] = actor.IdOffset + 4;
        attachment["tag"] = tag;
        attachment["trackside"] = offset;
        attachment["tracksideOffset"] = actor.TracksideOffset;
        attachment["sourceOffset"] = actor.CoordinateOffset;
        attachment["name"] = actor.Name;
        attachment["position"] = Position(actor.Position);
        attachment["resolvedPosition"] = Vector(position);
        attachment["center"] = Vector(center);
        attachment["rotation"] = BitConverter.UInt32BitsToSingle(actor.YawBits);
        attachment["yaw"] = yaw;
        if (gradedOrientation.HasValue) attachment["followGradient"] = true;
        attachment["handle"] = (uint)coordinate.Edge;
        attachment["distance"] = coordinate.Distance;
        attachment["forward"] = coordinate.Flipped;
        attachment["resolvedHandle"] = (uint)resolved.Edge;
        attachment["resolvedDistance"] = resolved.Distance;
        attachment["resolvedForward"] = resolved.Flipped;
        attachment["placementIndices"] = Array(indices);
        attachment["legacy"] = actor.HasPrimaryWindow;
        if (actor.HasPrimaryWindow)
        {
            attachment["legacyRangeWords"] = new JsonArray(JsonValue.Create(actor.InnerBits),JsonValue.Create(actor.OuterBits));
            attachment["legacyRangeFloats"] = new JsonArray(JsonValue.Create(BitConverter.UInt32BitsToSingle(actor.InnerBits)),
                JsonValue.Create(BitConverter.UInt32BitsToSingle(actor.OuterBits)));
        }
        attachedRows.Add(attachment);
        for (int i = 0; i < installed.Scripts.Length; i++)
        {
            var script = installed.Scripts[i].DeepClone().AsObject();
            string kind = script["kind"]!.GetValue<string>();
            script["id"] = $"{kind}:native:{bank}:{actor.Key.Id}" + (i == 0 ? "" : $"#{i+1}");
            script["world_pos"] = Vector(position);
            script["yaw"] = yaw;
            script["native_source_member"] = actor.Key.Member;
            script["native_source_id"] = actor.Key.Id;
            script["host"] = new JsonObject
            {
                ["source_handle"] = (uint)resolved.Edge, ["source_distance"] = resolved.Distance,
                ["facing"] = resolved.Flipped ? 1 : -1
            };
            scriptRows.Add(script);
        }
        if (installed.Speedboard98 is { } originalSpeedboard)
        {
            var speedboard = originalSpeedboard.DeepClone().AsObject();
            speedboard["id"] = $"speedboard:native:{bank}:{actor.Key.Id}";
            speedboard["bank"] = bank;
            speedboard["recordOffset"] = actor.IdOffset + 4;
            speedboard["position"] = Vector(position);
            speedboard["rotation"] = BitConverter.UInt32BitsToSingle(actor.YawBits);
            speedboard["host"] = (uint)resolved.Edge;
            speedboardRows.Add(speedboard);
        }
        return new(actor,position,yaw,resolved,indices.AsReadOnly(),hidden)
        {
            SignalTrigger98 = installed.SignalTrigger98
        };
    }
}
#endif
