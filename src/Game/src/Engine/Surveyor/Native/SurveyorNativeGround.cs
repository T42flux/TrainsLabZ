using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TrainzLab.Engine.Surveyor.Native;

public readonly record struct SurveyorNativeMaterial(byte Slot,byte Weight,byte Rotation);
public sealed record SurveyorNativeGroundVertex(uint HeightBits,SurveyorNativeMaterial[] Materials);
public sealed record SurveyorNativeWater(short X,short Y,uint HeightBits);
public sealed record SurveyorNativeGroundSection(int X,int Y,int VertexOffset,int TrailerOffset,int WaterCount);

/// <summary>Original GND13/14, 76x76 PADDED vertices/section (not editor73x73).
/// Uses retained independent gnd_v2.py grammar. Raw file-level block, palettes,
/// rotations/weights, section order,8192-byte trailers and all untouched bytes
/// survive edits. No invented normal/minimap/shoreline regeneration.</summary>
public sealed partial class SurveyorNativeGround
{
    private byte[] _bytes;
    private readonly record struct Vertex(int Offset, int Length, int Height, byte MaterialCount);
    private sealed class Section
    {
        internal int X,Y,Descriptor,Start,Trailer,WaterOffset,WaterCount;
        internal readonly List<(int Offset,SurveyorNativeKuid? Key,float Usage)> Slots=new();
        internal readonly Vertex[] Vertices = new Vertex[76 * 76];
    }
    private List<Section> _sections = new();
    private Dictionary<(int X, int Y), Section> _bySector = new();
    public IReadOnlyList<SurveyorNativeGroundSection> Sections=>_sections.Select(s=>new SurveyorNativeGroundSection(s.X,s.Y,s.Start,s.Trailer,s.WaterCount)).ToArray();
    public SurveyorNativeGround(byte[] bytes){_bytes=(byte[])bytes.Clone();Parse();}
    public byte[] Encode()=>(byte[])_bytes.Clone();
#if TRAINZLAB_SURVEYOR_90S1
    internal byte[]? EditHeights14(IReadOnlyDictionary<(long X, long Y), float> heights)
    {
        byte[] result = SurveyorGndFast96.SetHeights(_bytes, heights);
        return ReferenceEquals(result, _bytes) ? null : result;
    }
#endif
    private Section Find(int x, int y) => _bySector.TryGetValue((x, y), out var section) ? section :
        throw new InvalidOperationException("No original GND sector at those coordinates.");
    private static int Index(int x,int y)
    {if(x<0||y<0||x>=76||y>=76)throw new ArgumentOutOfRangeException("Padded GND indices must be0..75.");return y*76+x;}
    public SurveyorNativeGroundVertex VertexAt(int sx, int sy, int paddedX, int paddedY)
    {
        var vertex = Find(sx, sy).Vertices[Index(paddedX, paddedY)];
        return new(HeightBits(vertex), Materials(vertex));
    }

    internal IEnumerable<(long X, long Y, float Height, float Distance)> HeightDisc13(float east, float north, float radius)
    {
        long x0 = (long)MathF.Floor((east - radius) / 10f), x1 = (long)MathF.Ceiling((east + radius) / 10f);
        long y0 = (long)MathF.Floor((north - radius) / 10f), y1 = (long)MathF.Ceiling((north + radius) / 10f);
        for (long y = y0; y <= y1; y++)
            for (long x = x0; x <= x1; x++)
            {
                float dx = x * 10f - east, dy = y * 10f - north, distance = MathF.Sqrt(dx * dx + dy * dy);
                if (distance < radius && FirstPaddedHeight12(x, y) is float height)
                    yield return (x, y, height, distance);
            }
    }

    internal float? FirstPaddedHeight12(long x, long y)
    {
        foreach (var section in _sections)
        {
            long px = x - 72L * section.X + 2, py = y - 72L * section.Y + 2;
            if ((ulong)px < 76 && (ulong)py < 76)
                return BitConverter.UInt32BitsToSingle(HeightBits(section.Vertices[(int)py * 76 + (int)px]));
        }
        return null;
    }

    internal uint HeightBitsAt97f11(int sx, int sy, int paddedX, int paddedY)
        => HeightBits(Find(sx, sy).Vertices[Index(paddedX, paddedY)]);

    internal float[] BoardHeights08(int sx, int sy)
    {
        var records = Find(sx, sy).Vertices;
        var heights = new float[records.Length];
        for (int i = 0; i < records.Length; i++)
            heights[i] = BitConverter.UInt32BitsToSingle(HeightBits(records[i]));
        return heights;
    }

