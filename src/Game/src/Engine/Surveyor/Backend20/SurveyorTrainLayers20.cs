#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend20;

/// <summary>TrainControls9 writer583844 frames each Vehicle11 writer535534.
/// Trackside writer4bd058 calls MapObject4 writer4dc558, then Actor1 writer182548.
/// Script roots are original ACS$ envelopes, skipped by their encoded size.
/// Vehicle ordinal is NOT a native object ID; no identity is synthesized.</summary>
public sealed class SurveyorTrainLayers20
{
    public sealed record Member(uint TrainId,int Ordinal,SurveyorNativeKuid Resource,byte Layer,int LayerOffset,int BodyOffset,int BodyLength);
    private readonly byte[] _original;
    private byte[] _bytes;
    private readonly List<Member> _members;
    private readonly int _thread=Environment.CurrentManagedThreadId;
    public long Revision{get;private set;}
    public SurveyorTrainLayers20(byte[] actualTrc) : this(actualTrc, false) { }
    internal SurveyorTrainLayers20(byte[] bytes, bool profileBlock)
    {
        _original=(byte[])bytes.Clone();_bytes=(byte[])bytes.Clone();
        _members = profileBlock && bytes.Length == 0 ? [] : Decode(_bytes);
    }
    private static void Layer(byte value)
    {if(value is >=64 and <128 or >=192)throw new InvalidDataException("Train layer is outside original route/session banks.");}
    private static List<Member> Decode(byte[] bytes)
    {
        var container=new SurveyorNativeRecords(bytes);if(container.EndOffset!=bytes.Length)throw new InvalidDataException("Unowned trailing TRC bytes.");
        var result=new List<Member>();
        foreach(var train in container.Records)
        {
            int start=train.PayloadOffset,end=checked(start+train.PayloadLength);
            void Bound(int p,int n){if(p<start||n<0||(long)p+n>end)throw new InvalidDataException("Train member exceeds its owning record.");}
            Bound(start,12);
            if(train.Tag!=0x74724374||NativeBytes.U32(bytes,start)!=0xcaffa1da||NativeBytes.U32(bytes,start+4) is not (7 or 9))throw new NotSupportedException("Unknown original TrainControls serializer.");
            int count=NativeBytes.Size(NativeBytes.U32(bytes,start+8),1000000),p=start+28;
            if(count==0)continue;Bound(start,28);
            for(int ordinal=0;ordinal<count;ordinal++)
            {
                Bound(p,17);var asset=new SurveyorNativeKuid(NativeBytes.U32(bytes,p),NativeBytes.U32(bytes,p+4));
                if(bytes[p+8]>1||NativeBytes.U32(bytes,p+9)!=0)throw new NotSupportedException("Unknown original train member orientation/prefix version.");
                int length=NativeBytes.Size(NativeBytes.U32(bytes,p+13)),body=p+17;Bound(body,length);int bodyEnd=checked(body+length);
                void MemberBound(int at,int n){if(at<body||n<0||(long)at+n>bodyEnd)throw new InvalidDataException("Truncated framed vehicle common data.");}
                MemberBound(body,13);
                if(NativeBytes.U32(bytes,body) is not (9 or 10 or 11)||NativeBytes.U32(bytes,body+4)!=4)throw new NotSupportedException("Train layer decoder requires admitted original Vehicle9/10/11 and MapObject4.");
                int actor=body+13;byte script=bytes[body+12];
                if(script==1)
                {
                    MemberBound(actor,16);int size=NativeBytes.Size(NativeBytes.U32(bytes,actor+12));MemberBound(actor,checked(16+size));
                    // Validate the original envelope and every typed root field,
                    // not only its magic. Payload bytes remain opaque/unmodified.
                    _=new SurveyorNativeConfig(NativeBytes.Slice(bytes,actor,16+size));actor+=16+size;
                }
                else if(script!=0)throw new NotSupportedException("Unknown original script-root presence byte.");
                MemberBound(actor,34);if(bytes[actor]!=1)throw new NotSupportedException("Unknown original Actor common version.");
                int nameSize=NativeBytes.Size(NativeBytes.U32(bytes,actor+30),1024*1024);MemberBound(actor+34,nameSize);
                if(nameSize<1||bytes[actor+33+nameSize]!=0)throw new InvalidDataException("Original vehicle name is not terminated.");
                int layer=actor+29;Layer(bytes[layer]);
                result.Add(new(train.Id,ordinal,asset,bytes[layer],layer,body,length));p=bodyEnd;
            }
            // The remaining TrainControls dynamics/rules/couplers are not parsed
            // or rewritten: framed bodies establish all declared member layers.
        }
        return result;
    }
    private void Owner(){if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Train layer owner thread required.");}
    public IReadOnlyList<Member> Members{get{Owner();return _members.Select(m=>m with{Layer=_bytes[m.LayerOffset]}).ToArray();}}
    public byte[] Encode(){Owner();return (byte[])_bytes.Clone();}
    public bool Reassign(byte source,byte target)
    {
        Owner();Layer(source);Layer(target);if(source==target)return false;bool changed=false;
        foreach(var member in _members)if(_bytes[member.LayerOffset]==source){_bytes[member.LayerOffset]=target;changed=true;}
        if(changed)Revision++;return changed;
    }
    public void Restore(byte[] exactSnapshot)
    {
        Owner();ValidateSave(_original,exactSnapshot);if(_bytes.AsSpan().SequenceEqual(exactSnapshot))return;
        _bytes=(byte[])exactSnapshot.Clone();Revision++;
    }
    public void ValidateSave(byte[] actualOriginal,byte[] proposed)
    {
        Owner();if(!actualOriginal.AsSpan().SequenceEqual(_original)||proposed.Length!=_original.Length)throw new InvalidOperationException("Train contribution is not this source bundle.");
        byte[] restored=(byte[])proposed.Clone();
        foreach(var member in _members){Layer(restored[member.LayerOffset]);restored[member.LayerOffset]=_original[member.LayerOffset];}
        if(!restored.AsSpan().SequenceEqual(_original))throw new InvalidDataException("Train layer edit changed unowned identity/pose/dynamics/script/coupler bytes.");
    }
}
#endif
