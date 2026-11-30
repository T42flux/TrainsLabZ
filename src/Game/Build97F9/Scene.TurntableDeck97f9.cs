namespace TrainzLab.Engine;

/// <summary>build97-fix9: the old (pre-native) turntable pose writer in Scene.UpdateTurntables still ran for every train
/// with a car on a deck edge. Cars of native-driven trains (every train today) are posed by the native readback, which
/// already turns them with the deck; the old writer moved them a second time from the legacy pose and indexed the scene
/// consists with a stale consist index after QuickDrive consists were removed or re-placed, throwing
/// IndexOutOfRangeException (the game closed) as soon as a train stood on a turntable. It now only poses the legacy cars it
/// owns, and only with valid indices.</summary>
public sealed partial class Scene
{
    private bool LegacyDeckPoseOwned97f9(Train train, int vehicle)
    {
        if (train.Vehicles[vehicle].SourceGeometry is not null)
            return false; // the native readback owns this car's pose (it follows the deck)
        int consist = train.ConsistIndex;
        return consist >= 0 && consist < Consists.Count &&
            vehicle < Consists[consist].VehiclePartStarts.Length &&
            vehicle < Consists[consist].VehiclePartCounts.Length;
    }
}
