using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TrainzLab.Engine.Surveyor.Native;

public sealed record SurveyorNativeKnot(uint Id,SurveyorNativeCoordinate Position,uint[] Ports,byte[] Groups);
public sealed record SurveyorNativeLink(uint Id,uint Tag,uint Start,uint End,uint Flags,SurveyorNativeKuid Asset);

/// <summary>Original TRK2: distinct consecutive version5 link and knot containers.
/// Never rebuild IDs/ports/composite children from tessellated TLTR geometry.</summary>
public sealed partial class SurveyorNativeTrack
{
    private byte[] _bytes;
    private SurveyorNativeRecords _links=null!,_knots=null!;
    public IReadOnlyList<SurveyorNativeRecord> RawLinks=>_highlandLinkOrder98??_links.Records;
    public IReadOnlyList<SurveyorNativeRecord> RawKnots=>_highlandKnotOrder98??_knots.Records;
    public SurveyorNativeTrack(byte[] bytes)
    {
        _bytes=(byte[])bytes.Clone();
        if (_bytes.AsSpan().StartsWith("HPT1"u8)) ReadHighlandBank98();
        else Parse();
    }
    private void Parse()
    {
        _links=new(_bytes,0,2);_knots=new(_bytes,_links.EndOffset);
        if(_knots.EndOffset!=_bytes.Length)throw new InvalidDataException("Unconsumed original TRK bytes.");
    }
    public byte[] Encode()=>(byte[])_bytes.Clone();
    public SurveyorNativeKnot ReadKnot(uint id)
    {
        if (IsPartitioned) return ReadHighlandKnot98(id);
        var r=_knots.Record(id);var b=_knots.Payload(id);
        // Native xVkt record used by original AuthoredRouteData/raw decoder:
        // version, packed sectors/XYZ16, then four(handle u32,group u8) ports.
        // Original emitted r3 and British corpus are version3/payload41; the
        // final byte is retained uninterpreted, not discarded as padding.
        if(r.Tag!=0x746b5678||b.Length!=41||NativeBytes.U32(b,0)!=3)throw new NotSupportedException("Unknown knot payload/version; raw record preserved.");
        return new(id,SurveyorNativeCoordinate.Read(b,4),Enumerable.Range(0,4).Select(i=>NativeBytes.U32(b,20+i*5)).ToArray(),Enumerable.Range(0,4).Select(i=>b[24+i*5]).ToArray());
    }
    public SurveyorNativeLink ReadLink(uint id)
    {
        if (IsPartitioned) return ReadHighlandLink98(id);
        var r=_links.Record(id);var b=_links.Payload(id);
        if(r.Tag!=0x746b5374||b.Length<29||NativeBytes.U32(b,0)!=6)throw new NotSupportedException("Unknown ordinary stretch payload.");
        // ANG1 0x603498 reads the v6 layer and length-prefixed string.
        // The writer 0x600fa8 emits zero bytes for a null name and one
        // NUL byte for an allocated empty name. Both occur in source maps.
        uint nameLength=NativeBytes.U32(b,25);
        if(nameLength>=0x10000||29L+nameLength!=b.Length||(nameLength!=0&&b[^1]!=0))
            throw new InvalidDataException("Invalid original stretch name extent.");
        return new(id,r.Tag,NativeBytes.U32(b,4),NativeBytes.U32(b,8),NativeBytes.U32(b,20),r.Asset);
    }
    public void SetKnotPosition(uint id,SurveyorNativeCoordinate position)
    {
        if (IsPartitioned) throw new NotSupportedException("Highland knot movement requires the partitioned track edit owner.");
        _=ReadKnot(id);NativeBytes.Finite(position.X);NativeBytes.Finite(position.Y);NativeBytes.Finite(position.Z);
        var r=_knots.Record(id);position.Bytes().CopyTo(_bytes,r.PayloadOffset+4);Parse();
    }
    /// <summary>Validate the decoded simple graph while retaining all other
    /// record classes. A false result is not repaired by inventing endpoints.</summary>
    public IReadOnlyList<string> GraphDiagnostics()
    {
        // The Highland decoder validates its actual port and carried topology before admitting the bank.
        if (IsPartitioned) return Array.Empty<string>();
        var problems=new List<string>();var knots=new Dictionary<uint,SurveyorNativeKnot>();var links=new Dictionary<uint,SurveyorNativeLink>();
        foreach(var r in RawKnots)try{knots.Add(r.Id,ReadKnot(r.Id));}catch(NotSupportedException){problems.Add("Opaque knot "+r.Id);}
        foreach(var r in RawLinks)try{links.Add(r.Id,ReadLink(r.Id));}catch(NotSupportedException){problems.Add("Opaque link "+r.Id);}
        foreach(var l in links.Values)
        {
            if(!knots.ContainsKey(l.Start)||!knots.ContainsKey(l.End))problems.Add("Missing decoded endpoint of link "+l.Id);
            else if(!knots[l.Start].Ports.Contains(l.Id)||!knots[l.End].Ports.Contains(l.Id))problems.Add("Nonreciprocal original link "+l.Id);
        }
        foreach(var k in knots.Values)foreach(uint port in k.Ports.Where(p=>p!=uint.MaxValue))
            if(!links.TryGetValue(port,out var l)||(l.Start!=k.Id&&l.End!=k.Id))problems.Add("Unresolved original port "+k.Id+":"+port);
        return problems;
    }
}
