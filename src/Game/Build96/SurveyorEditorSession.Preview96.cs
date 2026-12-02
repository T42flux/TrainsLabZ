#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>build96 (plan 4.5): read-only access to the geometry the 3D preview boxes draw (the same scene catalog meshes,
/// spline resources and vehicle models the editor places).</summary>
public sealed partial class SurveyorEditorSession
{
    internal Scene ActualScene96 => _actualScene18;
    internal SurveyorS1Resource? Resource96(SurveyorNativeKuid key)
    {
        try
        {
            return TryManualJunctionTracksideTemplate98(key, out var junction)
                ? ManualJunctionPreview98(junction) : _resources.Palette.FirstOrDefault(r => r.Key == key);
        }
        catch (InvalidOperationException) { return null; }
    }
    internal SplineAssetInfo? SplineAsset96(SurveyorNativeKuid key)
    {
        var splines = _actualScene18.Assets.SplineAssets;
        if (splines.TryGetValue(LocalBridgeDefinition98.Wire(key), out var exact)) return exact;
        return splines.TryGetValue(key.User + ":" + key.Content, out var asset) && asset.LocalBridge98 is null ? asset : null;
    }
    internal QuickDriveVehicleTemplate? TrainModel96(SurveyorNativeKuid key)
        => _trainModels93 is { } models && models.TryGetValue(key.User + ":" + key.Content, out var model) ? model : null;
}
#endif
