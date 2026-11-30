#if TRAINZLAB_ANDROID
using OpenTK.Graphics.OpenGL4;
using Bitmap = global::Android.Graphics.Bitmap;
using Canvas = global::Android.Graphics.Canvas;
using Color = global::Android.Graphics.Color;
using Paint = global::Android.Graphics.Paint;
using Typeface = global::Android.Graphics.Typeface;

namespace TrainzLab.Engine;

public sealed partial class UiBatch
{
    private UiImage RasterizeNativeFontMobile98()
    {
        const int density = NativeGlyphFiles98.OutlineDensity;
        const int width = 256 * density, height = 192 * density;
        using var glyphAtlas = Bitmap.CreateBitmap(width, height, Bitmap.Config.Argb8888!);
        using var canvas = new Canvas(glyphAtlas);
        using var paint = new Paint
        {
            TextSize = 14f * density,
            AntiAlias = true,
            Color = Color.White,
            TextAlign = Paint.Align.Left
        };
        paint.SetTypeface(Typeface.SansSerif);

        // Original DEX renderGlyph (383) draws SANS_SERIF from x=0 at
        // height minus the font descent. Preserve the original glyph canvas,
        // clipping, advances and whitespace, and rasterize the mask at 4x.
        float baseline = 16 * density - paint.Descent();
        for (int glyph = 33; glyph < 127; glyph++)
        {
            int x = (glyph % 16 * 16 + 1) * density;
            int y = (glyph / 16 * 24 + 1) * density;
            canvas.Save();
            canvas.ClipRect(x, y, x + (_androidAdvances[glyph] + 1) * density, y + 16 * density);
            canvas.DrawText(((char)glyph).ToString(), x, y + baseline, paint);
            canvas.Restore();
        }

        var argb = new int[width * height];
        glyphAtlas.GetPixels(argb, 0, width, 0, 0, width, height);
        var rgba = new byte[argb.Length * 4];
        for (int i = 0; i < argb.Length; i++)
        {
            int offset = i * 4;
            rgba[offset] = rgba[offset + 1] = rgba[offset + 2] = 255;
            rgba[offset + 3] = (byte)((uint)argb[i] >> 24);
        }

        int texture = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, texture);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8,
            width, height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, rgba);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        MipFont97f9();
        var atlas = new UiImage(texture, width, height, "android:native-font-atlas");
        _owned.Add(atlas);
        return atlas;
    }
}
#endif
