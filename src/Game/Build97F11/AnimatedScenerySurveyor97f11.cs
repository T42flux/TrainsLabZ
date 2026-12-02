using System.Runtime.InteropServices;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine
{
#if TRAINZLAB_SURVEYOR_90S1
    internal sealed record SurveyorSceneryPart97f11(bool Night, Matrix4 Base, Matrix4[]? Frames, float Fps, bool Loop)
    {
        internal ClassicSceneryBone98? Kin98 { get; init; }

        internal Matrix4 Draw(Matrix4 placement, double elapsed)
        {
            if (Kin98 is { } kin) return kin.Pose(elapsed) * placement;
            if (Frames is not { Length: > 0 } frames) return placement;
            int frame = Loop ? (int)(elapsed * Fps % frames.Length) : 0;
            return frames[frame] * placement;
        }

        internal bool SameAnimation(SurveyorSceneryPart97f11 other)
        {
            if (!Equals(Kin98, other.Kin98) || Night != other.Night || Loop != other.Loop ||
                BitConverter.SingleToInt32Bits(Fps) != BitConverter.SingleToInt32Bits(other.Fps)) return false;
            return Frames is null ? other.Frames is null : other.Frames is not null &&
                MemoryMarshal.AsBytes(Frames.AsSpan()).SequenceEqual(MemoryMarshal.AsBytes(other.Frames.AsSpan()));
        }
    }

    public sealed partial class Scene
    {
        private readonly Dictionary<int, SurveyorSceneryPart97f11> _surveyedSceneryParts97f11 = new();
        internal double SceneryAnimationElapsed97f11 { get; private set; }
        internal sealed record EditorAnimation97f11(SceneryBatch Batch, int Slot, MeshData Mesh,
            Matrix4 Placement, SurveyorSceneryPart97f11 Part, double StartTime = 0);
        internal IReadOnlyList<EditorAnimation97f11> SurveyorAnimations97f11 { get; set; } = [];

        internal SurveyorSceneryPart97f11? SurveyorSceneryPartAt97f11(int placement)
            => _surveyedSceneryParts97f11.GetValueOrDefault(placement);

        internal void AdvanceSurveyorAnimationClock97f11(float seconds)
            => UpdateSurveyorAnimations97f11(SceneryAnimationElapsed97f11 + seconds);

        private void UpdateSurveyorAnimations97f11(double elapsed)
        {
            SceneryAnimationElapsed97f11 = elapsed;
            foreach (var entry in SurveyorAnimations97f11)
            {
                Matrix4 model = entry.Part.Draw(entry.Placement, elapsed - entry.StartTime);
                entry.Batch.Models[entry.Slot] = model;
                (entry.Batch.WorldMin[entry.Slot], entry.Batch.WorldMax[entry.Slot]) =
                    TransformAabb(entry.Mesh.AabbMin, entry.Mesh.AabbMax, model);
            }
        }
    }
#endif
}

namespace TrainzLab.Engine.Surveyor.ManagedS1
{
#if TRAINZLAB_SURVEYOR_90S1
    public sealed partial class SurveyorS1Resource
    {
        internal IReadOnlyList<SurveyorSceneryPart97f11>? AnimatedParts97f11 { get; private set; }

        internal bool PreviewBindPose98 { get; private set; }

        internal void BindAnimatedParts97f11(SurveyorSceneryPart97f11[] parts, bool previewBindPose98 = false)
        {
            if (parts.Length != Pieces.Count) throw new InvalidDataException("Scenery part coverage changed.");
            AnimatedParts97f11 = parts;
            PreviewBindPose98 = previewBindPose98;
        }
    }

    internal static partial class SurveyorWideCatalog97
    {
        private static SurveyorS1Resource? AnimatedPrototype97f11(SurveyorNativeKuid key, JsonElement? asset,
            SurveyorSceneActorBinding[] actors, SurveyorWideInputs97 inputs, IReadOnlyList<MeshData> meshes,
            Func<string, string, string, byte[]> read, HashSet<uint> claimed)
        {
            if (inputs.AnimationPart97f11 is not { } getPart || asset is not { } source ||
                source.GetProperty("meshTable").ValueKind != JsonValueKind.Null ||
                source.GetProperty("attachmentEntries").GetArrayLength() != 0 ||
                source.GetProperty("onDemand").GetArrayLength() != 0) return null;

            foreach (var actor in actors)
            {
                if (actor.Actor.Rotation1Bits != 0 ||
                    actor.Actor.Rotation2Bits != 0 && !actor.Actor.HasCargoShipHeightOffset97f11) continue;
                var parts = actor.PlacementIndices.Select(getPart).ToArray();
                if (parts.Any(p => p is null) || !parts.Any(p => p is { Loop: true, Frames.Length: > 1 })) continue;
                var exactParts = parts.Select(p => p!).ToArray();
                Matrix4 inverse = Matrix4.Invert(ActorModel(actor.Actor));
                var pieces = actor.PlacementIndices.Select((index, i) =>
                {
                    int mesh = inputs.Placements[index].MeshId;
                    return (mesh, meshes[mesh], exactParts[i].Base * inverse);
                }).ToArray();
                var resource = SurveyorS1Resource.FromScenePrototype97(key, Label(key, asset, read),
                    YawStep(asset, read), pieces, exactParts);
                resource.BindAnimatedParts97f11(exactParts);
                foreach (var candidate in actors)
                {
                    if (candidate.Actor.Rotation1Bits != 0 ||
                        candidate.Actor.Rotation2Bits != 0 && !candidate.Actor.HasCargoShipHeightOffset97f11 ||
                        candidate.PlacementIndices.Length != pieces.Length) continue;
                    Matrix4 model = ActorModel(candidate.Actor);
                    bool same = true;
                    for (int i = 0; same && i < pieces.Length; i++)
                    {
                        int index = candidate.PlacementIndices[i];
                        same = getPart(index) is { } part && inputs.Placements[index].MeshId == pieces[i].mesh &&
                            exactParts[i].SameAnimation(part) && Near(pieces[i].Item3 * model, part.Base);
                    }
                    if (same) claimed.Add(candidate.Key.Id);
                }
                return resource;
            }
            return null;
        }
    }
#endif
}
