#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorDesktop
{
    private SurveyorNativeKuid? _railPalette98, _scenerySplinePalette98;
    private SurveyorNativeKuid? _tracksideObjectPalette98, _trackmarkPalette98;

    private bool UseScenerySplinePalette98 => _panel90 == Panel90.Objects && SplineMode96;

    private static SurveyorNativeKuid? PaletteKey98(uint? content, uint? user)
        => content is { } id && user is { } packed ? new(id, packed) : null;

    private void CommitPaletteChoice98(Func<SurveyorPreferenceValues93,SurveyorPreferenceValues93> update)
    {
        if (_editor.Preferences93 is not { Values.DefaultToLastUsedAssets:true } preferences) return;
        var saved = preferences.Values;
        var next = update(saved);
        if (next != saved) preferences.Apply(next);
    }

    private void SelectSplinePalette98(SurveyorNativeKuid key, bool remember)
    {
        _trackAsset18 = key;
        if (_editor.SplineAssetIsTrack98(key))
        {
            _railPalette98 = key;
            if (remember) CommitPaletteChoice98(saved =>
            {
                var oldTrack = PaletteKey98(saved.LastTrackContent, saved.LastTrackPackedUser);
                if (!saved.LastScenerySplineContent.HasValue && oldTrack is { } old &&
                    _editor.TrackPalette18.Contains(old) && !_editor.SplineAssetIsTrack98(old))
                    saved = saved with { LastScenerySplineContent = old.Content, LastScenerySplinePackedUser = old.PackedUser };
                return saved with { LastTrackContent = key.Content, LastTrackPackedUser = key.PackedUser };
            });
        }
        else
        {
            _scenerySplinePalette98 = key;
            if (remember) CommitPaletteChoice98(saved => saved with
            {
                LastScenerySplineContent = key.Content, LastScenerySplinePackedUser = key.PackedUser
            });
        }
    }

    private void RestoreSplinePalette98(SurveyorPreferenceValues93? saved)
    {
        var legacy = PaletteKey98(saved?.LastTrackContent, saved?.LastTrackPackedUser);
        SurveyorNativeKuid? Admit(SurveyorNativeKuid? key, bool rail) =>
            key is { } admitted && _editor.TrackPalette18.Contains(admitted) &&
            _editor.SplineAssetIsTrack98(admitted) == rail ? admitted : null;
        _railPalette98 ??= Admit(legacy, rail:true);
        _scenerySplinePalette98 ??= Admit(PaletteKey98(saved?.LastScenerySplineContent,
            saved?.LastScenerySplinePackedUser), rail:false) ?? Admit(legacy, rail:false);
        _trackAsset18 = UseScenerySplinePalette98 ? _scenerySplinePalette98 : _railPalette98;
    }

    private SurveyorNativeKuid? _trackside97
    {
        get => TrackMode96 == 2 ? _trackmarkPalette98 : _tracksideObjectPalette98;
        set
        {
            if (TrackMode96 == 2) _trackmarkPalette98 = value;
            else _tracksideObjectPalette98 = value;
        }
    }

    private void RememberTracksideSelection98(SurveyorNativeKuid key)
        => CommitPaletteChoice98(saved =>
        {
            if (TrackMode96 == 2)
                return saved with { LastTrackmarkContent = key.Content, LastTrackmarkPackedUser = key.PackedUser };
            // Older settings used one field for both modes. Preserve its mark
            // before an object selection overwrites the legacy shared field.
            if (!saved.LastTrackmarkContent.HasValue &&
                PaletteKey98(saved.LastTrackObjectContent,saved.LastTrackObjectPackedUser) is { } legacy &&
                _editor.TracksideTemplates97(true).Any(mark => mark.Key == legacy))
                saved = saved with { LastTrackmarkContent = legacy.Content, LastTrackmarkPackedUser = legacy.PackedUser };
            return saved with { LastTrackObjectContent = key.Content, LastTrackObjectPackedUser = key.PackedUser };
        });

    private void SelectTrainStock98(NativeTrainStockKey93 key)
    {
        var stock = _editor.NativeStockPalette93.Single(item => item.Key == key);
        _trainStock93 = key;
        var asset = stock.Vehicle.Resource;
        CommitPaletteChoice98(saved => saved with
        {
            LastTrainContent = asset.Content, LastTrainPackedUser = asset.PackedUser
        });
        if (_editor.NativeStockInitialCargoText98(asset) is { } initialCargo)
            Status = initialCargo;
    }

    private void RestoreTrainPalette98()
    {
        if (_trainStock93 is not null || _editor.Preferences93?.Values is not { DefaultToLastUsedAssets:true } saved ||
            PaletteKey98(saved.LastTrainContent, saved.LastTrainPackedUser) is not { } asset) return;
        if (_editor.NativeStockTypes97f10().FirstOrDefault(item => item.Stock.Vehicle.Resource == asset).Stock is { } match)
            _trainStock93 = match.Key;
    }
}
#endif
