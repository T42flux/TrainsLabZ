using System.Buffers.Binary;
using System.Security.Cryptography;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal static class NativeDomainBytes93
{
    internal static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    internal static uint U(byte[] b,int p)=>BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(p,4));
    internal static int Extent(byte[] b,int p,int limit=128*1024*1024)
    {uint n=U(b,p);if(n>limit)throw new InvalidDataException("Native framed extent exceeds its codec budget.");return (int)n;}
    internal static SurveyorNativeCoordinate Coordinate(byte[] b,int p)=>new(BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(p,2)),BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(p+2,2)),U(b,p+4),U(b,p+8),U(b,p+12));
    internal static void RequireFinite(SurveyorNativeCoordinate p)
    {if(!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z))throw new InvalidDataException("Native Actor has a nonfinite serialized pose.");}
    internal static string Kuid(SurveyorNativeKuid k)=>$"{k.User}:{k.Content}";
}

public readonly record struct NativeDomainKey93(string Member,uint Id)
{
    public override string ToString()=>Member+":"+Id;
}

public sealed class NativeDomainFrame93
{
    private readonly byte[] bytes;
    public string Sha256 {get;}
    public int Length=>bytes.Length;
    public NativeDomainFrame93(byte[] encoded){bytes=(byte[])encoded.Clone();Sha256=NativeDomainBytes93.Hash(bytes);}
    public byte[] Capture()=>(byte[])bytes.Clone();
}
