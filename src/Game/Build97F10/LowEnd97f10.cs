using System;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>build97-fix10 (user: "add original lod and loading ect, as a tickbox for low end device loader"). Video settings
/// "Low-end device mode" (off by default, saved with the other settings; takes effect for the next route load):
///  - original vehicle LOD: each LM vehicle draws the level the original's Jet::ObjectLOD rule selects (decoded in 97-fix9,
///    Scene.VehicleLod97f9: (radius + 5 m) / (half screen / focal x depth), hysteresis 0.01). Off = the full-detail level
///    only (the port drew BOTH levels of the NOD wagons on top of each other before);
///  - lighter loading: scenery/vehicle/terrain textures of 256 px and more are loaded at half size (a quarter of the GPU
///    memory and upload time), and the existing Scenery detail Low / Track detail Medium levels are used (shorter scenery
///    and track drawing ranges, earlier tree thinning, small far objects skipped).
/// Every other setting stays as chosen; nothing is removed.</summary>
public static class LowEnd97f10
{
    /// <summary>Set from ShellSettings.LowEndDevice97f10 whenever settings are applied.</summary>
    public static volatile bool Enabled;

    /// <summary>Half-size RGBA8 copy (2x2 box filter) when low-end mode is on and the image is at least 256 x 256 with even
    /// sides; otherwise the input unchanged.</summary>
    public static (int Width, int Height, byte[] Rgba) Downsample(int width, int height, byte[] rgba)
    {
        if (!Enabled || width < 256 || height < 256 || (width & 1) != 0 || (height & 1) != 0 || rgba.Length < width * height * 4)
            return (width, height, rgba);
        int w = width / 2, h = height / 2;
        var output = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int r0 = (2 * y) * width * 4, r1 = r0 + width * 4, o = y * w * 4;
            for (int x = 0; x < w; x++, o += 4)
            {
                int a = r0 + x * 8, b = r1 + x * 8;
                for (int c = 0; c < 4; c++)
                    output[o + c] = (byte)((rgba[a + c] + rgba[a + 4 + c] + rgba[b + c] + rgba[b + 4 + c] + 2) >> 2);
            }
        }
        return (w, h, output);
    }
}

public sealed partial class TrainzLabWindow
{
    private void ToggleLowEnd97f10()
    {
        _shellSettings.LowEndDevice97f10 = !_shellSettings.LowEndDevice97f10;
        ApplyShellSettings();
        _shellMessage = _shellSettings.LowEndDevice97f10
            ? "Low-end device mode on: original LOD and lighter loading from the next route load."
            : "Low-end device mode off (full detail from the next route load).";
    }
}
