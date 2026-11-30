using OpenTK.Mathematics;

namespace TrainzLab.Engine;

internal static class DriverTelemetryData93
{
    internal readonly record struct Target(int Edge,float S,int Facing,int Id);

    // build97-fix2: original scripthud.gs FindTrackItems keeps a signal only when GetFacingRelativeToSearchDirection()
    // is true, i.e. the signal faces the SAME way as the search: its facing is the travel direction it governs (the
    // direction its own aspect walk searches, BeginTrackSearch(true)). The earlier "against the travel direction" test
    // showed the back of the opposite-direction signal (red: its block holds the player's own train) and skipped the
    // green signal ahead. Position ahead alone still cannot prove applicability.
    internal static bool FacesApproach(int face,int travel)
        =>(face is -1 or 1)&&(travel is -1 or 1)&&face==travel;

    internal static (int Id,float Metres)? Next(TrackPose start,float horizon,
        IReadOnlyDictionary<int,List<Target>> byEdge,Func<int,float> length,
        Func<TrackPose,float,TrackPose> advance,bool directional)
        => NextWithFacing97f11(start, horizon, byEdge, length, advance, directional, null);

    internal static (int Id,float Metres)? NextWithFacing97f11(TrackPose start,float horizon,
        IReadOnlyDictionary<int,List<Target>> byEdge,Func<int,float> length,
        Func<TrackPose,float,TrackPose> advance,bool directional,Func<Target,int>? resolveFacing)
    {
        if(start.Dir is not(-1 or 1)||!float.IsFinite(start.S)||horizon<0)return null;
        var pose=start;float travelled=0;
        for(int guard=0;guard<256&&travelled<=horizon;guard++)
        {
            int best=-1;float nearest=float.PositiveInfinity;
            if(byEdge.TryGetValue(pose.Edge,out var targets))
                foreach(var target in targets)
                {
                    float delta=pose.Dir>0?target.S-pose.S:pose.S-target.S;
                    if(!float.IsFinite(delta)||delta<-.5f)continue;
                    delta=MathF.Max(0,delta);
                    if (travelled + delta > horizon || delta >= nearest ||
                        directional && !FacesApproach(resolveFacing?.Invoke(target) ?? target.Facing, pose.Dir))
                        continue;
                    nearest=delta;best=target.Id;
                }
            if(best>=0)return(best,travelled+nearest);
            float toEnd=pose.Dir>0?length(pose.Edge)-pose.S:pose.S;
            if(!float.IsFinite(toEnd)||toEnd<0)return null;
            float step=toEnd+.1f;var next=advance(pose,step);
            if(next.Edge==pose.Edge&&MathF.Abs(next.S-pose.S)<1e-4f)return null;
            travelled+=step;pose=next;
        }
        return null;
    }

    internal static float? GradientPercent(Vector3 travelTangent)
    {
        if(!float.IsFinite(travelTangent.X)||!float.IsFinite(travelTangent.Y)||!float.IsFinite(travelTangent.Z))return null;
        float horizontal=MathF.Sqrt(travelTangent.X*travelTangent.X+travelTangent.Z*travelTangent.Z);
        if(!(horizontal>1e-6f))return null;
        float percent=100f*travelTangent.Y/horizontal;
        return float.IsFinite(percent)?(MathF.Abs(percent)<.005f?0:percent):null;
    }

    internal static string GradientText(float? percent)=>percent is{} value&&float.IsFinite(value)
        ?value.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+"%":"--";
}
