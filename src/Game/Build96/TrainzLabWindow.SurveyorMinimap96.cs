#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

/// <summary>build96: the per-board 64x64 minimap tiles of the ground file (drawn by the Map and the Surveyor Mini Map) are
/// redrawn for every board whose heights, paint or water changed, when the route is saved: ground texture colour
/// (average of the texture) with hill shading from the north-west, water in blue.</summary>
public sealed partial class TrainzLabWindow
{
    private readonly Dictionary<SurveyorNativeKuid, Vector3> _svGroundColours96 = new();
    private static readonly Vector3 SvDefaultGround96 = new(.45f, .5f, .35f);

    private void RefreshSurveyorMinimaps96()
    {
        _surveyorEditor90?.BindMinimapRenderer98(RenderSurveyorMinimap96);
    }

    private Vector3 SurveyorGroundColour96(SurveyorNativeKuid? key)
    {
        if (key is not { } k) return SvDefaultGround96;
        if (_scene?.Assets.LocalAddons98.ClassicGround98.GetValueOrDefault(k).Minimap is { } authoredColour)
            return authoredColour;
        if (_svGroundColours96.TryGetValue(k, out var colour)) return colour;
        colour = SvDefaultGround96;
        try
        {
            if (_surveyorEditor90?.GroundTexturePath94(k) is { Length: > 0 } path && _scene is not null && _scene.Assets.Textures.TryGetValue(path, out var image))
            {
                bool resident = image.CpuPixelsResident922; byte[] rgba = image.Rgba;
                int count = image.Width * image.Height;
                if (count > 0 && rgba.Length == count * 4)
                {
                    long r = 0, g = 0, b = 0, n = 0; int step = Math.Max(1, count / 4096);
                    for (int i = 0; i < count; i += step) { r += rgba[i * 4]; g += rgba[i * 4 + 1]; b += rgba[i * 4 + 2]; n++; }
                    colour = new Vector3(r, g, b) / (255f * n);
                }
                if (!resident) image.ReleaseReconstructiblePixels922();
            }
        }
        catch (Exception error) when (error is InvalidOperationException or InvalidDataException or KeyNotFoundException) { }
        _svGroundColours96[k] = colour; return colour;
    }

    /// <summary>64x64 BGR565, row 0 = north edge, 11.25 m per pixel.</summary>
    private ushort[] RenderSurveyorMinimap96(byte[] ground, SurveyorGndFast96.Board board)
    {
        var pixels = new ushort[64 * 64];
        var water = SurveyorGndFast96.Water(ground, board);
        var palette = board.Palette.Select(SurveyorGroundColour96).ToArray();
        var waterColour = new Vector3(.16f, .3f, .46f);
        for (int row = 0; row < 64; row++)
            for (int col = 0; col < 64; col++)
            {
                float fx = 2 + (col + .5f) * 72f / 64f, fy = 2 + (63 - row + .5f) * 72f / 64f;
                int px = Math.Clamp((int)MathF.Round(fx), 1, 74), py = Math.Clamp((int)MathF.Round(fy), 1, 74);
                float h = board.Height(px, py);
                float dx = board.Height(px + 1, py) - board.Height(px - 1, py), dy = board.Height(px, py + 1) - board.Height(px, py - 1);
                float shade = Math.Clamp(1f + (dy - dx) * .025f, .6f, 1.3f);
                int slot = board.Dominant[py * 76 + px];
                var colour = (slot < palette.Length ? palette[slot] : SvDefaultGround96) * shade;
                int wx = Math.Clamp((int)((fx - 2) * .5f), 0, 35), wy = Math.Clamp((int)((fy - 2) * .5f), 0, 35);
                if (water.TryGetValue(((short)wx, (short)wy), out float level) && level > h) colour = waterColour;
                pixels[row * 64 + col] = SurveyorGndFast96.Bgr565(colour.X, colour.Y, colour.Z);
            }
        return pixels;
    }
}
#endif
