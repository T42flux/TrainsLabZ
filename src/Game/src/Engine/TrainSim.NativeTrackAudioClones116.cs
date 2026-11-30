namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    /// <summary>The live split manager's original DriverSpatial track requests.
    /// The historical source Train has a separate roster and request owner.</summary>
    public IReadOnlyList<NativeTrackAudioRequest> TrackAudioRequests(NativeManagerClone manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        return _cloneTrackAudioRequests.TryGetValue(manager,out var requests)
            ?requests
            :throw new InvalidDataException(
                "No composed track-audio requests for split manager '"+manager.Name+"'.");
    }
}
