namespace TrainzLab.Engine;

public static class UserSessionCoordinatorGuards93
{
    private static bool User(string? id)=>id?.StartsWith("user-session:",StringComparison.Ordinal)==true;
    /// <summary>False means genuinely ordinary stock, not missing user context.</summary>
    public static bool RequirePlan(string? selected,string? loading,string? plan,
        string? saved=null,string? hostNamespace=null,bool userEvidence=false)
    {
        if(plan is null)
        {
            if(User(selected)||User(loading)||saved is not null||hostNamespace is not null||userEvidence)
                throw new InvalidOperationException("User session ownership was lost; stock host/save/restore fallback is refused.");
            return false;
        }
        if(!User(plan)||selected!=plan||loading is not null&&loading!=plan||
            saved is not null&&saved!=plan||hostNamespace is not null&&hostNamespace!=plan)
            throw new InvalidDataException("Selected/load/save/host user namespace differs from the admitted plan.");
        return true;
    }
    /// <summary>Actual selected physical member, never presumed leading end.</summary>
    public static string? SelectedOrigin(bool sameWorld,IReadOnlyList<TrainVehicle> members,string? selectedKey)
    {
        if(!sameWorld||selectedKey is null)return null;
        TrainVehicle? selected=null;
        foreach(var member in members)
        {
            if(member.SourceKey!=selectedKey)continue;
            if(selected is not null)return null;
            selected=member;
        }
        return selected is null?null:"vehicle:"+selected.SourceKey;
    }
}
