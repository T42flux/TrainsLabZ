#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.ManagedS1;

public sealed partial class SurveyorS1Source
{
    private SurveyorJunctionResource27? _junctionResource27;
    private readonly Dictionary<uint,byte[]> _constructedJunctions27=new();
    private readonly Dictionary<uint,byte[]> _recoveredJunctions28=new();
    private readonly Dictionary<uint,HashSet<string>> _junctionRevisions28=new();
    private static string RevisionKey28(byte[] row){var copy=(byte[])row.Clone();copy[58]=0;return NativeBytes.Hash(copy);}
    private void RememberJunctionRevision28(uint id,byte[] row){if(!_junctionRevisions28.TryGetValue(id,out var revisions))_junctionRevisions28.Add(id,revisions=new());revisions.Add(RevisionKey28(row));}
    private bool IsAuthorizedJunctionRevision28(uint id,byte[] row)=>_junctionRevisions28.TryGetValue(id,out var revisions)&&revisions.Contains(RevisionKey28(row));
    private bool _junctionSession28;
    internal void BindJunctionFactory27(SurveyorJunctionResource27 resource,bool session=false)
    {
        Ready();resource.RequireActive();if(_junctionResource27 is not null){if(!ReferenceEquals(_junctionResource27,resource)||session!=_junctionSession28)throw new InvalidOperationException("Another original junction resource factory/bank is bound.");return;}
        var original=new SurveyorNativeRecords(_original,0,9);var recovered=new Dictionary<uint,byte[]>();
        foreach(var row in original.Records.Where(r=>r.Tag==0x6a6e4f62))
        {var bytes=_original.AsSpan(row.Offset,20+row.PayloadLength).ToArray();if(resource.TryFactoryFrame28(bytes,session,out _))recovered.Add(row.Id,bytes);}
        _junctionResource27=resource;_junctionSession28=session;foreach(var pair in recovered){_recoveredJunctions28.Add(pair.Key,pair.Value);RememberJunctionRevision28(pair.Key,pair.Value);}
    }
    internal bool OwnsCreatedJunction27(uint id)=>_constructedJunctions27.ContainsKey(id);

    internal sealed record JunctionBankTransfer98(uint Id, byte[] Frame, bool Constructed, HashSet<string> Revisions);

    private JunctionBankTransfer98? PrepareJunctionBankTransfer98(SurveyorS1Source destination, uint id, byte[] frame)
    {
        bool constructed = _constructedJunctions27.ContainsKey(id);
        if (!constructed && !_recoveredJunctions28.ContainsKey(id)) return null;
        _ = RequireKnownJunction28(id);
        var resource = _junctionResource27 ?? throw new InvalidOperationException("The source junction factory is missing.");
        if (!ReferenceEquals(resource, destination._junctionResource27))
            throw new InvalidOperationException("The destination layer has a different junction factory.");
        var revisions = _junctionRevisions28[id];
        if (destination._junctionRevisions28.TryGetValue(id, out var destinationRevisions) &&
            !ReferenceEquals(revisions, destinationRevisions))
            throw new InvalidDataException("The destination already has unrelated history for this native junction ID.");
        var native = resource.RequireFactoryFrame28(frame, destination._junctionSession28);
        if (native.Id != id || !revisions.Contains(RevisionKey28(frame)))
            throw new InvalidDataException("A junction layer transfer changed its native factory frame.");
        return new(id, frame, constructed, revisions);
    }

