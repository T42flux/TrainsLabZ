using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

/// <summary>Immutable original JIRF KIN100 resource. Normalized parent-local
/// frames follow99b338/991ac0; raw event records remain preserved until their
/// original event owner is bound. This does not manufacture a model-ready task.</summary>
public sealed partial class NativeKinAnimation
{
    public sealed record Bone(string Name,int Parent);
    public string Sha256 {get;}
    public string SourceName {get;}
    public uint Version {get;}
    public int FrameCount {get;}
    public float FramesPerSecond {get;}
    public float Duration {get;}
    public IReadOnlyList<Bone> Bones {get;}
    public ReadOnlyMemory<byte> EventChunk {get;}
    private readonly NativeKinPose[][] _frames;

    private NativeKinAnimation(string hash,string name,uint version,int count,float fps,
        Bone[] bones,NativeKinPose[][] frames,byte[] events)
    {
        Sha256=hash;SourceName=name;Version=version;FrameCount=count;FramesPerSecond=fps;
        Duration=(float)(count-1)/fps;Bones=Array.AsReadOnly(bones);_frames=frames;EventChunk=events;
        Events=ReadFrameEvents(events);
    }

    public NativeKinPose Frame(int frame,int bone)=>_frames[frame][bone];
    public NativeKinPose SampleUnbound(int bone,NativeAnimationState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if(state.FrameCount!=FrameCount)throw new InvalidDataException("KIN frame owner differs from its resource.");
        return NativeKinMath.Sample(Frame(checked((int)state.FrameA),bone),
            Frame(checked((int)state.FrameB),bone),state.Blend);
    }

