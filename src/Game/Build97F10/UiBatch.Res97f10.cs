using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using StbImageSharp;

namespace TrainzLab.Engine;

/// <summary>build97-fix10: embedded original art (src/Game/Build97F10/res, LogicalName TrainzLab.Res97f10.&lt;file&gt;) as UI
/// images, and a textured quad with its own UV window (ground-projected Surveyor rings are drawn as small sub-quads so the
/// texture follows the perspective).</summary>
public sealed partial class UiBatch
{
    private readonly Dictionary<string, UiImage?> _res97f10 = new(StringComparer.Ordinal);

    /// <summary>The embedded fix10 image (null when absent); loaded once, owned by the batch.</summary>
    public UiImage? Res97f10(string file)
    {
        if (_res97f10.TryGetValue(file, out var cached)) return cached;
        UiImage? ui = null;
        using (Stream? stream = typeof(UiBatch).Assembly.GetManifestResourceStream("TrainzLab.Res97f10." + file))
        {
            if (stream is not null)
            {
                var img = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
                int tex = GL.GenTexture();
                GL.BindTexture(TextureTarget.Texture2D, tex);
                GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8,
                    img.Width, img.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, img.Data);
                // Sample the thin Surveyor ring and radius art at full resolution. Mip levels
                // average the narrow alpha bands into transparency as the camera moves away.
                bool baseLevelArt98 = file is "sv97f10_clicker.png" or "sv98_radius.png";
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter,
                    (int)(baseLevelArt98 ? TextureMinFilter.Linear : TextureMinFilter.LinearMipmapLinear));
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
                if (!baseLevelArt98) GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
                ui = new UiImage(tex, img.Width, img.Height, "embedded:" + file);
                _owned.Add(ui); // Flush() binds the batch's own texture before drawing, so the upload binding is harmless
            }
        }
        _res97f10[file] = ui;
        return ui;
    }

    /// <summary>Textured quad a-b-c-d (clockwise from top-left) sampling the UV window [u0,u1]x[v0,v1].</summary>
    public void ImageQuadUv97f10(UiImage image, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
        float u0, float v0, float u1, float v1, Vector4 tint)
    {
        if (image.Handle != _boundTexture) Flush();
        _boundTexture = image.Handle;
        P(a, u0, v0); P(b, u1, v0); P(c, u1, v1);
        P(a, u0, v0); P(c, u1, v1); P(d, u0, v1);
        void P(Vector2 p, float u, float v)
        {
            _vertices.Add(p.X * Scale); _vertices.Add(p.Y * Scale); _vertices.Add(u); _vertices.Add(v);
            EmitColor93(tint);
        }
    }
}
