#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TerrainIntegration;

namespace TrainzLab.Engine.Surveyor.Backend22;

public sealed record SurveyorBoardContext22(string CanonicalContext,string OriginalTrkSha256,string OriginalGndSha256,string OriginalTerrainSha256);

/// <summary>PORT-ONLY dependency file. It is NOT a native Trainz format, editor
/// world or assetdb. Stores actual source donor geometry/colour/padded heights
/// and a complete destination->donor map, bound to exact native files and IDs.</summary>
public sealed class SurveyorBoardConstruction22
{
    public const string RelativeFile="port/surveyor-board-construction-v1.bin";
    public const int MaxBytes=64*1024*1024,MaxBoards=4096;
    internal sealed record Donor(int X,int Y,float WorldX,float WorldY,float[] Vertices,uint[] Indices,uint[] Heights,SurveyorNativeWater[] Water)
    {
        internal string Id=>Hash(EncodeDonor(this));
    }
    internal readonly SurveyorBoardContext22 Context;
    internal readonly Dictionary<string,Donor> Donors;
    internal readonly Dictionary<(int X,int Y),string> Mapping;
    internal readonly string GndHash;
    internal readonly SurveyorNativeKuid Route,Profile;
    internal readonly string NativeHash;
    public SurveyorBoardContext22 CanonicalContext22=>Context;
    public SurveyorNativeKuid CurrentRoute22=>Route;
    public SurveyorNativeKuid CurrentProfile22=>Profile;
    private SurveyorBoardConstruction22(SurveyorBoardContext22 context,Dictionary<string,Donor> donors,Dictionary<(int,int),string> map,string ground,SurveyorNativeKuid route,SurveyorNativeKuid profile,string native)
    {Context=context;Donors=donors;Mapping=map;GndHash=ground;Route=route;Profile=profile;NativeHash=native;}
    public string StateKey22=>StateKey(Context,GndHash,Mapping);
    internal static string Hash(byte[] bytes) => Hash(bytes.AsSpan());
    private static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    internal static void WriteHash(BinaryWriter w,string hash)
    {if(hash.Length!=64||hash.Any(c=>!Uri.IsHexDigit(c)))throw new InvalidDataException("Invalid source dependency digest.");w.Write(Convert.FromHexString(hash));}
    private static string ReadHash(BinaryReader r)=>Convert.ToHexString(ReadBytes(r,32)).ToLowerInvariant();
    private static byte[] ReadBytes(BinaryReader r,int n){byte[] b=r.ReadBytes(n);if(b.Length!=n)throw new InvalidDataException("Truncated PORT construction file.");return b;}
    private static void Text(BinaryWriter w,string text)
    {byte[] b=new UTF8Encoding(false,true).GetBytes(text);if(b.Length==0||b.Length>1024||text.Contains('\0'))throw new InvalidDataException("Invalid canonical context identity.");w.Write(b.Length);w.Write(b);}
    private static string Text(BinaryReader r){int n=r.ReadInt32();if(n<1||n>1024)throw new InvalidDataException("Invalid context extent.");return new UTF8Encoding(false,true).GetString(ReadBytes(r,n));}
    internal static void WriteContext(BinaryWriter w,SurveyorBoardContext22 c){Text(w,c.CanonicalContext);WriteHash(w,c.OriginalTrkSha256);WriteHash(w,c.OriginalGndSha256);WriteHash(w,c.OriginalTerrainSha256);}
    private static SurveyorBoardContext22 ReadContext(BinaryReader r)=>new(Text(r),ReadHash(r),ReadHash(r),ReadHash(r));
    internal static string StateKey(SurveyorBoardContext22 context,string ground,IReadOnlyDictionary<(int X,int Y),string> mapping)
    {
        using var m=new MemoryStream();using(var w=new BinaryWriter(m,Encoding.UTF8,true))
        {WriteContext(w,context);WriteHash(w,ground);w.Write(mapping.Count);foreach(var row in mapping.OrderBy(p=>p.Key.Y).ThenBy(p=>p.Key.X)){w.Write(row.Key.X);w.Write(row.Key.Y);WriteHash(w,row.Value);}}
        return Hash(m.ToArray());
    }
    public static Dictionary<string, byte[]> NativeFiles(IReadOnlyDictionary<string, byte[]> all)
        => NativeMembers(all).ToDictionary(pair => pair.Key, pair => (byte[])pair.Value.Clone(), StringComparer.Ordinal);

