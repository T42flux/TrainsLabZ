using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TrainzLab.Engine.Surveyor.Native;

public sealed record SurveyorNativeRecord(uint Id,uint Tag,SurveyorNativeKuid Asset,int Offset,int PayloadOffset,int PayloadLength);
public sealed record SurveyorNativeActor(uint Id,uint Tag,SurveyorNativeKuid Asset,SurveyorNativeCoordinate Position,uint YawBits,uint Rotation1Bits,uint Rotation2Bits,byte Layer,byte[] TypeSpecificBytes)
{
    // ANG1 0x182548 serializes the final float from actor+0x84.
    // 0x1a653c adds it to sampled ground height before writing Z at +0x74.
    // Admit the exact observed Cargo Ship Arabesque record with that offset.
    internal static bool IsCargoShipHeightOffset97f11(uint tag, SurveyorNativeKuid resource, uint secondaryAngle, uint offset)
        => tag == 0x6d4f424a && resource.Content == 26144 && resource.PackedUser == 60238 &&
            secondaryAngle == 0 && offset == 0xc0a00000;

    internal bool HasCargoShipHeightOffset97f11 =>
        IsCargoShipHeightOffset97f11(Tag, Asset, Rotation1Bits, Rotation2Bits);
}

/// <summary>Original version5 container envelopes. Caller supplies only a known
/// format prefix (OBS9 family/TRK2/RLR14 or no prefix for TRC). Unknown record payloads
/// and nonempty tail containers remain byte-exact. Never scan for magic bytes.</summary>
public sealed class SurveyorNativeRecords
{
    private byte[] _bytes;
    private readonly List<SurveyorNativeRecord> _records=new();
    private readonly Dictionary<uint, SurveyorNativeRecord> _byId = new();
    public IReadOnlyList<SurveyorNativeRecord> Records=>_records.ToArray();
    public uint ContainerMember {get;}
    public int ContainerOffset {get;}
    public int EndOffset {get;}
    private static readonly byte[] HighlandEmptyTrc98 = Convert.FromHexString(
        "080000000c000000ffffffff10000000ebceedfe080000000c000000ffffffff");
    internal bool IsHighlandEmptyTrc98 { get; }
    public SurveyorNativeRecords(byte[] bytes,int offset=0,uint? prefix=null)
    {
        _bytes=(byte[])bytes.Clone();int p=offset;
        if (offset == 0 && prefix is null && _bytes.AsSpan().SequenceEqual(HighlandEmptyTrc98))
        {
            IsHighlandEmptyTrc98 = true;
            ContainerOffset = 0;
            ContainerMember = 12;
            EndOffset = _bytes.Length;
            return;
        }
        bool legacyObjects = offset == 0 && prefix == 9 && HasLegacyObjectHeader98(_bytes);
        if (prefix is { } expected)
        {
            if (NativeBytes.U32(_bytes, p) != expected && !legacyObjects)
                throw new InvalidDataException("Original container prefix mismatch.");
            p += 4;
        }
        ContainerOffset=p;
        if(NativeBytes.U32(_bytes,p)!=5)throw new NotSupportedException("Unknown original record-container version; preserve opaque.");
        ContainerMember=NativeBytes.U32(_bytes,p+4);p+=8;
        while(NativeBytes.U32(_bytes,p)!=uint.MaxValue)
        {
            NativeBytes.Bounds(_bytes,p,20);uint id=NativeBytes.U32(_bytes,p);
            int n=NativeBytes.Size(NativeBytes.U32(_bytes,p+16));NativeBytes.Bounds(_bytes,p+20,n);
            var record = new SurveyorNativeRecord(id, NativeBytes.U32(_bytes, p+4),
                new(NativeBytes.U32(_bytes,p+8),NativeBytes.U32(_bytes,p+12)), p, p+20, n);
            if (!_byId.TryAdd(id, record)) throw new InvalidDataException("Duplicate original stable record ID.");
            _records.Add(record);
            p = checked(p+20+n);
            if(_records.Count>1000000)throw new InvalidDataException("Record count exceeds codec budget.");
        }
        p+=4;int tail=NativeBytes.Size(NativeBytes.U32(_bytes,p));p+=4;NativeBytes.Bounds(_bytes,p,tail);
        if(tail<4||NativeBytes.U32(_bytes,p)!=0xfeedceeb)throw new InvalidDataException("Original tail-container marker missing.");
        EndOffset=p+tail;
        if (legacyObjects && (tail != 16 || EndOffset != _bytes.Length ||
            NativeBytes.U32(_bytes, p + 4) != 5 || NativeBytes.U32(_bytes, p + 8) != 8 ||
            NativeBytes.U32(_bytes, p + 12) != uint.MaxValue))
            throw new InvalidDataException("Invalid legacy OBS8 tail container.");
    }

