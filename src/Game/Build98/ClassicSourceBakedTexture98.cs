using System.Buffers.Binary;
using System.Numerics;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    private static Image DecodeBakedTexture(string path, ReadOnlySpan<byte> data, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (data.StartsWith("JIRF"u8))
            return DecodeJirfBakedTexture(path, data, cancellation);
        if (data.Length < 40 || !data[..8].SequenceEqual("FT2E\x08\0\0\0"u8))
            throw BakedTextureError(path, "unsupported baked texture version or codec");

        ReadOnlySpan<byte> codec = data[28..32];
        bool bc3 = codec.SequenceEqual("5txd"u8);
        if (!bc3 && !codec.SequenceEqual("1txd"u8))
            throw BakedTextureError(path, "unsupported baked texture version or codec");

        uint rawWidth = BinaryPrimitives.ReadUInt32LittleEndian(data[8..]);
        uint rawHeight = BinaryPrimitives.ReadUInt32LittleEndian(data[12..]);
        if (rawWidth > 4096 || rawHeight > 4096 ||
            !BitOperations.IsPow2(rawWidth) || !BitOperations.IsPow2(rawHeight))
            throw BakedTextureError(path, "unsupported baked texture dimensions");
        int width = (int)rawWidth;
        int height = (int)rawHeight;
        int levels = data[17];
        if (levels != BitOperations.Log2(Math.Max(rawWidth, rawHeight)) + 1 ||
            data[16] != 0 || data[18] != (bc3 ? 3 : 1) || !data[19..24].SequenceEqual("\0\x01\x03\x03\x01"u8) ||
            BinaryPrimitives.ReadUInt32LittleEndian(data[24..]) > 1)
            throw BakedTextureError(path, "unsupported baked texture mip or header mode");

        int blockSize = bc3 ? 16 : 8;
        // The length table follows the four swatch bytes. All mips must fit
        // their own block extents, even though the portable PNG uses the base.
        int start = 36 + levels * sizeof(uint);
        if (start > data.Length)
            throw BakedTextureError(path, "truncated baked texture mip length table");
        int position = start;
        for (int level = 0; level < levels; level++)
        {
            int mipWidth = Math.Max(1, width >> level);
            int mipHeight = Math.Max(1, height >> level);
            int extent = Blocks(mipWidth) * Blocks(mipHeight) * blockSize;
            uint declared = BinaryPrimitives.ReadUInt32LittleEndian(data[(36 + level * sizeof(uint))..]);
            if (declared != extent || extent > data.Length - position)
                throw BakedTextureError(path, $"invalid baked texture mip {level} extent");
            position += extent;
        }
        if (position != data.Length)
            throw BakedTextureError(path, "unexpected baked texture tail");

        byte[] pixels = DecodeBakedBlocks(data.Slice(start, Blocks(width) * Blocks(height) * blockSize),
            width, height, bc3, blockSize, cancellation);
        return new(width, height, pixels, true);
    }

    private static Image DecodeJirfBakedTexture(string path, ReadOnlySpan<byte> data, CancellationToken cancellation)
    {
        const int InfoSize = 96;
        const int InfoOffset = 20;
        if (data.Length < InfoOffset + InfoSize ||
            BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) != data.Length - 8 ||
            !data[8..16].SequenceEqual("MMTFINFO"u8) ||
            BinaryPrimitives.ReadUInt32LittleEndian(data[16..]) != InfoSize)
            throw BakedTextureError(path, "invalid JIRF baked texture frame");

        ReadOnlySpan<byte> info = data.Slice(InfoOffset, InfoSize);
        uint format = BinaryPrimitives.ReadUInt32LittleEndian(info[16..]);
        // The stored hint determines the pixel layout, independently of mip lengths.
        bool bgra = format is 1 or 3;
        bool bc3 = format == 12;
        if (!bgra && format != 10 && !bc3)
            throw BakedTextureError(path, "unsupported JIRF baked texture codec");
        if (BinaryPrimitives.ReadUInt32LittleEndian(info) != 0x108 ||
            BinaryPrimitives.ReadUInt32LittleEndian(info[4..]) != 0 ||
            BinaryPrimitives.ReadUInt32LittleEndian(info[12..]) > 1)
            throw BakedTextureError(path, "unsupported JIRF baked texture header mode");

        uint rawWidth = BinaryPrimitives.ReadUInt32LittleEndian(info[20..]);
        uint rawHeight = BinaryPrimitives.ReadUInt32LittleEndian(info[24..]);
        if (rawWidth > 4096 || rawHeight > 4096 ||
            !BitOperations.IsPow2(rawWidth) || !BitOperations.IsPow2(rawHeight))
            throw BakedTextureError(path, "unsupported JIRF baked texture dimensions");
        int width = (int)rawWidth;
        int height = (int)rawHeight;
        int levels = BitOperations.Log2(Math.Max(rawWidth, rawHeight)) + 1;
        if (BinaryPrimitives.ReadUInt32LittleEndian(info[8..]) != levels)
            throw BakedTextureError(path, "unsupported JIRF baked texture mip count");

        // Unlike FT2E, the original JIRF stores mips from 1x1 up to the base image.
        int position = InfoOffset + InfoSize;
        int blockSize = bc3 ? 16 : 8;
        ReadOnlySpan<byte> baseMip = default;
        for (int level = levels - 1; level >= 0; level--)
        {
            cancellation.ThrowIfCancellationRequested();
            if (data.Length - position < 8 || !data.Slice(position, 4).SequenceEqual("MMAP"u8))
                throw BakedTextureError(path, $"missing JIRF baked texture mip {level}");
            uint declared = BinaryPrimitives.ReadUInt32LittleEndian(data[(position + 4)..]);
            position += 8;
            int mipWidth = Math.Max(1, width >> level);
            int mipHeight = Math.Max(1, height >> level);
            int extent = bgra ? mipWidth * mipHeight * 4 : Blocks(mipWidth) * Blocks(mipHeight) * blockSize;
            if (declared != extent || extent > data.Length - position)
                throw BakedTextureError(path, $"invalid JIRF baked texture mip {level} extent");
            if (level == 0) baseMip = data.Slice(position, extent);
            position += extent;
        }
        if (position != data.Length)
            throw BakedTextureError(path, "unexpected JIRF baked texture tail");

        byte[] pixels = bgra
            ? DecodeJirfBgra(baseMip, width, height, cancellation)
            : DecodeBakedBlocks(baseMip, width, height, bc3, blockSize, cancellation);
        return new(width, height, pixels, true);
    }

    private static byte[] DecodeJirfBgra(ReadOnlySpan<byte> baseMip, int width, int height, CancellationToken cancellation)
    {
        var pixels = baseMip.ToArray();
        int stride = width * 4;
        for (int row = 0; row < height; row++)
        {
            cancellation.ThrowIfCancellationRequested();
            int end = (row + 1) * stride;
            for (int index = row * stride; index < end; index += 4)
                (pixels[index], pixels[index + 2]) = (pixels[index + 2], pixels[index]);
        }
        return pixels;
    }

    private static int Blocks(int pixels) => (pixels + 3) / 4;

    private static byte[] DecodeBakedBlocks(ReadOnlySpan<byte> blocks, int width, int height, bool bc3,
        int blockSize, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var rgba = new byte[width * height * 4];
        Span<BakedRgb> colors = stackalloc BakedRgb[4];
        Span<byte> alphas = stackalloc byte[8];
        int offset = 0;
        for (int blockY = 0; blockY < height; blockY += 4)
        {
            cancellation.ThrowIfCancellationRequested();
            int rows = Math.Min(4, height - blockY);
            for (int blockX = 0; blockX < width; blockX += 4)
            {
                ReadOnlySpan<byte> block = blocks.Slice(offset, blockSize);
                offset += blockSize;
                ulong alphaCodes = 0;
                if (bc3)
                {
                    ReadBakedAlpha(block, alphas);
                    alphaCodes = BinaryPrimitives.ReadUInt64LittleEndian(block) >> 16;
                }

                ReadOnlySpan<byte> colorBlock = block[^8..];
                ushort first = BinaryPrimitives.ReadUInt16LittleEndian(colorBlock);
                ushort second = BinaryPrimitives.ReadUInt16LittleEndian(colorBlock[2..]);
                uint colorCodes = BinaryPrimitives.ReadUInt32LittleEndian(colorBlock[4..]);
                bool punchThrough = !bc3 && first <= second;
                colors[0] = BakedRgb.Expand(first);
                colors[1] = BakedRgb.Expand(second);
                if (punchThrough)
                {
                    colors[2] = BakedRgb.Blend(colors[0], colors[1], 1, 2);
                    colors[3] = default;
                }
                else
                {
                    colors[2] = BakedRgb.Blend(colors[0], colors[1], 2, 3);
                    colors[3] = BakedRgb.Blend(colors[0], colors[1], 1, 3);
                }

                int columns = Math.Min(4, width - blockX);
                for (int y = 0; y < rows; y++)
                {
                    int target = ((blockY + y) * width + blockX) * 4;
                    for (int x = 0; x < columns; x++, target += 4)
                    {
                        int texel = y * 4 + x;
                        int code = (int)(colorCodes >> (texel * 2)) & 3;
                        var color = colors[code];
                        rgba[target] = (byte)color.Red;
                        rgba[target + 1] = (byte)color.Green;
                        rgba[target + 2] = (byte)color.Blue;
                        rgba[target + 3] = bc3 ? alphas[(int)(alphaCodes >> (texel * 3)) & 7] :
                            punchThrough && code == 3 ? (byte)0 : (byte)255;
                    }
                }
            }
        }
        return rgba;
    }

    private static void ReadBakedAlpha(ReadOnlySpan<byte> block, Span<byte> alphas)
    {
        int first = block[0], second = block[1];
        alphas[0] = (byte)first;
        alphas[1] = (byte)second;
        int denominator = first > second ? 7 : 5;
        for (int weight = 1; weight < denominator; weight++)
            alphas[weight + 1] = (byte)(((denominator - weight) * first + weight * second) / denominator);
        if (denominator == 5)
        {
            alphas[6] = 0;
            alphas[7] = 255;
        }
    }

    private readonly record struct BakedRgb(int Red, int Green, int Blue)
    {
        internal static BakedRgb Expand(ushort value)
        {
            int red = value >> 11;
            int green = value >> 5 & 63;
            int blue = value & 31;
            return new((red << 3) | (red >> 2), (green << 2) | (green >> 4), (blue << 3) | (blue >> 2));
        }

        internal static BakedRgb Blend(BakedRgb first, BakedRgb second, int firstWeight, int denominator)
        {
            int secondWeight = denominator - firstWeight;
            return new((firstWeight * first.Red + secondWeight * second.Red) / denominator,
                (firstWeight * first.Green + secondWeight * second.Green) / denominator,
                (firstWeight * first.Blue + secondWeight * second.Blue) / denominator);
        }
    }

    private static InvalidDataException BakedTextureError(string path, string reason) =>
        new($"Baked Classic .texture {path}: {reason}.");
}
