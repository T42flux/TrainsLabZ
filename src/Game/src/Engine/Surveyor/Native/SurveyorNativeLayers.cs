using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TrainzLab.Engine.Surveyor.Native;

public sealed record SurveyorNativeLayer(byte Slot,byte Flags,byte[] NameBytes);
public sealed record SurveyorNativeLayerOverride(byte Slot,byte Flags);

/// <summary>Original .lyr v1/v2 and the two retained Highland v4 bank shapes.
/// Bank1 slots0..63 / bank2 slots128..191.
/// Retains raw NUL-terminated name bytes and all layer flag bits. The file does
/// NOT persist native heap/stable layer object IDs; slots ARE the wire identity.</summary>
public sealed class SurveyorNativeLayers
{
    private const byte HighlandEditableLayerFlags98 = 2 | 4;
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
            // Only names and observed visibility/lock fields can vary. Keep
            // the original single-row identities, default bit, and opaque tails.
            if (_rows.Count != 1 || _rows[0].Slot != (Bank == 1 ? 0 : 128) ||
                (_bytes[_rows[0].Flag] & ~HighlandEditableLayerFlags98) != 1 ||
                (Bank == 2 && (_overrides.Count != 1 || _overrides[0].Slot != 0)) ||
                NativeBytes.U32(_bytes, p) != (Bank == 1 ? 0u : 1u))
                throw new InvalidDataException("Unknown Highland LYR4 bank shape.");
            p = checked(p + 4);
        }
        if(p!=_bytes.Length)throw new InvalidDataException("Unconsumed original layer bytes.");
    }
    public void SetFlags(byte slot,byte mask,bool enabled)
    {
        if (Version == 4 && (mask & ~HighlandEditableLayerFlags98) != 0)
            throw new NotSupportedException("Unknown Highland LYR4 row flag mutation.");
        var r=_rows.Single(r=>r.Slot==slot);_bytes[r.Flag]=enabled?(byte)(_bytes[r.Flag]|mask):(byte)(_bytes[r.Flag]&~mask);
    }
    internal void SetHighlandRowFlags98(byte slot, byte value)
    {
        if (Version != 4 || (value & ~HighlandEditableLayerFlags98) != 1)
            throw new NotSupportedException("Unknown Highland LYR4 row flag mutation.");
        var row = _rows.Single(row => row.Slot == slot);
        _bytes[row.Flag] = value;
    }
    internal bool SetHighlandRouteVisibility98(byte routeSlot, bool hidden)
    {
        if (Version != 4 || Bank != 2 || routeSlot != 0)
            throw new NotSupportedException("Only the existing Highland profile visibility entry can be edited.");
        byte value = hidden ? (byte)4 : (byte)0;
        if (_overrides[0].Flags == value) return false;
        // The validated one-entry prefix is version, count, slot, flags.
        _bytes[6] = value;
        _overrides[0] = new(routeSlot, value);
        return true;
    }
    public void Rename(byte slot,byte[] nulTerminatedName)
    {
        if(nulTerminatedName.Length==0||nulTerminatedName[^1]!=0||nulTerminatedName.AsSpan(0,nulTerminatedName.Length-1).Contains((byte)0))throw new ArgumentException("Provide raw original name bytes with exactly one trailing NUL.");
        var r=_rows.Single(r=>r.Slot==slot);var replacement=new byte[4+nulTerminatedName.Length];NativeBytes.U32(replacement,0,(uint)nulTerminatedName.Length);nulTerminatedName.CopyTo(replacement,4);
        var candidate=NativeBytes.Replace(_bytes,r.Name-4,4+r.Length,replacement);
        _=new SurveyorNativeLayers(candidate,Bank);_bytes=candidate;Parse();
    }
}