    internal static bool HasLegacyObjectHeader98(byte[] bytes) => bytes.Length >= 12 &&
        NativeBytes.U32(bytes, 0) == 8 && NativeBytes.U32(bytes, 4) == 5 && NativeBytes.U32(bytes, 8) == 8;

    // OBS8 calls the Actor reader but omits the later resolved-spec suffix.
    // The on-disk Actor1 layer is retained, including a promoted Actor0 default.
    internal static bool IsLegacyCompactActor98(byte[] bytes, int start, int length) =>
        start >= 32 && length == 30 && start <= bytes.Length - length &&
        bytes[start] == 1 && HasLegacyObjectHeader98(bytes);

    public byte[] Encode()=>(byte[])_bytes.Clone();
    public byte[] Payload(uint id){var r=Record(id);return NativeBytes.Slice(_bytes,r.PayloadOffset,r.PayloadLength);}
    internal SurveyorNativeRecord Record(uint id) => _byId.TryGetValue(id, out var row) ? row :
        throw new InvalidOperationException("No original record with stable ID " + id);
    internal static byte[] ReplaceActor1Name98(byte[] container, SurveyorNativeRecord row, int field, ReadOnlySpan<byte> name)
    {
        if (name.IsEmpty || name.Length > 1024 * 1024 || name[^1] != 0 || name[..^1].Contains((byte)0))
            throw new ArgumentException("Invalid native Actor1 name.");
        int oldLength = NativeBytes.Size(NativeBytes.U32(container, field), 1024 * 1024);
        if (oldLength == 0 || (long)field + 4 + oldLength > (long)row.PayloadOffset + row.PayloadLength)
            throw new InvalidDataException("The existing Actor1 name crosses its native record.");
        int delta = name.Length - oldLength;
        var result = new byte[checked(container.Length + delta)];
        container.AsSpan(0, field).CopyTo(result);
        NativeBytes.U32(result, field, (uint)name.Length);
        name.CopyTo(result.AsSpan(field + 4));
        container.AsSpan(field + 4 + oldLength).CopyTo(result.AsSpan(field + 4 + name.Length));
        NativeBytes.U32(result, row.Offset + 16, checked((uint)(row.PayloadLength + delta)));
        return result;
    }

    public SurveyorNativeActor ReadActor(uint id) => ReadActorFrame98(_bytes,Record(id));

    internal static SurveyorNativeActor ReadActorFrame98(byte[] bytes, SurveyorNativeRecord r)
    {
        var b=NativeBytes.Slice(bytes,r.PayloadOffset,r.PayloadLength);
        int p=ActorCommonOffset(r,bytes,r.PayloadOffset);
        var specific=b.AsSpan(0,p).ToArray().Concat(b.AsSpan(p+30).ToArray()).ToArray();
        return new(r.Id,r.Tag,r.Asset,SurveyorNativeCoordinate.Read(b,p+1),NativeBytes.U32(b,p+17),NativeBytes.U32(b,p+21),NativeBytes.U32(b,p+25),b[p+29],specific);
    }
    private static int ActorCommonOffset(SurveyorNativeRecord r, byte[] b, int start = 0)
        => TryCommonPoseOffset97f11(r.Tag, b, start, r.PayloadLength, out int actor) ? actor :
            throw new NotSupportedException("Actor subclass/script/payload version remains opaque; common pose offset is not guessed.");

