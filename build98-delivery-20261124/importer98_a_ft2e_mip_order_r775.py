"""Read the FT2E v8 base image after its physically earlier smaller mips."""

edit("ClassicSourceBakedTexture98.cs", '''        // The length table follows the four swatch bytes. All mips must fit
        // their own block extents, even though the portable PNG uses the base.
''', '''        // The length table follows the swatch and lists the largest extent first.
        // The compressed payload stores the smallest mip first and the base last.
''')

edit("ClassicSourceBakedTexture98.cs", '''        byte[] pixels = DecodeBakedBlocks(data.Slice(start, Blocks(width) * Blocks(height) * blockSize),
            width, height, bc3, blockSize, cancellation);
''', '''        int baseExtent = Blocks(width) * Blocks(height) * blockSize;
        byte[] pixels = DecodeBakedBlocks(data.Slice(position - baseExtent, baseExtent),
            width, height, bc3, blockSize, cancellation);
''')

edit("ClassicSourceBakedTexture98.cs", '''        // Unlike FT2E, the original JIRF stores mips from 1x1 up to the base image.
''', '''        // The original JIRF frames each mip from 1x1 up to the base image.
''')
