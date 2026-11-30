using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>build94 (user, 10 Nov 2026) window-side additions:
/// - Surveyor opens beside the railway at a modest height instead of ~800 m up in fog.
/// - Surveyor Paint palette shows texture thumbnails (made from the loaded ground textures).
/// - Surveyor draws the 10 m tile grid over the terrain while Topology/Paint is open.
/// - Video settings: Scenery detail and Track detail (Low/Medium/High) for slower phones.</summary>
public sealed partial class TrainzLabWindow
{
    /// <summary>Called from SetShellState: editor-only markers and the grid belong to the Surveyor.</summary>
    private void ShellStateChanged94(ShellStateKind next)
    {
        Scene.EditorMarkersVisible94 = next == ShellStateKind.Surveyor;
        if (next != ShellStateKind.Surveyor) Renderer.SurveyorGrid94 = false;
    }

#if TRAINZLAB_SURVEYOR_90S1
    private void PlaceSurveyorStartCamera94()
    {
        if (_scene is null || _camera is null) return;
        Vector3? target = null;
        // A track mark sits beside the railway at a named place on every route.
        foreach (var batch in _scene.SceneryBatches)
            if (batch.Count > 0 && Scene.IsEditorMarker94(batch)) { target = batch.Models[0].ExtractTranslation(); break; }
        if (target is null)
        {
            var c = _scene.TerrainCentre;
            float y = TerrainHeightAt(c.X, c.Z) ?? c.Y;
            target = new Vector3(c.X, y, c.Z);
        }
        var t = target.Value;
        var eye = t + new Vector3(-70f, 55f, -70f);
        if (TerrainHeightAt(eye.X, eye.Z) is float ground && eye.Y < ground + 35f) eye.Y = ground + 35f;
        _camera.Position = eye;
        _camera.LookAt(t);
    }

    // ---- Paint palette thumbnails ---------------------------------------------------------
    private readonly Dictionary<string, UiImage?> _surveyorThumbs94 = new(StringComparer.Ordinal);
    private UiImage? SurveyorThumb94(string name)
    {
        if (!name.StartsWith("sv94g:", StringComparison.Ordinal)) return null;
        if (_surveyorThumbs94.TryGetValue(name, out var cached)) return cached;
        UiImage? made = null;
        try { made = MakeGroundThumb94(name); }
        catch (Exception error) { DebugLog.Add(DebugSeverity.Warning, "surveyor", "Paint thumbnail unavailable: " + error.Message); }
        _surveyorThumbs94[name] = made;
        return made;
    }
    private bool SurveyorThumbAvailable94(string name) => SurveyorThumb94(name) is not null;
    private UiImage? MakeGroundThumb94(string name)
    {
        if (_scene is null || _surveyorEditor90 is not { } editor) return null;
        string key = name["sv94g:".Length..];
        var kuid = editor.GroundPalette18.FirstOrDefault(k => k.ToString() == key);
        if (kuid.ToString() != key) return null;
        if (editor.GroundTexturePath94(kuid) is not { } path || !_scene.Assets.Textures.TryGetValue(path, out var image)) return null;
        bool resident = image.CpuPixelsResident922;
        byte[] rgba = image.Rgba;
        if (rgba.Length != image.Width * image.Height * 4) return null;
        const int size = 64;
        var thumb = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Box filter over the source texels covered by this thumbnail texel.
                int x0 = x * image.Width / size, x1 = Math.Max(x0 + 1, (x + 1) * image.Width / size);
                int y0 = y * image.Height / size, y1 = Math.Max(y0 + 1, (y + 1) * image.Height / size);
                int r = 0, g = 0, b = 0, n = 0;
                for (int sy = y0; sy < y1; sy += Math.Max(1, (y1 - y0) / 4))
                    for (int sx = x0; sx < x1; sx += Math.Max(1, (x1 - x0) / 4))
                    {
                        int o = (sy * image.Width + sx) * 4;
                        r += rgba[o]; g += rgba[o + 1]; b += rgba[o + 2]; n++;
                    }
                int d = (y * size + x) * 4;
                thumb[d] = (byte)(r / n); thumb[d + 1] = (byte)(g / n); thumb[d + 2] = (byte)(b / n); thumb[d + 3] = 255;
            }
        if (!resident) image.ReleaseReconstructiblePixels922();
        int tex = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, tex);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, size, size, 0, PixelFormat.Rgba, PixelType.UnsignedByte, thumb);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        return new UiImage(tex, size, size, "memory:" + name);
    }
#endif

    // ---- Video settings: scenery / track detail ----------------------------------------------
    private static readonly string[] DetailNames94 = { "Low", "Medium", "High" };
    private void ApplyDetail94()
    {
        // build97-fix10: Low-end device mode = Scenery detail Low, Track detail Medium on every platform
        LowEnd97f10.Enabled = _shellSettings.LowEndDevice97f10;
        if (_shellSettings.LowEndDevice97f10) { Renderer.SetDetail94(0, 1); return; }
        // build94-fix1 (user): on phones both rows are hidden and follow the draw distance: Scenery detail Medium up to
        // 1000 m and High above; Track detail Medium up to 2500 m and High above. Desktop keeps the chosen levels.
        if (ShellSettings.MobileDisplayPolicy)
        {
            float distance = ShellSettings.MobileDrawDistance(_shellSettings.RenderChunkDistanceMetres);
            Renderer.SetDetail94(distance <= 1000f ? 1 : 2, distance <= 2500f ? 1 : 2);
            return;
        }
        Renderer.SetDetail94(_shellSettings.SceneryDetail94, _shellSettings.TrackDetail94);
    }
    private void CycleDetail94(bool track)
    {
        if (track) _shellSettings.TrackDetail94 = (_shellSettings.TrackDetail94 + 2) % 3;
        else _shellSettings.SceneryDetail94 = (_shellSettings.SceneryDetail94 + 2) % 3;
        ApplyShellSettings();
    }
    private const float DetailRowY94 = 448f, DetailRowStep94 = 30f;
    private void LayoutDetail94(float w, float h)
    {
        if (ShellSettings.MobileDisplayPolicy) return;
        for (int i = 0; i < 2; i++)
        {
            bool track = i == 1;
            var p = SettingsSourceTextPoint(w, h, 418, DetailRowY94 + i * DetailRowStep94);
            DriverButton(track ? "settings-detail94-track" : "settings-detail94-scenery", "", p.X, p.Y, 430 * p.Density, 26 * p.Density, () => CycleDetail94(track));
        }
    }
    private void DrawDetail94(float w, float h)
    {
        if (ShellSettings.MobileDisplayPolicy) return;
        for (int i = 0; i < 2; i++)
        {
            bool track = i == 1;
            int level = Math.Clamp(track ? _shellSettings.TrackDetail94 : _shellSettings.SceneryDetail94, 0, 2);
            var label = SettingsSourceTextPoint(w, h, 418, DetailRowY94 + i * DetailRowStep94 + 4);
            string text = track ? "Track detail" : "Scenery detail";
            _ui!.AndroidText(label.X, label.Y, text, Vector4.One, label.Density, 1, 1, 0x101u); _settingsTextDrawn.Add(text);
            var value = SettingsSourceTextPoint(w, h, 652, DetailRowY94 + i * DetailRowStep94 + 4);
            string shown = "< " + DetailNames94[level] + " >";
            _ui.AndroidText(value.X, value.Y, shown, new Vector4(.95f, .78f, .36f, 1), value.Density, 1, 1, 0x101u); _settingsTextDrawn.Add(shown);
        }
    }
}
