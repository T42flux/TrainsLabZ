"""Supplier edits added with wq.py."""

edit('ClassicSourceBakedTexture98.cs', r'''        cancellation.ThrowIfCancellationRequested();
        if (data.Length < 40 || !data[..8].SequenceEqual("FT2E\x08\0\0\0"u8))''',
    r'''        cancellation.ThrowIfCancellationRequested();
        if (data.StartsWith("JIRF"u8))
            return DecodeJirfBakedTexture(path, data, cancellation);
        if (data.Length < 40 || !data[..8].SequenceEqual("FT2E\x08\0\0\0"u8))''')

edit('ClassicSourceBakedTexture98.cs', r'''    private static int Blocks(int pixels) => (pixels + 3) / 4;''',
    r'''    private static Image DecodeJirfBakedTexture(string path, ReadOnlySpan<byte> data, CancellationToken cancellation)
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
        // TS12's baked MMAP blocks use hint 10 for BC1 and hint 12 for BC3.
        // BC2 has the same block length as BC3, so length cannot select the alpha decoder.
        bool bc3 = format == 12;
        if (format != 10 && !bc3)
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
            int extent = Blocks(Math.Max(1, width >> level)) * Blocks(Math.Max(1, height >> level)) * blockSize;
            if (declared != extent || extent > data.Length - position)
                throw BakedTextureError(path, $"invalid JIRF baked texture mip {level} extent");
            if (level == 0) baseMip = data.Slice(position, extent);
            position += extent;
        }
        if (position != data.Length)
            throw BakedTextureError(path, "unexpected JIRF baked texture tail");

        return new(width, height, DecodeBakedBlocks(baseMip, width, height, bc3, blockSize, cancellation), true);
    }

    private static int Blocks(int pixels) => (pixels + 3) / 4;''')
