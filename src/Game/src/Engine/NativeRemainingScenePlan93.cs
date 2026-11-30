namespace TrainzLab.Engine;

public sealed class NativeRemainingScenePlan93
{
    internal IReadOnlyDictionary<uint,sbyte>? ProfileJunctionBranches98 { get; set; }
    public NativeDomainBundle93 Source {get;}
    public NativeObsSceneProjection93 Scenery {get;}
    public NativeVehicleSceneProjection93 Vehicles {get;}
    public List<TrainzLab.Assets.SceneryPlacementData> Placements {get;}
    public NativeRemainingScenePlan93(NativeDomainBundle93 source,NativeObsSceneProjection93 scenery,NativeVehicleSceneProjection93 vehicles)
    {
        if(vehicles.SourceFingerprint!=source.Fingerprint||scenery.SourceFingerprint!=source.Fingerprint||vehicles.SourceSha256!=source.Vehicles.SourceSha256||scenery.Actors.Keys.Except(source.Obs.Actors.Keys).Any())throw new InvalidDataException("Remaining native projections do not share the exact current contribution.");
        Source=source;Scenery=scenery;Vehicles=vehicles;Placements=scenery.Placements.ToList();
    }
    public bool TrackVisible(uint actualHandle)=>Source.TrackLayers.TryGetValue(actualHandle,out byte slot)?!Source.Layers.Hidden(slot):throw new InvalidDataException("Native mesh has no current native link/layer owner.");
}