    private void AdoptJunctionBankTransfer98(JunctionBankTransfer98 transfer)
    {
        if (transfer.Constructed)
        {
            _constructedJunctions27[transfer.Id] = transfer.Frame;
            _createdIds.Add(transfer.Id);
        }
        else _recoveredJunctions28.TryAdd(transfer.Id, transfer.Frame);
        // Both snapshots can become live again through Undo or Redo. The same
        // actor owns its authorized poses across both banks.
        _junctionRevisions28[transfer.Id] = transfer.Revisions;
    }
    private byte[] RequireKnownJunction28(uint id)
    {
        Ready();var resource=_junctionResource27??throw new InvalidOperationException("Actual typed junction provider is missing.");
        if(!_constructedJunctions27.ContainsKey(id)&&!_recoveredJunctions28.ContainsKey(id))throw new NotSupportedException("Original bOnj remains protected; no matching factory constructor proof: "+id);
        var row = _currentObsRows98.Single(r => r.Id == id);
        _ = ReadKnownJunctionFrame98(row, resource, out var bytes);
        return bytes;
    }
    private SurveyorJunctionFrame28 ReadKnownJunctionFrame98(SurveyorNativeRecord row,
        SurveyorJunctionResource27 resource, out byte[] bytes)
    {
        if (row.Tag != 0x6a6e4f62) throw new InvalidDataException("Junction source tag changed.");
        bytes = _bytes.AsSpan(row.Offset, 20 + row.PayloadLength).ToArray();
        var frame = resource.RequireFactoryFrame28(bytes, _junctionSession28);
        if (!IsAuthorizedJunctionRevision28(row.Id, bytes))
            throw new InvalidDataException("Junction row has no actual source authoring revision.");
        return frame;
    }
    internal IReadOnlyList<SurveyorJunctionFrame28> FactoryJunctions28(bool session)
    {
        Ready();var resource=_junctionResource27??throw new InvalidOperationException("Actual typed junction provider is missing.");
        if(session!=_junctionSession28)throw new InvalidOperationException("Foreign OBS bank in typed junction lookup.");
        return _currentObsRows98.Where(r=>r.Tag==0x6a6e4f62&&(_constructedJunctions27.ContainsKey(r.Id)||_recoveredJunctions28.ContainsKey(r.Id)))
            .Select(r=>ReadKnownJunctionFrame98(r,resource,out _)).ToArray();
    }
    internal IReadOnlyList<SurveyorProtectedJunction28> ProtectedJunctions28(bool session)
    {
        Ready();var result=new List<SurveyorProtectedJunction28>();
        foreach(var r in Parse(_bytes).Records.Where(r=>r.Tag==0x6a6e4f62&&!_constructedJunctions27.ContainsKey(r.Id)&&!_recoveredJunctions28.ContainsKey(r.Id)))
        {var bytes=_bytes.AsSpan(r.Offset,20+r.PayloadLength).ToArray();var w=SurveyorJunctionWire25.Read(bytes);byte layer=TrainzLab.Engine.Surveyor.Backend25.SurveyorObsLayerAuthority25.Read(_bytes,r).Layer;result.Add(new(session,r.Id,r.Asset,layer,w.Handle,w.DistanceBits,w.Forward,w.HasPrimaryWindow,w.InnerRangeBits,w.OuterRangeBits,w.Policy,w.SecondaryPolicy,NativeBytes.Hash(bytes)));}
        return result;
    }
    internal void DeleteJunction28(uint id)
    {Ready();_=RequireKnownJunction28(id);Apply(WithMembership(_bytes,id,null),new[]{id},"Retire actual typed Junction");_ids.Remove(id);}
    internal void RepositionJunction28(uint id,SurveyorNativeCoordinate position,uint yaw,uint distanceBits)
        => WriteJunctionPose28(id,position,yaw,distanceBits,null);

    internal void ReattachJunctionAfterSplit98(uint id,SurveyorNativeCoordinate position,uint yaw,uint distanceBits,uint handle,bool forward)
        => WriteJunctionPose28(id,position,yaw,distanceBits,handle,forward);

