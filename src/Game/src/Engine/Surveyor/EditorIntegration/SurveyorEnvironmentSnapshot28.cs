#if TRAINZLAB_SURVEYOR_90S1
using System;
using TrainzLab.Engine.Surveyor.LayerIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal interface ISurveyorEnvironmentSession28
{
    event Action? PublicationCompleted90;
    bool HasFault {get;}
    SurveyorEnvironmentSnapshot28 CaptureEnvironment28();
    void EnvironmentUpdateFailed28(Exception error);
}

/// <summary>Internal owning-thread readback. All byte arrays are detached source
/// snapshots. No mutable Source/controller, ID allocator or mutation delegate is
/// exposed; canonical mutations remain exclusively in Session.</summary>
internal sealed record SurveyorEnvironmentSnapshot28(object RouteIdentity,object SessionIdentity,
    long RouteGeneration,long SessionGeneration,long Revision,byte[] RouteObs,byte[] SessionObs,
    byte[] RouteLayers,byte[] SessionLayers)
{
    internal SurveyorLayerDocument Layers()=>new(RouteLayers,SessionLayers);
}
#endif
