namespace TrainzLab.Engine;

internal static class EngineDemand93
{
    // Cab shared Input and per-car DCC handle are normalized positive demand.
    // Reverser/orientation are separate owners, never a leading-car filter.
    internal static float Input(uint mode,float cabInput,float? perCarDcc,float managerDemand)
    {
        float input=mode==2?cabInput:perCarDcc??managerDemand;
        return float.IsFinite(input)?Math.Clamp(input,0f,1f):0f;
    }
}
