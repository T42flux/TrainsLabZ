#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.CoreOperations18;

public sealed record SurveyorTrackChange18(string BeforeSha256,string AfterSha256,IReadOnlyList<uint> AffectedHandles);

/// <summary>Original TRK2/v5 membership and reciprocal four-port graph. New plain
/// tSkt v6/xVkt v3 fields follow the original-created239B stream and original
/// reader603498; no prototype JSON, GUID, magic scanning or opaque row template.
/// Caller supplies the actual resolved resource and explicit port-side choices.
/// Composite records remain exact and are not silently edited as plain stretches.</summary>
public sealed class SurveyorTrackGraph18
{
    private sealed class Model
    {
        internal readonly SortedDictionary<uint,byte[]> Links=new(),Knots=new();
    }
    private sealed record Frame(byte[] Before,byte[] After);
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly bool _session;
    private readonly byte[] _original;
    private byte[] _bytes;
    private readonly SurveyorS1Ids _linkIds=new(),_pointIds=new();
    private readonly List<Frame> _history=new();private int _cursor;
    private readonly HashSet<uint> _compositeChildren=new(),_strokeLinks=new(),_strokePoints=new();
    private readonly HashSet<uint> _createdLinks=new(),_createdPoints=new();
    private byte[]? _stroke;
    private readonly byte[] _linkHeader,_linkTail,_pointHeader,_pointTail;
    public long Revision {get;private set;}
    public string Sha256=>NativeBytes.Hash(_bytes);
    public bool InStroke=>_stroke is not null;
    public bool CanUndo=>!InStroke&&_cursor>0;
    public bool CanRedo=>!InStroke&&_cursor<_history.Count;
    public SurveyorTrackGraph18(byte[] actualTrk,bool session)
    {
        _bytes=(byte[])actualTrk.Clone();_original=(byte[])actualTrk.Clone();_session=session;
        var links=new SurveyorNativeRecords(_bytes,0,2);var knots=new SurveyorNativeRecords(_bytes,links.EndOffset);
        if(knots.EndOffset!=_bytes.Length)throw new InvalidDataException("Unknown original TRK suffix.");
        int linkEnd=links.Records.Count==0?12:links.Records.Max(r=>r.PayloadOffset+r.PayloadLength);
        int pointStart=links.EndOffset,pointEnd=knots.Records.Count==0?pointStart+8:knots.Records.Max(r=>r.PayloadOffset+r.PayloadLength);
        _linkHeader=_bytes.AsSpan(0,12).ToArray();_linkTail=_bytes.AsSpan(linkEnd,links.EndOffset-linkEnd).ToArray();
        _pointHeader=_bytes.AsSpan(pointStart,8).ToArray();_pointTail=_bytes.AsSpan(pointEnd,knots.EndOffset-pointEnd).ToArray();
        foreach(var row in links.Records)_linkIds.Restore(row.Id);foreach(var row in knots.Records)_pointIds.Restore(row.Id);
        if(links.Records.Count>0&&knots.Records.Count>0)foreach(uint child in AuthoredRouteData.Read(_bytes,NativeBytes.Hash(_bytes)).CompositeParents.Keys)_compositeChildren.Add(child);
        Validate(Read(_bytes));
    }
    private void Owner(){if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Original graph edits require the owning editor thread.");}
    private static Model Read(byte[] bytes)
    {
        var links=new SurveyorNativeRecords(bytes,0,2);var knots=new SurveyorNativeRecords(bytes,links.EndOffset);var model=new Model();
        foreach(var r in links.Records)model.Links.Add(r.Id,bytes.AsSpan(r.Offset,20+r.PayloadLength).ToArray());
        foreach(var r in knots.Records)model.Knots.Add(r.Id,bytes.AsSpan(r.Offset,20+r.PayloadLength).ToArray());return model;
    }
    private static uint Tag(byte[] row)=>NativeBytes.U32(row,4);
    private static byte[] Point(Model model,uint id)
    {
        if(!model.Knots.TryGetValue(id,out var row))throw new KeyNotFoundException("Missing original knot.");
        if(Tag(row)!=0x746b5678||row.Length!=61||NativeBytes.U32(row,20)!=3)throw new NotSupportedException("Knot subclass/version is not the original plain v3 writer.");return row;
    }
    private static byte[] Link(Model model,uint id)
    {
        if(!model.Links.TryGetValue(id,out var row))throw new KeyNotFoundException("Missing original stretch.");
        if(Tag(row)!=0x746b5374||row.Length<49||NativeBytes.U32(row,20)!=6||49L+NativeBytes.U32(row,45)!=row.Length)throw new NotSupportedException("Composite/unknown stretch requires its actual owning mutation service.");
        if(NativeBytes.U32(row,8)!=NativeBytes.U32(row,32)||NativeBytes.U32(row,12)!=NativeBytes.U32(row,36))throw new NotSupportedException("Aliased stretch resource needs its own original resource contract.");return row;
    }
    private static IEnumerable<(int Slot,uint Handle,byte Group)> Ports(byte[] point)
    {for(int i=0;i<4;i++)yield return(i,NativeBytes.U32(point,40+i*5),point[44+i*5]);}
    private static void Attach(byte[] point,uint handle,byte side)
    {
        if(side>1)throw new ArgumentException("Explicit original zero/nonzero port side required.");
        if(Ports(point).Any(p=>p.Handle==handle))throw new InvalidOperationException("Duplicate reciprocal port.");
        int slot=Ports(point).Where(p=>p.Handle==uint.MaxValue).Select(p=>p.Slot).DefaultIfEmpty(-1).First();
        if(slot<0)throw new InvalidOperationException("Original knot already has four ports.");NativeBytes.U32(point,40+slot*5,handle);point[44+slot*5]=side;
    }
    private static void Detach(byte[] point,uint handle)
    {
        var slots=Ports(point).Where(p=>p.Handle==handle).ToArray();if(slots.Length!=1)throw new InvalidDataException("Missing/duplicate original reciprocal port.");
        NativeBytes.U32(point,40+slots[0].Slot*5,uint.MaxValue);point[44+slots[0].Slot*5]=0;
    }
    private void MutablePoint(Model model,uint point)
    {foreach(var port in Ports(Point(model,point)).Where(p=>p.Handle!=uint.MaxValue)){if(_compositeChildren.Contains(port.Handle))throw new NotSupportedException("Composite child motion/connectivity requires its actual dependent finalizer.");_=Link(model,port.Handle);}}
    private void Layer(byte layer)
    {if(_session?layer<128||layer>=192:layer>=64)throw new ArgumentException("Track layer is outside this original bank.");}
    private static void Position(SurveyorNativeCoordinate point)
    {NativeBytes.Finite(point.X);NativeBytes.Finite(point.Y);NativeBytes.Finite(point.Z);if(point.X<0||point.X>=720||point.Y<0||point.Y>=720)throw new ArgumentException("Track request must be normalized to its actual sector.");}
    private static void Validate(Model model)
    {
        foreach(var item in model.Knots)
        {
            if(Tag(item.Value)!=0x746b5678)continue;var point=Point(model,item.Key);var seen=new HashSet<uint>();
            foreach(var port in Ports(point).Where(p=>p.Handle!=uint.MaxValue))
            {
                if(!seen.Add(port.Handle)||!model.Links.TryGetValue(port.Handle,out var link))throw new InvalidDataException("Dangling/duplicate original knot port.");
                int offset=Tag(link)==0x746b5374?24:Tag(link)==0x746b4272?28:throw new NotSupportedException("Unknown incident link class.");
                if(NativeBytes.U32(link,offset)!=item.Key&&NativeBytes.U32(link,offset+4)!=item.Key)throw new InvalidDataException("Unrelated original port endpoint.");
            }
        }
        foreach(var item in model.Links)
        {
            if(Tag(item.Value)!=0x746b5374)continue;var link=Link(model,item.Key);uint a=NativeBytes.U32(link,24),b=NativeBytes.U32(link,28);
            if(a==b||!Ports(Point(model,a)).Any(p=>p.Handle==item.Key)||!Ports(Point(model,b)).Any(p=>p.Handle==item.Key))throw new InvalidDataException("Invalid original reciprocal stretch endpoints.");
        }
    }
    private void MembershipTail()
    {
        static void Check(byte[] tail,byte[] header,int context)
        {if(tail.Length!=24||NativeBytes.U32(tail,0)!=uint.MaxValue||NativeBytes.U32(tail,4)!=16||NativeBytes.U32(tail,8)!=0xfeedceeb||NativeBytes.U32(tail,12)!=5||NativeBytes.U32(tail,16)!=NativeBytes.U32(header,context)||NativeBytes.U32(tail,20)!=uint.MaxValue)throw new NotSupportedException("Track reserved-ID tail requires its actual decoded reservation owner.");}
        Check(_linkTail,_linkHeader,8);Check(_pointTail,_pointHeader,4);
    }
    private byte[] Encode(Model model)
    {
        using var bytes=new MemoryStream();bytes.Write(_linkHeader);foreach(var row in model.Links.Values)bytes.Write(row);bytes.Write(_linkTail);bytes.Write(_pointHeader);foreach(var row in model.Knots.Values)bytes.Write(row);bytes.Write(_pointTail);return bytes.ToArray();
    }
    private void Reservations()
    {
        var rows=_history.SelectMany(h=>new[]{Read(h.Before),Read(h.After)}).Concat(_stroke is null?Array.Empty<Model>():new[]{Read(_stroke)}).ToArray();
        _linkIds.Reserve(rows.SelectMany(m=>m.Links.Keys).Concat(_strokeLinks));_pointIds.Reserve(rows.SelectMany(m=>m.Knots.Keys).Concat(_strokePoints));
    }
    private SurveyorTrackChange18 Change(Action<Model,List<uint>,List<uint>> edit)
    {
        Owner();var before=_bytes;var old=Read(before);var next=Read(before);var links=new List<uint>();var points=new List<uint>();
        byte[] encoded;
        try{edit(next,links,points);Validate(next);encoded=Encode(next);}
        catch{foreach(uint id in links)_linkIds.Remove(id);foreach(uint id in points)_pointIds.Remove(id);throw;}
        if(encoded.AsSpan().SequenceEqual(before))return new(NativeBytes.Hash(before),NativeBytes.Hash(before),Array.Empty<uint>());
        if(InStroke){_strokeLinks.UnionWith(old.Links.Keys.Concat(next.Links.Keys));_strokePoints.UnionWith(old.Knots.Keys.Concat(next.Knots.Keys));}
        if(!InStroke){if(_cursor<_history.Count)_history.RemoveRange(_cursor,_history.Count-_cursor);_history.Add(new(before,encoded));_cursor++;if(_history.Count>64){_history.RemoveAt(0);_cursor--;}}
        _bytes=encoded;Reservations();foreach(uint id in old.Links.Keys.Except(next.Links.Keys))_linkIds.Remove(id);foreach(uint id in old.Knots.Keys.Except(next.Knots.Keys))_pointIds.Remove(id);Revision++;
        // Rebuild the complete native current graph: neighbour selection can
        // change controls beyond the directly changed stretch, not only a chord.
        return new(NativeBytes.Hash(before),Sha256,next.Links.Keys.ToArray());
    }
    public uint CreatePoint(SurveyorNativeCoordinate position,byte layer)
    {
        Position(position);Layer(layer);MembershipTail();uint created=uint.MaxValue;
        Change((model,links,points)=>
        {
            created=_pointIds.Allocate(layer);points.Add(created);var row=new byte[61];NativeBytes.U32(row,0,created);NativeBytes.U32(row,4,0x746b5678);NativeBytes.U32(row,8,0xfffffffe);NativeBytes.U32(row,12,uint.MaxValue);NativeBytes.U32(row,16,41);NativeBytes.U32(row,20,3);position.Bytes().CopyTo(row,24);
            for(int i=0;i<4;i++)NativeBytes.U32(row,40+i*5,uint.MaxValue);model.Knots.Add(created,row);
        });_createdPoints.Add(created);return created;
    }
    public uint CreateStretch(uint start,uint end,SurveyorNativeKuid actualResource,byte layer,bool straight,byte startSide,byte endSide)
    {
        Layer(layer);MembershipTail();if(start==end)throw new ArgumentException("A native stretch requires distinct knots.");uint created=uint.MaxValue;
        Change((model,links,points)=>
        {
            MutablePoint(model,start);MutablePoint(model,end);var a=Point(model,start);var b=Point(model,end);
            created=_linkIds.Allocate(layer);links.Add(created);var row=new byte[49];NativeBytes.U32(row,0,created);NativeBytes.U32(row,4,0x746b5374);NativeBytes.U32(row,8,actualResource.Content);NativeBytes.U32(row,12,actualResource.PackedUser);NativeBytes.U32(row,16,29);NativeBytes.U32(row,20,6);NativeBytes.U32(row,24,start);NativeBytes.U32(row,28,end);NativeBytes.U32(row,32,actualResource.Content);NativeBytes.U32(row,36,actualResource.PackedUser);NativeBytes.U32(row,40,straight?0x20u:0);row[44]=layer;
            Attach(a,created,startSide);Attach(b,created,endSide);model.Links.Add(created,row);
        });_createdLinks.Add(created);return created;
    }
    public SurveyorTrackChange18 DeleteStretch(uint handle,bool removeOrphanEndpoints)
    {
        MembershipTail();return Change((model,links,points)=>
        {
            var link=Link(model,handle);uint a=NativeBytes.U32(link,24),b=NativeBytes.U32(link,28);MutablePoint(model,a);MutablePoint(model,b);
            Detach(Point(model,a),handle);Detach(Point(model,b),handle);model.Links.Remove(handle);
            if(removeOrphanEndpoints)foreach(uint id in new[]{a,b})if(Ports(Point(model,id)).All(p=>p.Handle==uint.MaxValue))model.Knots.Remove(id);
        });
    }
    public SurveyorTrackChange18 MovePoint(uint id,SurveyorNativeCoordinate position)
    {Position(position);return Change((model,links,points)=>{MutablePoint(model,id);position.Bytes().CopyTo(Point(model,id),24);});}
    public SurveyorTrackChange18 Straighten(uint handle,bool straight)
    {return Change((model,links,points)=>{var row=Link(model,handle);uint flags=NativeBytes.U32(row,40);NativeBytes.U32(row,40,straight?flags|0x20u:flags&~0x20u);});}
    public SurveyorTrackChange18 MoveStretchToLayer(uint handle,byte layer)
    {Layer(layer);return Change((model,links,points)=>Link(model,handle)[44]=layer);}
    public SurveyorTrackChange18 ConnectPoints(uint survivor,uint removed,IReadOnlyDictionary<uint,byte> explicitSides)
    {
        MembershipTail();if(survivor==removed)throw new ArgumentException("Choose two distinct original knots.");
        return Change((model,links,points)=>
        {
            MutablePoint(model,survivor);MutablePoint(model,removed);var a=Point(model,survivor);var b=Point(model,removed);
            var handles=Ports(a).Concat(Ports(b)).Where(p=>p.Handle!=uint.MaxValue).Select(p=>p.Handle).ToArray();
            if(handles.Length>4||handles.Distinct().Count()!=handles.Length||handles.Any(h=>!explicitSides.ContainsKey(h)))throw new InvalidOperationException("Connection needs at most four distinct ports and explicit actual side assignments.");
            foreach(uint handle in handles)
            {
                var row=Link(model,handle);uint start=NativeBytes.U32(row,24),end=NativeBytes.U32(row,28);
                if((start==survivor&&end==removed)||(end==survivor&&start==removed))throw new InvalidOperationException("Connection would collapse an existing stretch.");
                if(start==removed)NativeBytes.U32(row,24,survivor);if(end==removed)NativeBytes.U32(row,28,survivor);
            }
            for(int i=0;i<4;i++){NativeBytes.U32(a,40+i*5,uint.MaxValue);a[44+i*5]=0;}foreach(uint h in handles)Attach(a,h,explicitSides[h]);model.Knots.Remove(removed);
        });
    }
    public uint DisconnectEndpoint(uint handle,uint point,byte layer)
    {
        Layer(layer);MembershipTail();uint created=uint.MaxValue;
        Change((model,links,points)=>
        {
            MutablePoint(model,point);var row=Link(model,handle);var old=Point(model,point);var port=Ports(old).Single(p=>p.Handle==handle);
            created=_pointIds.Allocate(layer);points.Add(created);var added=new byte[61];Array.Copy(old,added,61);NativeBytes.U32(added,0,created);
            for(int i=0;i<4;i++){NativeBytes.U32(added,40+i*5,uint.MaxValue);added[44+i*5]=0;}added[60]=0;Attach(added,handle,port.Group);Detach(old,handle);
            if(NativeBytes.U32(row,24)==point)NativeBytes.U32(row,24,created);else if(NativeBytes.U32(row,28)==point)NativeBytes.U32(row,28,created);else throw new InvalidDataException("Unrelated selected endpoint.");model.Knots.Add(created,added);
        });_createdPoints.Add(created);return created;
    }
    public IReadOnlyList<SurveyorLayerReference18> LayerReferences(string relativeFile)
    {
        var model=Read(_bytes);var result=new List<SurveyorLayerReference18>();
        foreach(var item in model.Links)
        {
            var row=item.Value;int layer=Tag(row)==0x746b5374&&NativeBytes.U32(row,20)==6?44:Tag(row)==0x746b4272&&NativeBytes.U32(row,20)==3&&NativeBytes.U32(row,24)==6?48:throw new NotSupportedException("Unknown track layer owner class.");
            result.Add(new(relativeFile,item.Key,row[layer]));
        }
        return result;
    }
    public byte[] Encode(){Owner();if(InStroke)throw new InvalidOperationException("Finish/cancel original track stroke before save.");return (byte[])_bytes.Clone();}
    public byte[] Snapshot(){Owner();return (byte[])_bytes.Clone();}
    public void ValidateSave(byte[] actualOriginal,byte[] edited)
    {
        Owner();if(!actualOriginal.AsSpan().SequenceEqual(_original)||!edited.AsSpan().SequenceEqual(Encode()))throw new InvalidOperationException("TRK contribution is not this exact canonical source/generation.");
        var before=Read(actualOriginal);var after=Read(edited);Validate(after);
        foreach(var row in before.Links)
        {
            if(Tag(row.Value)!=0x746b5374)
            {if(!after.Links.TryGetValue(row.Key,out var preserved)||!row.Value.AsSpan().SequenceEqual(preserved))throw new InvalidDataException("Original opaque/composite link changed or disappeared.");continue;}
            _=Link(before,row.Key);
            if(!after.Links.TryGetValue(row.Key,out var current))continue;
            _=Link(after,row.Key);
            if(_createdLinks.Contains(row.Key))continue;
            byte[] restored=(byte[])current.Clone();if(restored.Length!=row.Value.Length)throw new InvalidDataException("Original stretch payload extent changed.");
            row.Value.AsSpan(24,8).CopyTo(restored.AsSpan(24,8));uint flags=NativeBytes.U32(restored,40),old=NativeBytes.U32(row.Value,40);
            NativeBytes.U32(restored,40,(flags&~0x20u)|(old&0x20u));restored[44]=row.Value[44];
            if(!restored.AsSpan().SequenceEqual(row.Value))throw new InvalidDataException("Original stretch changed unowned resource/label/opaque fields.");
        }
        foreach(var row in after.Links.Where(r=>!before.Links.ContainsKey(r.Key)||_createdLinks.Contains(r.Key)))
        {
            if(!_createdLinks.Contains(row.Key))throw new InvalidDataException("Added original stretch has no actual creation record.");var link=Link(after,row.Key);
            if(link.Length!=49||(NativeBytes.U32(link,40)&~0x20u)!=0||NativeBytes.U32(link,45)!=0)throw new InvalidDataException("New stretch changed unsupported constructor fields.");Layer(link[44]);
        }
        foreach(var row in before.Knots)
        {
            _=Point(before,row.Key);if(!after.Knots.TryGetValue(row.Key,out var current))continue;_=Point(after,row.Key);
            if(_createdPoints.Contains(row.Key))continue;
            byte[] restored=(byte[])current.Clone();row.Value.AsSpan(24,37).CopyTo(restored.AsSpan(24,37));
            if(!restored.AsSpan().SequenceEqual(row.Value))throw new InvalidDataException("Original knot changed its class/resource/version identity.");
        }
        foreach(var row in after.Knots.Where(r=>!before.Knots.ContainsKey(r.Key)||_createdPoints.Contains(r.Key)))
        {
            if(!_createdPoints.Contains(row.Key))throw new InvalidDataException("Added original knot has no actual creation record.");var point=Point(after,row.Key);
            if(NativeBytes.U32(point,8)!=0xfffffffe||NativeBytes.U32(point,12)!=uint.MaxValue)throw new InvalidDataException("New plain knot resource identity differs from the original constructor.");
        }
        var beforeLinks=new SurveyorNativeRecords(actualOriginal,0,2);var afterLinks=new SurveyorNativeRecords(edited,0,2);
        var beforePoints=new SurveyorNativeRecords(actualOriginal,beforeLinks.EndOffset);var afterPoints=new SurveyorNativeRecords(edited,afterLinks.EndOffset);
        if(beforeLinks.ContainerMember!=afterLinks.ContainerMember||beforePoints.ContainerMember!=afterPoints.ContainerMember)throw new InvalidDataException("Original TRK container member changed as a guessed counter.");
    }
    public void BeginStroke(){Owner();if(InStroke)throw new InvalidOperationException("Track stroke already open.");_stroke=(byte[])_bytes.Clone();_strokeLinks.Clear();_strokePoints.Clear();}
    public void EndStroke(){Owner();var before=_stroke??throw new InvalidOperationException("No track stroke.");_stroke=null;if(!before.AsSpan().SequenceEqual(_bytes)){if(_cursor<_history.Count)_history.RemoveRange(_cursor,_history.Count-_cursor);_history.Add(new(before,_bytes));_cursor++;if(_history.Count>64){_history.RemoveAt(0);_cursor--;}}_strokeLinks.Clear();_strokePoints.Clear();Reservations();}
    private void Restore(byte[] bytes)
    {
        var old=Read(_bytes);var next=Read(bytes);Validate(next);
        foreach(uint id in old.Links.Keys.Except(next.Links.Keys))_linkIds.Remove(id);foreach(uint id in next.Links.Keys.Except(old.Links.Keys))_linkIds.Restore(id);
        foreach(uint id in old.Knots.Keys.Except(next.Knots.Keys))_pointIds.Remove(id);foreach(uint id in next.Knots.Keys.Except(old.Knots.Keys))_pointIds.Restore(id);
        _bytes=bytes;Revision++;
    }
    public void CancelStroke(){Owner();var bytes=_stroke??throw new InvalidOperationException("No track stroke.");Restore(bytes);_stroke=null;_strokeLinks.Clear();_strokePoints.Clear();Reservations();}
    public void Undo(){Owner();if(!CanUndo)throw new InvalidOperationException("No original track undo entry.");Restore(_history[--_cursor].Before);}
    public void Redo(){Owner();if(!CanRedo)throw new InvalidOperationException("No original track redo entry.");Restore(_history[_cursor++].After);}
}
#endif
