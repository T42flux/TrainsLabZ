#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Backend20;

namespace TrainzLab.Assets;

public sealed partial class SceneAssets
{
    private byte[]? _surveyorTrainRoute93;
    internal bool HighlandSurveyorTrainPoses98 { get; private set; }
    internal byte[]? SurveyorTrainRouteBytes93=>_surveyorTrainRoute93 is{}bytes?(byte[])bytes.Clone():null;
    internal SceneAssets WithSurveyorTrainSource93(SurveyorSourcePacket20 packet,byte[] combinedTrack,AuthoredTerrainData nativeTerrain,TerrainData actualTerrain,NativeTopologyGraph93 rail)
    {
        if(packet.Source is null&&packet.Links.Count!=0||packet.TrkSha256!=NativeEditedSnapshot93.Hash(combinedTrack)||
            packet.GndSha256!=nativeTerrain.SourceSha256||packet.TrkSha256!=nativeTerrain.RouteSha256||!ReferenceEquals(rail.Source,packet))
            throw new InvalidDataException("Editor train preview requires its actual published track/ground generation.");
        var view=(SceneAssets)MemberwiseClone();
        // An editor-only source view, not a replacement Driver world or an
        // admission receipt for the other native domains.
        view.NativeCompletion93=null;view.UserTrackInput93=null;view.UserTerrainHeight93=null;view.NativeRemainingPlan93=null;
        view.originalRouteTrack93=packet.Source??AuthoredRouteData.Read(combinedTrack,packet.TrkSha256); /* build97-fix1: empty route (no track yet) */view.originalAuthoredTerrainHeight93=nativeTerrain;
        view.originalTerrainHeight93=actualTerrain;view.originalTrackHeight93=rail.Track;view.originalTrackLinks93=rail.Handles.ToList();view.originalTrackStyles93=rail.Styles.ToList();
        view.originalSourceLinkPaths93=rail.Paths.ToDictionary(p=>p.Key,p=>p.Value);
        view._surveyorTrainRoute93=(byte[])combinedTrack.Clone();view._nativeVehicleInitialInputs=null;
        return view;
    }
    internal SceneAssets WithSurveyorTrainVehicles93(NativeVehicleSceneProjection93 vehicles)
    {
        if(_surveyorTrainRoute93 is null)throw new InvalidOperationException("Current editor train source is not prepared.");
        var view=(SceneAssets)MemberwiseClone();
        view._consists=vehicles.Consists.ToList();
        view.HighlandSurveyorTrainPoses98=vehicles.SourceSha256==HighlandProfile4Placement98.EntrySha &&
            vehicles.Members.Count>0 && vehicles.Members.All(row=>row.HighlandActor98.HasValue);
        return view;
    }
}
#endif
