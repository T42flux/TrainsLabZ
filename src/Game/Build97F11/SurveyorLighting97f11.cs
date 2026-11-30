using OpenTK.Mathematics;

namespace TrainzLab.Engine;

internal static class SurveyorLighting97f11
{
    // World stores at most 32 rows of 0x68 bytes between +0x1f8 and +0xef8.
    internal const int MaxKeys = 32;
    internal const int RowSize = 26;
    internal const int Trs22RowSize = 28;
    internal static float Phase(double hours) => (float)((EnvironmentClock.Wrap(hours) / 24d + .5d) % 1d);
    internal static float ClockFraction(float phase) => (phase + .5f) % 1f;
    // ang1gs 0x211964 stores the literal at 0x21216c. FXEnvironmental at
    // 0x26cd98 multiplies the frame delta, adds the phase, and calls fmodf.
    internal static float AdvanceDiurnal(float phase, float seconds) => (phase + seconds * .03f) % 1f;

    // ANG1 IColors at 0x7037b0 and the TRS22 sampler at 0xf27430 read
    // the same first two RGB packets and three final RGBA groups.
    internal static int Channel(int selection, int rowSize) => selection switch
    {
        1 => rowSize - 12, 2 => rowSize - 8, 3 => rowSize - 4,
        4 => 5, 5 => 1, _ => -1,
    };

    internal static bool Valid(float[][] rows)
    {
        if (rows.Length is < 1 or > MaxKeys || rows[0] is null) return false;
        int rowSize = rows[0].Length;
        if (rowSize is not (RowSize or Trs22RowSize)) return false;
        var phases = new HashSet<float>();
        int wraps = 0;
        foreach (var row in rows)
        {
            if (row is null || row.Length != rowSize || row.Any(value => !float.IsFinite(value)) || row[0] < 0f || row[0] >= 1f || !phases.Add(row[0]))
                return false;
        }
        for (int i = 0; i < rows.Length; i++)
            if (rows[i][0] > rows[(i + 1) % rows.Length][0]) wraps++;
        return wraps <= 1;
    }

    internal static float[] At(float[][] keys, float phase)
    {
        NativeWorldEnvironment111.Bracket97f11(keys, phase, out var a, out var b, out float t);
        if (phase == a[0]) return (float[])a.Clone();
        if (phase == b[0]) return (float[])b.Clone();
        var row = new float[a.Length];
        row[0] = phase;
        for (int i = 1; i < row.Length; i++) row[i] = a[i] + t * (b[i] - a[i]);
        return row;
    }

    internal static float[][] Replace(float[][] keys, int selected, float[]? row)
    {
        var result = keys.Where((_, i) => i != selected);
        if (row is not null) result = result.Append(row);
        // Authored rows can start anywhere on the cycle. Retain that origin
        // so an edit on another key leaves the unchanged rows in source order.
        float pivot = selected == 0 ? row?[0] ?? keys[1][0] : keys[0][0];
        return result.OrderBy(key => key[0] < pivot).ThenBy(key => key[0]).ToArray();
    }
}

#if TRAINZLAB_SURVEYOR_90S1
public sealed partial class TrainzLabWindow
{
    private static readonly string[] LightingDials97f11 = ["FRED", "FGRE", "FBLU"];

    private float? AdvanceSurveyorDiurnal97f11(float seconds)
    {
        if (_svDialog96 is not { Lighting97f11: { } lighting } dialog || !dialog.On.Contains("DIUR"))
            return null;
        float phase = lighting.DiurnalPhase ?? SurveyorLighting97f11.Phase(dialog.Values["TIME"] * 24d);
        float next = SurveyorLighting97f11.AdvanceDiurnal(phase, seconds);
        lighting.DiurnalPhase = next;
        dialog.Values["TIME"] = SurveyorLighting97f11.ClockFraction(next);
        return next;
    }

    private sealed class LightingEdit97f11(float[][] original, float[][]? edited, float[]? water, Vector3 originalWater)
    {
        internal float[][] Keys = edited ?? original;
        internal bool KeysChanged = edited is not null;
        internal int Selected = -1;
        internal int Swatch;
        internal bool Moving;
        internal float? DiurnalPhase;
        internal float[]? Water = water;
        internal Vector3 WaterColour => Water is { } value ? new(value[0], value[1], value[2]) : originalWater;
        private int ColorChannel => SurveyorLighting97f11.Channel(Swatch, Keys[0].Length);
        internal bool DialsEnabled => Swatch == 6 || Selected >= 0 && ColorChannel >= 0;