    private static uint U(ReadOnlySpan<byte> data,ref int at)
    {
        if(at<0||at>data.Length-4)throw new InvalidDataException("Truncated KIN scalar.");
        uint value=BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(at,4));at+=4;return value;
    }
    private static float F(ReadOnlySpan<byte> data,ref int at)=>BitConverter.UInt32BitsToSingle(U(data,ref at));
    private static string Name(ReadOnlySpan<byte> data,ref int at)
    {
        int length=checked((int)U(data,ref at));
        if(length<1||at>data.Length-length)throw new InvalidDataException("Truncated KIN name.");
        var bytes=data.Slice(at,length);at+=length;
        int end=bytes.IndexOf((byte)0);if(end>=0)bytes=bytes[..end];
        return Encoding.UTF8.GetString(bytes);
    }
    private static (string Tag,int Start,int End) Chunk(ReadOnlySpan<byte> data,ref int at)
    {
        bool info=at<=data.Length-8&&data.Slice(at,8).SequenceEqual("ANIMINFO"u8);
        int tagLength=info?8:4;
        if(at>data.Length-tagLength-4)throw new InvalidDataException("Truncated KIN chunk.");
        string tag=Encoding.ASCII.GetString(data.Slice(at,tagLength));at+=tagLength;
        int length=checked((int)U(data,ref at));int start=at,end=checked(at+length);
        if(end>data.Length)throw new InvalidDataException("KIN chunk exceeds its resource.");
        at=end;return(tag,start,end);
    }
    private static void ReadBone(ReadOnlySpan<byte> data,int start,int end,int parent,List<Bone> bones,int depth=0)
    {
        if(depth>=64||bones.Count>=4096)throw new InvalidDataException("KIN hierarchy exceeds source resource bounds.");
        var body=data[start..end];int p=0;
        if(U(body,ref p)!=100)throw new InvalidDataException("Unproven KIN bone version.");
        string name=Name(body,ref p);int index=bones.Count;
        if(bones.Any(b=>b.Name==name))throw new InvalidDataException("Duplicate KIN bone identity.");
        bones.Add(new(name,parent));int children=checked((int)U(body,ref p));
        if(children<0||children>4096)throw new InvalidDataException("KIN bone count exceeds source resource bounds.");
        for(int i=0;i<children;i++)
        {
            var ch=Chunk(body,ref p);if(ch.Tag!="BONE")throw new InvalidDataException("Missing KIN child bone.");
            ReadBone(body,ch.Start,ch.End,index,bones,depth+1);
        }
        if(p!=body.Length)throw new InvalidDataException("Unconsumed KIN bone fields.");
    }

    public static NativeKinAnimation Read(ReadOnlySpan<byte> data,string? expectedSha256=null,float nativeUnitScale=1)
    {
        string hash=Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
        if(expectedSha256 is not null&&!hash.Equals(expectedSha256,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("KIN source hash differs from the declared archive entry.");
        int at=0;var container=Chunk(data,ref at);
        if(container.Tag!="JIRF"||at!=data.Length)throw new InvalidDataException("Invalid KIN JIRF container.");
        var body=data[container.Start..container.End];int cursor=0;string? name=null;
        uint version=0;int frameCount=0;float fps=0,scale=nativeUnitScale;
        var bones=new List<Bone>();var rawFrames=new List<byte[]>();byte[]? events=null;
        while(cursor<body.Length)
        {
            var ch=Chunk(body,ref cursor);var chunk=body[ch.Start..ch.End];int p=0;
            switch(ch.Tag)
            {
                case "ANIMINFO":
                    if(name is not null)throw new InvalidDataException("Duplicate KIN animation header.");
                    version=U(chunk,ref p);if(version!=100)throw new InvalidDataException("Unproven KIN animation version.");
                    name=Name(chunk,ref p);frameCount=checked((int)U(chunk,ref p));fps=(float)U(chunk,ref p);
                    if(frameCount<1||fps<=0||frameCount>100000)throw new InvalidDataException("Invalid KIN timing owner.");
                    if(p<chunk.Length)scale*=F(chunk,ref p);
                    if(p!=chunk.Length)throw new InvalidDataException("Unconsumed KIN100 animation header fields.");
                    break;
                case "SKEL":
                    if(bones.Count!=0||U(chunk,ref p)!=100)throw new InvalidDataException("Unproven or duplicate KIN skeleton.");
                    var root=Chunk(chunk,ref p);if(root.Tag!="BONE"||p!=chunk.Length)throw new InvalidDataException("Invalid KIN root bone.");
                    ReadBone(chunk,root.Start,root.End,-1,bones);break;
                case "EVNT":
                    if(events is not null||U(chunk,ref p)!=100)throw new InvalidDataException("Unproven or duplicate KIN event container.");
                    events=chunk.ToArray();break;
                case "FRAM":rawFrames.Add(chunk.ToArray());break;
                default:throw new InvalidDataException("Unproven KIN chunk "+ch.Tag);
            }
        }
        if(name is null||bones.Count==0||events is null||rawFrames.Count!=frameCount)
            throw new InvalidDataException("Incomplete KIN resource owners.");
        var frames=new NativeKinPose[frameCount][];
        foreach(byte[] raw in rawFrames)
        {
            int p=0;if(U(raw,ref p)!=100)throw new InvalidDataException("Unproven KIN frame version.");
            int index=checked((int)U(raw,ref p));
            if(index<0||index>=frameCount||frames[index]is not null)throw new InvalidDataException("Invalid or duplicate KIN frame identity.");
            var values=new NativeKinPose[bones.Count];
            for(int i=0;i<values.Length;i++)
            {
                Vector3 t=new(F(raw,ref p),F(raw,ref p),F(raw,ref p));
                Quaternion q=new(F(raw,ref p),F(raw,ref p),F(raw,ref p),F(raw,ref p));
                values[i]=NativeKinMath.NormalizeV100(t,q,scale);
            }
            if(p!=raw.Length)throw new InvalidDataException("Unconsumed KIN100 frame fields.");
            // 991ac0 walks backwards so every parent remains in its original
            // normalized source frame while its children are converted.
            for(int i=values.Length-1;i>=0;i--)
                if(bones[i].Parent>=0)values[i]=NativeKinMath.ParentRelative(values[i],values[bones[i].Parent]);
            frames[index]=values;
        }
        return new(hash,name,version,frameCount,fps,bones.ToArray(),frames,events);
    }
}
