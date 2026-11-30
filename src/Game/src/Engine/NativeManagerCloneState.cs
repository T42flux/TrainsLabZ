namespace TrainzLab.Engine;

/// <summary>Exact13 scalar stores of original56e0e8, after569c30 constructs
/// the destination. The26 follow-up fields and signed speed have separate owners.
/// Values absent from this copy retain constructor stores, including independent
/// brake0, train mode1, wheelslip0, thrashing0 and sanding0.</summary>
public static class NativeManagerCloneState
{
    public static NativeManagerState Copy(NativeManagerState source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new()
        {
            TrainHandle=source.TrainHandle,Reverser=source.Reverser,
            DynamicMode=source.DynamicMode,Parameter=source.Parameter,Limit=source.Limit,
            Demand=source.Demand,MemberFlag=source.MemberFlag,DitchFlag=source.DitchFlag,
            Highbeam=source.Highbeam,EpPosition=source.EpPosition,EpSelector=source.EpSelector,
            AuxiliaryMode=source.AuxiliaryMode,GraceEnabled=source.GraceEnabled,
            TrainMode=1,FloatingOffset=5,AverageMemberValue=50,Scale=50,
        };
    }
}
