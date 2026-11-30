using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

public sealed class NativeSceneryTemplateSet93
{
    private readonly Dictionary<SurveyorNativeKuid,SurveyorS1Resource> resources;
    public NativeSceneryTemplateSet93(IEnumerable<SurveyorS1Resource> actualResources)
    {
        resources=actualResources.ToDictionary(r=>r.Key);foreach(var resource in resources.Values)resource.ValidateResolved();
    }
    public bool TryResolve(SurveyorNativeKuid key,out SurveyorS1Resource resource)=>resources.TryGetValue(key,out resource!);
}
