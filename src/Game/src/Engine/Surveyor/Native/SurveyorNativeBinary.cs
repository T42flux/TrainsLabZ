using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace TrainzLab.Engine.Surveyor.Native;

internal static class NativeBytes
{
    internal static void Bounds(byte[] bytes,int offset,int length)
    { if(offset<0||length<0||(long)offset+length>bytes.Length)throw new InvalidDataException("Truncated original stream."); }
    internal static uint U32(byte[] b,int p){Bounds(b,p,4);return BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(p,4));}
    internal static int I32(byte[] b,int p)=>unchecked((int)U32(b,p));
    internal static short I16(byte[] b,int p){Bounds(b,p,2);return BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(p,2));}
    internal static float F32(byte[] b,int p)=>BitConverter.UInt32BitsToSingle(U32(b,p));
    internal static void U32(byte[] b,int p,uint v){Bounds(b,p,4);BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(p,4),v);}
    internal static void F32(byte[] b,int p,float value)=>U32(b,p,BitConverter.SingleToUInt32Bits(value));
    internal static byte[] Slice(byte[] b,int p,int n){Bounds(b,p,n);return b.AsSpan(p,n).ToArray();}
    internal static byte[] Replace(byte[] b,int p,int count,byte[] replacement)
    {Bounds(b,p,count);var result=new byte[checked(b.Length-count+replacement.Length)];b.AsSpan(0,p).CopyTo(result);replacement.CopyTo(result,p);b.AsSpan(p+count).CopyTo(result.AsSpan(p+replacement.Length));return result;}
    internal static int Size(uint v,int maximum=128*1024*1024)
    {if(v>maximum)throw new InvalidDataException("Original stream extent exceeds bounded codec capacity.");return (int)v;}
    internal static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    internal static void Finite(float value){if(!float.IsFinite(value))throw new ArgumentException("Edited values must be finite; unchanged raw original bits remain preserved.");}
}

/// <summary>Original eight-byte resource key: content first, packed user/version
/// second in record streams. Raw words retained; no invented zero-version key.</summary>
public readonly record struct SurveyorNativeKuid(uint Content,uint PackedUser)
{
    internal bool IsNullResource97f11 => Content == uint.MaxValue && PackedUser == uint.MaxValue;
    public uint Version=>PackedUser>>25;
    // Original KUID unpacker sign-extends author bit24; the high7 bits are
    // the independent revision. Builtin authors include -10 and -18, not only
    // the -1/-2 sentinels. Raw packed storage and resource identity never change.
    public int User=>unchecked((int)(PackedUser<<7))>>7;
    public override string ToString()=>$"{User}:{Content}:{Version}";
}
public readonly record struct SurveyorNativeCoordinate(short SectorX,short SectorY,uint XBits,uint YBits,uint ZBits)
{
    public float X=>BitConverter.UInt32BitsToSingle(XBits);
    public float Y=>BitConverter.UInt32BitsToSingle(YBits);
    public float Z=>BitConverter.UInt32BitsToSingle(ZBits);
    internal static SurveyorNativeCoordinate Read(byte[] bytes,int p)=>new(NativeBytes.I16(bytes,p),NativeBytes.I16(bytes,p+2),NativeBytes.U32(bytes,p+4),NativeBytes.U32(bytes,p+8),NativeBytes.U32(bytes,p+12));
    internal byte[] Bytes()
    {
        var b=new byte[16];BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(0,2),SectorX);BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(2,2),SectorY);
        NativeBytes.U32(b,4,XBits);NativeBytes.U32(b,8,YBits);NativeBytes.U32(b,12,ZBits);return b;
    }
    public static SurveyorNativeCoordinate FromLocal(short sx,short sy,float x,float y,float z)
    {NativeBytes.Finite(x);NativeBytes.Finite(y);NativeBytes.Finite(z);return new(sx,sy,BitConverter.SingleToUInt32Bits(x),BitConverter.SingleToUInt32Bits(y),BitConverter.SingleToUInt32Bits(z));}
}
