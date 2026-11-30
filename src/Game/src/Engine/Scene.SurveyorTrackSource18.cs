#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.Linq;
using TrainzLab.Engine.Surveyor.CoreOperations18;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    private readonly List<SurveyorBentSource18> _surveyorBentSource18=new();
    // Actual completed construction calls this immediately after uploading that
    // very BentSplineMesh. Source triangle ranges come from the same build pass.
    private void RegisterSurveyorBentSource18(BentSplineMesh source,Mesh actualGpu,SceneMaterial material)
    {
        var ranges=SplineStats.NativeTrackRanges18.Where(r=>r.Material==source.MaterialId).ToArray();
        if(ranges.Length==0)return;
        _surveyorBentSource18.Add(new(actualGpu,material,(float[])source.Vertices.Clone(),(uint[])source.Indices.Clone(),ranges));
    }
    internal IReadOnlyList<SurveyorBentSource18> CaptureSurveyorBentSources18()=>_surveyorBentSource18.ToArray();
}
#endif
