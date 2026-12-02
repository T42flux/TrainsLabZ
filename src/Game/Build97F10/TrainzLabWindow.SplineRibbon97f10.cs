#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine;

/// <summary>Draw the bridge drafting overlay with the original track texture,
/// curve step, width and the source BridgeSpec's lateral child offsets.</summary>
public sealed partial class TrainzLabWindow
{
    // build97-fix10: the Surveyor Main menu dropdown is the engine's generic dropdown (menu builder native 0x3f15d4, the same
    // class as the Driver's Main menu). The port's Driver dropdown is matched to the original (row 37.7, separator gap 19.5 and
    // a dark separator line in 1600-wide units); the Surveyor menu used 26-unit rows, no separator gaps and light lines. In
    // Surveyor units (density 2.4 at 3020 px, the Driver's 1.8875) that is a 29.6-unit row, a 15.3-unit gap and a 3.1-unit top
    // pad - the original recording's proportions (IMG_20261020_203420: row pitch 0.88 x the top bar).
    internal const float SvMenuRow97f10 = 29.6f, SvMenuGap97f10 = 15.3f, SvMenuPad97f10 = 3.1f, SvMenuTop97f10 = 36f;
    private static bool SvMenuSeparatorAfter97f10(int i) => i is 1 or 4 or 5 or 9 or 12;
    private static float SvMenuRowY97f10(int i)
    {
        int gaps = 0;
        for (int k = 0; k < i; k++) if (SvMenuSeparatorAfter97f10(k)) gaps++;
        return SvMenuTop97f10 + SvMenuPad97f10 + i * SvMenuRow97f10 + gaps * SvMenuGap97f10;
    }
    private static float SvMenuHeight97f10(int count) => SvMenuRowY97f10(count - 1) + SvMenuRow97f10 + SvMenuPad97f10 - SvMenuTop97f10;


    /// <summary>The original list icon of a traincar (assets/ui/hud_train_asset_icons83.json, shared with the Driver roster).</summary>
    private string? SurveyorTrainIcon97f10(string kuid)
    {
        _driverTrainAssetIcons83 ??= System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(
            System.IO.File.ReadAllText(System.IO.Path.Combine(_options.AssetsDir, "ui", "hud_train_asset_icons83.json"))) ?? new();
        return _driverTrainAssetIcons83.TryGetValue(kuid, out var icon) && Art(icon) is not null ? icon : null;
    }
    internal static bool UsesTwoBridgeGuides97f11(TrainzLab.Assets.SplineAssetInfo spline) =>
        spline.Class is not ("road-bridge" or "road") && spline.CarriedClass97f11 != "road" && spline.IsTrack97f11 != false;

    private void DrawSplineRibbon97f10(Matrix4 viewProjection, float width, float height)
    {
        if (!_placementDraftVisible98 || _placementDraft98 is not { } draft ||
            _placementGeometry98 is not { } geometry || _ui is null ||
            _surveyorEditor90?.SplineAsset96(draft.Resource) is not { } spline ||
            !UseBridgeGuide97f11(spline) || _ui.Res97f10("sv97f10_tracks.png") is not { } art) return;
        var state = geometry.Guide;
        var curve = state.Curve!;
        int segments = BridgeGuideGeometry97f11.SegmentCount(curve.Length);
        if (segments == 0) return;
        string kuid = spline.Kuid;
        ReadOnlySpan<float> offsets = spline.LocalBridge98 is { } local ? local.Offsets :
            BridgeGuideGeometry97f11.ChildOffsets(kuid, UsesTwoBridgeGuides97f11(spline));
        float step = 1f / segments;
        Vector2 Project(Vector3 world, out bool front)
        {
            var clip = Vector4.TransformRow(new Vector4(world, 1f), viewProjection);
            front = clip.W > 0.05f;
            if (!front) return default;
            var ndc = clip.Xyz / clip.W;
            front = ndc.Z <= 1f;
            return new Vector2((ndc.X + 1f) * 0.5f * width, (1f - ndc.Y) * 0.5f * height);
        }
        if (spline.LocalBridge98 is not null || BridgeGuideGeometry97f11.UsesAuthoredChildren(kuid)) DrawBand(0f);
        foreach (float offset in offsets) DrawBand(offset);

        void DrawBand(float offset)
        {
            Vector2 previousLeft = default, previousRight = default;
            bool previousVisible = false;
            float t = 0f;
            for (int section = 0; section <= segments; section++, t += step)
            {
                var pos = curve.Evaluate(t);
                var tangent = curve.PlanarTangentAtParameter98(t);
                pos.X -= tangent.Y * offset;
                pos.Y += tangent.X * offset;
                var world = Surveyor.Backend20.SurveyorSourceGeometry20.PlacementWorld98(state.Sector, pos);
                var (worldLeft, worldRight) = BridgeGuideGeometry97f11.Section(world, new(tangent.X, 0f, -tangent.Y), world.Y);
                Vector2 left = Project(worldLeft, out bool leftVisible);
                Vector2 right = Project(worldRight, out bool rightVisible);
                bool visible = leftVisible && rightVisible;
                if (visible && previousVisible)
                    _ui.ImageQuadUv97f10(art, previousLeft, previousRight, right, left, 0, 0, 1, 1, Vector4.One);
                previousLeft = left;
                previousRight = right;
                previousVisible = visible;
            }
        }
    }
}
#endif

