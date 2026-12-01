#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorSession
{
    private SurveyorHighlandJunctionBank98? _highlandJunctions98;

    // The partition-aware context calls this after installing its current HPT1
    // packet and initializing the existing authoring/history owner.
    internal void BindHighlandJunctionEditor98(byte[] originalTrack)
    {
        Thread();
        if (_highlandJunctions98 is not null || _actualScene18.Assets.MapId != HighlandProfile4Placement98.Map ||
            CurrentSource20.Source?.Sha256 != HighlandProfile4Placement98.TrackSha)
            throw new InvalidDataException("Highland junction editing needs its own current source packet.");
        var assets = _actualScene18.Assets;
        var directory = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
        _highlandJunctions98 = new(originalTrack, directory, Authoring93);
    }

    internal IReadOnlyDictionary<uint, sbyte> CaptureHighlandJunctionBranches98(SurveyorScope93 scope)
    {
        Thread();
        return (_highlandJunctions98 ?? throw new InvalidOperationException("The Highland editor junction bank is missing.")).EffectiveBranches(scope);
    }

    private SurveyorScope93 HighlandJunctionScope98() => AllowsRouteEditing ? SurveyorScope93.Route : SurveyorScope93.Session;

    private SurveyorHighlandJunctionBank98.Target? HighlandJunctionTarget98(SurveyorActorKey key)
        => key.Session ? null : _highlandJunctions98?.Targets.GetValueOrDefault(key.Id);
}
#endif