        internal void Choose(SvDialog96 dialog, int selection)
        {
            if (selection != 6 && Selected < 0) return;
            Swatch = selection;
            if (selection == 6) Selected = -1;
            SyncDials(dialog);
        }

        internal void SyncDials(SvDialog96 dialog)
        {
            int channel = ColorChannel;
            Vector3 colour = Swatch == 6 ? WaterColour : DialsEnabled
                ? new(Keys[Selected][channel], Keys[Selected][channel + 1], Keys[Selected][channel + 2]) : Vector3.Zero;
            for (int i = 0; i < LightingDials97f11.Length; i++) dialog.Values[LightingDials97f11[i]] = colour[i];
        }

        internal void ChangeDial(int component, float value)
        {
            if (!DialsEnabled) return;
            if (Swatch == 6)
            {
                var colour = WaterColour;
                colour[component] = value;
                Water = [colour.X, colour.Y, colour.Z];
                return;
            }
            var row = (float[])Keys[Selected].Clone();
            row[ColorChannel + component] = value;
            Keys = SurveyorLighting97f11.Replace(Keys, Selected, row);
            KeysChanged = true;
        }

        internal void UpdateClock(SvDialog96 dialog, Vector2 pointer, Vector4 box, bool pressed)
        {
            Vector2 centre = new(box.X + box.Z / 2, box.Y + box.W / 2);
            Vector2 offset = pointer - centre;
            float radius = MathF.Min(box.Z, box.W) / 2;
            float angle = MathF.Atan2(offset.X, -offset.Y);
            float clock = (angle / MathF.Tau + 1f) % 1f;
            float phase = SurveyorLighting97f11.Phase(clock * 24d);
            int hit = -1;
            if (pressed)
            {
                Moving = false;
                float best = 6 * dialog.K;
                for (int i = 0; i < Keys.Length; i++)
                {
                    float mark = SurveyorLighting97f11.ClockFraction(Keys[i][0]) * MathF.Tau;
                    var location = new Vector2(MathF.Sin(mark), -MathF.Cos(mark)) * (radius * 1.2f);
                    float distance = (offset - location).Length;
                    if (distance < best) { best = distance; hit = i; }
                }

                if (dialog.On.Contains("CL_D"))
                {
                    if (hit >= 0 && Keys.Length > 1)
                    {
                        Keys = SurveyorLighting97f11.Replace(Keys, hit, null);
                        KeysChanged = true;
                        Selected = -1;
                        Swatch = 0;
                        SyncDials(dialog);
                        dialog.Commands["TIME:change"]();
                    }
                    return;
                }

                if (dialog.On.Contains("CL_A") && hit < 0 && Keys.Length < SurveyorLighting97f11.MaxKeys)
                {
                    if (!Keys.Any(row => row[0] == phase))
                    {
                        var newKey = SurveyorLighting97f11.At(Keys, phase);
                        Keys = SurveyorLighting97f11.Replace(Keys, -1, newKey);
                        KeysChanged = true;
                        hit = Array.IndexOf(Keys, newKey);
                    }
                }

                Selected = hit;
                Moving = hit >= 0 && dialog.On.Contains("CL_M");
                Swatch = hit >= 0 ? (Swatch is >= 1 and <= 5 ? Swatch : 3) : 0;
                SyncDials(dialog);
            }

            if (Moving && !pressed && !Keys.Where((_, index) => index != Selected).Any(row => row[0] == phase))
            {
                var moved = (float[])Keys[Selected].Clone();
                moved[0] = phase;
                Keys = SurveyorLighting97f11.Replace(Keys, Selected, moved);
                Selected = Array.IndexOf(Keys, moved);
                KeysChanged = true;
            }

            if (Selected >= 0 && !Moving) clock = SurveyorLighting97f11.ClockFraction(Keys[Selected][0]);
            if (!pressed && !Moving && Selected >= 0) return;
            if (!KeysChanged && dialog.Values.GetValueOrDefault("TIME") == clock) return;
            dialog.Values["TIME"] = clock;
            dialog.Commands["TIME:change"]();
        }
    }
}
#endif