    internal bool HasSameGroundHeights98(SurveyorNativeGround other)
    {
        if (_sections.Count != other._sections.Count) return false;
        for (int s=0;s<_sections.Count;s++)
        {
            var a=_sections[s];
            var b=other._sections[s];
            if (a.X!=b.X || a.Y!=b.Y) return false;
            for (int i=0;i<a.Vertices.Length;i++)
                if (HeightBits(a.Vertices[i])!=other.HeightBits(b.Vertices[i])) return false;
        }
        return true;
    }

    private uint HeightBits(Vertex vertex) => vertex.Height < 0 ? 0u : NativeBytes.U32(_bytes, vertex.Height);

    private SurveyorNativeMaterial[] Materials(Vertex vertex)
    {
        if (_bytes[vertex.Offset] is 0xfe or 0xfd)
            return [new(_bytes[vertex.Offset + 1], 255, _bytes[vertex.Offset + 2])];
        var materials = new SurveyorNativeMaterial[vertex.MaterialCount];
        for (int n = 0; n < materials.Length; n++)
        {
            int offset = vertex.Offset + n * 3;
            materials[n] = new(_bytes[offset], _bytes[offset + 1], _bytes[offset + 2]);
        }
        return materials;
    }
    public IReadOnlyList<SurveyorNativeWater> WaterAt(int sx,int sy)
    {
        var s=Find(sx,sy);return Enumerable.Range(0,s.WaterCount).Select(i=>
        {int p=s.WaterOffset+4+i*8;return new SurveyorNativeWater(NativeBytes.I16(_bytes,p),NativeBytes.I16(_bytes,p+2),NativeBytes.U32(_bytes,p+4));}).ToArray();
    }
    internal Dictionary<(short X, short Y), float>? WaterLookup06(int sx, int sy)
    {
        if (!_bySector.TryGetValue((sx, sy), out var section) || section.WaterCount == 0) return null;
        var result = new Dictionary<(short X, short Y), float>(section.WaterCount);
        for (int i = 0, offset = section.WaterOffset + 4; i < section.WaterCount; i++, offset += 8)
            result[(NativeBytes.I16(_bytes, offset), NativeBytes.I16(_bytes, offset + 2))] = NativeBytes.F32(_bytes, offset + 4);
        return result;
    }

    internal (bool Loaded, SurveyorNativeKuid? Resource, byte Rotation) DominantTexture10(long x, long y, int? hitSectorX = null, int? hitSectorY = null)
    {
        int sx = (int)Math.Floor(x / 72d), sy = (int)Math.Floor(y / 72d);
        if (!_bySector.TryGetValue((sx, sy), out var section) &&
            (hitSectorX is not int hx || hitSectorY is not int hy ||
             !_bySector.TryGetValue((hx,hy), out section))) return (false, null, 0);
        long px = x - section.X * 72L + 2, py = y - section.Y * 72L + 2;
        if ((ulong)px >= 76 || (ulong)py >= 76) return (false, null, 0);
        var vertex = section.Vertices[Index((int)px, (int)py)];
        int offset = vertex.Offset, slot = 0, greatest = -1;
        byte rotation = 0;
        if (_bytes[offset] is 0xfe or 0xfd)
        {
            slot = _bytes[offset + 1];
            rotation = _bytes[offset + 2];
        }
        else
            for (int i = 0; i < vertex.MaterialCount; i++, offset += 3)
            {
                int weight = _bytes[offset + 1];
                if (weight <= greatest) continue;
                greatest = weight;
                slot = _bytes[offset];
                rotation = _bytes[offset + 2];
            }
        return (true, slot < section.Slots.Count ? section.Slots[slot].Key : null, rotation);
    }

