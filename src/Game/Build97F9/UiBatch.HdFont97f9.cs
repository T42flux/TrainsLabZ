using OpenTK.Graphics.OpenGL4;
using StbImageSharp;

namespace TrainzLab.Engine;

/// <summary>build97-fix9 (user, 17 Nov 2026: "text is also very pixelated"). The UI font atlases (ui/hud_font.png and the
/// Android Roboto atlas ui/hud_android_font.png) are 16x24-pixel cells drawn magnified 2-4x on phones, and the Android
/// atlas used whole-texel "sharp" sampling, so letters showed as blocks. The original Android game draws its text with the
/// system font at the screen's real resolution. The game now carries 4x copies of both atlases with exactly the same
/// layout and glyph positions (artifacts/build97-fix9-20261117/gen_fonts97f9.py fits size and pen origin to the shipped
/// atlases), sampled with mipmaps: same letters, sizes and spacing, sharp at every UI scale. Without the embedded copies
/// the old atlases are used as before.</summary>
public sealed partial class UiBatch
{
    private bool _hdFont97f9;
    private bool _hdAndroidFont97f9;

    /// <summary>Mipmaps for the bound HD font atlas, limited to 2 levels below the 4x base (= the old 1x size) so
    /// neighbouring glyph cells never blend.</summary>
    private static void MipFont97f9()
    {
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureBaseLevel, 0);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, 2);
        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
    }

    /// <summary>Load an embedded HD atlas as a UI image (null when the resource is absent).</summary>
    private UiImage? LoadEmbedded97f9(string resource)
    {
        using Stream? stream = typeof(UiBatch).Assembly.GetManifestResourceStream(resource);
        if (stream is null) return null;
        var img = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        int tex = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, tex);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8,
            img.Width, img.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, img.Data);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        MipFont97f9();
        var ui = new UiImage(tex, img.Width, img.Height, "embedded:" + resource);
        _owned.Add(ui);
        _hdAndroidFont97f9 = true;
        return ui;
    }
}
