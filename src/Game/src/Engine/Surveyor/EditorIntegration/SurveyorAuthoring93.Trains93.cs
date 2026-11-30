using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorAuthoring93
{
    // Called exclusively by the already transactional native train owner.
    // Its global Frame owns replay; do not create a second authoring history.
    internal void AssignNativeTrainAuthority93(NativeTrainAuthoringSave93? actual)
    {Thread();var next=_document with{TrainAuthoring93=actual};Validate(next);_document=next;Revision++;}
}