    public IReadOnlyList<SurveyorNativeKuid?> PaletteAt(int sx,int sy)=>Find(sx,sy).Slots.Select(s=>s.Key).ToArray();
    public byte[] TrailerAt(int sx,int sy)=>NativeBytes.Slice(_bytes,Find(sx,sy).Trailer,8192);
    private void Parse()
    {
        NativeBytes.Bounds(_bytes,0,8);if(!_bytes.AsSpan(0,3).SequenceEqual("GND"u8))throw new InvalidDataException("Original GND magic mismatch.");
        if(_bytes[3] is not (13 or 14))throw new NotSupportedException("Unknown GND version; preserve opaque rather than migrate.");
        int count=NativeBytes.Size(NativeBytes.U32(_bytes,4),4096);NativeBytes.Bounds(_bytes,8,count*20);
        _sections = new(count);
        _bySector = new(count);
        int previousEnd = 8 + count * 20;
        for(int i=0;i<count;i++)
        {
            int d=8+i*20;var s=new Section{X=NativeBytes.I32(_bytes,d),Y=NativeBytes.I32(_bytes,d+4),Descriptor=d,Start=NativeBytes.Size(NativeBytes.U32(_bytes,d+12)),Trailer=NativeBytes.Size(NativeBytes.U32(_bytes,d+16))};
            if(!_bySector.TryAdd((s.X,s.Y),s)||!_bytes.AsSpan(d+8,4).SequenceEqual("sceS"u8)||s.Start<previousEnd||s.Trailer<s.Start)throw new InvalidDataException("Invalid/overlapping GND section descriptor.");
            NativeBytes.Bounds(_bytes,s.Trailer,8192);int p=s.Start;
            int slots=NativeBytes.Size(NativeBytes.U32(_bytes,p),250);p+=4;
            for(int j=0;j<slots;j++)
            {
                int start=p;float usage=NativeBytes.F32(_bytes,p);p+=4;
                if(!float.IsFinite(usage)||usage<0||usage!=MathF.Floor(usage))throw new InvalidDataException("Invalid GND palette usage.");
                SurveyorNativeKuid? key=null;
                if(usage!=0){key=new(NativeBytes.U32(_bytes,p),NativeBytes.U32(_bytes,p+4));p+=8;}
                s.Slots.Add((start,key,usage));
            }
            s.WaterOffset=p;s.WaterCount=NativeBytes.Size(NativeBytes.U32(_bytes,p),1296);p+=4;NativeBytes.Bounds(_bytes,p,s.WaterCount*8);p+=s.WaterCount*8;
            int[] actualUsage = new int[slots];
            void RegisterMaterial(byte slot)
            {
                if (slot >= slots || s.Slots[slot].Key is null)
                    throw new InvalidDataException("GND references empty/missing palette slot.");
                actualUsage[slot]++;
            }
            for (int n = 0; n < s.Vertices.Length; n++)
            {
                NativeBytes.Bounds(_bytes, p, 1);
                int start = p, height;
                byte materialCount = 0, op = _bytes[p++];
                if(op is 0xfe or 0xfd)
                {
                    NativeBytes.Bounds(_bytes, p, 2);
                    RegisterMaterial(_bytes[p]);
                    materialCount = 1;
                    p += 2;
                    height=op==0xfe?-1:p;if(op==0xfd)p+=4;
                }
                else
                {
                    p--;
                    while(true)
                    {
                        NativeBytes.Bounds(_bytes,p,1);if(_bytes[p]==0xff){p++;break;}
                        if (materialCount == 3) throw new InvalidDataException("GND vertex exceeds three material layers.");
                        NativeBytes.Bounds(_bytes, p, 3);
                        RegisterMaterial(_bytes[p]);
                        materialCount++;
                        p += 3;
                    }
                    height=p;p+=4;
                }
                NativeBytes.Bounds(_bytes,start,p-start);if(p>s.Trailer)throw new InvalidDataException("GND vertex overlaps trailer.");
                s.Vertices[n] = new(start, p - start, height, materialCount);
            }
            if(p!=s.Trailer||s.Slots.Where((slot,j)=>slot.Usage!=actualUsage[j]).Any())throw new InvalidDataException("GND vertex extent/palette usage mismatch.");
            _sections.Add(s);previousEnd=s.Trailer+8192;
        }
    }
    private void Replace(int offset,int count,byte[] replacement,byte[]? input=null)
    {
        int delta=replacement.Length-count;byte[] candidate=NativeBytes.Replace(input??_bytes,offset,count,replacement);
        foreach(var s in _sections)
        {
            if(s.Start>offset)NativeBytes.U32(candidate,s.Descriptor+12,checked((uint)(s.Start+delta)));
            if(s.Trailer>=offset+count)NativeBytes.U32(candidate,s.Descriptor+16,checked((uint)(s.Trailer+delta)));
        }
        var validated = new SurveyorNativeGround(candidate);
        _bytes = validated._bytes;
        _sections = validated._sections;
        _bySector = validated._bySector;
    }
    public void SetHeight(int sx,int sy,int paddedX,int paddedY,float height)
    {
        NativeBytes.Finite(height);var v=Find(sx,sy).Vertices[Index(paddedX,paddedY)];uint bits=BitConverter.SingleToUInt32Bits(height);
        if(v.Height<0)
        {
            if(bits==0)return;var record=new byte[7];record[0]=0xfd;record[1]=_bytes[v.Offset+1];record[2]=_bytes[v.Offset+2];NativeBytes.U32(record,3,bits);Replace(v.Offset,v.Length,record);
        }
        else {var candidate=(byte[])_bytes.Clone();NativeBytes.U32(candidate,v.Height,bits);_=new SurveyorNativeGround(candidate);_bytes=candidate;}
    }
    /// <summary>Coordinate-identical classic padded peers, from original
    /// (paddedIndex-2)*10 / sector720 and the observed four-row304-peer rings.
    /// Applies all serialized peers atomically; not a replacement brush/flood,
    /// normalizer, live native ring owner or GPU rebuild.</summary>
    public int SetHeightWithPeers(int sx,int sy,int paddedX,int paddedY,float height)
    {
        _=Find(sx,sy);_=Index(paddedX,paddedY);NativeBytes.Finite(height);
        long x=(long)sx*72+paddedX-2,y=(long)sy*72+paddedY-2;
        var peers=_sections.Select(s=>(Section:s,X:x-(long)s.X*72+2,Y:y-(long)s.Y*72+2)).Where(p=>p.X>=0&&p.X<76&&p.Y>=0&&p.Y<76).ToArray();
        var candidate=new SurveyorNativeGround(_bytes);
        foreach(var peer in peers)candidate.SetHeight(peer.Section.X,peer.Section.Y,(int)peer.X,(int)peer.Y,height);
        _bytes = candidate._bytes;
        _sections = candidate._sections;
        _bySector = candidate._bySector;
        return peers.Length;
    }
    public void SetWater(int sx,int sy,short x,short y,float? height)
    {
        if(x<0||y<0||x>=36||y>=36)throw new ArgumentOutOfRangeException("Original classic water indices must be0..35.");if(height is {} h)NativeBytes.Finite(h);
        var s=Find(sx,sy);var rows=WaterAt(sx,sy).ToList();int index=rows.FindIndex(w=>w.X==x&&w.Y==y);
        if(rows.Count(w=>w.X==x&&w.Y==y)>1)throw new InvalidDataException("Duplicate original water cell cannot be safely edited.");
        if(height is {} value){var row=new SurveyorNativeWater(x,y,BitConverter.SingleToUInt32Bits(value));if(index<0)rows.Add(row);else rows[index]=row;}
        else if(index<0)return;else rows.RemoveAt(index);
        byte[] b=new byte[4+rows.Count*8];NativeBytes.U32(b,0,(uint)rows.Count);
        for(int i=0;i<rows.Count;i++)
        {int p=4+i*8;System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(p,2),rows[i].X);System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(p+2,2),rows[i].Y);NativeBytes.U32(b,p+4,rows[i].HeightBits);}
        Replace(s.WaterOffset,4+s.WaterCount*8,b);
    }
    public void SetMaterials(int sx,int sy,int paddedX,int paddedY,SurveyorNativeMaterial[] layers)
    {
        if(layers.Length>3||layers.Select(l=>l.Slot).Distinct().Count()!=layers.Length||layers.Sum(l=>(int)l.Weight)!=255)throw new ArgumentException("Provide up to three unique materials with total weight255.");
        var s=Find(sx,sy);var v=s.Vertices[Index(paddedX,paddedY)];var delta=new int[s.Slots.Count];
        foreach (var old in Materials(v)) delta[old.Slot]--;
        foreach(var l in layers){if(l.Slot>=s.Slots.Count||s.Slots[l.Slot].Key is null)throw new NotSupportedException("New palette-resource admission is not implemented; use original occupied slots.");delta[l.Slot]++;}
        var candidate=(byte[])_bytes.Clone();
        for(int i=0;i<delta.Length;i++)if(delta[i]!=0)
        {
            float usage=s.Slots[i].Usage+delta[i];if(usage<=0)throw new NotSupportedException("Last-reference palette removal requires explicit resource retirement; file is unchanged.");
            NativeBytes.F32(candidate,s.Slots[i].Offset,usage);
        }
        uint bits=v.Height<0?0:NativeBytes.U32(_bytes,v.Height);byte[] bytes;
        if(layers.Length==1&&layers[0].Weight==255)
        {bytes=new byte[bits==0?3:7];bytes[0]=bits==0?(byte)0xfe:(byte)0xfd;bytes[1]=layers[0].Slot;bytes[2]=layers[0].Rotation;if(bits!=0)NativeBytes.U32(bytes,3,bits);}
        else
        {bytes=new byte[layers.Length*3+5];for(int i=0;i<layers.Length;i++){bytes[i*3]=layers[i].Slot;bytes[i*3+1]=layers[i].Weight;bytes[i*3+2]=layers[i].Rotation;}bytes[layers.Length*3]=0xff;NativeBytes.U32(bytes,layers.Length*3+1,bits);}
        Replace(v.Offset,v.Length,bytes,candidate);
    }
}
