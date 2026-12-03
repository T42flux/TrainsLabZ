#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend20;

public sealed record SurveyorTrackChange20(string BeforeSha256,string AfterSha256,IReadOnlyList<uint> AffectedHandles);

/// <summary>Original TRK2/v5 membership and reciprocal four-port graph. New plain
/// tSkt v6/xVkt v3 fields follow the original-created239B stream and original
/// reader603498; no prototype JSON, GUID, magic scanning or opaque row template.
/// Caller supplies the actual resolved resource and explicit port-side choices.
/// Composite records remain exact and are not silently edited as plain stretches.</summary>
public sealed partial class SurveyorTrackGraph20
{
private SurveyorSourceGeometry20? _source20;
public SurveyorSourcePacket20? CurrentSource20 {get;private set;}
public void BindSource20(SurveyorSourceGeometry20 actualOwner)
{BindSource97f11(actualOwner, null);}
internal void BindSource97f11(SurveyorSourceGeometry20 actualOwner, SurveyorSourcePacket20? reusable)
{
    Owner();
    var prepared = reusable is not null && actualOwner.CanReuse97f11(_bytes, reusable)
        ? reusable : actualOwner.Build(_bytes);
    _source20 = actualOwner;
    CurrentSource20 = prepared;
}
internal bool CanMoveHighlandEndpoint98(uint point) => _highlandSource98?.CanMoveHighlandEndpoint98(point) == true;
internal bool HighlandEndpointAcceptsHeight98(uint point) => _highlandSource98?.HighlandEndpointAcceptsHeight98(point) == true;

internal SurveyorNativeCoordinate OriginalHighlandEndpoint98(uint point)
{
    Owner();
    return (_highlandPoints98 ?? throw new InvalidOperationException("Original Highland endpoints are unavailable."))[point];
}

internal SurveyorHighlandEndpointMove98 CreateHighlandEndpointMove98(uint point, NativeSectorPoint target)
{
    Owner();
    return (_highlandSource98 ?? throw new InvalidOperationException("Original Highland refit source is unavailable."))
        .CreateHighlandEndpointMove98(_bytes, point, target);
}

internal SurveyorSourcePacket20 ApplyHighlandEndpoints98(SurveyorHighlandEndpointMove98[]? edits)
{
    Owner();
    var current = CurrentSource20 ?? throw new InvalidOperationException("Actual current source geometry is not prepared.");
    if (current.MatchesHighlandEndpoints98(edits)) return current;
    if (_highlandSource98 is null || _source20 is null)
        throw new InvalidDataException("Highland endpoint authoring requires its actual partition-aware geometry owner.");
    return CurrentSource20 = _source20.BuildHighlandEndpoints98(_bytes, edits, current.TerrainSha256);
}

internal bool RebindSameHeights98(SurveyorNativeGround ground,TerrainData terrain)
{
    Owner();
    if (CurrentSource20 is not { } previous || previous.TrkSha256!=Sha256 ||
        _source20?.RebindSameHeights98(ground,terrain,previous) is not { } next)
        return false;
    CurrentSource20=next;
    return true;
}
public void RestoreSnapshot20(byte[] actualSnapshot){Owner();Restore((byte[])actualSnapshot.Clone());Reservations();}
public void DiscardRedo20(){Owner();if(InStroke)throw new InvalidOperationException("Finish/cancel the graph stroke before cutting its future.");if(_cursor<_history.Count)_history.RemoveRange(_cursor,_history.Count-_cursor);Reservations();}
public void ClearHistory20(){Owner();if(InStroke)throw new InvalidOperationException("Finish/cancel the graph stroke before retiring history.");_history.Clear();_cursor=0;Reservations();}
public IReadOnlyList<(int Slot,uint Handle,byte Side)> PointPorts20(uint point)
{
    Owner();
    return _highlandSource98 is { } highland ? HighlandPorts98(highland.Knots[point]) :
        Ports(Point(ReadCurrentModel98(),point)).Where(p=>p.Handle!=uint.MaxValue).Select(p=>(p.Slot,p.Handle,p.Group)).ToArray();
}
public SurveyorNativeCoordinate PointPosition20(uint point)
{
    Owner();
    return _highlandPoints98 is { } points ? (CurrentSource20?.Points ?? points)[point] : SurveyorNativeCoordinate.Read(Point(ReadCurrentModel98(),point),24);
}
public sbyte ReadJunctionBranch27(uint point)
{
    Owner();
    return _highlandSource98 is { } highland ? highland.Knots[point].SelectedBranch : unchecked((sbyte)Point(ReadCurrentModel98(),point)[60]);
}
public void WriteJunctionBranch27(uint point,sbyte branch)
{
    Owner();if(branch<0||branch>2)throw new ArgumentOutOfRangeException(nameof(branch));
    Change((model,links,points)=>{var row=Point(model,point);if(Ports(row).Count(p=>p.Handle!=uint.MaxValue)<3)throw new InvalidOperationException("Actual native point is not a junction.");row[60]=unchecked((byte)branch);});
}

private static int BaseOffset20(byte[] row)=>Tag(row)==0x746b4272?28:24;
private static bool DetachedLink98(byte[] row) => Tag(row) == 0x746b5374 &&
    NativeBytes.U32(row, 24) == uint.MaxValue && NativeBytes.U32(row, 28) == uint.MaxValue;
private static int CountOffset20(byte[] row)=>checked(53+NativeBytes.Size(NativeBytes.U32(row,49),65535));
private static IReadOnlyList<(uint Start,uint End,uint Link)> Children20(byte[] row)
{
    if(Tag(row)!=0x746b4272)return Array.Empty<(uint,uint,uint)>();
    int at=CountOffset20(row),count=row[at];var result=new List<(uint,uint,uint)>();
    for(int i=0;i<count;i++){int p=at+1+i*12;result.Add((NativeBytes.U32(row,p),NativeBytes.U32(row,p+4),NativeBytes.U32(row,p+8)));}return result;
}
private static void SetChildren20(Model model,uint parent,IReadOnlyList<(uint Start,uint End,uint Link)> children)
{
    byte[] row=Link(model,parent);if(Tag(row)!=0x746b4272||children.Count>255)throw new InvalidDataException("Invalid composite child owner/count.");
    int at=CountOffset20(row);var next=new byte[checked(at+1+children.Count*12)];Array.Copy(row,next,at);next[at]=(byte)children.Count;
    for(int i=0;i<children.Count;i++){int p=at+1+i*12;NativeBytes.U32(next,p,children[i].Start);NativeBytes.U32(next,p+4,children[i].End);NativeBytes.U32(next,p+8,children[i].Link);}
    NativeBytes.U32(next,16,(uint)(next.Length-20));model.Links[parent]=next;
}
private static Dictionary<uint,uint> Parents20(Model model)
{
    var parents=new Dictionary<uint,uint>();
    foreach(var item in model.Links)
    foreach(var child in Children20(Link(model,item.Key)))
    {
        var row=Link(model,child.Link);int at=BaseOffset20(row);uint a=NativeBytes.U32(row,at),b=NativeBytes.U32(row,at+4);
        bool valid = DetachedLink98(row)
            ? child.Start != child.End && model.Knots.ContainsKey(child.Start) && model.Knots.ContainsKey(child.End)
            : (a == child.Start && b == child.End) || (a == child.End && b == child.Start);
        if (!valid || !parents.TryAdd(child.Link, item.Key))
            throw new InvalidDataException("Composite child endpoints/ownership are inconsistent.");
    }
    foreach (var (id, row) in model.Links)
        if (DetachedLink98(row) && !parents.ContainsKey(id))
            throw new InvalidDataException("Detached original stretch has no composite owner.");
    foreach(uint child in parents.Keys){var seen=new HashSet<uint>();uint id=child;while(parents.TryGetValue(id,out uint parent)){if(!seen.Add(id))throw new InvalidDataException("Cyclic original composite ownership.");id=parent;}}
    return parents;
}
private static void RebindTables20(Model model,uint oldPoint,uint newPoint,uint? onlyChild=null)
{
    foreach(uint parent in model.Links.Keys.ToArray())
    {
        var row=Link(model,parent);if(Tag(row)!=0x746b4272)continue;
        var children=Children20(row).Select(c=>onlyChild is null||c.Link==onlyChild.Value?(c.Start==oldPoint?newPoint:c.Start,c.End==oldPoint?newPoint:c.End,c.Link):c).ToArray();
        SetChildren20(model,parent,children);
    }
}
public IReadOnlyList<uint> AssemblyHandles20(uint selected)
{
    Owner();
    if (_highlandSource98 is { } highland) return HighlandAssembly98(highland, selected);
    var model=ReadCurrentModel98();_=Link(model,selected);
    var parents=model.ParentIndex98 ??= Parents20(model);
    uint root=selected;
    while(parents.TryGetValue(root,out uint parent))root=parent;
    var result=new HashSet<uint>();void Visit(uint id){if(!result.Add(id))return;foreach(var child in Children20(Link(model,id)))Visit(child.Link);}Visit(root);return result.OrderBy(id=>id).ToArray();
}
private static HashSet<uint> RelatedKnots20(Model model,uint selected)
{
    _=Point(model,selected);var knots=new HashSet<uint>{selected};bool changed;
    do
    {
        changed=false;
        foreach(var item in model.Links)
        {
            var row=Link(model,item.Key);if(Tag(row)!=0x746b4272)continue;int at=BaseOffset20(row);
            var owned=new HashSet<uint>{NativeBytes.U32(row,at),NativeBytes.U32(row,at+4)};
            foreach(var child in Children20(row)){owned.Add(child.Start);owned.Add(child.End);}
            if(owned.Overlaps(knots))foreach(uint id in owned)if(knots.Add(id))changed=true;
        }
    }while(changed);
    return knots;
}
public IReadOnlyList<uint> PointDependencyHandles20(uint point)
{
    Owner();
    if (_highlandSource98 is { } highland) return HighlandPointDependencies98(highland, point);
    var model=ReadCurrentModel98();
    var row=Point(model,point);
    var bridgeKnots=model.BridgeKnots98 ??= BridgeDependencyKnots98(model);
    if (!bridgeKnots.Contains(point))
        return Ports(row).Where(port=>port.Handle!=uint.MaxValue).Select(port=>port.Handle).Distinct().ToArray();
    return RelatedKnots20(model,point).SelectMany(id=>Ports(Point(model,id))).Where(p=>p.Handle!=uint.MaxValue).Select(p=>p.Handle).Distinct().ToArray();
}

private static HashSet<uint> BridgeDependencyKnots98(Model model)
{
    var knots=new HashSet<uint>();
    foreach (var pair in model.Links)
    {
        var link=Link(model,pair.Key);
        if (Tag(link)!=0x746b4272) continue;
        int endpoints=BaseOffset20(link);
        knots.Add(NativeBytes.U32(link,endpoints));
        knots.Add(NativeBytes.U32(link,endpoints+4));
        foreach (var child in Children20(link))
        {
            knots.Add(child.Start);
            knots.Add(child.End);
        }
    }
    return knots;
}

internal byte TrackLayer98(uint handle)
{
    Owner();
    if (_highlandSource98 is { } highland)
    {
        _ = highland.SerializedLinks98[handle];
        return HighlandRouteLayer98;
    }
    return ReadLayer98(Link(ReadCurrentModel98(),handle));
}
internal bool IsDetachedLink98(uint id)
{
    Owner();
    if (_highlandSource98 is { } highland) return highland.SerializedLinks98.TryGetValue(id, out var source) && source.IsDetached98;
    return ReadCurrentModel98().Links.TryGetValue(id, out var row) && DetachedLink98(row);
}
public bool IsCreatedLink20(uint id)=>_createdLinks.Contains(id);
public bool IsCreatedPoint20(uint id)=>_createdPoints.Contains(id);
public SurveyorTrackChange20 DeletePoint20(uint point,bool deleteConnected,bool removeOtherOrphans)
{
    Owner();var model=ReadCurrentModel98();var ports=Ports(Point(model,point)).Where(p=>p.Handle!=uint.MaxValue).ToArray();
    if(ports.Length>0&&!deleteConnected)throw new InvalidOperationException("The actual point has live stretches; explicitly select connected assembly deletion.");
    var closure=ports.SelectMany(p=>AssemblyHandles20(p.Handle)).ToHashSet();MembershipTail();
    return Change((next,links,points)=>
    {
        var candidates=new HashSet<uint>{point};
        foreach(uint id in closure){var row=Link(next,id);if(DetachedLink98(row))continue;int at=BaseOffset20(row);uint a=NativeBytes.U32(row,at),b=NativeBytes.U32(row,at+4);candidates.Add(a);candidates.Add(b);Detach(Point(next,a),id);Detach(Point(next,b),id);}
        foreach(uint id in closure)next.Links.Remove(id);
        foreach(uint id in candidates)if((id==point||removeOtherOrphans)&&Ports(Point(next,id)).All(p=>p.Handle==uint.MaxValue))next.Knots.Remove(id);
    });
}


