using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TrainzLab.Engine.Surveyor.Native;

public sealed record SurveyorNativeConfigField(string Name,byte Kind,byte[] Value);

/// <summary>Original ACS$ config.chump envelope/field grammar. Unknown typed
/// values and nested soups remain raw, ordered and byte-exact; no JSON rewrite.</summary>
public sealed class SurveyorNativeConfig
{
    private byte[] _bytes;
    private sealed record Field(string Name,byte Kind,int Start,int End,int Value);
    private List<Field> _fields=new();
    private static readonly UTF8Encoding Utf8=new(false,true);
    public IReadOnlyList<SurveyorNativeConfigField> Fields=>_fields.Select(f=>new SurveyorNativeConfigField(f.Name,f.Kind,NativeBytes.Slice(_bytes,f.Value,f.End-f.Value))).ToArray();
    public SurveyorNativeConfig(byte[] bytes){_bytes=(byte[])bytes.Clone();Parse();}
    private void Parse()
    {
        NativeBytes.Bounds(_bytes,0,16);
        if(!_bytes.AsSpan(0,4).SequenceEqual("ACS$"u8))throw new InvalidDataException("Original config.chump magic mismatch.");
        if(NativeBytes.U32(_bytes,4)!=1||NativeBytes.U32(_bytes,8)!=0)throw new NotSupportedException("Unknown original ACS$ envelope version.");
        if(NativeBytes.U32(_bytes,12)!=(uint)(_bytes.Length-16))throw new InvalidDataException("Original chump length mismatch.");
        _fields=new();int p=16;
        while(p<_bytes.Length)
        {
            int start=p,n=NativeBytes.Size(NativeBytes.U32(_bytes,p));p+=4;NativeBytes.Bounds(_bytes,p,n);
            if(n<2)throw new InvalidDataException("Truncated original chump field.");int end=p+n,len=_bytes[p++];
            if(len<1||p+len>=end||_bytes[p+len-1]!=0)throw new InvalidDataException("Invalid original chump field name.");
            string name=Utf8.GetString(_bytes,p,len-1);p+=len;byte kind=_bytes[p++];_fields.Add(new(name,kind,start,end,p));p=end;
        }
    }
    public byte[] Encode()=>(byte[])_bytes.Clone();
    private Field Find(string name)
    {var rows=_fields.Where(f=>f.Name==name).ToArray();if(rows.Length!=1)throw new InvalidDataException("Missing/ambiguous original config field: "+name);return rows[0];}
    public string ReadText(string name)
    {
        var f=Find(name);if(f.Kind!=3||f.End<=f.Value||_bytes[f.End-1]!=0)throw new NotSupportedException("Original field is not a supported NUL-terminated text.");
        return Utf8.GetString(_bytes,f.Value,f.End-f.Value-1);
    }
    public SurveyorNativeKuid ReadKuid(string name)
    {
        var f=Find(name);if(f.Kind!=13||f.End-f.Value!=8)throw new NotSupportedException("Original field is not the tested eight-byte KUID type13.");
        // Config type13 stores user then content, opposite record-wire order.
        return new(NativeBytes.U32(_bytes,f.Value+4),NativeBytes.U32(_bytes,f.Value));
    }
    public void SetText(string name,string value)
    {
        if(value.Contains('\0'))throw new ArgumentException("Embedded NUL in edited text.");var f=Find(name);_=ReadText(name);
        byte[] bytes=Utf8.GetBytes(value+'\0');var field=NativeBytes.Slice(_bytes,f.Start,f.Value-f.Start).Concat(bytes).ToArray();
        NativeBytes.U32(field,0,(uint)(field.Length-4));var candidate=NativeBytes.Replace(_bytes,f.Start,f.End-f.Start,field);NativeBytes.U32(candidate,12,(uint)(candidate.Length-16));
        _=new SurveyorNativeConfig(candidate);_bytes=candidate;Parse();
    }
}
