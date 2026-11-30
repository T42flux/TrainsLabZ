using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static partial class NativeSourceSplineGeometry
{
    public static bool HasUserTrackBinding93(SceneAssets assets,TrackNetwork network)
        =>Networks.TryGetValue(network,out var bound)&&ReferenceEquals(bound.Assets,assets)&&ReferenceEquals(bound.Scene.Binding.Source,assets.AuthoredRoute)&&
          ReferenceEquals(bound.Scene.Binding.Sectors?.TerrainSource93,assets.AuthoredTerrain)&&Prepared.TryGetValue(assets,out var prepared)&&ReferenceEquals(prepared,bound.Scene);
}