    private static IEnumerable<KeyValuePair<string, byte[]>> NativeMembers(IReadOnlyDictionary<string, byte[]> all)
    {
        foreach (var pair in all)
        {
            if(string.Equals(pair.Key,RelativeFile,StringComparison.OrdinalIgnoreCase))
            {if(pair.Key!=RelativeFile)throw new InvalidDataException("Case-aliased PORT construction dependency.");continue;}
            if(pair.Key.StartsWith('/')||pair.Key.Contains('\\')||pair.Key.Contains(':')||pair.Key.Split('/').Any(s=>s is "" or "." or ".."))throw new InvalidDataException("Unsafe native handoff member.");
            yield return pair;
        }
    }
    public static string NativeFingerprint(IReadOnlyDictionary<string,byte[]> files)
        => NativeFingerprintCore98(files, null);

    internal static string NativeFingerprintFromVerifiedDigests98(IReadOnlyDictionary<string,byte[]> files,
        IReadOnlyDictionary<string,byte[]> verifiedDigests)
        => NativeFingerprintCore98(files, verifiedDigests);

    private static string NativeFingerprintCore98(IReadOnlyDictionary<string,byte[]> files,
        IReadOnlyDictionary<string,byte[]>? verifiedDigests)
    {
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer, Encoding.UTF8, true))
        {
            foreach (var pair in NativeMembers(files).OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                byte[] name = Encoding.UTF8.GetBytes(pair.Key);
                writer.Write(name.Length);
                writer.Write(name);
                writer.Write(pair.Value.LongLength);
                writer.Write(verifiedDigests is null ? SHA256.HashData(pair.Value) : verifiedDigests[pair.Key]);
            }
        }
        return Hash(buffer.ToArray());
    }
    private static (SurveyorNativeKuid Route,SurveyorNativeKuid Profile) Identities(IReadOnlyDictionary<string,byte[]> files)
    {
        var route=new SurveyorNativeConfig(files["route/config.chump"]);var profile=new SurveyorNativeConfig(files["session/config.chump"]);
        var r=route.ReadKuid("kuid");var p=profile.ReadKuid("kuid");
        if(route.ReadText("kind")!="map"||profile.ReadText("kind")!="profile"||profile.ReadKuid("map-kuid")!=r)throw new InvalidDataException("Actual native map/profile identity mismatch.");return(r,p);
    }
    private static int DonorLength(Donor d) => checked(32 +
        (d.Vertices.Length + d.Indices.Length + d.Heights.Length) * sizeof(uint) + d.Water.Length * 8);

    private static void WriteDonor(BinaryWriter writer, Donor d)
    {
        writer.Write(d.X);
        writer.Write(d.Y);
        writer.Write(d.WorldX);
        writer.Write(d.WorldY);
        writer.Write(d.Vertices.Length);
        if (BitConverter.IsLittleEndian) writer.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(d.Vertices.AsSpan()));
        else foreach (float value in d.Vertices) writer.Write(value);
        writer.Write(d.Indices.Length);
        if (BitConverter.IsLittleEndian) writer.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(d.Indices.AsSpan()));
        else foreach (uint index in d.Indices) writer.Write(index);
        writer.Write(d.Heights.Length);
        if (BitConverter.IsLittleEndian) writer.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(d.Heights.AsSpan()));
        else foreach (uint height in d.Heights) writer.Write(height);
        writer.Write(d.Water.Length);
        foreach (var cell in d.Water)
        {
            writer.Write(cell.X);
            writer.Write(cell.Y);
            writer.Write(cell.HeightBits);
        }
    }

    internal static byte[] EncodeDonor(Donor d)
    {
        var output = new byte[DonorLength(d)];
        using var stream = new MemoryStream(output);
        using var writer = new BinaryWriter(stream);
        WriteDonor(writer, d);
        return output;
    }
    private static bool SameDonor(ReadOnlySpan<byte> payload, Donor donor)
    {
        int length = DonorLength(donor);
        if (payload.Length != length) return false;
        byte[] buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(length);
        try
        {
            using var stream = new MemoryStream(buffer, 0, length, true);
            using var writer = new BinaryWriter(stream);
            WriteDonor(writer, donor);
            return stream.Position == length && payload.SequenceEqual(buffer.AsSpan(0, length));
        }
        finally { System.Buffers.ArrayPool<byte>.Shared.Return(buffer); }
    }

    private static Donor DecodeDonor(byte[] bytes, int offset, int length)
    {
        using var m=new MemoryStream(bytes, offset, length, false);using var r=new BinaryReader(m,Encoding.UTF8,true);
        int x=r.ReadInt32(),y=r.ReadInt32();float wx=r.ReadSingle(),wy=r.ReadSingle();
        if(x<short.MinValue||x>short.MaxValue||y<short.MinValue||y>short.MaxValue||!float.IsFinite(wx)||!float.IsFinite(wy))throw new InvalidDataException("Invalid real donor sector/datum.");
        if(r.ReadInt32()!=73*73*9)throw new InvalidDataException("Donor is not the actual classic source topology.");var vertices=new float[73*73*9];for(int i=0;i<vertices.Length;i++){vertices[i]=r.ReadSingle();if(!float.IsFinite(vertices[i]))throw new InvalidDataException("Nonfinite donor data.");}
        if(r.ReadInt32()!=72*72*6)throw new InvalidDataException("Invalid donor triangle extent.");var indices=new uint[72*72*6];for(int i=0;i<indices.Length;i++){indices[i]=r.ReadUInt32();if(indices[i]>=73*73)throw new InvalidDataException("Donor triangle escapes its section.");}
        if(r.ReadInt32()!=76*76)throw new InvalidDataException("Missing actual donor padded heights.");var heights=new uint[76*76];for(int i=0;i<heights.Length;i++){heights[i]=r.ReadUInt32();if(!float.IsFinite(BitConverter.UInt32BitsToSingle(heights[i])))throw new InvalidDataException("Invalid donor height.");}
        int count=r.ReadInt32();if(count<0||count>36*36)throw new InvalidDataException("Invalid donor water extent.");var water=new SurveyorNativeWater[count];for(int i=0;i<count;i++)water[i]=new(r.ReadInt16(),r.ReadInt16(),r.ReadUInt32());
        if(m.Position!=m.Length)throw new InvalidDataException("Unowned donor suffix.");
        var seen=new HashSet<(int,int)>();for(int i=0;i<73*73;i++)
        {
            float east=(vertices[i*9]-x*720f)/10,north=(-vertices[i*9+2]-y*720f)/10;int px=(int)MathF.Round(east),py=(int)MathF.Round(north);
            if(px<0||px>72||py<0||py>72||MathF.Abs(px-east)>.0001f||MathF.Abs(py-north)>.0001f||!seen.Add((px,py))||vertices[i*9+1]!=BitConverter.UInt32BitsToSingle(heights[(py+2)*76+px+2]))throw new InvalidDataException("Donor source grid/height identity mismatch.");
        }
        return new(x,y,wx,wy,vertices,indices,heights,water);
    }
    internal static SurveyorBoardConstruction22 Create(SurveyorBoardContext22 context,IReadOnlyDictionary<string,Donor> registry,IReadOnlyDictionary<(int,int),string> map,IReadOnlyDictionary<string,byte[]> native)
    {
        var ids=Identities(native);var donors=map.Values.Distinct().ToDictionary(id=>id,id=>registry.TryGetValue(id,out var donor)?donor:throw new InvalidDataException("Actual donor generation is missing."));
        var result=new SurveyorBoardConstruction22(context,donors,new(map),Hash(native["route/mapfile.gnd"]),ids.Route,ids.Profile,NativeFingerprint(native));result.ValidateNative(native);return result;
    }
    public byte[] Encode()
    {
        long size = 264L + Encoding.UTF8.GetByteCount(Context.CanonicalContext) + Mapping.Count * 40L;
        foreach (Donor donor in Donors.Values) size += 36L + DonorLength(donor);
        if (size > MaxBytes) throw new InvalidDataException("PORT construction dependency exceeds bounded capacity.");
        var bytes = new byte[(int)size];
        using var output = new MemoryStream(bytes);
        using (var writer = new BinaryWriter(output, Encoding.UTF8, true))
        {
            writer.Write("TLZBC22\0"u8);
            writer.Write(1u);
            WriteContext(writer, Context);
            writer.Write(Route.Content);
            writer.Write(Route.PackedUser);
            writer.Write(Profile.Content);
            writer.Write(Profile.PackedUser);
            WriteHash(writer, NativeHash);
            WriteHash(writer, GndHash);
            WriteHash(writer, StateKey22);
            writer.Write(Donors.Count);
            foreach (var row in Donors.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                WriteHash(writer, row.Key);
                writer.Write(DonorLength(row.Value));
                WriteDonor(writer, row.Value);
            }
            writer.Write(Mapping.Count);
            foreach (var row in Mapping.OrderBy(p => p.Key.Y).ThenBy(p => p.Key.X))
            {
                writer.Write(row.Key.X);
                writer.Write(row.Key.Y);
                WriteHash(writer, row.Value);
            }
        }
        int body = bytes.Length - 32;
        if (output.Position != body) throw new InvalidDataException("PORT construction size mismatch.");
        SHA256.HashData(bytes.AsSpan(0, body), bytes.AsSpan(body));
        return bytes;
    }
    public static SurveyorBoardConstruction22 Decode(byte[] bytes, IReadOnlyDictionary<string, byte[]> native)
        => Decode(bytes, native, null);

    internal static SurveyorBoardConstruction22 Decode(byte[] bytes, IReadOnlyDictionary<string, byte[]> native,
        IReadOnlyDictionary<string, Donor>? canonicalDonors)
    {
        if(bytes.Length<64||bytes.Length>MaxBytes||!SHA256.HashData(bytes.AsSpan(0,bytes.Length-32)).AsSpan().SequenceEqual(bytes.AsSpan(bytes.Length-32)))throw new InvalidDataException("PORT construction dependency hash/extent mismatch.");
        using var m=new MemoryStream(bytes,0,bytes.Length-32,false);using var r=new BinaryReader(m,Encoding.UTF8,true);
        if(!ReadBytes(r,8).AsSpan().SequenceEqual("TLZBC22\0"u8)||r.ReadUInt32()!=1)throw new NotSupportedException("Unknown PORT construction dependency format.");
        var context=ReadContext(r);var route=new SurveyorNativeKuid(r.ReadUInt32(),r.ReadUInt32());var profile=new SurveyorNativeKuid(r.ReadUInt32(),r.ReadUInt32());string hash=ReadHash(r),ground=ReadHash(r),state=ReadHash(r);
        int count=r.ReadInt32();if(count<1||count>MaxBoards)throw new InvalidDataException("Invalid donor count.");var donors=new Dictionary<string,Donor>(StringComparer.Ordinal);
        for (int i = 0; i < count; i++)
        {
            string id = ReadHash(r);
            int length = r.ReadInt32();
            int offset = checked((int)m.Position);
            if (length < 1 || length > 1024 * 1024 || length > m.Length - offset)
                throw new InvalidDataException("Invalid donor payload extent.");
            var payload = bytes.AsSpan(offset, length);
            if (donors.ContainsKey(id) || Hash(payload) != id)
                throw new InvalidDataException("Conflicting donor content identity.");
            if (canonicalDonors is null) donors.Add(id, DecodeDonor(bytes, offset, length));
            else
            {
                if (!canonicalDonors.TryGetValue(id, out var actual) || !SameDonor(payload, actual))
                    throw new InvalidDataException("Saved donor geometry/colour/padded data differs from the actual pinned original context.");
                donors.Add(id, actual);
            }
            m.Position += length;
        }
        count=r.ReadInt32();if(count<1||count>MaxBoards)throw new InvalidDataException("Invalid destination count.");var map=new Dictionary<(int,int),string>();for(int i=0;i<count;i++){int x=r.ReadInt32(),y=r.ReadInt32();string id=ReadHash(r);if(!donors.ContainsKey(id)||!map.TryAdd((x,y),id))throw new InvalidDataException("Missing/duplicate actual donor binding.");}
        if(m.Position!=m.Length)throw new InvalidDataException("Unowned PORT dependency bytes.");var result=new SurveyorBoardConstruction22(context,donors,map,ground,route,profile,hash);
        if(result.StateKey22!=state||!donors.Keys.ToHashSet().SetEquals(map.Values))throw new InvalidDataException("Construction state or donor membership differs.");result.ValidateNative(native);return result;
    }
    public void ValidateNative(IReadOnlyDictionary<string,byte[]> native)
    {
        var ids=Identities(native);var ground=new SurveyorNativeGround(native["route/mapfile.gnd"]);
        if(ids.Route!=Route||ids.Profile!=Profile||Hash(native["route/mapfile.gnd"])!=GndHash||NativeFingerprint(native)!=NativeHash||!Mapping.Keys.ToHashSet().SetEquals(ground.Sections.Select(s=>(s.X,s.Y))))throw new InvalidDataException("PORT donor dependency belongs to another native bundle, ground or content identity.");
    }
    public static void ValidateHandoff(IReadOnlyDictionary<string,byte[]> files)
    {if(files.TryGetValue(RelativeFile,out var bytes))_=Decode(bytes,NativeFiles(files));}
    public static byte[] RebindSaveAs(byte[] actualCompanion,IReadOnlyDictionary<string,byte[]> actualSource,IReadOnlyDictionary<string,byte[]> desired)
    {
        var source=NativeFiles(actualSource);var target=NativeFiles(desired);var doc=Decode(actualCompanion,source);
        if(!source.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(target.Keys)||source.Any(p=>p.Key is not ("route/config.chump" or "session/config.chump")&&!p.Value.AsSpan().SequenceEqual(target[p.Key])))throw new InvalidDataException("SaveAs donor rebind changed native payloads instead of only actual config identities/names.");
        return Create(doc.Context,doc.Donors,doc.Mapping,target).Encode();
    }
}
#endif