    private sealed class Model
    {
        internal readonly SortedDictionary<uint,byte[]> Links=new(),Knots=new();
        internal Dictionary<uint,uint>? ParentIndex98;
        internal HashSet<uint>? BridgeKnots98;
        internal Dictionary<uint,int>? KnotWireOffsets98;
        internal Dictionary<uint,SurveyorNativeKuid>? AdjoiningStyleWrites98;
    }
    private sealed record Frame(byte[] Before,byte[] After);
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly bool _session;
    private readonly byte[] _original;
    private byte[] _bytes;
    private Model? _readModel98;
    private sealed record TrackHash98(byte[] Bytes, string Sha256);
    private TrackHash98? _trkSha98;
    private Model ReadCurrentModel98()
    {
        RequireLegacyTrackWriter98();
        return _readModel98 ??= Read(_bytes);
    }
    private readonly SurveyorS1Ids _linkIds=new(),_pointIds=new();
    private readonly List<Frame> _history=new();private int _cursor;
    private readonly HashSet<uint> _compositeChildren=new(),_strokeLinks=new(),_strokePoints=new();
    private readonly HashSet<uint> _createdLinks=new(),_createdPoints=new();
    private sealed record CreatedBridge97f11(SurveyorNativeKuid Parent, SurveyorNativeKuid Carried,
        int LaneCount, uint Flags);
    private readonly Dictionary<uint, CreatedBridge97f11> _createdBridges97f11 = new();
    private byte[]? _stroke;
    private readonly byte[] _linkHeader,_linkTail,_pointHeader,_pointTail;
    public long Revision {get;private set;}
    public string Sha256
    {
        get
        {
            var bytes = _bytes;
            if (_trkSha98 is { } cached && ReferenceEquals(cached.Bytes, bytes)) return cached.Sha256;
            string sha256 = NativeBytes.Hash(bytes);
            _trkSha98 = new(bytes, sha256);
            return sha256;
        }
    }
    public bool InStroke=>_stroke is not null;
    public bool CanUndo=>!InStroke&&_cursor>0;
    public bool CanRedo=>!InStroke&&_cursor<_history.Count;
    public SurveyorTrackGraph20(byte[] actualTrk,bool session)
    {
        _bytes=(byte[])actualTrk.Clone();_original=(byte[])actualTrk.Clone();_session=session;
        if (HasHighlandTrackMarker98(_bytes))
        {
            if (session) throw new InvalidDataException("Highland HPT1 is the original route bank.");
            _highlandSource98 = AuthoredRouteData.Read(_bytes, SurveyorNativeTrack.HighlandTrackSha98);
            _highlandPoints98 = _highlandSource98.ReadHighlandSurveyorTrack98(_bytes).Points;
            _compositeChildren.UnionWith(_highlandSource98.CompositeParents.Keys);
            _linkHeader = _linkTail = _pointHeader = _pointTail = Array.Empty<byte>();
            return;
        }
        var links=new SurveyorNativeRecords(_bytes,0,2);var knots=new SurveyorNativeRecords(_bytes,links.EndOffset);
        if(knots.EndOffset!=_bytes.Length)throw new InvalidDataException("Unknown original TRK suffix.");
        int linkEnd=links.Records.Count==0?12:links.Records.Max(r=>r.PayloadOffset+r.PayloadLength);
        int pointStart=links.EndOffset,pointEnd=knots.Records.Count==0?pointStart+8:knots.Records.Max(r=>r.PayloadOffset+r.PayloadLength);
        _linkHeader=_bytes.AsSpan(0,12).ToArray();_linkTail=_bytes.AsSpan(linkEnd,links.EndOffset-linkEnd).ToArray();
        _pointHeader=_bytes.AsSpan(pointStart,8).ToArray();_pointTail=_bytes.AsSpan(pointEnd,knots.EndOffset-pointEnd).ToArray();
        foreach(var row in links.Records)_linkIds.Restore(row.Id);foreach(var row in knots.Records)_pointIds.Restore(row.Id);
        if(links.Records.Count>0&&knots.Records.Count>0)foreach(uint child in AuthoredRouteData.Read(_bytes,NativeBytes.Hash(_bytes)).CompositeParents.Keys)_compositeChildren.Add(child);
        var model = Read(_bytes);
        Validate(model);
        _ = Parents20(model);
        _readModel98 = model;
    }
    private void Owner(){if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Original graph edits require the owning editor thread.");}
    private static Model Read(byte[] bytes)
    {
        var links=new SurveyorNativeRecords(bytes,0,2);var knots=new SurveyorNativeRecords(bytes,links.EndOffset);var model=new Model();
        foreach(var r in links.Records)model.Links.Add(r.Id,bytes.AsSpan(r.Offset,20+r.PayloadLength).ToArray());
        foreach(var r in knots.Records)model.Knots.Add(r.Id,bytes.AsSpan(r.Offset,20+r.PayloadLength).ToArray());return model;
    }
    private static uint Tag(byte[] row)=>NativeBytes.U32(row,4);
    private static bool SameRows98(SortedDictionary<uint,byte[]> a,SortedDictionary<uint,byte[]> b)
    {
        if (a.Count!=b.Count) return false;
        using IEnumerator<KeyValuePair<uint,byte[]>> right=b.GetEnumerator();
        foreach (var pair in a)
        {
            if (!right.MoveNext() || pair.Key!=right.Current.Key ||
                !pair.Value.AsSpan().SequenceEqual(right.Current.Value)) return false;
        }
        return true;
    }
    private static byte[] Point(Model model,uint id)
    {
        if(!model.Knots.TryGetValue(id,out var row))throw new KeyNotFoundException("Missing original knot.");
        if(Tag(row)!=0x746b5678||row.Length!=61||NativeBytes.U32(row,20)!=3)throw new NotSupportedException("Knot subclass/version is not the original plain v3 writer.");return row;
    }
    private static byte[] Link(Model model,uint id)
    {
        if(!model.Links.TryGetValue(id,out var row))throw new KeyNotFoundException("Missing original stretch.");
        if(Tag(row)==0x746b5374)
        {if(row.Length<49||NativeBytes.U32(row,20)!=6||49L+NativeBytes.U32(row,45)!=row.Length)throw new NotSupportedException("Unknown tSkt serialization.");}
        else if(Tag(row)==0x746b4272)
        {
            if(row.Length<54||NativeBytes.U32(row,20)!=3||NativeBytes.U32(row,24)!=6)throw new NotSupportedException("Unknown rBkt/base serialization.");
            int count=CountOffset20(row);NativeBytes.Bounds(row,count,1);
            if((long)count+1+12*row[count]!=row.Length)throw new InvalidDataException("Invalid original composite child extent.");
        }
        else throw new NotSupportedException("Unknown original link class.");
        return row;
    }
    private static IEnumerable<(int Slot,uint Handle,byte Group)> Ports(byte[] point)
    {for(int i=0;i<4;i++)yield return(i,NativeBytes.U32(point,40+i*5),point[44+i*5]);}
    private static void Attach(byte[] point,uint handle,byte side)
    {
        // Serialized groups are raw u8; consumers distinguish zero/nonzero.
        // Preserve an existing explicit group byte rather than inventing a
        // narrower enum that would reject a genuine loaded nonzero value.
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
    {foreach(var port in Ports(Point(model,point)).Where(p=>p.Handle!=uint.MaxValue))_=Link(model,port.Handle);}
    private void Layer(byte layer)
    {if(layer is >=64 and <128 or >=192)throw new ArgumentException("Track layer is outside the original route/session banks.");}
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
            var link=Link(model,item.Key);int offset=BaseOffset20(link);uint a=NativeBytes.U32(link,offset),b=NativeBytes.U32(link,offset+4);
            if (DetachedLink98(link)) continue;
            if(a==uint.MaxValue||b==uint.MaxValue||a==b||!Ports(Point(model,a)).Any(p=>p.Handle==item.Key)||!Ports(Point(model,b)).Any(p=>p.Handle==item.Key))throw new InvalidDataException("Invalid original reciprocal stretch endpoints.");
        }
    }
    private void MembershipTail()
    {
        RequireLegacyTrackWriter98();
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
    private SurveyorTrackChange20 Change(Action<Model,List<uint>,List<uint>> edit, bool appendDetachedKnot = false,
        bool movesExistingKnots = false)
    {
        Owner();var before=_bytes;string beforeSha=Sha256;var old=ReadCurrentModel98();var next=Read(before);var links=new List<uint>();var points=new List<uint>();
        bool reserveNow = !InStroke || !movesExistingKnots;
        byte[] encoded;SurveyorSourcePacket20 prepared;
        try
        {
            edit(next,links,points);
            if (!reserveNow && (links.Count != 0 || points.Count != 0 ||
                !old.Links.Keys.SequenceEqual(next.Links.Keys) || !old.Knots.Keys.SequenceEqual(next.Knots.Keys)))
                throw new InvalidDataException("Moving existing spline knots changed the track ID membership.");
            Validate(next);
            bool sameLinks=SameRows98(old.Links,next.Links);
            // The preceding guard proves that a held coordinate move retains
            // the knot IDs. Equal link bytes also retain the entire composite
            // structure and every link layer, independent of knot heights.
            next.ParentIndex98=!reserveNow && sameLinks && old.ParentIndex98 is { } parents ? parents : Parents20(next);
            if (!reserveNow && sameLinks) next.BridgeKnots98=old.BridgeKnots98;
            encoded=sameLinks&&SameRows98(old.Knots,next.Knots)?before:Encode(next);
            var source = _source20??throw new InvalidOperationException("Bind the actual source geometry owner before editing.");
            prepared = appendDetachedKnot && points.Count == 1 && CurrentSource20 is { Projection: not null } previous
                ? source.AppendDetachedKnot97f11(encoded, previous, points[0])
                : !reserveNow && CurrentSource20 is { } held
                    ? source.BuildHeldSpline98(encoded, held)
                    : source.Build(encoded);
            if (!reserveNow && sameLinks && !ReferenceEquals(encoded,before))
                prepared.SameLinkRowsBeforeMove98=beforeSha;
        }
        catch{foreach(uint id in links)_linkIds.Remove(id);foreach(uint id in points)_pointIds.Remove(id);throw;}
        if(encoded.AsSpan().SequenceEqual(before))return new(beforeSha,beforeSha,Array.Empty<uint>());
        if(InStroke && reserveNow){_strokeLinks.UnionWith(old.Links.Keys.Concat(next.Links.Keys));_strokePoints.UnionWith(old.Knots.Keys.Concat(next.Knots.Keys));}
        if(!InStroke){if(_cursor<_history.Count)_history.RemoveRange(_cursor,_history.Count-_cursor);_history.Add(new(before,encoded));_cursor++;if(_history.Count>64){_history.RemoveAt(0);_cursor--;}}
        _bytes=encoded;_readModel98=next;_trkSha98=null;CurrentSource20=prepared;
        if (next.AdjoiningStyleWrites98 is { } inherited)
        {
            foreach (var (id, resource) in inherited)
            {
                if (!_adjoiningStyles98.TryGetValue(id, out var styles))
                    _adjoiningStyles98.Add(id, styles = new());
                styles.Add(resource);
            }
        }
        if (reserveNow)
        {
            Reservations();
            foreach (uint id in old.Links.Keys.Except(next.Links.Keys)) _linkIds.Remove(id);
            foreach (uint id in old.Knots.Keys.Except(next.Knots.Keys)) _pointIds.Remove(id);
        }
        // Coordinate-only stroke samples leave every ID occupied. A later
        // membership edit reserves both graphs before releasing IDs, and
        // EndStroke/CancelStroke retain their exact reservation rebuild.
        Revision++;
        // Rebuild the complete native current graph: neighbour selection can
        // change controls beyond the directly changed stretch, not only a chord.
        return new(beforeSha,Sha256,next.Links.Keys.ToArray());
    }
    internal uint WriteBridge97f11(uint start, uint? end, SurveyorNativeCoordinate? destination,
        SurveyorNativeKuid resource, SurveyorBridgePlan97f11 plan, byte layer, bool straight,
        byte startSide, byte endSide,
        Action<NativePortCurveCatalog,byte[]>? captureRebuild = null)
    {
        Layer(layer);
        MembershipTail();
        if (end == start || end.HasValue == destination.HasValue)
            throw new ArgumentException("A bridge requires a distinct endpoint or a new knot coordinate.");
        if (destination is { } position) Position(position);

        uint parent = uint.MaxValue, next = uint.MaxValue;
        uint[] newLinks = [], newPoints = [];
        Change((model, links, points) =>
        {
            (parent, next) = WriteBridgeRows98(model, links, points, _linkIds, _pointIds,
                start, end, destination, resource, plan, layer, straight, startSide, endSide,captureRebuild);
            newLinks = links.ToArray();
            newPoints = points.ToArray();
        });
        _createdLinks.UnionWith(newLinks);
        _createdPoints.UnionWith(newPoints);
        _createdBridges97f11[parent] = new(resource, plan.Carried, plan.Offsets.Length, plan.Flags);
        return end.HasValue ? parent : next;
    }

    private (uint Parent, uint End) WriteBridgeRows98(Model model, List<uint> links, List<uint> points,
        SurveyorS1Ids linkIds, SurveyorS1Ids pointIds, uint start, uint? end,
        SurveyorNativeCoordinate? destination, SurveyorNativeKuid resource, SurveyorBridgePlan97f11 plan,
        byte layer, bool straight, byte startSide, byte endSide,
        Action<NativePortCurveCatalog,byte[]>? captureRebuild = null)
    {
        uint next = end ?? AddPointRow97f11(model, points, destination!.Value, layer, pointIds);
        MutablePoint(model, start);
        MutablePoint(model, next);
        var a = SurveyorNativeCoordinate.Read(Point(model, start), 24);
        var b = SurveyorNativeCoordinate.Read(Point(model, next), 24);
        var normal = BridgeGuideGeometry97f11.ChildNormal(a, b);
        uint parent = linkIds.Allocate(layer);
        links.Add(parent);

        // rBkt v3 embeds TrackStretch v6, then the ordered (A,B,link)
        // table. See the untouched 100292 and 100412 rows in Outback TRK.
        var row = new byte[54];
        NativeBytes.U32(row, 0, parent);
        NativeBytes.U32(row, 4, 0x746b4272);
        NativeBytes.U32(row, 8, resource.Content);
        NativeBytes.U32(row, 12, resource.PackedUser);
        NativeBytes.U32(row, 16, 34);
        NativeBytes.U32(row, 20, 3);
        NativeBytes.U32(row, 24, 6);
        NativeBytes.U32(row, 28, start);
        NativeBytes.U32(row, 32, next);
        NativeBytes.U32(row, 36, resource.Content);
        NativeBytes.U32(row, 40, resource.PackedUser);
        NativeBytes.U32(row, 44, plan.Flags | (straight ? 0x20u : 0u));
        row[48] = layer;
        Attach(Point(model, start), parent, startSide);
        Attach(Point(model, next), parent, endSide);
        model.Links.Add(parent, row);
        RepairDegenerateBridgePair98(start);
        RepairDegenerateBridgePair98(next);
        OrientBridgeChain98(model,parent,captureRebuild);

        var children = new List<(uint Start, uint End, uint Link)>(plan.Offsets.Length);
        for (int lane = 0; lane < plan.Offsets.Length; lane++)
        {
            var shift = normal * plan.Offsets[lane];
            var near = BridgeGuideGeometry97f11.OffsetKnot(a, shift);
            var far = BridgeGuideGeometry97f11.OffsetKnot(b, shift);
            uint childA = SharedBridgeKnot98(model,start,parent,plan.Offsets.Length,lane) ??
                AddPointRow97f11(model, points, near, layer, pointIds);
            uint childB = SharedBridgeKnot98(model,next,parent,plan.Offsets.Length,lane) ??
                AddPointRow97f11(model, points, far, layer, pointIds);
            byte Side(uint point, byte fallback)
            {
                var present = Ports(Point(model, point)).Where(p => p.Handle != uint.MaxValue).ToArray();
                return present.Length == 1 ? (byte)(present[0].Group == 0 ? 1 : 0) : fallback;
            }
            // 0x60d6c8 keeps near/far socket words independently of the
            // physical span. Its unset direction byte attaches far first.
            bool forward = lane < plan.LaneDirections98.Count && plan.LaneDirections98[lane];
            byte nearSide = Side(childA,startSide), farSide = Side(childB,endSide);
            uint member = AddStretchRow97f11(model,links,forward ? childA : childB,forward ? childB : childA,
                plan.Carried,layer,straight,forward ? nearSide : farSide,forward ? farSide : nearSide,linkIds);
            var laneRow = Link(model,member);
            NativeBytes.U32(laneRow,40,NativeBytes.U32(laneRow,40) | (plan.Flags & 0x18u));
            children.Add((childA, childB, member));
        }
        SetChildren20(model,parent,children);
        if (children.Count != 0) RefitCreatedBridge98(model,parent,captureRebuild);
        return (parent,next);

        void RepairDegenerateBridgePair98(uint knot)
        {
            var occupied = Ports(Point(model,knot)).Where(port => port.Handle != uint.MaxValue).ToArray();
            if (occupied.Length == 2 && occupied[0].Group == occupied[1].Group)
                GroupOriginalSplinePorts98(model,knot);
        }
    }

    private uint? SharedBridgeKnot98(Model model,uint point,uint owner,int expectedLanes,int lane)
    {
        if (SelectedBridgePeer98(model,point,owner) is not uint peer) return null;
        var neighbour = Link(model,peer);
        var lanes = Children20(neighbour);
        if (lanes.Count != expectedLanes) return null;
        var child = lanes[lane];
        uint socket = NativeBytes.U32(neighbour,28) == point ? child.Start : child.End;
        return Ports(Point(model,socket)).Any(port => port.Handle == uint.MaxValue) ? socket : null;
    }

    public uint CreatePoint(SurveyorNativeCoordinate position,byte layer)
    {
        Position(position);Layer(layer);MembershipTail();uint created=uint.MaxValue;
        Change((model,links,points)=>
        {
            created = AddPointRow97f11(model, points, position, layer);
        }, appendDetachedKnot: true);_createdPoints.Add(created);return created;
    }
    internal (uint Start,uint End) CreateFirstSpline98(SurveyorNativeCoordinate first,
        SurveyorNativeCoordinate next, uint? existing, SurveyorNativeKuid resource,byte layer,byte startSide,byte endSide,bool originalGroups=false)
    {
        Position(first);
        if (!existing.HasValue) Position(next);
        Layer(layer);
        MembershipTail();
        uint start=uint.MaxValue, end=uint.MaxValue, link=uint.MaxValue;
        Change((model,links,points)=>
        {
            start=AddPointRow97f11(model,points,first,layer);
            end=existing??AddPointRow97f11(model,points,next,layer);
            link=AddStretchRow97f11(model,links,start,end,resource,layer,false,startSide,endSide, inheritsAdjoining98: true);
            if(originalGroups){GroupOriginalSplinePorts98(model,start);GroupOriginalSplinePorts98(model,end);}
        });
        _createdPoints.Add(start);
        if (!existing.HasValue) _createdPoints.Add(end);
        _createdLinks.Add(link);
        return (start,end);
    }

    public uint CreateStretch(uint start,uint end,SurveyorNativeKuid actualResource,byte layer,bool straight,byte startSide,byte endSide,bool originalGroups=false)
    {
        Layer(layer);MembershipTail();if(start==end)throw new ArgumentException("A native stretch requires distinct knots.");uint created=uint.MaxValue;
        Change((model,links,points)=>
        {
            created = AddStretchRow97f11(model, links, start, end, actualResource, layer, straight, startSide, endSide, inheritsAdjoining98: true);
            if(originalGroups){GroupOriginalSplinePorts98(model,start);GroupOriginalSplinePorts98(model,end);}
        });_createdLinks.Add(created);return created;
    }
    private uint AddPointRow97f11(Model model, List<uint> points, SurveyorNativeCoordinate position,
        byte layer, SurveyorS1Ids? pointIds = null)
    {
        uint id = (pointIds ?? _pointIds).Allocate(layer);
        points.Add(id);
        var row = new byte[61];
        NativeBytes.U32(row,0,id);
        NativeBytes.U32(row,4,0x746b5678);
        NativeBytes.U32(row,8,0xfffffffe);
        NativeBytes.U32(row,12,uint.MaxValue);
        NativeBytes.U32(row,16,41);
        NativeBytes.U32(row,20,3);
        position.Bytes().CopyTo(row,24);
        for (int port = 0; port < 4; port++) NativeBytes.U32(row,40+port*5,uint.MaxValue);
        model.Knots.Add(id,row);
        return id;
    }

    private uint AddStretchRow97f11(Model model, List<uint> links, uint start, uint end, SurveyorNativeKuid resource,
        byte layer, bool straight, byte startSide, byte endSide, SurveyorS1Ids? linkIds = null,
        bool inheritsAdjoining98 = false)
    {
        MutablePoint(model,start);
        MutablePoint(model,end);
        uint id = (linkIds ?? _linkIds).Allocate(layer);
        links.Add(id);
        var row = new byte[49];
        NativeBytes.U32(row,0,id);
        NativeBytes.U32(row,4,0x746b5374);
        NativeBytes.U32(row,8,resource.Content);
        NativeBytes.U32(row,12,resource.PackedUser);
        NativeBytes.U32(row,16,29);
        NativeBytes.U32(row,20,6);
        NativeBytes.U32(row,24,start);
        NativeBytes.U32(row,28,end);
        NativeBytes.U32(row,32,resource.Content);
        NativeBytes.U32(row,36,resource.PackedUser);
        NativeBytes.U32(row,40,straight?0x20u:0);
        row[44]=layer;
        if (inheritsAdjoining98)
        {
            PropagateNewOrdinarySplineStyle98(model, start, resource);
            PropagateNewOrdinarySplineStyle98(model, end, resource);
        }
        Attach(Point(model,start),id,startSide);
        Attach(Point(model,end),id,endSide);
        model.Links.Add(id,row);
        return id;
    }

    // ANG1 0x5f6054 traverses fixed and adjoining stretches when an ordinary
    // span attaches. An existing ordinary span ends this style transfer.
    private void PropagateNewOrdinarySplineStyle98(Model model, uint start, SurveyorNativeKuid resource)
    {
        var pending = new Queue<uint>();
        var visited = new HashSet<uint> { start };
        var adjoining = new Dictionary<uint, byte[]>();
        pending.Enqueue(start);
        while (pending.TryDequeue(out uint knot))
        {
            foreach (var port in Ports(Point(model, knot)))
            {
                if (port.Handle == uint.MaxValue) continue;
                var row = Link(model, port.Handle);
                if (Tag(row) != 0x746b5374) return;
                uint ownership = NativeBytes.U32(row, 40) & 0xc0;
                if (ownership == 0) return;
                if (ownership == 0x40 && _createdCompositeSpans98.TryGetValue(port.Handle, out var created) &&
                    created.Flags == NativeBytes.U32(row, 40))
                    adjoining.TryAdd(port.Handle, row);
                uint first = NativeBytes.U32(row, 24), last = NativeBytes.U32(row, 28);
                uint opposite = first == knot ? last : first;
                if (visited.Add(opposite)) pending.Enqueue(opposite);
            }
        }
        foreach (var (id, row) in adjoining)
        {
            if (NativeBytes.U32(row, 8) == resource.Content && NativeBytes.U32(row, 12) == resource.PackedUser &&
                NativeBytes.U32(row, 32) == resource.Content && NativeBytes.U32(row, 36) == resource.PackedUser) continue;
            NativeBytes.U32(row, 8, resource.Content);
            NativeBytes.U32(row, 12, resource.PackedUser);
            NativeBytes.U32(row, 32, resource.Content);
            NativeBytes.U32(row, 36, resource.PackedUser);
            (model.AdjoiningStyleWrites98 ??= new())[id] = resource;
        }
    }

    internal uint ExtendSpline97f11(uint start, SurveyorNativeCoordinate position, SurveyorNativeKuid resource,
        byte layer, byte startSide, byte endSide,bool originalGroups=false)
    {
        Position(position);
        Layer(layer);
        MembershipTail();
        uint point = uint.MaxValue, link = uint.MaxValue;
        Change((model, links, points) =>
        {
            point = AddPointRow97f11(model,points,position,layer);
            link = AddStretchRow97f11(model,links,start,point,resource,layer,false,startSide,endSide, inheritsAdjoining98: true);
            if(originalGroups){GroupOriginalSplinePorts98(model,start);GroupOriginalSplinePorts98(model,point);}
        });
        _createdPoints.Add(point);
        _createdLinks.Add(link);
        return point;
    }

    internal bool CanSplicePlainSpline12(uint first, uint second)
    {
        Owner();
        if (IsHighlandSource98) return false;
        var model = ReadCurrentModel98();
        var parents = Parents20(model);
        return !parents.ContainsKey(first) && !parents.ContainsKey(second) &&
            SurveyorTrackWire98.PlainWithEmptyLabel(Link(model, first)) &&
            SurveyorTrackWire98.PlainWithEmptyLabel(Link(model, second));
    }

    internal static Func<uint, bool> PlainSpliceRetirementProof98(byte[] original, byte[] current)
    {
        if (VerifyUnchangedHighlandHistory98(original, current)) return _ => false;
        var before = new Lazy<Model>(() => Read(original));
        var after = new Lazy<Model>(() => Read(current));
        var parents = new Lazy<Dictionary<uint, uint>>(() => Parents20(before.Value));
        return handle =>
        {
            if (after.Value.Links.ContainsKey(handle) ||
                !before.Value.Links.TryGetValue(handle, out var span) || !PlainOwner(handle, span))
                return false;
            return RemovedKnot(NativeBytes.U32(span, 24)) || RemovedKnot(NativeBytes.U32(span, 28));

            bool RemovedKnot(uint knot)
            {
                if (after.Value.Knots.ContainsKey(knot)) return false;
                var adjacent = Ports(Point(before.Value, knot)).Where(port => port.Handle != uint.MaxValue).ToArray();
                if (adjacent.Length != 2 || !adjacent.Any(port => port.Handle == handle)) return false;
                uint remaining = adjacent.Single(port => port.Handle != handle).Handle;
                return !after.Value.Links.ContainsKey(remaining) && PlainOwner(remaining, Link(before.Value, remaining));
            }
        };

        bool PlainOwner(uint handle, byte[] row) => !parents.Value.ContainsKey(handle) &&
            SurveyorTrackWire98.PlainWithEmptyLabel(row) && (NativeBytes.U32(row, 40) & 4u) == 0;
    }

    internal uint SplicePlainSpline12(uint point, uint first, uint second, byte layer)
    {
        Layer(layer);
        MembershipTail();
        uint replacement = uint.MaxValue;
        Change((model, links, _) =>
        {
            var firstSpan = Link(model, first);
            var secondSpan = Link(model, second);
            uint start = OppositeKnot(secondSpan, point);
            uint end = OppositeKnot(firstSpan, point);
            var startRow = Point(model, start);
            var endRow = Point(model, end);
            var startPort = Ports(startRow).Single(port => port.Handle == second);
            var endPort = Ports(endRow).Single(port => port.Handle == first);
            // ANG1 0x460f28 takes the second native port's resource and orders its
            // exterior knot first. The replacement inherits only fixed height.
            var resource = new SurveyorNativeKuid(NativeBytes.U32(secondSpan, 32), NativeBytes.U32(secondSpan, 36));
            uint fixedHeight = (NativeBytes.U32(firstSpan, 40) | NativeBytes.U32(secondSpan, 40)) & 0x10u;
            Detach(startRow, second);
            Detach(endRow, first);
            model.Links.Remove(first);
            model.Links.Remove(second);
            model.Knots.Remove(point);
            replacement = AddStretchRow97f11(model, links, start, end, resource, layer, false,
                startPort.Group, endPort.Group);
            NativeBytes.U32(Link(model, replacement), 40, fixedHeight);
            // The live factory reads the dirty ordering and the record writer
            // regroups the refitted owner using its resulting first port.
            RegroupSplicedEndpoint(start, startRow);
            RegroupSplicedEndpoint(end, endRow);

            void RegroupSplicedEndpoint(uint knot, byte[] row)
            {
                if (Ports(row).Count(port => port.Handle != uint.MaxValue) < 3) return;
                GroupOriginalSplinePorts98(model, knot);
                GroupOriginalSplinePorts98(model, knot);
            }
        });
        _createdLinks.Add(replacement);
        return replacement;

        static uint OppositeKnot(byte[] span, uint knot)
        {
            uint start = NativeBytes.U32(span, 24), end = NativeBytes.U32(span, 28);
            return start == knot ? end : start;
        }
    }

    internal (uint Knot,uint Second) SplitPlainStretch98(uint handle, SurveyorNativeCoordinate position)
    {
        Position(position);
        MembershipTail();
        uint inserted=uint.MaxValue, second=uint.MaxValue;
        Change((model,links,points)=>
        {
            var retained=Link(model,handle);
            if (!SurveyorTrackWire98.PlainWithEmptyLabel(retained) ||
                NativeBytes.U32(retained,40) is not (0u or 0x10u or 0x20u or 0x30u or 0x94u or 0xb4u) ||
                Parents20(model).ContainsKey(handle))
                throw new InvalidOperationException("This spline has an owning assembly or extra authored data.");
            byte layer=retained[44];
            uint first=NativeBytes.U32(retained,24), last=NativeBytes.U32(retained,28);
            MutablePoint(model,first);
            MutablePoint(model,last);
            var end=Point(model,last);
            int lastPort=Ports(end).Single(port=>port.Handle==handle).Slot;
            inserted=AddPointRow97f11(model,points,position,layer);
            second=_linkIds.Allocate(layer);
            links.Add(second);
            var newLink=retained.AsSpan(0,49).ToArray();
            NativeBytes.U32(newLink,0,second);
            // Original 0x605f98 preserves the retained span's flags. The new
            // span inherits fixed height but takes its own geometry flags.
            NativeBytes.U32(newLink,40,NativeBytes.U32(retained,40)&0x10u);
            NativeBytes.U32(newLink,16,29);
            NativeBytes.U32(newLink,45,0);
            NativeBytes.U32(newLink,24,inserted);
            model.Links.Add(second,newLink);
            NativeBytes.U32(retained,28,inserted);
            NativeBytes.U32(end,40+lastPort*5,second);
            var knot=Point(model,inserted);
            Attach(knot,handle,0);
            Attach(knot,second,1);
        });
        _createdPoints.Add(inserted);
        _createdLinks.Add(second);
        return (inserted,second);
    }

    public SurveyorTrackChange20 DeleteStretch(uint handle,bool removeOrphanEndpoints)
    {
        MembershipTail();var closure=AssemblyHandles20(handle).ToHashSet();
        return Change((model,links,points)=>
        {
            var candidates=new HashSet<uint>();
            foreach(uint id in closure){var row=Link(model,id);if(DetachedLink98(row))continue;int at=BaseOffset20(row);uint a=NativeBytes.U32(row,at),b=NativeBytes.U32(row,at+4);candidates.Add(a);candidates.Add(b);Detach(Point(model,a),id);Detach(Point(model,b),id);}
            foreach(uint id in closure)model.Links.Remove(id);
            if(removeOrphanEndpoints)foreach(uint id in candidates)if(Ports(Point(model,id)).All(p=>p.Handle==uint.MaxValue))model.Knots.Remove(id);
        });
    }
    public SurveyorTrackChange20 MovePoint(uint id,SurveyorNativeCoordinate position)
        =>MovePointCore98(id,position,null);

    private SurveyorTrackChange20 MovePointCore98(uint id,SurveyorNativeCoordinate position,
        Dictionary<uint,List<NativePortCurveState>>? rebuilds)
    {
        Position(position);
        Owner();
        if (InStroke && CurrentSource20 is { } previous)
        {
            var current = ReadCurrentModel98();
            if (!BridgeMoveOwners98(current,id).Any() &&
                TryMovePlainKnotFrame98(current,previous,id,position) is { } moved)
                return moved;
        }
        return Change((model,_,_)=>
        {
            MutablePoint(model,id);
            var row=Point(model,id);
            var bytes=position.Bytes();
            if(row.AsSpan(24,bytes.Length).SequenceEqual(bytes))return;
            bytes.CopyTo(row,24);
            RefitMovedBridgeOwners98(model,id,rebuilds);
        }, movesExistingKnots: true);
    }
    private SurveyorTrackChange20? TryMovePlainKnotFrame98(Model current, SurveyorSourcePacket20 previous,
        uint id, SurveyorNativeCoordinate position)
    {
        MutablePoint(current,id);
        var row=Point(current,id);
        var moved=position.Bytes();
        string beforeSha=Sha256;
        if (row.AsSpan(24,moved.Length).SequenceEqual(moved))
            return new(beforeSha,beforeSha,Array.Empty<uint>());

        var before=_bytes;
        if (current.KnotWireOffsets98 is null)
        {
            var links=new SurveyorNativeRecords(before,0,2);
            var knots=new SurveyorNativeRecords(before,links.EndOffset);
            var linkRows=links.Records;
            var knotRows=knots.Records;
            int linkEnd=linkRows.Count==0 ? _linkHeader.Length : linkRows[^1].PayloadOffset+linkRows[^1].PayloadLength;
            int knotEnd=knotRows.Count==0 ? links.EndOffset+_pointHeader.Length : knotRows[^1].PayloadOffset+knotRows[^1].PayloadLength;
            // Encode(Model) writes its fixed envelopes and sorted original
            // IDs. A restored or imported frame can need that complete path.
            if (!linkRows.Select(link=>link.Id).SequenceEqual(current.Links.Keys) ||
                !knotRows.Select(knot=>knot.Id).SequenceEqual(current.Knots.Keys) ||
                links.EndOffset-linkEnd!=_linkTail.Length || knots.EndOffset-knotEnd!=_pointTail.Length ||
                !before.AsSpan(0,_linkHeader.Length).SequenceEqual(_linkHeader) ||
                !before.AsSpan(linkEnd,_linkTail.Length).SequenceEqual(_linkTail) ||
                !before.AsSpan(links.EndOffset,_pointHeader.Length).SequenceEqual(_pointHeader) ||
                !before.AsSpan(knotEnd,_pointTail.Length).SequenceEqual(_pointTail) ||
                knots.EndOffset != before.Length)
                return null;
            current.KnotWireOffsets98=knotRows.ToDictionary(knot=>knot.Id,knot=>knot.Offset);
        }
        int at=current.KnotWireOffsets98[id];
        if (!before.AsSpan(at,row.Length).SequenceEqual(row))
            throw new InvalidOperationException("Current knot wire frame differs from its admitted record.");

        // The typed point frame above and empty bridge notification walk
        // constrain this edit to the 16 coordinate bytes. IDs, ports, groups,
        // layers, composite children and record order retain their exact bytes.
        var encoded=(byte[])before.Clone();
        moved.CopyTo(encoded,at+24);
        var nextRow=(byte[])row.Clone();
        moved.CopyTo(nextRow,24);
        var source=_source20??throw new InvalidOperationException("Bind the actual source geometry owner before editing.");
        var prepared=source.BuildHeldKnotCoordinate98(before,encoded,previous,id,at+24);
        prepared.SameLinkRowsBeforeMove98=beforeSha;
        var affected=current.Links.Keys.ToArray();

        // Commit only after the same complete native source build succeeds.
        current.Knots[id]=nextRow;
        _bytes=encoded;
        _trkSha98=new(encoded,prepared.TrkSha256);
        CurrentSource20=prepared;
        Revision++;
        return new(beforeSha,prepared.TrkSha256,affected);
    }

    public SurveyorTrackChange20 Straighten(uint handle,bool straight)
    {return Change((model,links,points)=>{var row=Link(model,handle);int at=BaseOffset20(row)+16;uint flags=NativeBytes.U32(row,at);NativeBytes.U32(row,at,straight?flags|0x20u:flags&~0x20u);});}
    public SurveyorTrackChange20 MoveStretchToLayer(uint handle,byte layer)
    {Layer(layer);var closure=AssemblyHandles20(handle);return Change((model,links,points)=>{foreach(uint id in closure){var row=Link(model,id);row[BaseOffset20(row)+20]=layer;}});}
    public SurveyorTrackChange20 ConnectPoints(uint survivor,uint removed,IReadOnlyDictionary<uint,byte> explicitSides,bool preserveSlots=false)
        => ConnectPointsCore98(survivor, removed, explicitSides, preserveSlots, null);

    internal uint ConnectMovePoints98(uint survivor, uint removed, IReadOnlyDictionary<uint, byte> explicitSides)
        => ConnectMovePointsWithLaneValidation98(survivor, removed, explicitSides, null);

    internal uint ConnectMovePointsWithLaneValidation98(uint survivor, uint removed,
        IReadOnlyDictionary<uint, byte> explicitSides, Action<uint, uint, uint?>? validateLane,
        Dictionary<uint, List<NativePortCurveState>>? rebuilds = null)
    {
        uint first = uint.MaxValue;
        ConnectPointsCore98(survivor, removed, explicitSides, preserveSlots: true,
            handle => first = handle, validateLane, rebuilds);
        return first;
    }

    private SurveyorTrackChange20 ConnectPointsCore98(uint survivor, uint removed,
        IReadOnlyDictionary<uint, byte> explicitSides, bool preserveSlots, Action<uint>? capturePhysicalPort,
        Action<uint, uint, uint?>? validateLane = null,
        Dictionary<uint, List<NativePortCurveState>>? rebuilds = null)
    {
        MembershipTail();if(survivor==removed)throw new ArgumentException("Choose two distinct original knots.");
        return Change((model,links,points)=>
        {
            MutablePoint(model,survivor);MutablePoint(model,removed);var a=Point(model,survivor);var b=Point(model,removed);
            var handles=Ports(a).Concat(Ports(b)).Where(p=>p.Handle!=uint.MaxValue).Select(p=>p.Handle).ToArray();
            if(handles.Length>4||handles.Distinct().Count()!=handles.Length||explicitSides.Count!=handles.Length||handles.Any(h=>!explicitSides.ContainsKey(h)))throw new InvalidOperationException("Connection needs at most four distinct ports and exactly their explicit actual side assignments.");
            foreach (var port in Ports(b))
            {
                if (port.Handle == uint.MaxValue) continue;
                var incoming = Link(model, port.Handle);
                if (Tag(incoming) == 0x746b5374 && (NativeBytes.U32(incoming, 40) & 0xc0) == 0)
                {
                    PropagateNewOrdinarySplineStyle98(model, survivor,
                        new SurveyorNativeKuid(NativeBytes.U32(incoming, 32), NativeBytes.U32(incoming, 36)));
                    break;
                }
            }
            foreach(uint handle in handles)
            {
                var row=Link(model,handle);int at=BaseOffset20(row);uint start=NativeBytes.U32(row,at),end=NativeBytes.U32(row,at+4);
                if((start==survivor&&end==removed)||(end==survivor&&start==removed))throw new InvalidOperationException("Connection would collapse an existing stretch.");
                if(start==removed)NativeBytes.U32(row,at,survivor);if(end==removed)NativeBytes.U32(row,at+4,survivor);
            }
            RebindTables20(model,removed,survivor);
            model.Knots.Remove(removed);
            if(preserveSlots)
            {
                foreach(var port in Ports(a).Where(port=>port.Handle!=uint.MaxValue))
                    a[44+port.Slot*5]=explicitSides[port.Handle];
                foreach(var port in Ports(b).Where(port=>port.Handle!=uint.MaxValue))
                    Attach(a,port.Handle,explicitSides[port.Handle]);
                if (capturePhysicalPort is null)
                    GroupOriginalSplinePorts98(model, survivor);
                else
                {
                    uint[] physicalPorts = Ports(a).Where(port => port.Handle != uint.MaxValue)
                        .Select(port => port.Handle).ToArray();
                    // ANG1 reads dirty slots for ordinary spans. A direct rBkt's
                    // pre-factory endpoint query regroups the dirty survivor.
                    // A carried tSkt still uses the ordinary native vtable.
                    bool bridgeQueriesSurvivor = physicalPorts.Any(handle => Tag(Link(model, handle)) == 0x746b4272);
                    if (bridgeQueriesSurvivor)
                        MergeMoveBridgeLanes98(model, survivor, validateLane, rebuilds);
                    else
                        GroupOriginalSplinePorts98(model, survivor);
                    capturePhysicalPort(bridgeQueriesSurvivor
                        ? Ports(a).First(port => port.Handle != uint.MaxValue).Handle
                        : physicalPorts[0]);
                }
            }
            else
            {
                for(int i=0;i<4;i++){NativeBytes.U32(a,40+i*5,uint.MaxValue);a[44+i*5]=0;}
                foreach(uint handle in handles)Attach(a,handle,explicitSides[handle]);
            }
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
            int endpoint=BaseOffset20(row);if(NativeBytes.U32(row,endpoint)==point)NativeBytes.U32(row,endpoint,created);else if(NativeBytes.U32(row,endpoint+4)==point)NativeBytes.U32(row,endpoint+4,created);else throw new InvalidDataException("Unrelated selected endpoint.");model.Knots.Add(created,added);RebindTables20(model,point,created,handle);
        });_createdPoints.Add(created);return created;
    }
    internal void RemapLayers98(IReadOnlyDictionary<uint, byte> layers)
    {
        var affected = LayerReferences("combined").Where(row => layers[row.Id] != row.Layer).ToArray();
        bool changesBank = affected.Any(row => (row.Layer >= 128) != (layers[row.Id] >= 128));
        var remapped = new Dictionary<uint, uint>();
        Change((model, _, points) =>
        {
            foreach (var item in affected)
            {
                var row = Link(model, item.Id);
                byte layer = layers[item.Id];
                Layer(layer);
                row[BaseOffset20(row) + 20] = layer;
            }
            if (!changesBank) return;

            // Native writer 0x617c74 scans the live vertices in ID order and
            // requests an odd lane if any incident stretch has session membership.
            foreach (var (id, row) in model.Knots)
            {
                var ports = Ports(row).Where(port => port.Handle != uint.MaxValue).ToArray();
                if (ports.Length == 0) continue; // editor-owned detached draft
                bool session = ports.Any(port => layers[port.Handle] >= 128);
                if (((id & 1) != 0) == session) continue;
                uint replacement = _pointIds.Allocate(session ? (byte)128 : (byte)0);
                points.Add(replacement);
                remapped.Add(id, replacement);
            }
            if (remapped.Count == 0) return;
            foreach (var (before, after) in remapped)
            {
                byte[] knot = Point(model, before);
                model.Knots.Remove(before);
                NativeBytes.U32(knot, 0, after);
                model.Knots.Add(after, knot);
            }
            uint Map(uint point) => remapped.GetValueOrDefault(point, point);
            foreach (uint handle in model.Links.Keys.ToArray())
            {
                byte[] row = Link(model, handle);
                int start = BaseOffset20(row);
                NativeBytes.U32(row, start, Map(NativeBytes.U32(row, start)));
                NativeBytes.U32(row, start + 4, Map(NativeBytes.U32(row, start + 4)));
                var children = Children20(row);
                if (children.Count != 0 && children.Any(child => remapped.ContainsKey(child.Start) || remapped.ContainsKey(child.End)))
                    SetChildren20(model, handle, children.Select(child => (Map(child.Start), Map(child.End), child.Link)).ToArray());
            }
        });
        foreach (uint id in remapped.Values) _createdPoints.Add(id);
    }

    internal static byte ReadLayer98(byte[] row)
    {
        if (Tag(row) == 0x746b5374 && NativeBytes.U32(row,20) == 6) return row[44];
        if (Tag(row) == 0x746b4272 && NativeBytes.U32(row,20) == 3 && NativeBytes.U32(row,24) == 6)
            return row[48];
        throw new NotSupportedException("Unknown track layer owner class.");
    }

    public IReadOnlyList<SurveyorLayerReference20> LayerReferences(string relativeFile)
    {
        if (_highlandSource98 is { } highland)
            return highland.SerializedLinks98.Keys.OrderBy(id => id).Select(id => new SurveyorLayerReference20(relativeFile, id, HighlandRouteLayer98)).ToArray();
        var model = ReadCurrentModel98();
        var result = new List<SurveyorLayerReference20>(model.Links.Count);
        foreach(var item in model.Links)
        {
            result.Add(new(relativeFile,item.Key,ReadLayer98(item.Value)));
        }
        return result;
    }
    public byte[] Encode(){Owner();if(InStroke)throw new InvalidOperationException("Finish/cancel original track stroke before save.");return (byte[])_bytes.Clone();}
    public byte[] Snapshot(){Owner();return (byte[])_bytes.Clone();}
    public void ValidateSave(byte[] actualOriginal,byte[] edited)
    {
        Owner();if(!actualOriginal.AsSpan().SequenceEqual(_original)||!edited.AsSpan().SequenceEqual(Encode()))throw new InvalidOperationException("TRK contribution is not this exact canonical source/generation.");
        if (IsHighlandSource98) return;
        var before=Read(actualOriginal);var after=Read(edited);Validate(after);var parents=Parents20(after);
        foreach(var row in before.Links)
        {

            _=Link(before,row.Key);
            if(!after.Links.TryGetValue(row.Key,out var current))continue;
            _=Link(after,row.Key);
            if(_createdLinks.Contains(row.Key))continue;
            int baseOffset=BaseOffset20(row.Value),limit=Tag(row.Value)==0x746b4272?CountOffset20(row.Value):row.Value.Length;
            if(Tag(current)!=Tag(row.Value)||(Tag(current)==0x746b4272?CountOffset20(current):current.Length)!=limit)throw new InvalidDataException("Original link class/resource label extent changed.");
            byte[] restored=(byte[])row.Value.Clone();current.AsSpan(0,limit).CopyTo(restored);
            NativeBytes.U32(restored,16,NativeBytes.U32(row.Value,16));row.Value.AsSpan(baseOffset,8).CopyTo(restored.AsSpan(baseOffset,8));
            uint flags=NativeBytes.U32(restored,baseOffset+16),old=NativeBytes.U32(row.Value,baseOffset+16);
            NativeBytes.U32(restored,baseOffset+16,(flags&~0x20u)|(old&0x20u));restored[baseOffset+20]=row.Value[baseOffset+20];
            if(!restored.AsSpan().SequenceEqual(row.Value))throw new InvalidDataException("Original stretch changed unowned resource/label/opaque fields.");
        }
        foreach(var row in after.Links.Where(r=>!before.Links.ContainsKey(r.Key)||_createdLinks.Contains(r.Key)))
        {
            if(!_createdLinks.Contains(row.Key))throw new InvalidDataException("Added original stretch has no actual creation record.");var link=Link(after,row.Key);
            if (Tag(link) == 0x746b4272) ValidateCreatedBridge97f11(after, row.Key, link);
            else
            {
                uint bridgeFlags = parents.TryGetValue(row.Key,out uint owner) ? NativeBytes.U32(Link(after,owner),44) : 0;
                if (!SurveyorTrackWire98.NewPlainStretch(link,bridgeFlags) && !IsCreatedCompositeSpan98(row.Key, link))
                    throw new InvalidDataException("New stretch changed unsupported constructor fields.");
                Layer(link[44]);
            }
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
    private void ValidateCreatedBridge97f11(Model model, uint handle, byte[] link)
    {
        static bool HasKuid(byte[] bytes, int offset, SurveyorNativeKuid expected)
            => NativeBytes.U32(bytes, offset) == expected.Content &&
                NativeBytes.U32(bytes, offset + 4) == expected.PackedUser;

        var children = Children20(link);
        if (!_createdBridges97f11.TryGetValue(handle, out var constructor) ||
            !HasKuid(link, 8, constructor.Parent) || !HasKuid(link, 36, constructor.Parent) ||
            (NativeBytes.U32(link, 44) & ~0x20u) != constructor.Flags ||
            SurveyorTrackWire98.EmptyLabelEnd(link,49)<0 || children.Count != constructor.LaneCount)
            throw new InvalidDataException("New bridge differs from its authored constructor.");
        Layer(link[48]);
        foreach (var row in children)
        {
            var child = Link(model, row.Link);
            if (!_createdLinks.Contains(row.Link) || Tag(child) != 0x746b5374 ||
                !HasKuid(child, 8, constructor.Carried) || !HasKuid(child, 32, constructor.Carried))
                throw new InvalidDataException("New bridge lane differs from its authored carried track.");
        }
    }
    public void BeginStroke(){Owner();RequireLegacyTrackWriter98();if(InStroke)throw new InvalidOperationException("Track stroke already open.");_stroke=(byte[])_bytes.Clone();_strokeLinks.Clear();_strokePoints.Clear();}
    public void EndStroke(){Owner();var before=_stroke??throw new InvalidOperationException("No track stroke.");_stroke=null;if(!before.AsSpan().SequenceEqual(_bytes)){if(_cursor<_history.Count)_history.RemoveRange(_cursor,_history.Count-_cursor);_history.Add(new(before,_bytes));_cursor++;if(_history.Count>64){_history.RemoveAt(0);_cursor--;}}_strokeLinks.Clear();_strokePoints.Clear();Reservations();}
    private void Restore(byte[] bytes)
    {
        if (IsHighlandSource98)
        {
            if (!bytes.AsSpan().SequenceEqual(_bytes))
                throw new InvalidDataException("Highland track restore differs from its authenticated original bank.");
            return;
        }
        var old=ReadCurrentModel98();var next=Read(bytes);Validate(next);_=Parents20(next);var prepared=(_source20??throw new InvalidOperationException("Source geometry owner is missing.")).Build(bytes);
        foreach(uint id in old.Links.Keys.Except(next.Links.Keys))_linkIds.Remove(id);foreach(uint id in next.Links.Keys.Except(old.Links.Keys))_linkIds.Restore(id);
        foreach(uint id in old.Knots.Keys.Except(next.Knots.Keys))_pointIds.Remove(id);foreach(uint id in next.Knots.Keys.Except(old.Knots.Keys))_pointIds.Restore(id);
        _bytes=(byte[])bytes.Clone();_readModel98=next;_trkSha98=null;CurrentSource20=prepared;Revision++;
    }
    public void CancelStroke(){Owner();var bytes=_stroke??throw new InvalidOperationException("No track stroke.");Restore(bytes);_stroke=null;_strokeLinks.Clear();_strokePoints.Clear();Reservations();}
    public void Undo(){Owner();if(!CanUndo)throw new InvalidOperationException("No original track undo entry.");Restore(_history[_cursor-1].Before);_cursor--;}
    public void Redo(){Owner();if(!CanRedo)throw new InvalidOperationException("No original track redo entry.");Restore(_history[_cursor].After);_cursor++;}
}
#endif
