namespace TrainzLab.Engine;

// Slot order is original Navigation Point Icons 401543:1162.
public enum SessionNavigationIcon93 { Forward, Left, Right, Stop, Turnaround, Load, Unload, Couple, Decouple }
public enum SessionObjectiveState93 { Unknown, Inactive, Active, Complete, Failed }
public sealed record SessionNavigationPoint93(string Id, string ObjectiveId,
    string TargetKey, SessionNavigationIcon93 Icon, string Text = "");
public readonly record struct SessionNavigationLocation93(double X, double Y, double Z);
public sealed record SessionNavigationView93(string Id, string ObjectiveId, string TargetKey,
    SessionNavigationIcon93 Icon, SessionNavigationLocation93 Location, double DistanceMetres, string Text = "");

/// <summary>Read-only guidance, not a second goal/award owner. Recompute from the actual
/// restored objective state; no distance threshold completes a session objective.</summary>
public static class SessionNavigation93
{
    public static void Validate(IReadOnlyList<SessionNavigationPoint93> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var point in points)
            if (point is null || string.IsNullOrWhiteSpace(point.Id) || !ids.Add(point.Id) ||
                string.IsNullOrWhiteSpace(point.ObjectiveId) || string.IsNullOrWhiteSpace(point.TargetKey) ||
                !Enum.IsDefined(point.Icon))
                throw new InvalidDataException("Navigation points require unique identities, a real objective, target and original icon.");
    }

    public static IReadOnlyList<SessionNavigationView93> Project(
        IReadOnlyList<SessionNavigationPoint93> points, SessionNavigationLocation93 origin,
        Func<string, SessionObjectiveState93> objective,
        Func<string, SessionNavigationLocation93?> locate)
    {
        var result = new List<SessionNavigationView93>();
        if (!Finite(origin)) return result;
        foreach (var point in points)
        {
            if (objective(point.ObjectiveId) != SessionObjectiveState93.Active) continue;
            if (locate(point.TargetKey) is not { } target || !Finite(target)) continue;
            double x = target.X - origin.X, y = target.Y - origin.Y, z = target.Z - origin.Z;
            double distance = Math.Sqrt(x*x + y*y + z*z);
            if (!double.IsFinite(distance)) continue;
            result.Add(new(point.Id, point.ObjectiveId, point.TargetKey, point.Icon, target, distance, point.Text));
        }
        return result;
    }

    private static bool Finite(SessionNavigationLocation93 p)
        => double.IsFinite(p.X) && double.IsFinite(p.Y) && double.IsFinite(p.Z);
}
