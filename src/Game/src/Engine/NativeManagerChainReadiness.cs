namespace TrainzLab.Engine;

/// <summary>Machine-checked inventory of the per-manager production chain's members.
///
/// The chain class exists (`NativeManagerProductionServices`) and the composition can
/// construct the manager graph and source services, but it cannot yet build one chain per
/// manager: several member owners have no producer in the game.
///
/// The dangerous failure mode for work like that is silent drift - a member renamed, added
/// or accidentally dropped, and the "missing" list quietly stops matching reality. This
/// class enumerates the chain's member surface by reflecting over the declared records, so
/// the host checks pin exactly what the chain needs and what is still missing. A member
/// added to the chain fails the check until this inventory is updated; a member removed
/// likewise. The report is a readiness list, not a producer: it never supplies a value.</summary>
public static class NativeManagerChainReadiness
{
    public sealed record Report(
        IReadOnlyList<string> Bound,
        IReadOnlyList<string> Missing,
        IReadOnlyList<string> Unaccounted);

    /// <summary>The per-manager `Services` member names, in declaration order.</summary>
    public static IReadOnlyList<string> ServiceMembers { get; } = MemberNames(
        typeof(NativeManagerProductionServices<>.Services));

    /// <summary>The per-vehicle owner member names, in declaration order.</summary>
    public static IReadOnlyList<string> VehicleMembers { get; } = MemberNames(
        typeof(NativeManagerProductionServices<>.Vehicle));

    private static IReadOnlyList<string> MemberNames(Type record)
        => record.GetProperties(System.Reflection.BindingFlags.Public |
                                System.Reflection.BindingFlags.Instance)
            .Select(property => property.Name)
            .ToArray();

    /// <summary>Compare the chain's declared members with the capabilities a caller can
    /// actually supply. Every declared member must appear in one list: supplied, or known
    /// missing - an unaccounted member means the readiness list has drifted from the
    /// chain and must be updated.</summary>
    public static Report Build(IEnumerable<string> supplied)
    {
        ArgumentNullException.ThrowIfNull(supplied);
        var suppliedSet = new HashSet<string>(supplied, StringComparer.Ordinal);
        var declared = new HashSet<string>(ServiceMembers.Concat(VehicleMembers), StringComparer.Ordinal);
        var bound = declared.Where(suppliedSet.Contains).OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        var missing = declared.Where(name => !suppliedSet.Contains(name))
            .OrderBy(name => name, StringComparer.Ordinal).ToArray();
        var unaccounted = suppliedSet.Where(name => !declared.Contains(name))
            .OrderBy(name => name, StringComparer.Ordinal).ToArray();
        return new(bound, missing, unaccounted);
    }
}
