using System.Buffers.Binary;
using System.Security.Cryptography;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>The recovered original Choppy-water WANI cache. Serializer957aec /
/// reader957e10 write 128x128 BGRA normal/height pixels, 10x5 frames, after the
/// plugin string and exact settings. These are not PN's intermediate floats.</summary>
public sealed class OriginalWaterAnimation93
{
    public const string SourceSha256="51fba6be6199f0492155e882af1a61ba154dc02e8f9bbc8e7c3e7271c4862e14";
    private readonly byte[] bytes;
    public int Width {get;} public int Height {get;} public int FrameCount {get;}
    public float Period { get; }
    public int SampleRate { get; }
    public float AnimSpeed { get; }
    private OriginalWaterAnimation93(byte[] source, string expectedHash = SourceSha256)
    {
        if(source.Length<112||!Convert.ToHexString(SHA256.HashData(source)).Equals(expectedHash,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Original water animation source pin differs.");
        int Int(int offset)=>BinaryPrimitives.ReadInt32LittleEndian(source.AsSpan(offset,4));
        if(!source.AsSpan(0,4).SequenceEqual("WANI"u8)||Int(4)!=16||!source.AsSpan(8,16).SequenceEqual("WaterAnimationPN"u8))
            throw new InvalidDataException("Unsupported original water cache/plugin.");
        Width = Int(24);
        Height = Int(28);
        SampleRate = Int(44);
        Period = Int(48);
        FrameCount = checked(SampleRate * Int(48));
        AnimSpeed = BitConverter.Int32BitsToSingle(Int(52));
        if (Width != 128 || Height != 128 || SampleRate <= 0 || Period <= 0 ||
            FrameCount is <1 or >50 || !float.IsFinite(AnimSpeed) || AnimSpeed <= 0 ||
            source.Length!=112+checked(Width*Height*FrameCount*4))
            throw new InvalidDataException("Original water frame dimensions/period differ.");
        bytes=source;
    }
    public static OriginalWaterAnimation93 Read(byte[] source)=>new((byte[])source.Clone());
    internal static OriginalWaterAnimation93 ReadCaptured97f11(byte[] source, string sha256) => new(source, sha256);
    public static OriginalWaterAnimation93 Load(string file)=>new(File.ReadAllBytes(file));
    public bool Matches(WaterData water)=>water.Period==Period&&water.WorldSize==450&&water.Frequency==15&&water.Speed==10&&water.Octaves==3&&water.NormalScale==4;
    public byte[] RgbaFrame(int index)
    {
        if(index<0||index>=FrameCount)throw new ArgumentOutOfRangeException(nameof(index));
        int count=checked(Width*Height*4),start=112+index*count;var rgba=new byte[count];
        for(int p=0;p<count;p+=4){rgba[p]=bytes[start+p+2];rgba[p+1]=bytes[start+p+1];rgba[p+2]=bytes[start+p];rgba[p+3]=bytes[start+p+3];}
        return rgba;
    }
    public (int First,int Next,float Mix) At(double seconds)
    {
        if(!double.IsFinite(seconds)||seconds<0)throw new ArgumentOutOfRangeException(nameof(seconds));
        // Original ANG1 initializer 0x95747c and frame update 0x9574dc.
        // AnimSpeed is a separate input to the render plugin at 0x95d7bc.
        return FrameAt97f11((float)seconds, SampleRate, FrameCount);
    }

    internal static (int First, int Next, float Mix) FrameAt97f11(float seconds, int sampleRate, int frameCount)
    {
        float position = seconds * sampleRate;
        float whole = MathF.Floor(position);
        int frame = (int)(whole % frameCount);
        return (frame, (frame + 1) % frameCount, position - whole);
    }
}
