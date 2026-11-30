#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.ManagedS1;

public sealed partial class SurveyorS1Source
{
    private SurveyorJunctionWire25 NativeStockRefit98(uint actor,uint handle,float distance,
        SurveyorNativeCoordinate pose,byte[] current)
    {
        var row = ObsRow98(actor);
        // Carried-lane splits never use this path. Knot drags keep both the
        // span and the actor's own window and property words.
        var prior = SurveyorJunctionWire25.Read(SurveyorTrackside97.RecordBytes(_bytes,row));
        if (prior.Handle != handle) throw new InvalidDataException("A stock spline knot move cannot transfer its attachment to another span.");
        var window = prior.HasPrimaryWindow ? (prior.InnerRangeBits,prior.OuterRangeBits) : ((uint,uint)?)null;
        var next = SurveyorStockJunctionMoveWire98.Move(prior,pose,new((int)handle,distance,prior.Forward),window);
        SurveyorStockJunctionMoveWire98.RequireDelta(OriginalStockJunctionMotion98(actor),next,
            _directStockJunctionOriginal98!.Value.Session);
        next.Encode().CopyTo(current,row.Offset);
        return next;
    }
}
#endif
