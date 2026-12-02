using TrainzLab.Engine;

namespace TrainzLab.Assets;

public sealed partial class SceneAssets
{
    internal HighlandSavedScenery98? AppliedHighlandScenery98 { get; private set; }

    internal SceneAssets WithHighlandSavedScenery98(HighlandSavedScenery98 proof, string originalBundle)
    {
        if (NativeRemainingPlan93 is not null || NativeCompletion93 is not null || AppliedHighlandScenery98 is not null)
            throw new InvalidDataException("Highland saved scenery requires one unmodified source placement list.");

        var placements = new List<SceneryPlacementData>(Placements);
        foreach (var (index, position) in proof.Bind(this, originalBundle))
        {
            var placement = placements[index];
            placements[index] = new()
            {
                Position = position,
                MeshId = placement.MeshId,
                YawDeg = placement.YawDeg,
                Scale = placement.Scale,
                Name = placement.Name,
                SourceAttached = placement.SourceAttached,
                NativeSceneryOrientation98 = placement.NativeSceneryOrientation98,
                IndustryRecordOffset98 = placement.IndustryRecordOffset98,
                IndustryBone98 = placement.IndustryBone98,
                IndustryIdlePose98 = placement.IndustryIdlePose98
            };
        }

        var result = (SceneAssets)MemberwiseClone();
        result.originalPlacements93 = placements;
        result.AppliedHighlandScenery98 = proof;
        return result;
    }
}
