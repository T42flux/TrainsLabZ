using TrainzLab.Engine;

namespace TrainzLab.Assets;

public sealed partial class SceneAssets
{
    public UserTerrainHeightConsumer93? UserTerrainHeight93 {get;private set;}
    private TrackData? userHeightTrack93;
    public SceneAssets WithUserTerrainHeight93(UserTerrainHeightConsumer93 actual)
    {
        actual.RequirePreparedSource();if(UserTerrainHeight93 is not null)throw new InvalidOperationException("User terrain source view cannot be stacked/reused.");
        var view=(SceneAssets)MemberwiseClone();view.UserTerrainHeight93=actual;
        // Existing NativeSourceSplineGeometry.Prepare writes Track.Vertices.
        // Clone ALL TrackData fields/arrays so cold reconstruction cannot mutate
        // a cached original or another user's/stock scene through this view.
        view.userHeightTrack93=new TrackData{Vertices=(float[])Track.Vertices.Clone(),Edges=(uint[])Track.Edges.Clone(),Junctions=(uint[])Track.Junctions.Clone(),
            TotalLength=Track.TotalLength,MinEdgeLength=Track.MinEdgeLength,MaxEdgeLength=Track.MaxEdgeLength};
        return view;
    }
}
