using System.Buffers.Binary;

namespace TrainzLab.Engine;

/// <summary>Original CString archive867570/86918c: little-endian byte count,
/// optional trailing NUL,65536 admission boundary. No digit filter or8-byte cap.</summary>
public static class NativeRunningNumberArchive129
{
    public static byte[] ReadPresent(ReadOnlySpan<byte> source,out int consumed)
    {
        consumed=0;
        if(source.Length<4)throw new InvalidDataException("Original CString read error4: missing count.");
        uint length=BinaryPrimitives.ReadUInt32LittleEndian(source);
        if(length>=65536)throw new InvalidDataException("Original CString read error3: count is not below65536.");
        if(length>(uint)(source.Length-4))throw new InvalidDataException("Original CString read error4: truncated payload.");
        consumed=checked(4+(int)length);
        var field=source.Slice(4,(int)length);int nul=field.IndexOf((byte)0);
        return (nul<0?field:field[..nul]).ToArray();
    }
    public static byte[] Write(ReadOnlySpan<byte> value)
    {
        if(value.Contains((byte)0))throw new InvalidDataException("CString logical value contains an embedded NUL.");
        // Original86918c writes count0 for empty OR a byte-count+1 >=65536.
        int count=value.Length==0||value.Length>=65535?0:value.Length+1;
        byte[] result=new byte[4+count];BinaryPrimitives.WriteUInt32LittleEndian(result,(uint)count);
        if(count>0)value.CopyTo(result.AsSpan(4));
        return result;
    }
}
