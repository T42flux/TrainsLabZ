"""Admit original v100 NINF with absent triangle neighbors"""

edit('ClassicStaticIm98.cs', r'''ReadOnlyMemory<byte> material = default, geometry = default;''',
    r'''ReadOnlyMemory<byte> material = default, geometry = default, neighbors = default;''')

edit('ClassicStaticIm98.cs', r'''                case "GEOM" when geometry.IsEmpty && !section.Body.IsEmpty: geometry = section.Body; break;''',
    r'''                case "GEOM" when geometry.IsEmpty && !section.Body.IsEmpty: geometry = section.Body; break;
                case "NINF" when !material.IsEmpty && !geometry.IsEmpty && remaining.IsEmpty && !section.Body.IsEmpty:
                    neighbors = section.Body;
                    break;''')

edit('ClassicStaticIm98.cs', r'''        return new(id, material, vertices, indices) { Tangents = tangents, Parent = parent };
    }''',
    r'''        if (!neighbors.IsEmpty) CheckNeighborTable(neighbors.Span, indices.Length, name);
        return new(id, material, vertices, indices) { Tangents = tangents, Parent = parent };
    }

    private static void CheckNeighborTable(ReadOnlySpan<byte> data, int cornerCount, string name)
    {
        if (data.Length != 4 + cornerCount * 4L || BinaryPrimitives.ReadUInt32LittleEndian(data) != 100)
            throw Invalid(name, "Invalid NINF version or triangle neighbor extent");
        // Original mesh-instance neighbor accessors (native 0x2c078c and 0x2c07fc)
        // return the same no-reference result for an absent table and a 0xffffffff entry.
        if (data[4..].IndexOfAnyExcept(byte.MaxValue) >= 0)
            throw Invalid(name, "Populated NINF triangle neighbors require their own receiver");
    }''')
