using TrainzLab.Engine;

namespace TrainzLab.Assets;

public sealed partial class SceneAssets
{
    public UserTrackSourceInput93? UserTrackInput93 {get;private set;}
    private TrackData? userTrackProjection93;
    private List<LinkHandle>? userTrackLinks93;
    public SceneAssets WithUserTrackInput93(UserTrackSourceInput93 actual)
    {
        if(UserTrackInput93 is not null||UserTerrainHeight93 is not null)throw new InvalidOperationException("Unproved user geometry domains cannot be stacked or dropped.");
        var graph=actual.ProjectTrack(this);var links=actual.ProjectLinks(this);
        var view=(SceneAssets)MemberwiseClone();view.UserTrackInput93=actual;view.userTrackProjection93=graph;view.userTrackLinks93=links;return view;
    }
}
