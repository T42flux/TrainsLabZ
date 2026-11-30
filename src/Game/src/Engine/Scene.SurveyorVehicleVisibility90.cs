#if TRAINZLAB_SURVEYOR_90S1
using System;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    internal Func<int,int,bool>? SurveyorVehicleVisible90;
    internal bool IsSurveyorVehicleVisible90(int consist,int vehicle)
        =>SurveyorVehicleVisible90?.Invoke(consist,vehicle)??true;
}
#endif
