#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorDesktop
{
    private bool? SplineToolTrackScope98 => OriginalMode93 ? ActiveGroup93?.Com switch
    {
        "M_TK" when TrackMode96 == 0 => true,
        "M_OB" when SplineMode96 => false,
        _ => null,
    } : null;

    private uint? PickSplineToolStretch98(SurveyorWorldRay ray)
        => _editor.PickSplineToolStretch98(ray,SplineToolTrackScope98);
}

public sealed partial class SurveyorEditorSession
{
    internal bool SplineAssetIsTrack98(SurveyorNativeKuid asset)
        => SplineAsset96(asset) is { } source && SplineSnapTrack98(source);

    private bool? SplineSpanIsTrack98(uint handle)
        => CurrentSource20.Links.TryGetValue(handle,out var link) &&
           _actualScene18.Assets.SplineAssets.TryGetValue(link.Kuid,out var asset)
            ? SplineSnapTrack98(asset) : null;

    internal bool SplineSpanMatchesScope98(uint handle,bool track) => SplineSpanIsTrack98(handle)==track;

    // ANG1 lazily sets knot+0x15 from the first occupied native port.
    internal bool SplineKnotMatchesScope98(uint knot,bool track)
    {
        if (CurrentSource20.Source?.Knots.GetValueOrDefault(knot) is { } source)
            foreach (uint handle in source.Handles)
                if (handle != uint.MaxValue)
                    return (SplineSpanIsTrack98(handle)??true)==track;
        return track;
    }

    internal uint? PickSplineToolStretch98(SurveyorWorldRay ray,bool? track)
    {
        RequirePointerRead98(idle:true,track:true);
        return PickPublishedTrackStretch98(ray, track is bool scope
            ? handle => SplineSpanMatchesScope98(handle,scope) : null);
    }
}
#endif
