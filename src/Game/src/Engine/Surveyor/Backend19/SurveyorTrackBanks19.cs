#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend19;

public sealed record SurveyorLayerReference19(string RelativeFile,uint Id,byte Layer);

/// <summary>One source graph and one journal across the two real TRK files.
/// IDs are global native handles, NOT bank-prefixed render IDs. Every original
/// record retains its file owner; new records follow the existing native
/// even-route/odd-session allocator. Headers/tails retain each bank's bytes.</summary>
public sealed class SurveyorTrackBanks19
{
    private sealed record Bank(byte[] LinkHeader,byte[] LinkTail,byte[] KnotHeader,byte[] KnotTail,uint[] LinkOrder,uint[] KnotOrder);
    private readonly Bank _route,_session;
    private readonly byte[] _originalRoute,_originalSession,_originalCombined;
    private readonly Dictionary<uint,bool> _linkOwners=new(),_knotOwners=new();
    public SurveyorTrackGraph19 Graph{get;}
    public SurveyorTrackBanks19(byte[] route,byte[] session)
    {
        _originalRoute=(byte[])route.Clone();_originalSession=(byte[])session.Clone();
        var a=Read(route);var b=Read(session);_route=a.Bank;_session=b.Bank;
        // Both streams' reservation tails must be understood before their
        // allocation domains can share one allocator. Never ignore session-only
        // retained-history IDs when constructing a combined graph.
        CheckTail(_route.LinkTail,_route.LinkHeader,8);CheckTail(_route.KnotTail,_route.KnotHeader,4);
        CheckTail(_session.LinkTail,_session.LinkHeader,8);CheckTail(_session.KnotTail,_session.KnotHeader,4);
        foreach(uint id in a.Links.Keys)_linkOwners.Add(id,false);
        foreach(uint id in b.Links.Keys)if(!_linkOwners.TryAdd(id,true))throw new InvalidDataException("Route/session stretch IDs collide in the original global graph.");
        foreach(uint id in a.Knots.Keys)_knotOwners.Add(id,false);
        foreach(uint id in b.Knots.Keys)if(!_knotOwners.TryAdd(id,true))throw new InvalidDataException("Route/session point IDs collide in the original global graph.");
        _originalCombined=Write(_route,a.Links.Concat(b.Links).ToDictionary(p=>p.Key,p=>p.Value),a.Knots.Concat(b.Knots).ToDictionary(p=>p.Key,p=>p.Value));
        Graph=new(_originalCombined,false);
    }
    private static void CheckTail(byte[] tail,byte[] header,int member)
    {if(tail.Length!=24||NativeBytes.U32(tail,0)!=uint.MaxValue||NativeBytes.U32(tail,4)!=16||NativeBytes.U32(tail,8)!=0xfeedceeb||NativeBytes.U32(tail,12)!=5||NativeBytes.U32(tail,16)!=NativeBytes.U32(header,member)||NativeBytes.U32(tail,20)!=uint.MaxValue)throw new NotSupportedException("Two-bank allocation requires decoded original reservation tails.");}
    private static (Bank Bank,Dictionary<uint,byte[]> Links,Dictionary<uint,byte[]> Knots) Read(byte[] bytes)
    {
        var links=new SurveyorNativeRecords(bytes,0,2);var knots=new SurveyorNativeRecords(bytes,links.EndOffset);
        if(knots.EndOffset!=bytes.Length)throw new InvalidDataException("Unowned trailing two-bank TRK bytes.");
        int le=links.Records.Count==0?12:links.Records.Max(r=>r.PayloadOffset+r.PayloadLength);
        int ke=knots.Records.Count==0?links.EndOffset+8:knots.Records.Max(r=>r.PayloadOffset+r.PayloadLength);
        return(new(bytes.AsSpan(0,12).ToArray(),bytes.AsSpan(le,links.EndOffset-le).ToArray(),bytes.AsSpan(links.EndOffset,8).ToArray(),bytes.AsSpan(ke).ToArray(),links.Records.Select(r=>r.Id).ToArray(),knots.Records.Select(r=>r.Id).ToArray()),
            links.Records.ToDictionary(r=>r.Id,r=>bytes.AsSpan(r.Offset,20+r.PayloadLength).ToArray()),
            knots.Records.ToDictionary(r=>r.Id,r=>bytes.AsSpan(r.Offset,20+r.PayloadLength).ToArray()));
    }
    private static byte[] Write(Bank bank,IReadOnlyDictionary<uint,byte[]> links,IReadOnlyDictionary<uint,byte[]> knots)
    {
        using var stream=new MemoryStream();stream.Write(bank.LinkHeader);
        static IEnumerable<uint> Order(uint[] original,IReadOnlyDictionary<uint,byte[]> current)
            =>original.Where(current.ContainsKey).Concat(current.Keys.Except(original).OrderBy(id=>id));
        foreach(uint id in Order(bank.LinkOrder,links))stream.Write(links[id]);stream.Write(bank.LinkTail);stream.Write(bank.KnotHeader);
        foreach(uint id in Order(bank.KnotOrder,knots))stream.Write(knots[id]);stream.Write(bank.KnotTail);return stream.ToArray();
    }
    private static bool Owner(uint id,IReadOnlyDictionary<uint,bool> original)=>original.TryGetValue(id,out bool owner)?owner:(id&1)!=0;
    public byte[] SnapshotCombined()=>Graph.Snapshot();
    public (byte[] Route,byte[] Session) Encode()
    {
        return Split(Graph.Encode());
    }
    public (byte[] Route,byte[] Session) Snapshot()=>Split(Graph.Snapshot());
    private (byte[] Route,byte[] Session) Split(byte[] bytes)
    {
        var union=Read(bytes);
        byte[] Export(bool session,Bank bank)=>Write(bank,union.Links.Where(p=>Owner(p.Key,_linkOwners)==session).ToDictionary(p=>p.Key,p=>p.Value),union.Knots.Where(p=>Owner(p.Key,_knotOwners)==session).ToDictionary(p=>p.Key,p=>p.Value));
        return(Export(false,_route),Export(true,_session));
    }
    public void ValidateSave(byte[] originalRoute,byte[] originalSession,byte[] currentRoute,byte[] currentSession)
    {
        if(!originalRoute.AsSpan().SequenceEqual(_originalRoute)||!originalSession.AsSpan().SequenceEqual(_originalSession))throw new InvalidOperationException("Two-bank save belongs to another original source.");
        Graph.ValidateSave(_originalCombined,Graph.Encode());var current=Encode();
        if(!currentRoute.AsSpan().SequenceEqual(current.Route)||!currentSession.AsSpan().SequenceEqual(current.Session))throw new InvalidDataException("Two-bank save is not the current canonical split generation.");
    }
    public IReadOnlyList<SurveyorLayerReference19> LayerReferences()
        =>Graph.LayerReferences("combined").Select(r=>r with{RelativeFile=Owner(r.Id,_linkOwners)?"session/profile.trk":"route/mapfile.trk"}).ToArray();
}
#endif
