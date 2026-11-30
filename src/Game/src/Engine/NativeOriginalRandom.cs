namespace TrainzLab.Engine;

/// <summary>The original ANG1GS random owner: 0xad3158, seeded by 0xad3228.
/// The normal 0xf263a8 owner has 250 words and lag 147. Callers must share
/// this owner; constructing one generator per consumer changes call order.
/// A seed is explicit because original startup uses a host clock, not a fixed seed.</summary>
public sealed class NativeOriginalRandom
{
    public const int WordCount = 250;
    public const int Lag = 147;
    private readonly uint[] _words;
    private int _index;

    /// <summary>Owned copies make cold continuation independent of mutable callers.</summary>
    public sealed record Snapshot(int Index, uint[] Words);

    public NativeOriginalRandom(uint seed)
    {
        _words = new uint[WordCount];
        var pool = new uint[100];
        uint working = seed;
        for (int i = 0; i < pool.Length; i++)
            pool[i] = working = SeedWord(working);
        working = SeedWord(working);
        for (int i = 0; i < _words.Length; i++)
        {
            // Original VCVT/VMUL stages round separately to binary32.
            float unit = (float)working * BitConverter.UInt32BitsToSingle(0x2f800000);
            int picked = (int)(99f * unit);
            _words[i] = pool[picked];
            pool[picked] = working = SeedWord(working);
        }
        for (int i = 0; i < _words.Length; i++)
        {
            uint word = working = SeedWord(working);
            if (word > 0x40000000u) _words[i] |= 0x80000000u;
        }
        uint mask = uint.MaxValue, bit = 0x80000000u;
        for (int i = 0; i < 32; i++)
        {
            int picked = 7 * i + 3;
            _words[picked] = (_words[picked] & mask) | bit;
            mask >>= 1;
            bit >>= 1;
        }
    }

    private NativeOriginalRandom(Snapshot saved)
    {
        if (saved.Words is null || saved.Words.Length != WordCount ||
            saved.Index < 0 || saved.Index >= WordCount)
            throw new InvalidDataException("Invalid original RNG continuation");
        _words = (uint[])saved.Words.Clone();
        _index = saved.Index;
    }

    public static NativeOriginalRandom FromSnapshot(Snapshot saved) => new(saved);
    public Snapshot Capture() => new(_index, (uint[])_words.Clone());

    public uint NextWord()
    {
        int previous = _index >= Lag ? _index - Lag : _index + WordCount - Lag;
        uint value = _words[_index] ^ _words[previous];
        _words[_index] = value;
        _index = _index == WordCount - 1 ? 0 : _index + 1;
        return value;
    }

    /// <summary>0x866268. Zero word returns zero even if the minimum is nonzero.</summary>
    public float Range(float minimum, float maximum)
        => RangeWord(NextWord(), minimum, maximum);

    public static float RangeWord(uint word, float minimum, float maximum)
    {
        if (word == 0) return 0f;
        float difference = maximum - minimum;
        double scale = (double)difference / uint.MaxValue;
        double product = scale * word;
        return (float)((double)minimum + product);
    }

    /// <summary>0x866578. The upper bound is inclusive when the word is UINT_MAX;
    /// use the native range conversion, not a modulo operation.</summary>
    public int Range(int minimum, int maximum)
        => RangeWord(NextWord(), minimum, maximum);

    public static int RangeWord(uint word, int minimum, int maximum)
    {
        if (word == 0) return 0;
        int difference = unchecked(maximum - minimum);
        double scale = (double)difference / uint.MaxValue;
        double product = scale * word;
        double value = (double)minimum + product;
        // ARM VCVT.S32.F64 saturates; its rounding mode is toward zero.
        return double.IsNaN(value) ? 0 : value >= int.MaxValue ? int.MaxValue :
            value <= int.MinValue ? int.MinValue : (int)value;
    }

    public float Unit() => Range(-.5f, .5f);
    public int Variant(int count) => Range(0, count);

    // Instruction-exact original seed helper 0xad31b0 (uint32 wraparound).
    private static uint SeedWord(uint value)
    {
        unchecked
        {
            if (value <= 0x3e63au)
            {
                uint product = 0x41a7u * value;
                return product + (product == uint.MaxValue ? 1u : 0u);
            }
            uint quotient = (uint)(((ulong)0x834e0b5fu * (value >> 1)) >> 48);
            uint remainder = value - 0x3e63au * quotient;
            uint result = 0x41a7u * remainder - 0x1629u * quotient;
            return (int)result <= 0 ? result - 1u : result;
        }
    }
}
