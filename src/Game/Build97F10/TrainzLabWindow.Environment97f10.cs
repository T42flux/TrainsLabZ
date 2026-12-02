#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

/// <summary>build97-fix10 Surveyor Environment window vs the original (Surveyor-reference/Environment IMG_20261020_2038xx,
/// Surveyor/EditWorld.txt):
/// - elements inside a pane are pane-relative (pane at 38,3 beside the 32-wide tabs); the port placed them relative to the
///   dialog, so the add/move/delete key buttons sat on the tab strip and the clock 38 units left;
/// - the pane's frame (EditWorld static texture 7000 over the pane rectangle) is drawn;
/// - the time clock uses its own texture 6275 (24-hour face: 24 at the top, 12 at the bottom) - the port drew the compass
///   (6249) - with a black hour hand and hub, and green marks on a faint outer ring at the route's diurnal key times
///   (the original's 7 marks: 5.1, 6.0, 6.5, 12, 18, 18.7, 19.1 h in the recording; the port draws the open route's
///   authored GND diurnal keys from NativeWorldEnvironment111, e.g. Rosworth 5.28, 6.24, 6.72, 12, 18 ...);
/// - the red/green/blue lighting dials carry their "swatch" colour as a rim (EditWorld swatch 1,0,0 / 0,1,0 / 0,0,1);
/// - the "colors" box shows the route's sky texture (Sky page 100x100; Lighting page as a square) and, on the wider
///   Lighting box, three swatches: the sampled directional light, ambient light and fog colours at the clock time. Which
///   three colours the original swatches show is not decoded (recording: cream, white, teal) - recorded as unknown.</summary>
public sealed partial class TrainzLabWindow
{
    private static readonly Vector4 ClockHand97f10 = new(.08f, .08f, .08f, 1f);
    private UiImage? _skyPreview97f10; private string? _skyPreviewPath97f10;
    internal bool DateShort97f10;
    /// <summary>The original World origin buttons (Surveyor/GUI world_O*.tga): 6355 add/move, 6356 find, 6357 edit.</summary>
    private UiImage? WorldOriginArt97f10(int texture, bool on) => texture switch
    {
        6355 => _ui!.Res97f10(on ? "sv97f10_worldO_on.png" : "sv97f10_worldO_off.png"),
        6356 => _ui!.Res97f10(on ? "sv97f10_worldO_fnd_on.png" : "sv97f10_worldO_fnd_off.png"),
        6357 => _ui!.Res97f10(on ? "sv97f10_worldO_ed_on.png" : "sv97f10_worldO_ed_off.png"),
        _ => null
    };

    /// <summary>Pane-relative offset for an element of a paned dialog (EditWorld).</summary>
    private static Vector2 PaneOffset97f10(SurveyorDialogDefinition96 def, SurveyorDialogElement96 e)
    {
        if (e.Pane == 0 || e.Kind == "pane") return Vector2.Zero;
        foreach (var p in def.Elements) if (p.Kind == "pane" && p.Pane == e.Pane) return new Vector2(p.X, p.Y);
        return Vector2.Zero;
    }

    private void Disc97f10(Vector2 centre, float radius, Vector4 colour, int segments = 36)
    {
        var ui = _ui!;
        for (int i = 0; i < segments; i++)
        {
            float a0 = i * MathF.Tau / segments, a1 = (i + 1) * MathF.Tau / segments;
            ui.Triangle(centre, centre + new Vector2(MathF.Sin(a0), -MathF.Cos(a0)) * radius, centre + new Vector2(MathF.Sin(a1), -MathF.Cos(a1)) * radius, colour);
        }
    }

    /// <summary>The original 24-hour clock (TIME 0..1 = hours/24, 24 at the top).</summary>
    private void DrawEnvironmentClock97f10(SvDialog96 dialog, float x, float y, float w, float h, float value, float k, float ts)
    {
        var ui = _ui!; var c = new Vector2(x + w / 2, y + h / 2); float r = MathF.Min(w, h) / 2;
        // faint outer ring and the route's diurnal keys on it
        float ring = r * 1.2f;
        for (int i = 0; i < 72; i++)
        {
            float a0 = i * MathF.Tau / 72, a1 = (i + 1) * MathF.Tau / 72;
            SurveyorLine96(c + new Vector2(MathF.Sin(a0), -MathF.Cos(a0)) * ring, c + new Vector2(MathF.Sin(a1), -MathF.Cos(a1)) * ring, MathF.Max(1f, .6f * k), new Vector4(.55f, .62f, .68f, .55f));
        }
        if (dialog.Lighting97f11 is { } lighting)
            for (int i = 0; i < lighting.Keys.Length; i++)
            {
                float a = SurveyorLighting97f11.ClockFraction(lighting.Keys[i][0]) * MathF.Tau;
                var p = c + new Vector2(MathF.Sin(a), -MathF.Cos(a)) * ring;
                // Build 98: the original keys are LED marks (the IDial mark-on art of -1:6249, 6 x 6 units as EditWorld's
                // clock "marks 7,29,6,6"); the selected key keeps the port's highlight.
                if (i != lighting.Selected && OriginalSurveyorDialAsset97f11("sv97dial:mark-on") is { } led98)
                    ui.Image(led98, p.X - 3 * k, p.Y - 3 * k, 6 * k, 6 * k, Vector4.One);
                else
                {
                    Disc97f10(p, 3.6f * k, new Vector4(.06f, .22f, .06f, 1f), 16);
                    Disc97f10(p, 2.7f * k, i == lighting.Selected ? new Vector4(.95f, .86f, .36f, 1f) : new Vector4(.25f, .72f, .25f, 1f), 16);
                }
            }
        if (ui.Res97f10("sv97f10_clock.png") is { } face) ui.Image(face, x, y, w, h, Vector4.One);
        else DriverImage("hud_sv93_compass_dial.png", x, y, w, h);
        float hand = value * MathF.Tau; var dir = new Vector2(MathF.Sin(hand), -MathF.Cos(hand));
        SurveyorLine96(c - dir * r * .08f, c + dir * r * .58f, 4.2f * k, ClockHand97f10);
        Disc97f10(c, 5.5f * k, ClockHand97f10, 20);
        // Build 98 (user, 28 Nov): no time readout on the face, as on the original (IMG_20261020_203830).
    }

