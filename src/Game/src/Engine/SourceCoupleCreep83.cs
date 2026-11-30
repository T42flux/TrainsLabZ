namespace TrainzLab.Engine;

/// <summary>Original train.gsl CommandCoupleVehicle offsets329..486:
/// own stopped timer/event, actual blocking Train containing the target, then
/// CONTROL_SCRIPT and sqrt(binary32(2.3)/GetAITrainMaxSpeed()). The original
///5638c8 getter reads manager+e4 (Scale). No proximity/reached flag is supplied.</summary>
public static class SourceCoupleCreep83
{
    public static float? Demand(bool ownMessage,bool stopped,bool targetInBlockingTrain,float maximum)
    {
        if(!ownMessage||!stopped||!targetInBlockingTrain)return null;
        if(!float.IsFinite(maximum)||maximum<=0)
            throw new InvalidDataException("Coupling has no valid native AI maximum speed.");
        return MathF.Sqrt(2.3f/maximum);
    }
}
