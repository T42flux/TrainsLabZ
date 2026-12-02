"""Route validated groundtexture CDP file banks to the adaptive LZSS reader."""

edit("ClassicSourceGroundTextureInput98.cs", '''        if (mode > 2 || level >= 7)
            throw new InvalidDataException("Unsupported Classic CDP LZSS payload mode: " + name);
        var tokens = new LzssTokens(payload[1..]);''', '''        if (mode > 2)
            throw new InvalidDataException("Unsupported Classic CDP LZSS payload mode: " + name);
        if (level >= 7)
            return ClassicCdpHuffman98.Decode(payload[1..], mode, extent, name, cancellation);
        var tokens = new LzssTokens(payload[1..]);''')
