#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.ManagedS1;

namespace TrainzLab.Engine;

public sealed partial class NativeObsSceneProjection93
{
    private static AuthoredProfileObject? ProjectNewProfileMarker98(NativeObsActor93 actor,
        NativeDomainBundle93 bundle, SceneAssets assets, NativeAuthoredTrackRoute route)
    {
        if (assets.AuthoredSession is not { } selected || actor.Key.Member != "session/profile.obs" ||
            actor.Tag != SurveyorTrackside97.Trackside2)
            return null;
        string kuid = SurveyorTrackside97.Wire(actor.Resource);
        // Class identities from the original session-object asset catalogue.
        var (className,kind) = kuid switch
        {
            "-1:6131" => ("TrackMark","trackmark"),
            "-1:6132" => ("Trigger","trigger"),
            _ => ("","")
        };
        if (kind.Length == 0) return null;

        var bytes = actor.Record.Capture();
        foreach (var donor in bundle.Obs.OriginalActors.Values.Where(source =>
            source.Tag == actor.Tag && source.Resource == actor.Resource))
        {
            var record = donor.Record.Capture();
            var document = SurveyorTrackside97.Wrap(record);
            var row = document.Records[0];
            if (!SurveyorTrackside97.TryLayout(document.Encode(), row, out var layout)) continue;
            var template = new SurveyorTracksideTemplate97(donor.Resource, donor.Tag, donor.Name, true, record,
                SurveyorTrackside97.Relative(layout, row));
            if (!SurveyorTrackside97.IsInstance(template, bytes)) continue;

            string instance = assets.AuthoredObjects.FirstOrDefault(source => source.RecordId == donor.Key.Id &&
                source.Kuid == kuid && donor.Key.Member == actor.Key.Member)?.InstanceJson ?? "{}";
            return Project(instance);
        }
        return InstalledTrackObjects98.ReadMarkers(assets).TryGetValue(actor.Resource, out var installed) &&
            SurveyorTrackside97.IsInstance(installed.Template, bytes) ? Project("{}") : null;

        AuthoredProfileObject Project(string instance)
        {
            if (actor.Coordinate is not { Edge: >= 0 } coordinate ||
                !route.TryLength(coordinate.Edge, out float length) || coordinate.Distance > length + .001f ||
                !actor.HasPrimaryWindow)
                throw new InvalidDataException("Authored marker has no valid rail, arc or original event window: " + actor.Key);
            float inner = BitConverter.UInt32BitsToSingle(actor.InnerBits);
            float outer = BitConverter.UInt32BitsToSingle(actor.OuterBits);
            if (!float.IsFinite(inner) || !float.IsFinite(outer) || inner < 0 || outer < 0)
                throw new InvalidDataException("Authored marker has invalid event ranges: " + actor.Key);
            return new(checked((int)actor.Key.Id),
                FormattableString.Invariant($"profile:{selected.Kuid}:{actor.Key.Id}"),
                actor.Name,kuid,className,kind,coordinate,World(actor.Position),
                BitConverter.UInt32BitsToSingle(actor.YawBits),instance,null,[inner,outer]);
        }
    }
}
#endif
