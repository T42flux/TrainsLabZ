using System.Buffers.Binary;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    private static Image DecodeClassicGroundBmp(string path, ReadOnlySpan<byte> data)
    {
        const int HeaderBytes = 54; // 14-byte file header and 40-byte BITMAPINFOHEADER.
        if (data.Length < HeaderBytes || !data[..2].SequenceEqual("BM"u8) ||
            BinaryPrimitives.ReadUInt32LittleEndian(data[14..]) != 40 ||
            BinaryPrimitives.ReadUInt16LittleEndian(data[26..]) != 1 ||
            BinaryPrimitives.ReadUInt32LittleEndian(data[30..]) != 0)
            throw new InvalidDataException("Unsupported Classic ground BMP encoding: " + path);
        int bits = BinaryPrimitives.ReadUInt16LittleEndian(data[28..]);
        if (bits is not (8 or 32))
            throw new InvalidDataException("Unsupported Classic ground BMP encoding: " + path);

        int width = BinaryPrimitives.ReadInt32LittleEndian(data[18..]);
        int signedHeight = BinaryPrimitives.ReadInt32LittleEndian(data[22..]);
        if (width is < 1 or > 4096 || signedHeight is < -4096 or 0 or > 4096)
            throw new InvalidDataException("Ground image exceeds the portable decoded texture limits: " + path);
        int height = Math.Abs(signedHeight);
        uint pixelOffset = BinaryPrimitives.ReadUInt32LittleEndian(data[10..]);
        uint paletteCount = BinaryPrimitives.ReadUInt32LittleEndian(data[46..]);
        if (bits == 8 && paletteCount == 0) paletteCount = 256;
        long tableEnd = HeaderBytes + 4L * paletteCount;
        if (bits == 8 && (paletteCount > 256 || tableEnd > pixelOffset || tableEnd > data.Length))
            throw new InvalidDataException("Invalid Classic ground BMP palette extent: " + path);

        int bytesPerPixel = bits / 8;
        int stride = (width * bytesPerPixel + 3) & ~3;
        long pixelEnd = pixelOffset + (long)stride * height;
        uint declaredSize = BinaryPrimitives.ReadUInt32LittleEndian(data[2..]);
        if (pixelOffset < tableEnd || pixelEnd > data.Length ||
            declaredSize != 0 && (declaredSize < pixelEnd || declaredSize > data.Length))
            throw new InvalidDataException("Invalid Classic ground BMP pixel extent: " + path);

        var pixels = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            int sourceRow = signedHeight < 0 ? y : height - 1 - y;
            var source = data.Slice((int)pixelOffset + sourceRow * stride, width * bytesPerPixel);
            var destination = pixels.AsSpan(y * width * 4, width * 4);
            for (int x = 0; x < width; x++)
            {
                int start = x * 4;
                var color = source;
                int channel = start;
                if (bits == 8)
                {
                    int index = source[x];
                    if (index >= paletteCount)
                        throw new InvalidDataException("Invalid Classic ground BMP palette index: " + path);
                    color = data;
                    channel = HeaderBytes + index * 4;
                }
                // Both RGBQUAD and 32-bit BI_RGB reserve their fourth byte.
                destination[start] = color[channel + 2];
                destination[start + 1] = color[channel + 1];
                destination[start + 2] = color[channel];
                destination[start + 3] = 255;
            }
        }
        return new(width, height, pixels, HasAlpha: false);
    }
}