    internal static bool TryCommonPoseOffset97f11(uint tag, byte[] b, int start, int length, out int offset)
    {
        offset = 0;
        if (start < 0 || length < 0 || (long)start + length > b.Length) return false;
        if (tag == 0x6d6f6273)
            return HasLegacyObjectHeader98(b) ? IsLegacyCompactActor98(b, start, length) :
                length == 41 && b[start] == 1 && b[start + 30] == 1;
        // Original live225-byte OBS predictor additionally proves MapObject v4
        // with empty script root: version/color/script-byte + actor-common + name.
        bool admitted = tag == 0x6d4f424a;
#if TRAINZLAB_SURVEYOR_90S1
        bool compound = ManagedS1.SurveyorCompositeObs98.IsSupportedTag(tag);
        admitted |= compound;
#endif
        if (!admitted || length < 44 || NativeBytes.U32(b, start) != 4) return false;
        int actor = b[start + 8] switch
        {
            0 => 9,
            1 when length >= 60 && b.AsSpan(start + 9, 4).SequenceEqual("ACS$"u8) &&
                NativeBytes.U32(b, start + 13) == 1 && NativeBytes.U32(b, start + 17) == 0 &&
                NativeBytes.U32(b, start + 21) == 0 => 25,
            _ => -1
        };
#if TRAINZLAB_SURVEYOR_90S1
        if (actor < 0 && compound && b[start + 8] == 1 && length >= 60 &&
            b.AsSpan(start + 9, 4).SequenceEqual("ACS$"u8))
        {
            uint scriptLength = NativeBytes.U32(b, start + 21);
            if (scriptLength > length - 60) return false;
            actor = checked(25 + (int)scriptLength);
            _ = new SurveyorNativeConfig(b.AsSpan(start + 9, actor - 9).ToArray());
        }
#endif
        if (actor < 0 || b[start + actor] != 1) return false;
        uint nameLength = NativeBytes.U32(b, start + actor + 30);
        long nameEnd = actor + 34L + nameLength;
        if (nameLength == 0 || nameLength > 1024 * 1024 || nameEnd > length ||
            (tag == 0x6d4f424a ? nameEnd != length : nameEnd == length) ||
            b[checked(start + (int)nameEnd - 1)] != 0) return false;
        offset = actor;
        return true;
    }
    public void SetActorPose(uint id,SurveyorNativeCoordinate position,uint? yawBits=null,byte? layer=null)
    {
        _=ReadActor(id);NativeBytes.Finite(position.X);NativeBytes.Finite(position.Y);NativeBytes.Finite(position.Z);
        if(yawBits is {} yaw)NativeBytes.Finite(BitConverter.UInt32BitsToSingle(yaw));
        if(layer is {} slot&&slot is >=64 and <128 or >=192)throw new ArgumentException("Layer slot outside original route/session banks.");
        var r=Record(id);int p=r.PayloadOffset+ActorCommonOffset(r,_bytes,r.PayloadOffset);position.Bytes().CopyTo(_bytes,p+1);
        if(yawBits is {} rotation)NativeBytes.U32(_bytes,p+17,rotation);
        if(layer is {} target)_bytes[p+29]=target;
    }
#if TRAINZLAB_SURVEYOR_90S1
    internal void SetRigidCrossingHeightOffset98(uint id, uint offset)
    {
        var row = Record(id);
        if (row.Tag != TrainzLab.Assets.ClassicSourceGroundTextures98.RawFixedTrack98.CrossingTag)
            throw new InvalidDataException("Expected a native crossing height offset.");
        NativeBytes.Finite(BitConverter.UInt32BitsToSingle(offset));
        // Actor1 writer at 0x182548 stores actor + 0x84 as the last pose word.
        int common = row.PayloadOffset + ActorCommonOffset(row, _bytes, row.PayloadOffset);
        NativeBytes.U32(_bytes, common + 25, offset);
    }
#endif
    internal static byte[] RewriteHeldActorPose98(byte[] bytes, SurveyorNativeRecord row,
        SurveyorNativeCoordinate position, uint? yaw)
    {
        if (!TryCommonPoseOffset97f11(row.Tag,bytes,row.PayloadOffset,row.PayloadLength,out int common))
            throw new NotSupportedException("Actor subclass/script/payload version remains opaque; common pose offset is not guessed.");
        int at=row.PayloadOffset+common;
        byte[] coordinate=position.Bytes();
        if (yaw is uint requested) NativeBytes.Finite(BitConverter.UInt32BitsToSingle(requested));
        if (bytes.AsSpan(at+1,coordinate.Length).SequenceEqual(coordinate) &&
            (!yaw.HasValue || NativeBytes.U32(bytes,at+17)==yaw.Value))
            return bytes;
        var next=(byte[])bytes.Clone();
        coordinate.CopyTo(next,at+1);
        if (yaw is uint rotation) NativeBytes.U32(next,at+17,rotation);
        return next;
    }

