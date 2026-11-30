#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.IO;
using System.Linq;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend21;

public sealed record SurveyorPublicationIdentity21(string SceneOriginalRouteSha256,string DesiredRouteSha256,string DesiredSessionSha256,string DesiredCombinedSha256)
{
    public static SurveyorPublicationIdentity21 Validate(SceneAssets actualSceneAssets,byte[] sceneOriginalRoute,byte[] desiredRoute,byte[] desiredSession,SurveyorSourcePacket20 desired)
    {
        string original=NativeBytes.Hash(sceneOriginalRoute);
        if (actualSceneAssets.AuthoredRoute is not { } sceneSource ||
            (sceneSource.Sha256 != original && !NativeRouteContent111.IsCanonicalRosworthTrailer97f11(actualSceneAssets.MapId, sceneOriginalRoute, sceneSource.Sha256)))
            throw new InvalidDataException("Actual converted Scene is not its pinned ORIGINAL route source.");
        var originalCodec=new SurveyorNativeTrack(sceneOriginalRoute);
        if(originalCodec.RawLinks.Count!=sceneSource.SerializedLinks98.Count||originalCodec.RawKnots.Count!=sceneSource.Knots.Count)throw new InvalidDataException("Original Scene route authority is incomplete.");
        var banks=new SurveyorTrackBanks20(desiredRoute,desiredSession);byte[] combined=banks.SnapshotCombined();string current=NativeBytes.Hash(combined);
        if(current!=desired.TrkSha256)throw new InvalidDataException("Desired imported route/session do not match the prepared CURRENT source packet.");
        var codec=new SurveyorNativeTrack(combined);
        if(!codec.RawLinks.Select(r=>r.Id).ToHashSet().SetEquals(desired.Source?.SerializedLinks98.Keys ?? desired.Links.Keys)||!codec.RawKnots.Select(r=>r.Id).ToHashSet().SetEquals(desired.Points.Keys))throw new InvalidDataException("Desired native publication dropped a current source identity.");
        foreach(var knot in codec.RawKnots)if(codec.ReadKnot(knot.Id).Position!=desired.Points[knot.Id])throw new InvalidDataException("Desired packet has stale current native point poses.");
        if(desired.Links.Count>0&&(desired.Source?.Sha256!=current||desired.Projection is null||!desired.NativeCurves.Keys.ToHashSet().SetEquals(desired.Links.Keys)))throw new InvalidDataException("Desired imported graph lacks actual current native projection/control ownership.");
        return new(original,NativeBytes.Hash(desiredRoute),NativeBytes.Hash(desiredSession),current);
    }


}
#endif
