using System.Buffers.Binary;

namespace TrainzLab.Backend;

/// <summary>
/// Low-level Trainz "JA" (Auran JET) archive primitives: magic numbers, the
/// CRC-32/BZIP2 checksum and the full CFIL/LZSS grammar decompressor.
///
/// Format reference: <c>ja-lab/reports/02-ja-format.md</c> (container) and
/// <c>ja-lab/reports/07-engine-libs.md</c> (multi-chunk CFIL, segment-2 fix).
/// The Python reference implementation is <c>ja-lab/scripts/ja_format.py</c>;
/// this file is a faithful port of it.
/// </summary>
public static class JaFormat
{
    public const string ArchiveMagic = "ARCHINFO ";
    public const string FilMagic = "FIL ";
    public const string IdxMagic = "IDX ";
    public const string CfilMagic = "CFIL";

    /// <summary>Bytes of the ARCHINFO header (field area ends at 0x2C).</summary>
    public const int ArchiveHeaderSize = 0x2C;

    /// <summary>Fixed FIL header block that follows the 8-byte tag+size field.</summary>
    public const int FilHeaderSize = 288;

    /// <summary>Bytes between two FIL records: 8-byte tag/size + 288-byte header.</summary>
    public const int FilRecordOverhead = 8 + FilHeaderSize;

    /// <summary>Size of one IDX record.</summary>
    public const int IdxRecordSize = 296;

    /// <summary>Entry flag: payload is CFIL-compressed.</summary>
    public const uint EntryFlagCompressed = 0x80;

    /// <summary>CFIL chunk length bit: chunk body is stored raw, not grammar-coded.</summary>
    public const int CfilRawChunkBit = 0x8000;

    /// <summary>CFIL chunk length mask: stored byte count of the chunk.</summary>
    public const int CfilLengthMask = 0x7FFF;

    /// <summary>Maximum decompressed output of one CFIL chunk (0x4000 bytes).</summary>
    public const int CfilChunkMaxOutput = 0x4000;

    /// <summary>CFIL header bytes: magic(4) + version(4) + unc(4) + chunk1 length(2).</summary>
    public const int CfilHeaderSize = 14;

    // ---------------------------------------------------------------- LE reads