    private void WriteJunctionPose28(uint id,SurveyorNativeCoordinate position,uint yaw,uint distanceBits,uint? newHandle,
        bool? forward = null)
    {
        Ready();Position(position);var resource=_junctionResource27??throw new InvalidOperationException("No typed junction provider.");var prior=resource.RequireFactoryFrame28(RequireKnownJunction28(id),_junctionSession28);
        if (newHandle.HasValue && (prior.DistanceBits == 0) != (distanceBits == 0))
            throw new InvalidDataException("Split changed the typed junction endpoint coordinate form.");
        var replacement=resource.Construct(id,position,yaw,prior.Layer,newHandle??prior.Handle,forward??prior.Forward,distanceBits);resource.ValidateCreated(replacement);
        var row=Parse(_bytes).Records.Single(r=>r.Id==id);Apply(NativeBytes.Replace(_bytes,row.Offset,20+row.PayloadLength,replacement),new[]{id},"Reproject attached typed Junction");RememberJunctionRevision28(id,replacement);
    }
    private readonly HashSet<(uint Id, string Hash)> _spliceJunctionRetirements98 = new();

    internal bool WasSplicedJunctionRetired98(uint id)
        => _spliceJunctionRetirements98.Any(entry => entry.Id == id);

    internal void RetireSplicedJunction98(uint id, uint handle)
    {
        Ready();
        var row = Parse(_bytes).Records.Single(record => record.Id == id);
        var frame = _bytes.AsSpan(row.Offset, 20 + row.PayloadLength);
        if (SurveyorJunctionWire25.Read(frame).Handle != handle)
            throw new InvalidDataException("Retired junction does not belong to the removed span.");
        string hash = NativeBytes.Hash(frame.ToArray());
        Apply(WithMembership(_bytes, id, null), [id], "Retire junction carried by a spliced span");
        _spliceJunctionRetirements98.Add((id, hash));
        _ids.Remove(id);
    }

    internal void AdmitReopenedSpliceJunctions98(byte[] original, Func<uint, bool> retiredSpan)
    {
        Ready();
        var current = Parse(_bytes).Records.Select(record => record.Id).ToHashSet();
        foreach (var row in Parse(original).Records)
        {
            if (row.Tag != 0x6a6e4f62 || current.Contains(row.Id)) continue;
            var frame = original.AsSpan(row.Offset, 20 + row.PayloadLength);
            if (retiredSpan(SurveyorJunctionWire25.Read(frame).Handle))
                _spliceJunctionRetirements98.Add((row.Id, NativeBytes.Hash(frame.ToArray())));
        }
    }

