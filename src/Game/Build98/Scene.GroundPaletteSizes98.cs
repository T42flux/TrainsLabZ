using OpenTK.Graphics.OpenGL4;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    internal static Texture2DArray BuildGroundPalette98(GroundData ground,
        IReadOnlyDictionary<string, TextureImage> textures)
    {
        var sizes = ground.Palette.Select((path, palette) => (Image: textures[path], Palette: palette))
            .GroupBy(row => (row.Image.Width, row.Image.Height))
            .Select(group => (Extent: group.Key, Entries: group.ToArray())).ToArray();
        if (sizes.Length == 0)
            throw new InvalidDataException("The terrain has no texture palette.");
        if (sizes.Length == 1)
            return UploadGroup(sizes[0].Entries.Select(row => row.Image).ToArray());

        // Queue the limit check before queuing any of the allocations on a cold scene load.
        GpuUploadQueue.Run(() =>
        {
            GroundPaletteBankBindings98.RequireCapacity(sizes.Length, GroundPaletteBankBindings98.Capacity());
            int maximum = GL.GetInteger(GetPName.MaxTextureSize);
            if (ground.Palette.Count > maximum)
                throw new NotSupportedException($"The terrain palette needs {ground.Palette.Count} index texels; this graphics context supports {maximum} per row.");
            foreach (var size in sizes)
                if (size.Extent.Width > maximum || size.Extent.Height > maximum)
                    throw new NotSupportedException($"The terrain needs a {size.Extent.Width}x{size.Extent.Height} texture; this graphics context supports up to {maximum} pixels per side.");
        });

        // Each layer remains in a native-sized array. The lookup only maps render indices;
        // the route's authored references, blend weights and UVs are independent of the bank order.
        var banks = new List<Texture2DArray>(sizes.Length);
        Texture2DArray? remap = null;
        try
        {
            var lookup = new byte[checked(ground.Palette.Count * 4)];
            for (int bank = 0; bank < sizes.Length; bank++)
            {
                var rows = sizes[bank].Entries;
                for (int layer = 0; layer < rows.Length; layer++)
                {
                    int offset = rows[layer].Palette * 4;
                    lookup[offset] = checked((byte)(layer & 255));
                    lookup[offset + 1] = checked((byte)(layer >> 8));
                    lookup[offset + 2] = checked((byte)bank);
                }
                banks.Add(UploadGroup(rows.Select(row => row.Image).ToArray()));
            }

            remap = new Texture2DArray(ground.Palette.Count, 1, 1, TextureMinFilter.Nearest,
                TextureMagFilter.Nearest, mipmaps: false, repeat: false);
            remap.UploadLayer97f11(0, lookup, transferPixels: true, generateMipmaps: false);
            var primary = banks[0];
            primary.AdditionalGroundPalettes98 = banks.GetRange(1, banks.Count - 1);
            primary.GroundPaletteRemap98 = remap;
            return primary;
        }
        catch
        {
            remap?.Dispose();
            foreach (var bank in banks)
                bank.Dispose();
            throw;
        }
    }

    private static Texture2DArray UploadGroup(TextureImage[] sources)
    {
        var size = sources[0];
        var array = new Texture2DArray(size.Width, size.Height, sources.Length,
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
