#if TRAINZLAB_SURVEYOR_90S1
using System;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class ScenerySoundSystem
{
    private SurveyorDormantSceneryScope26? _dormantEditorResources26;
    internal void BindDormantEditorResources26(SurveyorDormantSceneryScope26 scope)
    {
        scope.RequireAssets(_sourceAssets);
        if(_editorEnvironment27 is null||_editorLayers26 is not null||_admitted.Count!=0||_events.Count!=0||Started!=0)
            throw new InvalidOperationException("Dormant editor policy must bind before any sound activation/consumer lease.");
        if(_dormantEditorResources26 is not null&&!ReferenceEquals(_dormantEditorResources26,scope))throw new InvalidOperationException("Another editor resource owner is bound.");
        _dormantEditorResources26=scope;
    }
    private bool IsDormantEditorSound26(string wire)=>_dormantEditorResources26?.HasAdmittedWire(wire)??false;
}
#endif
