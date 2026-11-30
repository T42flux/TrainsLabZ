using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Original declared target domain for a detached selected-profile restore.
/// A saved map-object ledger entry alone is never a source declaration.</summary>
internal static class DetachedTrackmarkSource23
{
    internal static bool IsDeclared(string target,
        IReadOnlyList<InProcessRouteRegistry83.RouteObject>? mapObjects,
        AuthoredSessionSelection? selected,IReadOnlyList<AuthoredProfileObject> profileObjects)
    {
        var map=mapObjects?.SingleOrDefault(o=>o.VmKey==target&&o.Kind=="trackmark");
        var profile=selected is null?null:profileObjects.SingleOrDefault(o=>
            o.Kind=="trackmark"&&o.ClassName=="TrackMark"&&
            o.RouteObjectId=="profile:"+selected.Kuid+":"+o.RecordId.ToString(System.Globalization.CultureInfo.InvariantCulture)&&
            target=="route:"+o.RouteObjectId);
        if(map is not null&&profile is not null)
            throw new InvalidDataException("Detached trackmark has two original source owners.");
        return map is not null||profile is not null;
    }
}
