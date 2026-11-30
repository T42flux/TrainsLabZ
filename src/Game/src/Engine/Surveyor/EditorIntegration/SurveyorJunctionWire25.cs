using System.Buffers.Binary;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

// Isolated next-cohort source, NOT adopted into the immutable23supplier runtime.
// Native4bd058/5ef7a0 wire layout, not MOJunction object-memory offsets.
public sealed record SurveyorJunctionWire25(uint Id,uint Content,uint PackedUser,byte[] MapObjectPrefix,
    bool HasPrimaryWindow,uint InnerRangeBits,uint OuterRangeBits,uint Handle,uint DistanceBits,bool Forward,
    byte Policy,byte SecondaryPolicy)
{
    private const uint Tag=0x6a6e4f62;
    private static uint U(ReadOnlySpan<byte> bytes,int at)
    {if(at<0||at>bytes.Length-4)throw new InvalidDataException("Truncated junction wire word.");return BinaryPrimitives.ReadUInt32LittleEndian(bytes[at..]);}
    private static void W(Span<byte> bytes,int at,uint value)=>BinaryPrimitives.WriteUInt32LittleEndian(bytes[at..],value);
    private static int PrefixLength(ReadOnlySpan<byte> data)
    {
        if(data.Length<9||U(data,0)!=4||data[8]>1)throw new InvalidDataException("Unknown original MapObject prefix.");
        int actor=9;
        if(data[8]==1)
        {
            if(data.Length<actor+16||!data.Slice(actor,4).SequenceEqual("ACS$"u8)||U(data,actor+4)!=1||U(data,actor+8)!=0)throw new InvalidDataException("Unknown script-properties envelope.");
            uint extent=U(data,actor+12);if(extent>1024*1024)throw new InvalidDataException("Oversized script-properties prefix.");actor=checked(actor+16+(int)extent);
        }
        if(actor>data.Length-34||data[actor]!=1)throw new InvalidDataException("Unknown Actor prefix.");
        for(int p=actor+5;p<=actor+25;p+=4)if(!float.IsFinite(BitConverter.UInt32BitsToSingle(U(data,p))))throw new InvalidDataException("Nonfinite original Actor pose.");
        byte layer=data[actor+29];if(layer is >=64 and <128 or >=192)throw new InvalidDataException("Unknown original actor layer.");
        uint length=U(data,actor+30);if(length<1||length>65536)throw new InvalidDataException("Unknown original actor name extent.");
        int end=checked(actor+34+(int)length);if(end>data.Length||data[end-1]!=0)throw new InvalidDataException("Unterminated original actor name.");
        return end;
    }
    public static SurveyorJunctionWire25 Read(ReadOnlySpan<byte> record)
    {
        if(record.Length<20||U(record,4)!=Tag||U(record,16)!=(uint)(record.Length-20))throw new InvalidDataException("Not a complete original bOnjrecord.");
        var payload=record[20..];int prefix=PrefixLength(payload),p=prefix;
        if(U(payload,p)!=2)throw new InvalidDataException("Unreviewed trackside writer version.");p+=4;
        if(p>=payload.Length||payload[p]>1)throw new InvalidDataException("Invalid primary-window presence.");bool window=payload[p++]!=0;
        uint inner=0,outer=0;
        if(window){inner=U(payload,p);outer=U(payload,p+4);p+=8;if(!float.IsFinite(BitConverter.UInt32BitsToSingle(inner))||!float.IsFinite(BitConverter.UInt32BitsToSingle(outer)))throw new InvalidDataException("Nonfinite original primary window.");}
        if(U(payload,p)!=0)throw new InvalidDataException("Unreviewed serialized coordinate version.");p+=4;
        uint handle=U(payload,p),distance=U(payload,p+4),forward=U(payload,p+8);p+=12;
        if(handle==uint.MaxValue||!float.IsFinite(BitConverter.UInt32BitsToSingle(distance))||forward>1)throw new InvalidDataException("Invalid attached original junction coordinate.");
        if(p!=payload.Length-2)throw new InvalidDataException("Unowned junction suffix bytes.");
        return new(U(record,0),U(record,8),U(record,12),payload[..prefix].ToArray(),window,inner,outer,handle,distance,forward!=0,payload[p],payload[p+1]);
    }
    public byte[] Encode()
    {
        if(MapObjectPrefix is null||PrefixLength(MapObjectPrefix)!=MapObjectPrefix.Length)throw new InvalidDataException("Not a complete original prefix.");
        int size=checked(MapObjectPrefix.Length+4+1+(HasPrimaryWindow?8:0)+16+2);
        byte[] record=new byte[checked(20+size)];W(record,0,Id);W(record,4,Tag);W(record,8,Content);W(record,12,PackedUser);W(record,16,(uint)size);
        MapObjectPrefix.CopyTo(record,20);int p=20+MapObjectPrefix.Length;W(record,p,2);p+=4;record[p++]=HasPrimaryWindow?(byte)1:(byte)0;
        if(HasPrimaryWindow){W(record,p,InnerRangeBits);W(record,p+4,OuterRangeBits);p+=8;}
        W(record,p,0);W(record,p+4,Handle);W(record,p+8,DistanceBits);W(record,p+12,Forward?1u:0u);p+=16;record[p++]=Policy;record[p]=SecondaryPolicy;
        _=Read(record);return record;
    }
    // Actual actor/world initialization must supply the already-prepared prefix,
    // range and policy values. This codec NEVER fabricates GS/controller defaults.
    public SurveyorJunctionWire25 Reattach(uint newId,uint actualHandle,uint actualDistanceBits,bool actualForward,byte[] actualPreparedPrefix)
        =>this with{Id=newId,Handle=actualHandle,DistanceBits=actualDistanceBits,Forward=actualForward,MapObjectPrefix=(byte[])actualPreparedPrefix.Clone()};
}
