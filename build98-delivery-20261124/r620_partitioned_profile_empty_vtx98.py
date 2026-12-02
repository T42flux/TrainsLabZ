"""Preserve a VTX-only sector when its native partition is the exact empty frame."""

owner = "PartitionedNativeProfileImports98.cs"
edit(owner,
     '    private static readonly string[] Banks = ["obs", "trk", "vtx", "rlr"];',
     '''    private static readonly string[] Banks = ["obs", "trk", "vtx", "rlr"];
    private static readonly byte[] EmptyVtxPartition =
        Convert.FromHexString("0800000002000000ffffffffffffffffffffffffffffffff00000000");''')
edit(owner,
     '''        if (!perBank["trk"].SetEquals(perBank["vtx"]) || perBank["rlr"].Count != 0)''',
     '''        if (!perBank["trk"].IsSubsetOf(perBank["vtx"]) || perBank["rlr"].Count != 0)''')
edit(owner,
     '''            throw new InvalidDataException("Native partition indexes and declared bank files differ.");
        foreach (string bank in expected)''',
     '''            throw new InvalidDataException("Native partition indexes and declared bank files differ.");
        foreach (var point in perBank["vtx"].Except(perBank["trk"]))
        {
            string name = FormattableString.Invariant($"profile_{point.X}_{point.Y}.vtx");
            if (!IsExactEmptyVtxPartition(Path.Combine(folder, name)))
                throw new InvalidDataException("Unpaired VTX is not an exact empty native partition: " + name);
        }
        foreach (string bank in expected)''')
edit(owner,
     '''    private static uint FileVersion(string path)''',
     '''    private static bool IsExactEmptyVtxPartition(string path)
    {
        using var input = File.OpenRead(path);
        if (input.Length != EmptyVtxPartition.Length) return false;
        Span<byte> frame = stackalloc byte[EmptyVtxPartition.Length];
        input.ReadExactly(frame);
        return frame.SequenceEqual(EmptyVtxPartition);
    }

    private static uint FileVersion(string path)''')