    /// <summary>The coloured rim of a lighting dial (EditWorld "swatch").</summary>
    private void DialSwatch97f10(string key, float x, float y, float w, float h, float value)
    {
        Vector3? swatch = key switch { "FRED" => new Vector3(1, 0, 0), "FGRE" => new Vector3(0, 1, 0), "FBLU" => new Vector3(0, 0, 1), _ => null };
        if (swatch is not { } s) return;
        float level = .1f + .22f * Math.Clamp(value, 0f, 1f); // recorded rims are dark (about 100,15,15 for red)
        Disc97f10(new Vector2(x + w / 2, y + h / 2), MathF.Min(w, h) * .5f, new Vector4(s * level + new Vector3(.03f), 1f));
    }

    /// <summary>The "colors" box: the route's sky texture (+ three lighting swatches on the Lighting page).</summary>
    private bool DrawEnvironmentColors97f10(SvDialog96 dialog, float x, float y, float w, float h, float k)
    {
        var ui = _ui!;
        if (_renderer?.SkyPreviewPath97f10() is not { } path) return false;
        if (_skyPreviewPath97f10 != path)
        {
            _skyPreview97f10 = null; _skyPreviewPath97f10 = path;
            try { _skyPreview97f10 = ui.Load(path); } catch (Exception error) when (error is System.IO.IOException or InvalidOperationException or ArgumentException) { _skyPreview97f10 = null; }
        }
        if (_skyPreview97f10 is not { } sky) return false;
        bool lighting = w > h * 1.3f;
        float side = lighting ? 100 * k : MathF.Min(w, h);
        NativeWell(x - 1 * k, y - 1 * k, side + 2 * k, side + 2 * k, k);
        ui.Image(sky, x, y, side, side, Vector4.One);
        if (!lighting || _renderer?.EnvironmentMap97f10 is not { } map) return true;
        double hours = dialog.Values.GetValueOrDefault("TIME", .5f) * 24d;
        NativeWorldEnvironmentSample111 sample;
        try { sample = NativeWorldEnvironment111.SampleLighting97f11(map, hours, lightingKeys: dialog.Lighting97f11?.Keys,
            latitude: _renderer?.PreparedWorldEnvironment98?.Latitude); }
        catch (System.IO.InvalidDataException) { return true; }
        float sx = x + 110 * k, sw = 40 * k;
        void Swatch(float top, float height, Vector3 colour)
        {
            ui.Rect(sx - 1 * k, top - 1 * k, sw + 2 * k, height + 2 * k, new Vector4(.06f, .1f, .13f, 1));
            ui.Rect(sx, top, sw, height, new Vector4(Vector3.Clamp(colour, Vector3.Zero, Vector3.One), 1));
        }
        Swatch(y, 18 * k, sample.SecondPacket);
        Swatch(y + 27 * k, 18 * k, sample.FirstPacket);
        Swatch(y + 55 * k, 45 * k, dialog.Lighting97f11?.WaterColour ?? Vector3.Zero);
        if (dialog.Lighting97f11?.Swatch is >= 1 and <= 6)
        {
            int selection = dialog.Lighting97f11.Swatch;
            float left = selection <= 3 ? x : sx, width = selection <= 3 ? side : sw;
            float top = y + (selection switch { 2 => 50, 3 => 90, 5 => 27, 6 => 55, _ => 0 }) * k;
            float height = (selection switch { 1 => 50, 2 => 40, 3 => 10, 6 => 45, _ => 18 }) * k;
            var border = Vector4.One;
            ui.Rect(left, top, width, k, border);
            ui.Rect(left, top + height - k, width, k, border);
            ui.Rect(left, top, k, height, border);
            ui.Rect(left + width - k, top, k, height, border);
        }
        return true;
    }
}

public sealed partial class Renderer
{
    /// <summary>build97-fix10: the open route's environment id (Surveyor Environment clock keys).</summary>
    internal string? EnvironmentMap97f10 => _worldEnvironmentMap111;
    /// <summary>build97-fix10: file of the open route's normal sky texture (Surveyor Environment "colors" box).</summary>
    internal string? SkyPreviewPath97f10()
    {
        return ResolveSkyTextures97f11() is { } textures && _weatherTextures113.TryGetValue(textures.Normal, out var texture)
            ? texture.Path : null;
    }
}
#endif