    private bool ValidateRemovedJunction28(byte[] original,SurveyorNativeRecord row,bool requireCreatorProvenance)
    {
        if (row.Tag != 0x6a6e4f62) return false;
        if (ValidateDirectStockJunctionRetirement98(original,row,requireCreatorProvenance)) return true;
        var frame = original.AsSpan(row.Offset, 20 + row.PayloadLength);
        if (_spliceJunctionRetirements98.Contains((row.Id, NativeBytes.Hash(frame.ToArray())))) return true;
        if (SurveyorManualJunctionWire98.IsRecord(original,row) &&
            (UserTrackside97(row.Id) || _createdIds.Contains(row.Id))) return false;
        var resource=_junctionResource27??throw new InvalidDataException("Removed bOnj has no typed resource owner.");
        if(!_recoveredJunctions28.TryGetValue(row.Id,out var proof))throw new NotSupportedException("Cannot remove protected original junction/script/radius/permissions.");
        var before=original.AsSpan(row.Offset,20+row.PayloadLength).ToArray();var a=resource.RequireFactoryFrame28(before,_junctionSession28);var b=resource.RequireFactoryFrame28(proof,_junctionSession28);
        if((requireCreatorProvenance&&!before.AsSpan().SequenceEqual(proof))||a.Id!=b.Id||a.Asset!=b.Asset||a.Handle!=b.Handle||a.Forward!=b.Forward)throw new InvalidDataException("Removed junction source/attachment differs from its actual cold constructor.");return true;
    }
    private bool NormalizeKnownJunction28(byte[] original,SurveyorNativeRecord before,byte[] edited,SurveyorNativeRecord after)
    {
        if(before.Tag!=0x6a6e4f62||!_recoveredJunctions28.ContainsKey(before.Id)||_junctionResource27 is not{}resource)return false;
        var old=original.AsSpan(before.Offset,20+before.PayloadLength).ToArray();if(!resource.TryFactoryFrame28(old,_junctionSession28,out var a))return false; // Legacy originals remain on strict readonly authority.
        var current=edited.AsSpan(after.Offset,20+after.PayloadLength).ToArray();var b=resource.RequireFactoryFrame28(current,_junctionSession28);
        if(a.Id!=b.Id||a.Asset!=b.Asset||(a.Handle==b.Handle&&a.Forward!=b.Forward)||
            (a.DistanceBits == 0) != (b.DistanceBits == 0)||!IsAuthorizedJunctionRevision28(b.Id,current))throw new InvalidDataException("Typed junction delta has foreign identity/attachment/unowned authoring fields.");
        original.AsSpan(before.Offset+30,20).CopyTo(edited.AsSpan(after.Offset+30));edited[after.Offset+58]=original[before.Offset+58];
        // The exact authorized revision may have moved to a split successor.
        // Normalize the handle, distance and facing of that exact revision.
        // The two policy bytes and the rest of the constructor still match.
        old.AsSpan(old.Length - 14, 12).CopyTo(edited.AsSpan(after.Offset + current.Length - 14, 12));
        if(!original.AsSpan(before.Offset,20+before.PayloadLength).SequenceEqual(edited.AsSpan(after.Offset,20+after.PayloadLength)))throw new InvalidDataException("Typed junction restoration changed unowned native fields.");return true;
    }
    internal uint CreateJunction27(SurveyorNativeCoordinate position,uint yaw,byte layer,uint handle,bool forward,uint distanceBits)
    {
        Ready();Position(position);Layer(layer);var resource=_junctionResource27??throw new InvalidOperationException("Original region MOJunction factory is not bound.");
        if(_junctionSession28?layer<128||layer>=192:layer>=64)throw new InvalidOperationException("Factory actor layer belongs to another native OBS bank.");
        // Verify exact payload/resource/tail before advancing original ID allocation.
        byte[] candidate=resource.Construct(0,position,yaw,layer,handle,forward,distanceBits);resource.ValidateCreated(candidate);_=WithMembership(_bytes,uint.MaxValue,candidate);
        uint id=_ids.Allocate(layer);
        try
        {
            var row=resource.Construct(id,position,yaw,layer,handle,forward,distanceBits);resource.ValidateCreated(row);
            Apply(WithMembership(_bytes,id,row),new[]{id},"Create original MOJunction");_constructedJunctions27[id]=row;_createdIds.Add(id);RememberJunctionRevision28(id,row);return id;
        }
        catch{_ids.Remove(id);throw;}
    }
    private bool ValidateCreatedJunction27(byte[] edited,SurveyorNativeRecord row,bool requireCreatorProvenance)
    {
        if (row.Tag != 0x6a6e4f62 || SurveyorManualJunctionWire98.IsRecord(edited,row)) return false;
        var resource=_junctionResource27??throw new InvalidDataException("Added bOnj lacks its owning original region MOJunction factory.");
        var bytes=edited.AsSpan(row.Offset,checked(20+row.PayloadLength)).ToArray();_=resource.RequireFactoryFrame28(bytes,_junctionSession28);
        if(!_constructedJunctions27.ContainsKey(row.Id)&&!_recoveredJunctions28.ContainsKey(row.Id))throw new InvalidDataException("Added bOnj lacks this source's verified saved/created constructor proof.");
        if(requireCreatorProvenance&&(!_constructedJunctions27.ContainsKey(row.Id)||!IsAuthorizedJunctionRevision28(row.Id,bytes)))throw new InvalidDataException("Added bOnj has no exact native constructor/authoring provenance.");
        return true;
    }
}
#endif
