using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine.Surveyor.Native;

public sealed record SurveyorNativeConfigField(string Name,byte Kind,byte[] Value);

internal readonly record struct SurveyorWorldOrigin98(double Latitude, double Longitude, float Altitude)
{
    internal static (int Degrees, float Minutes) Split(double signedDegrees)
    {
        double magnitude = Math.Abs(signedDegrees);
        int degrees = checked((int)Math.Floor(magnitude));
        return (degrees, (float)((magnitude - degrees) * 60d));
    }

    internal static SurveyorWorldOrigin98? ReadEditorTools(JsonElement? tools)
    {
        if (tools is not { ValueKind: JsonValueKind.Object } metadata ||
            !metadata.TryGetProperty("Names", out var names) || names.ValueKind != JsonValueKind.Object) return null;
        string? Text(string key) => names.TryGetProperty("origin:" + key, out var value) &&
            value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        bool Number(string key, out float value) =>
            float.TryParse(Text(key), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value);
        string? ns = Text("ns"), ew = Text("ew");
        if (ns is not ("N" or "S") || ew is not ("E" or "W") ||
            !Number("latd", out float latd) || !Number("latm", out float latm) ||
            !Number("lngd", out float lngd) || !Number("lngm", out float lngm) || !Number("alt", out float altitude))
            return null;
        double latitude = latd + latm / 60d, longitude = lngd + lngm / 60d;
        if (Math.Abs(latitude) > int.MaxValue || Math.Abs(longitude) > int.MaxValue) return null;
        return new(ns == "N" ? latitude : -latitude, ew == "E" ? longitude : -longitude, altitude);
    }
}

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
    private SurveyorNativeConfig OpenOriginSoup98(Field field)
    {
        if (field.Kind != 0) throw new InvalidDataException("The native world-origin is not a config soup.");
        var bytes = new byte[16 + field.End - field.Value];
        _bytes.AsSpan(0, 12).CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), bytes.Length - 16);
        _bytes.AsSpan(field.Value, field.End - field.Value).CopyTo(bytes.AsSpan(16));
        return new SurveyorNativeConfig(bytes);
    }

    internal SurveyorWorldOrigin98 ReadWorldOrigin98()
    {
        if (!_fields.Any(field => field.Name == "world-origin")) return default;
        var origin = OpenOriginSoup98(Find("world-origin"));

        double Coordinate(string key)
        {
            if (!origin._fields.Any(item => item.Name == key)) return 0;
            var coord = origin.Find(key);
            int length = coord.End - coord.Value;
            if (coord.Kind is not (1 or 2) || length < 8 || length % 4 != 0)
                throw new InvalidDataException("Invalid native world-origin coordinate: " + key);
            double value = origin.OriginNumber98(coord, 0) + (double)origin.OriginNumber98(coord, 4) / 60d;
            if (!double.IsFinite(value) || Math.Abs(value) > int.MaxValue)
                throw new InvalidDataException("Invalid native world-origin magnitude: " + key);
            return length >= 12 && origin.OriginNumber98(coord, 8) < 0f ? -value : value;
        }

        float altitude = 0f;
        if (origin._fields.Any(item => item.Name == "altitude"))
        {
            var alt = origin.Find("altitude");
            if (alt.Kind is not (1 or 2) || alt.End - alt.Value != 4)
                throw new InvalidDataException("Invalid native world-origin altitude.");
            altitude = origin.OriginNumber98(alt, 0);
            if (!float.IsFinite(altitude)) throw new InvalidDataException("Nonfinite native world-origin altitude.");
        }
        return new(Coordinate("latitude"), Coordinate("longitude"), altitude);
    }

    internal byte[] EncodeWorldOrigin98(SurveyorWorldOrigin98 value)
    {
        if (!_fields.Any(field => field.Name == "world-origin")) return Encode();
        var field = Find("world-origin");
        var origin = OpenOriginSoup98(field);
        // Only rewrite a complete source soup. The authoring metadata still owns
        // edits on older maps which did not publish this coordinate container.
        if (!new[] { "latitude", "longitude", "altitude" }.All(key => origin._fields.Count(item => item.Name == key) == 1))
            return Encode();
        if (value == ReadWorldOrigin98()) return Encode();

        static byte[] Coordinate(double signed)
        {
            var (degrees, minutes) = SurveyorWorldOrigin98.Split(signed);
            byte[] data = new byte[12];
            NativeBytes.U32(data, 0, BitConverter.SingleToUInt32Bits(degrees));
            NativeBytes.U32(data, 4, BitConverter.SingleToUInt32Bits(minutes));
            NativeBytes.U32(data, 8, BitConverter.SingleToUInt32Bits(signed >= 0d ? 1f : -1f));
            return data;
        }
        byte[] altitude = new byte[4];
        NativeBytes.U32(altitude, 0, BitConverter.SingleToUInt32Bits(value.Altitude));
        origin.ReplaceField98(origin.Find("latitude"), 2, Coordinate(value.Latitude));
        origin.ReplaceField98(origin.Find("longitude"), 2, Coordinate(value.Longitude));
        origin.ReplaceField98(origin.Find("altitude"), 2, altitude);
        var result = new SurveyorNativeConfig(_bytes);
        result.ReplaceField98(result.Find("world-origin"), 0, origin._bytes.AsSpan(16).ToArray());
        return result.Encode();
    }

    private void ReplaceField98(Field field, byte kind, byte[] value)
    {
        byte[] entry = NativeBytes.Slice(_bytes, field.Start, field.Value - field.Start).Concat(value).ToArray();
        entry[field.Value - field.Start - 1] = kind;
        NativeBytes.U32(entry, 0, (uint)(entry.Length - 4));
        byte[] candidate = NativeBytes.Replace(_bytes, field.Start, field.End - field.Start, entry);
        NativeBytes.U32(candidate, 12, (uint)(candidate.Length - 16));
        _bytes = candidate;
        Parse();
    }

    internal static bool IsWorldOriginEdit98(byte[] original, byte[] edited)
    {
        var before = new SurveyorNativeConfig(original);
        var after = new SurveyorNativeConfig(edited);
        var previous = before.Fields.Where(field => field.Name == "world-origin").ToArray();
        var current = after.Fields.Where(field => field.Name == "world-origin").ToArray();
        if (previous.Length != 1 || current.Length != 1 ||
            previous[0].Value.AsSpan().SequenceEqual(current[0].Value)) return false;
        return before.EncodeWorldOrigin98(after.ReadWorldOrigin98()).AsSpan().SequenceEqual(edited);
    }

    private float OriginNumber98(Field field, int offset)
    {
        return field.Kind == 1 ? NativeBytes.I32(_bytes, field.Value + offset) : NativeBytes.F32(_bytes, field.Value + offset);
    }

    public void SetText(string name,string value)
    {
        if(value.Contains('\0'))throw new ArgumentException("Embedded NUL in edited text.");var f=Find(name);_=ReadText(name);
        byte[] bytes=Utf8.GetBytes(value+'\0');var field=NativeBytes.Slice(_bytes,f.Start,f.Value-f.Start).Concat(bytes).ToArray();
        NativeBytes.U32(field,0,(uint)(field.Length-4));var candidate=NativeBytes.Replace(_bytes,f.Start,f.End-f.Start,field);NativeBytes.U32(candidate,12,(uint)(candidate.Length-16));
        _=new SurveyorNativeConfig(candidate);_bytes=candidate;Parse();
    }
}