    internal static bool IsEmptyScriptActor97f11(byte[] bytes, SurveyorNativeRecord actor)
    {
        if (actor.Tag != 0x6d4f424a || actor.PayloadLength < 60 || bytes[actor.PayloadOffset + 8] != 1)
            return false;
        try { return ActorCommonOffset(actor, NativeBytes.Slice(bytes, actor.PayloadOffset, actor.PayloadLength)) == 25; }
        catch (NotSupportedException) { return false; }
    }

    internal static void NormalizeEmptyScriptActorPose97f11(byte[] original, SurveyorNativeRecord before,
        byte[] scratch, SurveyorNativeRecord after)
    {
        if (before.Tag != 0x6d4f424a || after.Tag != before.Tag || after.Asset != before.Asset ||
            before.PayloadLength != after.PayloadLength || before.PayloadLength < 60 ||
            original[before.PayloadOffset + 8] != 1 || scratch[after.PayloadOffset + 8] != 1)
            return;

        var originalBody = NativeBytes.Slice(original, before.PayloadOffset, before.PayloadLength);
        var currentBody = NativeBytes.Slice(scratch, after.PayloadOffset, after.PayloadLength);
        int a, b;
        try { a = ActorCommonOffset(before, originalBody); b = ActorCommonOffset(after, currentBody); }
        catch (NotSupportedException) { return; }
        if (a != 25 || b != a) return;

        var position = SurveyorNativeCoordinate.Read(currentBody, b + 1);
        NativeBytes.Finite(position.X); NativeBytes.Finite(position.Y); NativeBytes.Finite(position.Z);
        NativeBytes.Finite(BitConverter.UInt32BitsToSingle(NativeBytes.U32(currentBody, b + 17)));
        originalBody.AsSpan(a + 1, 20).CopyTo(scratch.AsSpan(after.PayloadOffset + b + 1, 20));
    }

    internal static void NormalizeOrdinaryActorPose97f11(byte[] original, SurveyorNativeRecord before,
        byte[] scratch, SurveyorNativeRecord after)
    {
        if (before.Tag != 0x6d4f424a || after.Tag != before.Tag || after.Asset != before.Asset ||
            before.PayloadLength != after.PayloadLength) throw new InvalidDataException("Scenery sound actor identity changed.");
        int a = ActorCommonOffset(before, NativeBytes.Slice(original, before.PayloadOffset, before.PayloadLength));
        int b = ActorCommonOffset(after, NativeBytes.Slice(scratch, after.PayloadOffset, after.PayloadLength));
        if (a != b) throw new InvalidDataException("Scenery sound actor layout changed.");
        // Restore the canonical coordinate and yaw only. The existing layer
        // verifier still compares every remaining actor and opaque byte.
        original.AsSpan(before.PayloadOffset+a+1,20).CopyTo(scratch.AsSpan(after.PayloadOffset+b+1,20));
    }
    public (uint Members,uint Segment,uint DistanceBits,uint Orientation) ReadTrainHead(uint id)
    {
        var r=Record(id);var b=Payload(id);
        if(r.Tag!=0x74724374||b.Length<28||NativeBytes.U32(b,0)!=0xcaffa1da||NativeBytes.U32(b,4)!=9||NativeBytes.U32(b,12)!=0)throw new NotSupportedException("Unknown original TrainControls payload.");
        return (NativeBytes.U32(b,8),NativeBytes.U32(b,16),NativeBytes.U32(b,20),NativeBytes.U32(b,24));
    }
    // Train payload is intentionally read-only: head-field location is known,
    // but editing it without trailing-car/coupler/graph semantics is not proven.
}
