#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Assets;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorSession
{
    private SurveyorHighlandObsEditor98? _highlandObs98;
    private string[] _highlandObsMembers98 = Array.Empty<string>();

    private void BindHighlandObs98(SceneAssets assets, IReadOnlyDictionary<string, byte[]> nativeFiles,
        byte[] sceneRouteObs)
    {
        if (!_baseline.Track.IsPartitioned)
            return;
        string? profile = _baseline.SessionId.ToString() == HighlandProfile4Placement98.ProfileKuid
            ? Path.Combine(assets.AssetsDir, "maps", assets.MapId, HighlandProfile4Session98.Bank)
            : null;
        var adapter = new SurveyorHighlandObsEditor98(assets, profile);
        if (!adapter.SceneProjection(false).AsSpan().SequenceEqual(sceneRouteObs))
            throw new InvalidDataException("Highland's saved editor view does not match the source scene projection.");
        _highlandObsMembers98 = adapter.CaptureOriginalMembers().Keys.ToArray();
        _highlandObs98 = adapter;
        ValidateHighlandObs98(nativeFiles);
        _route.BindRetainedActorIds98(adapter.RouteActorIds);
    }

    private void ValidateHighlandObs98(IReadOnlyDictionary<string, byte[]> nativeFiles)
    {
        if (_highlandObs98 is not { } adapter)
            return;
        adapter.RequireOriginalMembers(_highlandObsMembers98.ToDictionary(member => member, member => nativeFiles[member],
            StringComparer.Ordinal));
        _ = adapter.CaptureMoves(nativeFiles["route/mapfile.obs"], nativeFiles["session/profile.obs"]);
    }
}
#endif
