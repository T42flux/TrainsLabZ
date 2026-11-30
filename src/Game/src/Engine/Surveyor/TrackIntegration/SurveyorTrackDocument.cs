using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Buffers.Binary;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.TrackIntegration;

/// <summary>Original TRK2/v5containers; stable IDs, ports, full resource keys,
/// composite/type-specific fields and tails remain original bytes. Extends the
/// sealed native codec with proven straightening0x20/serialized v3branch byte.</summary>
public sealed class SurveyorTrackDocument
{
    private byte[] _bytes;
    private SurveyorNativeTrack _track;
    private SurveyorNativeRecords _links,_knots;
    public string Sha256=>Hash(_bytes);
    public AuthoredRouteData Authored {get;private set;}
    public static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    public SurveyorTrackDocument(byte[] original)
    {_bytes=(byte[])original.Clone();_track=null!;_links=null!;_knots=null!;Authored=null!;Read();}
    private void Read()
    {
        _track=new(_bytes);_links=new(_bytes,0,2);_knots=new(_bytes,_links.EndOffset);
        Authored=AuthoredRouteData.Read(_bytes,Sha256);
        // Existing production reader independently verifies persisted v3branch
        // location/fingerprint; never reinterpret a heap point flag as a branch.
        _=NativeRouteJunctionOwner.ReadInitialBranches(Authored,_bytes);
    }
    public byte[] Encode()=>(byte[])_bytes.Clone();
    public IReadOnlyList<SurveyorNativeRecord> Links=>_links.Records;
    public IReadOnlyList<SurveyorNativeRecord> Knots=>_knots.Records;
    public SurveyorNativeKnot Knot(uint id)=>_track.ReadKnot(id);
    public sbyte Branch(uint id)
    {var r=_knots.Records.Single(r=>r.Id==id);_=Knot(id);return unchecked((sbyte)_bytes[r.PayloadOffset+40]);}
    public uint Flags(uint id)=>Authored.Links[id].Flags;
    public void SetPlainKnot(uint id,SurveyorNativeCoordinate position)
    {
        var point=Knot(id);
        foreach(uint handle in point.Ports.Where(h=>h!=uint.MaxValue))
            if(Authored.Links[handle].Kind!="tSkt"||Authored.CompositeParents.ContainsKey(handle))throw new NotSupportedException("Original bridge/composite dependent motion requires its actual owning finalizer, not a one-knot guess.");
        var edited=new SurveyorNativeTrack(_bytes);edited.SetKnotPosition(id,position);var candidate=edited.Encode();_=new SurveyorTrackDocument(candidate);_bytes=candidate;Read();
    }
    public void SetStraight(uint handle,bool enabled)
    {
        var r=_links.Records.Single(r=>r.Id==handle);_= _track.ReadLink(handle);
        if(Authored.CompositeParents.ContainsKey(handle))throw new NotSupportedException("Original composite child straightening requires its owner.");
        uint old=Flags(handle),value=enabled?old|0x20u:old&~0x20u;
        var candidate=(byte[])_bytes.Clone();BinaryPrimitives.WriteUInt32LittleEndian(candidate.AsSpan(r.PayloadOffset+20,4),value);
        _=new SurveyorTrackDocument(candidate);_bytes=candidate;Read();
    }
    public sbyte CycleBranch(uint id)
    {
        var knot=Knot(id);sbyte value=NativeJunctionBranch.Cycle(knot.Ports,knot.Groups,Branch(id));SetBranch(id,value);return value;
    }
    public void SetBranch(uint id,sbyte value)
    {
        _=Knot(id);var r=_knots.Records.Single(r=>r.Id==id);var candidate=(byte[])_bytes.Clone();candidate[r.PayloadOffset+40]=unchecked((byte)value);
        _=new SurveyorTrackDocument(candidate);_bytes=candidate;Read();
    }
    public void ValidateCompatibleEdits(SurveyorTrackDocument edited)
    {
        var restored=edited.Encode();
        foreach(var old in _knots.Records)
        {
            var now=edited._knots.Records.Single(r=>r.Id==old.Id);_=Knot(old.Id);_=edited.Knot(old.Id);
            if(Knot(old.Id).Position!=edited.Knot(old.Id).Position)
                foreach(uint h in Knot(old.Id).Ports.Where(h=>h!=uint.MaxValue))
                    if(Authored.Links[h].Kind!="tSkt"||Authored.CompositeParents.ContainsKey(h))throw new NotSupportedException("Saved bridge-dependent knot change is not admitted by plain point consumer.");
            _bytes.AsSpan(old.PayloadOffset+4,16).CopyTo(restored.AsSpan(now.PayloadOffset+4,16));
            restored[now.PayloadOffset+40]=_bytes[old.PayloadOffset+40];
        }
        foreach(var old in _links.Records)
        {
            if(Authored.Links[old.Id].Kind!="tSkt"||Authored.CompositeParents.ContainsKey(old.Id))continue;
            var now=edited._links.Records.Single(r=>r.Id==old.Id);uint flags=edited.Flags(old.Id);flags=(flags&~0x20u)|(Flags(old.Id)&0x20u);
            BinaryPrimitives.WriteUInt32LittleEndian(restored.AsSpan(now.PayloadOffset+20,4),flags);
        }
        if(!restored.AsSpan().SequenceEqual(_bytes))throw new InvalidDataException("Original TRK changes more than admitted plain knot/straightening/branch fields; IDs/resources/ports/opaque tails are not guessed.");
    }
}
