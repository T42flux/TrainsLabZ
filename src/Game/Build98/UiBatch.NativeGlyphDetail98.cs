using OpenTK.Graphics.OpenGL4;

namespace TrainzLab.Engine;

internal readonly record struct NativeGlyphFiles98(string? Atlas, string? Metrics, string? DetailAtlas, bool Native)
{
    internal const int OutlineDensity = 4;
    private const string NativeFace = "hud_android_native_skia14";
    private const string CompatibilityFace = "hud_android_font";
    private const string Outlines = "hud_android_native_hd98.png";

    internal static NativeGlyphFiles98 Find(string? assetRoot, string executableRoot)
    {
        var roots = new[] { assetRoot, executableRoot };
        foreach (string face in new[] { NativeFace, CompatibilityFace })
            foreach (string? root in roots)
            {
                if (string.IsNullOrEmpty(root)) continue;
                string ui = Path.Combine(root, "ui");
                string atlas = Path.Combine(ui, face + ".png");
                string metrics = Path.Combine(ui, face + ".json");
                if (!File.Exists(atlas) || !File.Exists(metrics)) continue;
                bool native = face == NativeFace;
                string detail = Path.Combine(ui, Outlines);
                return new(atlas, metrics, native && File.Exists(detail) ? detail : null, native);
            }
        return default;
    }

    internal static bool Magnifies(float density, float batchScale, float scaleX, float scaleY,
        int projectionWidth, int projectionHeight, int rasterWidth, int rasterHeight) =>
        density * batchScale * scaleX * rasterWidth > projectionWidth ||
        density * batchScale * scaleY * rasterHeight > projectionHeight;
}

public sealed partial class UiBatch
{
#if !TRAINZLAB_ANDROID
    private readonly string? _desktopNativeGlyphFile98;
#endif
    private UiImage? _nativeGlyphDetail98;
    internal bool NativeGlyphDetailReady98 => _nativeGlyphDetail98 is not null;

    private UiImage? NativeGlyphDetail98()
    {
        if (_nativeGlyphDetail98 is { } cached) return cached;
#if TRAINZLAB_ANDROID
        return _nativeGlyphDetail98 = RasterizeNativeFontMobile98();
#else
        if (_desktopNativeGlyphFile98 is not { } file) return null;
        var image = Load(file);
        if (image.Width != 256 * NativeGlyphFiles98.OutlineDensity || image.Height != 192 * NativeGlyphFiles98.OutlineDensity)
            throw new InvalidDataException("Native glyph outline atlas has a different cell layout.");
        GL.BindTexture(TextureTarget.Texture2D, image.Handle);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        MipFont97f9();
        return _nativeGlyphDetail98 = image;
#endif
    }
}
