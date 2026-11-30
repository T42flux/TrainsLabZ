namespace TrainzLab.Engine;

/// <summary>build97-fix13 (user 24 Nov 2026: "these little black lines in routes menu, saved sessions ... need removing").
/// UI images were sampled with GL's default REPEAT wrap. The eight browser_info_border_* pieces that frame the Routes,
/// Sessions and Saved Sessions lists (and the route/session info boxes) are 16x16 images whose inner edge is the panel
/// colour and whose outer edge is transparent: with REPEAT, bilinear filtering at each piece's inner edge blended in the
/// transparent opposite edge, so the dark page showed through as thin lines inside every panel (measured on the 3020x1440
/// captures, fix13-base-menu-capture). The browser page art (borders, menu tiles, buttons) and the native list scrollbar
/// and arrows are now clamped like the Fix 10 dialog and button atlases. No browser image is drawn tiled (every
/// ImageRegion samples inside its image), so only those edge seams change.</summary>
public sealed partial class UiBatch
{
    internal static bool ClampBrowserArt97f13(string file)
        => file.StartsWith("browser_", StringComparison.OrdinalIgnoreCase) ||
           file.StartsWith("hud_native_", StringComparison.OrdinalIgnoreCase);
}
