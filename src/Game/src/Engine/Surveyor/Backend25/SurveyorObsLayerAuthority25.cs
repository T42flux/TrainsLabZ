#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend25;

/// <summary>Readonly OBS Actor1 authority, separate from any constructor/pose
/// admission. MapObject writer4dc558 serializes optional length-framed ACS$ then
/// Actor1 writer182548. Trackside4bd058, camera4e2320, turntable4c9e94 and
/// industry4fcf64/crossing35d054 preserve this base prefix. Subclass suffixes are
/// never reconstructed. No observed OBS class is source-proven non-actor.</summary>
public static class SurveyorObsLayerAuthority25
{
    public sealed record Reference(uint Id,uint Tag,SurveyorNativeKuid Asset,
        SurveyorNativeCoordinate Position,byte Layer,int LayerOffset);
    public static void RequireLayer(byte slot)
    {if(slot is >=64 and <128 or >=192)throw new InvalidDataException("OBS layer outside original route/session banks.");}
    public static Reference Read(byte[] bytes,SurveyorNativeRecord row)
    {
        int start=row.PayloadOffset,end=checked(start+row.PayloadLength);
        void Bound(int at,int length){if(at<start||length<0||(long)at+length>end)throw new InvalidDataException("Truncated OBS actor base.");NativeBytes.Bounds(bytes,at,length);}
        NativeBytes.Bounds(bytes,row.Offset,20);
        if(start!=row.Offset+20||NativeBytes.U32(bytes,row.Offset)!=row.Id||NativeBytes.U32(bytes,row.Offset+4)!=row.Tag||NativeBytes.U32(bytes,row.Offset+8)!=row.Asset.Content||NativeBytes.U32(bytes,row.Offset+12)!=row.Asset.PackedUser||NativeBytes.U32(bytes,row.Offset+16)!=row.PayloadLength)
            throw new InvalidDataException("Foreign/stale OBS envelope reference.");
        Bound(start,row.PayloadLength);int actor=start;
        if (row.Tag == 0x6d6f6273)
        {
            if (SurveyorNativeRecords.HasLegacyObjectHeader98(bytes))
            {
                if (!SurveyorNativeRecords.IsLegacyCompactActor98(bytes, start, row.PayloadLength))
                    throw new NotSupportedException("Unknown legacy OBS8 compact actor layout.");
            }
            else
            {
                Bound(start, 41);
                if (row.PayloadLength != 41 || bytes[start + 30] != 1)
                    throw new NotSupportedException("Unknown sbom subclass layout.");
            }
        }
        else
        {
            // JBOm,bOnj,bOgs,bOmc,rCbo,2Ost,DNIm,bOtt,TXFm and the legacy unbound MOBuildable.
            if(row.Tag is not (0x6d4f424a or 0x6a6e4f62 or 0x73674f62 or 0x636d4f62 or 0x6f624372 or 0x74734f32 or 0x6d494e44 or 0x74744f62 or 0x6d465854 or 0x6d425549))
                throw new NotSupportedException("Unproved OBS layer-reference class: "+row.Tag.ToString("x8"));
            Bound(start,9);if(NativeBytes.U32(bytes,start)!=4)throw new NotSupportedException("Unknown MapObject base version.");
            actor=start+9;
            if(bytes[start+8]==1)
            {
                Bound(actor,16);int length=checked(16+NativeBytes.Size(NativeBytes.U32(bytes,actor+12)));Bound(actor,length);
                _=new SurveyorNativeConfig(NativeBytes.Slice(bytes,actor,length));actor=checked(actor+length);
            }
            else if(bytes[start+8]!=0)throw new NotSupportedException("Unknown MapObject script presence byte.");
            Bound(actor,34);int name=NativeBytes.Size(NativeBytes.U32(bytes,actor+30),1024*1024);Bound(actor+34,name);
            if(name<1||bytes[actor+33+name]!=0)throw new InvalidDataException("Unterminated original MapObject name.");
            if(row.Tag==0x6d425549)
            {
                // ANG1 type slot 0x4f95e0, shared Industry writer 0x4fcf64.
                // The retained Northbay actor has an empty name, no asset,
                // three empty track arrays and the checked Industry1 state.
                int suffix=checked(actor+34+name);
                ReadOnlySpan<byte> unbound=[
                    0,0,0,0, 0,0,0,0, 0,0,0,0, 0,0,0,0,
                    1,0,0,0, 0,0,128,63, 2,0,0,0, 0,0,0,0, 1,1,0];
                if(row.Asset.Content!=uint.MaxValue||row.Asset.PackedUser!=uint.MaxValue||
                    name!=1||bytes[start+8]!=0||!bytes.AsSpan(suffix,end-suffix).SequenceEqual(unbound))
                    throw new NotSupportedException("MOBuildable requires an authenticated nonempty asset and track implementation.");
            }
        }
        Bound(actor,30);if(bytes[actor]!=1)throw new NotSupportedException("Unknown Actor common version.");
        var position=SurveyorNativeCoordinate.Read(bytes,actor+1);
        NativeBytes.Finite(position.X);NativeBytes.Finite(position.Y);NativeBytes.Finite(position.Z);
        for(int offset=17;offset<=25;offset+=4)NativeBytes.Finite(BitConverter.UInt32BitsToSingle(NativeBytes.U32(bytes,actor+offset)));
        byte layer=bytes[actor+29];RequireLayer(layer);
        return new(row.Id,row.Tag,row.Asset,position,layer,actor+29);
    }
    public static IReadOnlyList<Reference> ReadAll(byte[] bytes)
    {
        var doc=new SurveyorNativeRecords(bytes,0,9);if(doc.EndOffset!=bytes.Length)throw new InvalidDataException("Unowned trailing OBS bytes.");
        return doc.Records.Select(r=>Read(bytes,r)).ToArray();
    }
    public static byte[] Rewrite(byte[] original,IReadOnlyCollection<uint> ids,byte target)
    {
        RequireLayer(target);var requested=ids.ToHashSet();if(requested.Count!=ids.Count)throw new ArgumentException("Duplicate layer-only actor ID.");
        var rows=ReadAll(original).Where(r=>requested.Contains(r.Id)).ToArray();
        if(rows.Length!=requested.Count)throw new KeyNotFoundException("Missing existing OBS actor.");
        foreach(var row in rows)if((row.Layer<64)!=(target<64))throw new NotSupportedException("Layer-only rewrite cannot transfer original owner banks.");
        byte[] result=(byte[])original.Clone();foreach(var row in rows)result[row.LayerOffset]=target;
        ValidateOnly(original,result,requested);return result;
    }
    public static void ValidateOnly(byte[] original,byte[] edited,IReadOnlyCollection<uint> allowedIds)
    {
        if(original.Length!=edited.Length)throw new InvalidDataException("Layer-only edit changed OBS extent.");
        var allowed=allowedIds.ToHashSet();var before=ReadAll(original);var after=ReadAll(edited).ToDictionary(r=>r.Id);byte[] normalized=(byte[])edited.Clone();
        foreach(var row in before)
        {
            if(!after.TryGetValue(row.Id,out var next)||row.LayerOffset!=next.LayerOffset||row.Tag!=next.Tag||row.Asset!=next.Asset)throw new InvalidDataException("Layer-only edit changed actor identity/layout.");
            if(!allowed.Contains(row.Id))continue;
            if((row.Layer<64)!=(next.Layer<64))throw new InvalidDataException("Layer-only edit crossed owner banks.");
            normalized[row.LayerOffset]=row.Layer;
        }
        if(!normalized.AsSpan().SequenceEqual(original))throw new InvalidDataException("Layer-only edit changed non-layer/unowned OBS bytes.");
    }
    /// <summary>Validate exactly one surviving record, including header/full KUID,
    /// script, pose and opaque subclass tail; container/tail checked by S1 owner.</summary>
    public static void NormalizeRecordLayer(byte[] original,SurveyorNativeRecord before,byte[] edited,SurveyorNativeRecord after)
    {
        var a=Read(original,before);var b=Read(edited,after);
        if(before.PayloadLength!=after.PayloadLength||a.Id!=b.Id||a.Tag!=b.Tag||a.Asset!=b.Asset||a.LayerOffset-before.Offset!=b.LayerOffset-after.Offset||(a.Layer<64)!=(b.Layer<64))throw new InvalidDataException("Existing actor layer-only identity/bank mismatch.");
        int offset=a.LayerOffset-before.Offset,length=checked(20+before.PayloadLength);
        if(!original.AsSpan(before.Offset,offset).SequenceEqual(edited.AsSpan(after.Offset,offset))||!original.AsSpan(a.LayerOffset+1,length-offset-1).SequenceEqual(edited.AsSpan(b.LayerOffset+1,length-offset-1)))throw new InvalidDataException("Readonly actor edit changed more than its proved layer byte.");
        edited[b.LayerOffset]=a.Layer;
    }
}
#endif
