#if TRAINZLAB_SURVEYOR_90S1
using System;
using TrainzLab.Engine.Surveyor.Backend21;
namespace TrainzLab.Engine.Surveyor.TerrainIntegration;
public sealed partial class SurveyorTerrainScene
{
    private SurveyorTerrainKey21? _requiredRenderKey21,_actualRenderKey21;
    public SurveyorTerrainKey21? ActualRenderKey21=>_actualRenderKey21;
    public void RequireRenderedKey21(SurveyorTerrainKey21 actualCurrentKey)
    {Owner();if(actualCurrentKey.GndSha256!=Current.CurrentGndSha256)throw new InvalidOperationException("Current terrain render requirement has stale GND.");_requiredRenderKey21=actualCurrentKey;_requireRendered=true;}
    private void ValidateRenderedKey21()
    {if(_requiredRenderKey21 is not null&&_actualRenderKey21!=_requiredRenderKey21)throw new InvalidOperationException("Current TRK/GND/CPU terrain has not published its actual final picking geometry.");}
    public void AttachActualRenderedSurface21(SurveyorTerrainKey21 actualCurrentKey,SurveyorTerrainRenderGeometry exactUploadedGeometry)
    {
        Owner();if(actualCurrentKey!=_requiredRenderKey21||actualCurrentKey.GndSha256!=Current.CurrentGndSha256)throw new InvalidOperationException("Stale final terrain geometry cohort.");
        _rendered=exactUploadedGeometry;_renderedHash=actualCurrentKey.GndSha256;_actualRenderKey21=actualCurrentKey;_requireRendered=true;
    }
}
#endif
