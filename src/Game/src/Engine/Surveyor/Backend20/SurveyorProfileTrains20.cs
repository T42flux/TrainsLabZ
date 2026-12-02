#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend20;

/// <summary>Original profile3 leading length-delimited blocks: rule records,
/// rule-state block, then train records. Walks EXACT boundaries, not signatures.
/// All outer bytes, rules, later object/global/camera data remain byte-exact.
/// Unsupported layouts are an explicit retirement/reference hold, never zero
/// members. Controls7/9, Vehicle9/10/11 common layer fields are source-gated.</summary>
public sealed class SurveyorProfileTrains20
{
    private readonly byte[] _original;
    private readonly int _offset,_length;
    private readonly SurveyorTrainLayers20? _trains;
    public string? AuthorityFailure{get;}
    public bool CompleteAuthority=>_trains is not null;
    public long Revision=>_trains?.Revision??0;
    public SurveyorProfileTrains20(byte[] actualProfile) : this(actualProfile, false) { }
    internal SurveyorProfileTrains20(byte[] actualProfile, bool absentProfile98, bool localSessionTrains98=false)
    {
        _original=(byte[])actualProfile.Clone();
        if (localSessionTrains98)
        {
            _length = _original.Length;
            _trains = new(_original, profileBlock: true);
            return;
        }
        if (absentProfile98)
        {
            if (_original.Length != 0) throw new InvalidDataException("Map-only working profile must be absent.");
            _trains = new(Array.Empty<byte>(), profileBlock: true);
            return;
        }
        if (NorthbayFirstSaveEditor98.ExactDat(_original))
        {
            // The pinned DAT4's train block has extent zero.
            _trains = new(Array.Empty<byte>(), profileBlock: true);
            return;
        }
        try
        {
            if(NativeBytes.U32(_original,0)!=3)throw new NotSupportedException("Unknown original profile leading version.");
            int p=4;var blocks=new List<(int Offset,int Length)>();
            for(int i=0;i<3;i++)
            {
                int n=NativeBytes.Size(NativeBytes.U32(_original,p));int start=checked(p+4);NativeBytes.Bounds(_original,start,n);blocks.Add((start,n));p=checked(start+n);
            }
            var rules=new SurveyorNativeRecords(NativeBytes.Slice(_original,blocks[0].Offset,blocks[0].Length));
            if(rules.EndOffset!=blocks[0].Length)throw new NotSupportedException("Unknown rule-container suffix in profile3.");
            // The middle block remains opaque. Its declared enclosing extent,
            // not its contents or coincident train/resource tags, selects block3.
            _offset=blocks[2].Offset;_length=blocks[2].Length;
            _trains=new(NativeBytes.Slice(_original,_offset,_length), profileBlock:true);
        }
        catch(Exception error)when(error is NotSupportedException or InvalidDataException or OverflowException)
        {AuthorityFailure=error.Message;_trains=null;}
    }
    public void RequireRetirementAuthority()
    {if(_trains is null)throw new NotSupportedException("Loaded profile train references are not fully admitted; layer retirement/merge is held: "+AuthorityFailure);}
    public IReadOnlyList<SurveyorTrainLayers20.Member> Members
    {
        get
        {
            RequireRetirementAuthority();return _trains!.Members.Select(m=>m with{LayerOffset=checked(m.LayerOffset+_offset),BodyOffset=checked(m.BodyOffset+_offset)}).ToArray();
        }
    }
    public byte[] Encode()
    {
        var result=(byte[])_original.Clone();if(_trains is null)return result;
        byte[] block=_trains.Encode();if(block.Length!=_length)throw new InvalidDataException("Profile train-layer edit changed block extent.");block.CopyTo(result,_offset);return result;
    }
    public bool Reassign(byte source,byte target){RequireRetirementAuthority();return _trains!.Reassign(source,target);}
    public void Restore(byte[] exactSnapshot)
    {
        ValidateSave(_original,exactSnapshot);
        if(_trains is not null)_trains.Restore(NativeBytes.Slice(exactSnapshot,_offset,_length));
    }
    public void ValidateSave(byte[] actualOriginal,byte[] proposed)
    {
        if(!actualOriginal.AsSpan().SequenceEqual(_original)||proposed.Length!=_original.Length)throw new InvalidDataException("Profile train edit belongs to another original source.");
        if(_trains is null)
        {if(!proposed.AsSpan().SequenceEqual(_original))throw new NotSupportedException("Opaque loaded profile must remain byte-exact.");return;}
        _trains.ValidateSave(NativeBytes.Slice(_original,_offset,_length),NativeBytes.Slice(proposed,_offset,_length));
        byte[] restored=(byte[])proposed.Clone();_original.AsSpan(_offset,_length).CopyTo(restored.AsSpan(_offset,_length));
        if(!restored.AsSpan().SequenceEqual(_original))throw new InvalidDataException("Profile layer edit changed opaque rules/state/camera/unknown bytes.");
    }
}
#endif