    public static uint ReadU32(byte[] data, int offset) =>
        BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset, 4));

    public static ushort ReadU16(byte[] data, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(offset, 2));

    public static int ReadI32(byte[] data, int offset) =>
        BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(offset, 4));

    // ------------------------------------------------------------ CRC-32/BZIP2

    private static readonly uint[] CrcTable = BuildCrcTable();

    private static uint[] BuildCrcTable()
    {
        const uint poly = 0x04C11DB7;
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i << 24;
            for (int bit = 0; bit < 8; bit++)
                c = (c & 0x80000000u) != 0 ? (c << 1) ^ poly : c << 1;
            table[i] = c;
        }
        return table;
    }

    /// <summary>
    /// CRC-32/BZIP2 (poly 0x04C11DB7, init/xorout 0xFFFFFFFF, MSB-first,
    /// non-reflected). This is the checksum stored in FIL/IDX headers.
    /// </summary>
    public static uint Crc32Bzip2(ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFFu;
        foreach (byte b in data)
            crc = (crc << 8) ^ CrcTable[((crc >> 24) ^ b) & 0xFF];
        return crc ^ 0xFFFFFFFFu;
    }

    /// <summary>Self-test value for CRC-32/BZIP2 over ASCII "123456789".</summary>
    public const uint Crc32Bzip2Check = 0xFC891918u;

    // ----------------------------------------------------------- CFIL decoding

    /// <summary>Result of a CFIL decompression attempt.</summary>
    public sealed class CfilResult
    {
        public required byte[] Data { get; init; }
        public required bool Complete { get; init; }
        public required uint UncompressedSize { get; init; }
        public required ushort FirstChunkLength { get; init; }
        public required int Chunks { get; init; }
        public required string Detail { get; init; }
    }

    /// <summary>
    /// Decode a CFIL payload. Multi-chunk format: the header u16 is chunk 1's
    /// stored length; every later chunk is prefixed by its own u16 length.
    /// A length with bit 0x8000 set is stored raw. Compressed chunks are a
    /// sequence of grammar blocks ([table][u16 BE count][codes]) expanding to
    /// at most 0x4000 bytes each. Chunk outputs concatenate to <c>unc</c> bytes.
    /// </summary>
    public static CfilResult DecompressCfil(byte[] blob, bool allowPartial = false)
    {
        if (blob.Length < CfilHeaderSize ||
            blob[0] != (byte)'C' || blob[1] != (byte)'F' ||
            blob[2] != (byte)'I' || blob[3] != (byte)'L')
            throw new JaException("not a CFIL payload");

        uint version = ReadU32(blob, 4);
        uint unc = ReadU32(blob, 8);
        ushort seg1Len = ReadU16(blob, 12);

        CfilResult RawMode(string note)
        {
            int avail = blob.Length - CfilHeaderSize;
            int take = (int)Math.Min(unc, (uint)Math.Max(avail, 0));
            var data = new byte[take];
            Array.Copy(blob, CfilHeaderSize, data, 0, take);
            bool complete = avail >= unc;
            string detail = complete
                ? note
                : $"{note}; truncated ({avail} of {unc} bytes)";
            return new CfilResult
            {
                Data = data,
                Complete = complete,
                UncompressedSize = unc,
                FirstChunkLength = seg1Len,
                Chunks = 0,
                Detail = detail,
            };
        }

        // Some entries are raw data behind a CFIL-looking header with an
        // implausible first-chunk length; keep the Python fallback behaviour.
        if (seg1Len != 0xC000 && seg1Len > blob.Length - CfilHeaderSize)
            return RawMode("raw-mode (implausible chunk length)");

        var output = new ByteBuffer((int)Math.Min(unc, 1 << 20));
        int pos = CfilHeaderSize;
        int chunks = 0;
        bool truncated = false;

        while (true)
        {
            int slen;
            if (chunks == 0)
            {
                slen = seg1Len;
            }
            else
            {
                if (pos + 2 > blob.Length)
                    break;
                slen = ReadU16(blob, pos);
                pos += 2;
            }

            bool raw = (slen & CfilRawChunkBit) != 0;
            slen &= CfilLengthMask;
            if (pos + slen > blob.Length)
            {
                truncated = true;
                break;
            }

            int end = pos + slen;
            if (raw)
            {
                output.Add(blob.AsSpan(pos, end - pos));
                pos = end;
            }
            else
            {
                try
                {
                    while (pos < end)
                    {
                        int count = ParseTable(blob, ref pos, out byte[] keys, out byte[] values);
                        pos = DecodeCodes(blob, pos, count, keys, values, output);
                        if (output.Length > unc)
                            throw new JaException("decoded more data than declared uncompressed size");
                    }
                    if (pos > end)
                        throw new JaException("block overran chunk boundary");
                }
                catch (JaException)
                {
                    if (chunks == 0)
                    {
                        long avail = blob.Length - CfilHeaderSize;
                        if ((long)unc - 64 <= avail && avail <= (long)unc + 4096)
                            return RawMode("raw-mode (fallback)");
                    }
                    if (allowPartial)
                    {
                        truncated = true;
                        break;
                    }
                    throw;
                }
                pos = end;
            }

            chunks++;
            if (output.Length >= unc || pos >= blob.Length)
                break;
        }

        bool complete2 = output.Length == unc && !truncated;
        if (!complete2 && !allowPartial)
            throw new JaException(
                $"incomplete CFIL decode: {output.Length} of {unc} bytes " +
                $"({chunks} chunk(s), pos={pos:#x}/{blob.Length:#x})");

        string detail2 = complete2
            ? "ok"
            : $"partial: {output.Length} of {unc} bytes ({chunks} chunks)";
        return new CfilResult
        {
            Data = output.ToArray(),
            Complete = complete2,
            UncompressedSize = unc,
            FirstChunkLength = seg1Len,
            Chunks = chunks,
            Detail = detail2,
        };
    }

    /// <summary>
    /// Parse one self-delimiting dictionary table at <paramref name="pos"/>.
    /// Keys start as the identity map, Values as zero; a byte &gt; 0x7F skips
    /// that many identity slots, otherwise the next t+1 entries are read with
    /// an optional value byte whenever Keys[head] != head. Returns the code
    /// byte count from the trailing u16 BE.
    /// </summary>
    public static int ParseTable(byte[] blob, ref int pos, out byte[] keys, out byte[] values)
    {
        keys = new byte[256];
        values = new byte[256];
        for (int i = 0; i < 256; i++)
            keys[i] = (byte)i;

        int head = 0;
        while (head < 256)
        {
            if (pos >= blob.Length)
                throw new JaException("table runs past end of data");
            byte t = blob[pos++];
            if (t > 0x7F)
            {
                head += t - 0x7F;
            }
            else
            {
                for (int n = 0; n <= t && head < 256; n++)
                {
                    if (pos >= blob.Length)
                        throw new JaException("table entry runs past end of data");
                    keys[head] = blob[pos++];
                    if (head != keys[head])
                    {
                        if (pos >= blob.Length)
                            throw new JaException("table value runs past end of data");
                        values[head] = blob[pos++];
                    }
                    head++;
                }
            }
        }

        if (pos + 2 > blob.Length)
            throw new JaException("missing code count");
        int count = (blob[pos] << 8) | blob[pos + 1];
        pos += 2;
        return count;
    }

    /// <summary>
    /// Expand <paramref name="count"/> code bytes through the grammar forest.
    /// A code whose Keys entry is itself is a literal; any other code expands
    /// to expand(Keys[c]) followed by expand(Values[c]).
    /// </summary>
    public static int DecodeCodes(
        byte[] blob, int pos, int count, byte[] keys, byte[] values, ByteBuffer output)
    {
        byte[] stack = new byte[4096];
        int sp = 0;
        int remaining = count;
        long steps = 0;
        long maxSteps = 200L * count + 10_000_000L;

        while (true)
        {
            steps++;
            if (steps > maxSteps)
                throw new JaException("code expansion did not terminate (cyclic table?)");

            byte h;
            if (sp > 0)
            {
                h = stack[--sp];
            }
            else
            {
                if (remaining == 0)
                    return pos;
                remaining--;
                if (pos >= blob.Length)
                    throw new JaException("codes run past end of data");
                h = blob[pos++];
            }

            byte tc = keys[h];
            if (h == tc)
            {
                output.Add(h);
            }
            else
            {
                if (sp + 2 > stack.Length)
                    Array.Resize(ref stack, stack.Length * 2);
                stack[sp++] = values[h];
                stack[sp++] = tc;
            }
        }
    }
}

/// <summary>Archive/format error raised by the JA reader.</summary>
public sealed class JaException : Exception
{
    public JaException(string message) : base(message) { }
}

/// <summary>Growable byte buffer used by the CFIL decoder.</summary>
public sealed class ByteBuffer
{
    private byte[] _data;

    public ByteBuffer(int capacity)
    {
        _data = new byte[Math.Max(capacity, 16)];
    }

    public int Length { get; private set; }

    public void Add(byte value)
    {
        if (Length == _data.Length)
            Grow(Length + 1);
        _data[Length++] = value;
    }

    public void Add(ReadOnlySpan<byte> values)
    {
        if (Length + values.Length > _data.Length)
            Grow(Length + values.Length);
        values.CopyTo(_data.AsSpan(Length));
        Length += values.Length;
    }

    private void Grow(int needed)
    {
        int size = _data.Length;
        while (size < needed)
            size = size <= 1 << 26 ? size * 2 : size + (1 << 26);
        Array.Resize(ref _data, size);
    }

    public byte[] ToArray() => _data.AsSpan(0, Length).ToArray();
}
