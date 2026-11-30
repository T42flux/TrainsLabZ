namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private string OriginalNamedTrackMark146(string name)
        => FindOriginalNamedTrackMark98(name) ?? throw new InvalidDataException(
            "Navigation command requires its exact unique original named target: "+name);

    private IEnumerable<(string Key,string Name)> CurrentNamedProfileObjects15(
        string sessionId,string kind,string className,string kuid)
    {
        Dictionary<string,string>? original = null;
        foreach (var actor in compiledProfileObjects83.Values)
        {
            if (actor.Kind!=kind || actor.ClassName!=className || actor.Kuid!=kuid) continue;
            string name = actor.Name ?? (original ??= ReadNativeConditionObjectNames83(sessionId))
                .GetValueOrDefault(actor.RouteObjectId) ?? "";
            yield return (actor.RouteObjectId,name);
        }
    }

    private string? FindOriginalNamedTrackMark98(string name)
    {
        var targets=RouteObjects.Where(o=>o.Kind=="trackmark"&&o.Kuid!="-3:10124"&&
            DirectSessionObjectName83(o.VmKey,o.MapName??o.Name)==name).Select(o=>o.VmKey).ToList();
        // Profile.obs TrackMarks are already registered in the selected native
        // world. Resolve their original name, not a route-only UI alias/snap.
        if(ActiveInProcessRestoreContext83 is{}candidate)
            targets.AddRange(candidate.Assets.AuthoredObjects.Where(o=>o.Kind=="trackmark"&&
                o.ClassName=="TrackMark"&&o.Kuid=="-1:6131"&&o.Name==name)
                .Select(o=>"route:"+o.RouteObjectId));
        else if(CurrentSession is{Bound:true}profile)
        {
            targets.AddRange(CurrentNamedProfileObjects15(profile.Id,"trackmark","TrackMark","-1:6131")
                .Where(marker=>marker.Name==name).Select(marker=>"route:"+marker.Key));
        }
        var unique=targets.Distinct(StringComparer.Ordinal).ToArray();
        if (unique.Length > 1) throw new InvalidDataException(
            "Navigation command requires its exact unique original named target: "+name);
        return unique.SingleOrDefault();
    }
}
