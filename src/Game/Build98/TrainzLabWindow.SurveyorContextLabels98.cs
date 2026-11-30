#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    internal int SurveyorTrackmarkLabelsDrawn98 { get; private set; }

    private void DrawSurveyorTrackmarkNames98(float width, float height)
    {
        SurveyorTrackmarkLabelsDrawn98 = 0;
        if (_surveyorEditor90 is not { HasFault: false } editor || _surveyorDesktop90 is not { } desktop ||
            _camera is null || _ui is null || ClientSize.X <= 0 || ClientSize.Y <= 0) return;
        float fade = desktop.AdvanceTrackmarkNames98(_overlayClock97f9.Elapsed.TotalSeconds);
        if (fade <= 0) return;

        var view = _camera.ViewMatrix;
        var projection = _camera.ProjectionMatrix(ClientSize.X / (float)ClientSize.Y);
        var viewProjection = view * projection;
        foreach (var mark in editor.CaptureTrackmarkNames98())
        {
            if (!editor.TrackmarkLayerVisible98(mark.Layer)) continue;
            Vector3 world = editor.TrackmarkPreviewPosition98(mark.Actor,mark.World);
            float depth = Vector3.Dot(world - _camera.Position, _camera.Forward);
            if (depth <= 0) continue;
            float inverseDepth = 1f / depth;
            // Native 0x4dba94 fades by depth, clamps apparent scale and adds a world height.
            if (inverseDepth <= .003f) continue;
            float alpha = MathF.Min(1, (inverseDepth - .003f) / .002f) * fade;
            float size = Math.Clamp(inverseDepth, .005f, .01f) / inverseDepth;
            var anchor = world + Vector3.UnitY * (size * 3f + 2f);
            if (!JunctionOverlay.TryProject(viewProjection, anchor, (int)width, (int)height, out var pixel, out float labelDepth) || labelDepth <= 0) continue;
            // 0x28f730 scales the camera-facing glyph plane by 0.025 * size in world units.
            float glyphScale = height * .5f * projection.M22 * (.025f * size) / labelDepth;
            float textWidth = _ui.AndroidTextWidth(mark.Name, glyphScale);
            if (pixel.X + textWidth * .5f < 0 || pixel.X - textWidth * .5f >= desktop.EditorPanelLeft93 ||
                pixel.Y < 0 || pixel.Y >= height) continue;
            _ui.AndroidText(pixel.X - textWidth * .5f, pixel.Y, mark.Name,
                new Vector4(1, 1, 1, alpha), glyphScale, 1, 1, 0x80, snapNativeRaster: false);
            SurveyorTrackmarkLabelsDrawn98++;
        }
    }
}
#endif
