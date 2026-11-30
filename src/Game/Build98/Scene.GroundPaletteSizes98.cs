using OpenTK.Graphics.OpenGL4;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    internal static Texture2DArray BuildGroundPalette98(GroundData ground,
        IReadOnlyDictionary<string, TextureImage> textures)
    {
        var images = ground.Palette.Select(path => textures[path]).ToArray();
        var sizes = images.GroupBy(image => (image.Width, image.Height)).ToArray();
        if (sizes.Length is < 1 or > 2)
            throw new InvalidDataException("A ground palette needs one or two texture sizes.");

        Texture2DArray? primary = null, extra = null, remap = null;
        try
        {
            primary = UploadGroup(sizes[0]);
            if (sizes.Length == 1)
                return primary;

            extra = UploadGroup(sizes[1]);
            var lookup = new byte[checked(images.Length * 4)];
            int primaryLayer = 0, extraLayer = 0;
            for (int i = 0; i < images.Length; i++)
            {
                bool isExtra = (images[i].Width, images[i].Height) != sizes[0].Key;
                int index = isExtra ? extraLayer++ : primaryLayer++;
                lookup[i * 4] = checked((byte)(index & 255));
                lookup[i * 4 + 1] = checked((byte)(index >> 8));
                lookup[i * 4 + 2] = isExtra ? (byte)1 : (byte)0;
            }

            remap = new Texture2DArray(images.Length, 1, 1, TextureMinFilter.Nearest,
                TextureMagFilter.Nearest, mipmaps: false, repeat: false);
            remap.UploadLayer97f11(0, lookup, transferPixels: true, generateMipmaps: false);
            primary.ExtraGroundPalette98 = extra;
            primary.GroundPaletteRemap98 = remap;
            return primary;
        }
        catch
        {
            remap?.Dispose();
            extra?.Dispose();
            primary?.Dispose();
            throw;
        }
    }

    private static Texture2DArray UploadGroup(IGrouping<(int Width, int Height), TextureImage> size)
    {
        var sources = size.ToArray();
        var array = new Texture2DArray(size.Key.Width, size.Key.Height, sources.Length,
            TextureMinFilter.LinearMipmapLinear, TextureMagFilter.Linear, mipmaps: true, repeat: true);
        try
        {
            for (int i = 0; i < sources.Length; i++)
                array.UploadLayer97f11(i, sources[i].Rgba, transferPixels: false, generateMipmaps: i == sources.Length - 1);
            return array;
        }
        catch
        {
            array.Dispose();
            throw;
        }
    }
}
