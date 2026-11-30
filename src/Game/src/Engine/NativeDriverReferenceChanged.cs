namespace TrainzLab.Engine;

/// <summary>Original manager reference-change virtual5641b4→5641bc.
/// Called after14a254 has committed the new token, with its previous token.
/// The connected-client observer/broadcast layer is a separate producer.</summary>
public static class NativeDriverReferenceChanged
{
    public static void Apply(NativeManagerState state,bool previousNonempty,
        bool currentNonempty,bool ready,string? firstPrimaryDriver,
        Action<string>? restartSourceDriver)
    {
        if(!previousNonempty||currentNonempty||!ready)return;
        if(state.ControlType is 2 or 4)
        {
            if(firstPrimaryDriver is null)return;
            (restartSourceDriver??throw new NotSupportedException(
                "No source591ca4/5936e8 driver receiver is bound for ownership-loss restart."))(firstPrimaryDriver);
            return;
        }
        if(state.Stop==0)state.Hold=1;
    }
}
