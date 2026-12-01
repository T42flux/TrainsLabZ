using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TrainzLab.Engine.Surveyor.Native;

public sealed record SurveyorNativeLayer(byte Slot,byte Flags,byte[] NameBytes);
public sealed record SurveyorNativeLayerOverride(byte Slot,byte Flags);

/// <summary>Original .lyr version1/2, bank1 slots0..63 / bank2 slots128..191.
/// Retains raw NUL-terminated name bytes and all layer flag bits. The file does
/// NOT persist native heap/stable layer object IDs; slots ARE the wire identity.</summary>
public sealed class SurveyorNativeLayers
{
    private const string HighlandRouteLayersSha98 = "9747d09e910e3671ea1fb3bd027d9c11ba8e58cf52dde9f5ed2b146479f1553f";
    private const string HighlandSessionLayersSha98 = "ae989a0ed700c6ffa8bce92c663913bfcf64db582ade60270366044e68fe6b7d";
    private byte[] _bytes;
    public uint Version {get;private set;}
    public int Bank {get;}
    private sealed record Row(int Start,int Name,int Length,int Flag,byte Slot);
    private List<Row> _rows=new();
    private List<SurveyorNativeLayerOverride> _overrides=new();
    public IReadOnlyList<SurveyorNativeLayer> Layers=>_rows.Select(r=>new SurveyorNativeLayer(r.Slot,_bytes[r.Flag],NativeBytes.Slice(_bytes,r.Name,r.Length))).ToArray();
    public IReadOnlyList<SurveyorNativeLayerOverride> Overrides=>_overrides.ToArray();
    public SurveyorNativeLayers(byte[] bytes,int bank){if(bank is not (1 or 2))throw new ArgumentException("Original layer bank must be1or2.");Bank=bank;_bytes=(byte[])bytes.Clone();Parse();}
    public byte[] Encode()=>(byte[])_bytes.Clone();
    private void Parse()
    {
        Version=NativeBytes.U32(_bytes,0);
        bool highland = Version == 4;
        if (highland && NativeBytes.Hash(_bytes) != (Bank == 1 ? HighlandRouteLayersSha98 : HighlandSessionLayersSha98))
            throw new InvalidDataException("Unknown Highland LYR4 bank.");
        if(Version is not (1 or 2 or 4))throw new NotSupportedException("Unknown original layer version; retain file opaque.");
        int p=4;byte B(){NativeBytes.Bounds(_bytes,p,1);return _bytes[p++];}
        _rows=new();_overrides=new();
        if((Version==2||highland)&&Bank==2)
        {
            int count=B();var seen=new HashSet<byte>();
            for(int i=0;i<count;i++){byte slot=B(),flags=B();if(slot>=64||(flags&~4)!=0||!seen.Add(slot))throw new InvalidDataException("Invalid original layer override.");_overrides.Add(new(slot,flags));}
        }
        int n=B();if(n>64)throw new InvalidDataException("Too many layer slots.");var slots=new HashSet<byte>();
        for(int i=0;i<n;i++)
        {
            int start=p;byte slot=B();if(!(Bank==1?slot<64:slot>=128&&slot<192)||!slots.Add(slot))throw new InvalidDataException("Duplicate/out-of-bank layer slot.");
            int length=NativeBytes.Size(NativeBytes.U32(_bytes,p),1024*1024);p+=4;NativeBytes.Bounds(_bytes,p,length+1);
            if(length==0||_bytes[p+length-1]!=0||Array.IndexOf(_bytes,(byte)0,p,length-1)>=0)throw new InvalidDataException("Invalid original layer name.");
            int name=p;p+=length;_rows.Add(new(start,name,length,p,slot));p++;
        }
        if (highland)
        {
            // The two exact source tails stay opaque. Their independent pins
            // authenticate the differing route and profile byte words.
            p = checked(p + 4);
        }
        if(p!=_bytes.Length)throw new InvalidDataException("Unconsumed original layer bytes.");
    }
    public void SetFlags(byte slot,byte mask,bool enabled)
    {RequireMutable98();var r=_rows.Single(r=>r.Slot==slot);_bytes[r.Flag]=enabled?(byte)(_bytes[r.Flag]|mask):(byte)(_bytes[r.Flag]&~mask);}
    private void RequireMutable98()
    {
        if (Version == 4) throw new NotSupportedException("Highland layer edits require their original LYR4 writer.");
    }
    public void Rename(byte slot,byte[] nulTerminatedName)
    {
        RequireMutable98();
        if(nulTerminatedName.Length==0||nulTerminatedName[^1]!=0||nulTerminatedName.AsSpan(0,nulTerminatedName.Length-1).Contains((byte)0))throw new ArgumentException("Provide raw original name bytes with exactly one trailing NUL.");
        var r=_rows.Single(r=>r.Slot==slot);var replacement=new byte[4+nulTerminatedName.Length];NativeBytes.U32(replacement,0,(uint)nulTerminatedName.Length);nulTerminatedName.CopyTo(replacement,4);
        var candidate=NativeBytes.Replace(_bytes,r.Name-4,4+r.Length,replacement);
        _=new SurveyorNativeLayers(candidate,Bank);_bytes=candidate;Parse();
    }
}
