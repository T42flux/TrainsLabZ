"""Supplier edits added with wq.py."""

edit('ClassicSourceBakedTexture98.cs', r'''        // TS12's baked MMAP blocks use hint 10 for BC1 and hint 12 for BC3.
        // BC2 has the same block length as BC3, so length cannot select the alpha decoder.
        bool bc3 = format == 12;
        if (format != 10 && !bc3)''',
    r'''        // The stored hint determines the pixel layout, independently of mip lengths.
        bool bgra = format is 1 or 3;
        bool bc3 = format == 12;
        if (!bgra && format != 10 && !bc3)''')

edit('ClassicSourceBakedTexture98.cs', r'''            int extent = Blocks(Math.Max(1, width >> level)) * Blocks(Math.Max(1, height >> level)) * blockSize;''',
    r'''            int mipWidth = Math.Max(1, width >> level);
            int mipHeight = Math.Max(1, height >> level);
            int extent = bgra ? mipWidth * mipHeight * 4 : Blocks(mipWidth) * Blocks(mipHeight) * blockSize;''')

edit('ClassicSourceBakedTexture98.cs', r'''        return new(width, height, DecodeBakedBlocks(baseMip, width, height, bc3, blockSize, cancellation), true);
    }

    private static int Blocks''',
    r'''        byte[] pixels = bgra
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

    private static int Blocks''')
