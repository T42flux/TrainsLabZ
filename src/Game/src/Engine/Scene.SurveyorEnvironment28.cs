#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    /// <summary>Read only the exact registered original occurrence's CURRENT
    /// animation delta. Never match a mesh name/position or hide a shared batch.</summary>
    internal Matrix4 SurveyorAnimationDelta28(int originalPlacement,int expectedMeshId)
    {
        if(!_surveyorOccurrencesSealed21||!_surveyorOccurrences21.TryGetValue(originalPlacement,out var occurrence)||
            Assets.Placements[originalPlacement].MeshId!=expectedMeshId||!ReferenceEquals(occurrence.Mesh,Assets.Meshes[expectedMeshId]))
            throw new InvalidDataException("Editor environment attachment escaped its original occurrence.");
        if(!occurrence.Animated)return Matrix4.Identity;
        var matches=_sceneryAnimations.Where(a=>ReferenceEquals(a.Batch,occurrence.Batch)&&a.Slot==occurrence.Slot).ToArray();
        if(matches.Length!=1)throw new InvalidDataException("Original animated attachment lacks its exact live source frame.");
        return occurrence.Batch.Models[occurrence.Slot]*Matrix4.Invert(matches[0].Placement);
    }
}
#endif
