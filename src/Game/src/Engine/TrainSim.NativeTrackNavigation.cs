using TrainzLab.Assets;
namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    public NativeTrackNavigationTopology? SourceTrackNavigation {get;private set;}
    private NativeTrackNavigationInputs? sourceTrackNavigationInputs;
    internal void BindNativeTrackNavigation(SceneAssets assets)
    {
        if(SourceTrackGraph is not {} graph)return; // Historical absent context stays absent.
        sourceTrackNavigationInputs=PreparedGeometry97f11.DriverNavigationResources(assets);
        SourceTrackNavigation=new(graph,assets.AuthoredRoute!.Knots,sourceTrackNavigationInputs.Markers);
        InitializeDriverNavigation83(assets);
    }
}
