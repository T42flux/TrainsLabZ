"""Keep borrowed Classic ACS$ frames within their source span."""

edit('ClassicSourceConsists98.cs', r'''            var frame = Next(ref cursor);
            frames++;''', r'''            var frame = Next(cursor);
            cursor = cursor[frame.Encoded.Length..];
            frames++;''')

edit('ClassicSourceConsists98.cs', r'''            var owner = Next(ref assets);
            if (owner.Kind''', r'''            var owner = Next(assets);
            assets = assets[owner.Encoded.Length..];
            if (owner.Kind''')

edit('ClassicSourceConsists98.cs', r'''            var field = Next(ref body);''', r'''            var field = Next(body);
            body = body[field.Encoded.Length..];''')

edit('ClassicSourceConsists98.cs', r'''    private static Frame Next(ref ReadOnlySpan<byte> remaining)''', r'''    private static Frame Next(ReadOnlySpan<byte> remaining)''')

edit('ClassicSourceConsists98.cs', r'''        remaining = remaining[end..];
        return new(name, source[kind], source[(kind + 1)..], source);''', r'''        return new(name, source[kind], source[(kind + 1)..], source);''')
