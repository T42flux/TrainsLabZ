namespace TrainzLab.Engine;

/// <summary>Member-end selection in whole source4e8618: nonnegative manager
/// signed speed selects the first member; negative or unordered selects last.
/// The selected member's actual+abc stretch is the search target.</summary>
public static class NativeJunctionTrainDirection
{
    public static uint Handle<T>(IReadOnlyList<T> members,float signedSpeed,Func<T,uint?> currentStretch)
    {
        ArgumentNullException.ThrowIfNull(members);ArgumentNullException.ThrowIfNull(currentStretch);
        if(members.Count==0)return uint.MaxValue;
        return currentStretch(members[signedSpeed>=0?0:members.Count-1])??uint.MaxValue;
    }
}
