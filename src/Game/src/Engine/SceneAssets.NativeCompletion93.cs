using TrainzLab.Engine;

namespace TrainzLab.Assets;

public sealed partial class SceneAssets
{
    public NativeRuntimeConversion93? NativeCompletion93 {get;private set;}
    public SceneAssets WithNativeCompletion93(NativeRuntimeConversion93 conversion,GroundData? currentGround=null)
    {
        if(NativeCompletion93 is not null||UserTrackInput93 is not null)throw new InvalidOperationException("Current native graph cannot stack with a different already-consumed track generation.");
        if(conversion.Geometry.Source is null)throw new InvalidDataException("Current native source graph is absent.");
        var view=(SceneAssets)MemberwiseClone();view.NativeCompletion93=conversion;
        if(conversion.EditedSurface98 is { } edited)
        {
            view.originalTerrainHeight93=edited.Terrain;
            view._ground97f1=currentGround??throw new InvalidDataException("Edited terrain needs its actual material layers.");
            view._gnd97f1=conversion.Snapshot.Member("route/mapfile.gnd");
        }
        return view;
    }
}
