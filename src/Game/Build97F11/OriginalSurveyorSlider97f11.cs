#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

internal static class OriginalSurveyorSlider97f11
{
    internal const float Arrow = 16f;

    // ANG1 IScrollBar's horizontal slider path, ELF 0x6faa00 and 0x6fad04.
    internal static float Thumb(float left, float right, float value)
    {
        float centre = left + Arrow + ((right - left) - 2 * Arrow) * value;
        return Math.Clamp(centre, left + 1.25f * Arrow, right - 1.25f * Arrow);
    }

    internal static float Value(float left, float right, float pointer)
        => Math.Clamp(((pointer - left) - Arrow) / ((right - left) - 2 * Arrow), 0f, 1f);
}

public sealed partial class TrainzLabWindow
{
    private void DrawOriginalSurveyorSlider97f11(string key, float x, float y, float w, float h,
        float scale, float value, float step)
    {
        var ui = _ui!;
        const float arrow = OriginalSurveyorSlider97f11.Arrow;
        float stepSize = arrow * scale;
        float middle = y + h / 2f;
        float textureTop = middle - stepSize / 2f;
        float width = w / scale;
        float thumb = OriginalSurveyorSlider97f11.Thumb(0f, width, value);
        ui.Rect(x + stepSize / 4f, textureTop, w - stepSize / 2f, stepSize, new(.2f, .2f, .2f, .65f));
        if (step > 0f)
        {
            for (float tick = 0f; tick <= 1f + step * .5f; tick += step)
            {
                float grey = tick < value ? 1f : .4f;
                ui.Rect(x + (20f + (width - 40f) * tick) * scale, middle - 8f * scale,
                    scale, 4f * scale, new(grey, grey, grey, 1f));
            }
        }

        bool active = _svDialogDrag96 == "slider:" + key;
        float pointer = UiPointer.X - x;
        bool inRow = UiPointer.Y >= y && UiPointer.Y < y + h && pointer >= 0 && pointer < w;
        string less = active && inRow && pointer < stepSize ? "on" : "off";
        string more = active && inRow && pointer > w - stepSize ? "on" : "off";
        DriverImage($"hud_settings_slider_arrowup_{less}_horizontal.png", x - stepSize / 4f,
            textureTop, stepSize, stepSize, Vector4.One);
        DriverImage($"hud_settings_slider_arrowdown_{more}_horizontal.png", x + w - .75f * stepSize,
            textureTop, stepSize, stepSize, Vector4.One);
        DriverImage("hud_settings_slider_scrollbar.png", x + thumb * scale - stepSize / 2f,
            textureTop, stepSize, stepSize, Vector4.One);
    }
}
#endif
