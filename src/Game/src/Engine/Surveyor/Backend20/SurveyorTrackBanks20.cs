#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend20;

public sealed record SurveyorLayerReference20(string RelativeFile,uint Id,byte Layer);

/// <summary>One source graph and one journal across the two real TRK files.
/// IDs are global native handles, NOT bank-prefixed render IDs. Every original
/// record retains its file owner; new records follow the existing native
/// even-route/odd-session allocator. Headers/tails retain each bank's bytes.</summary>
public sealed class SurveyorTrackBanks20
{
    private sealed record Bank(byte[] LinkHeader,byte[] LinkTail,byte[] KnotHeader,byte[] KnotTail,uint[] LinkOrder,uint[] KnotOrder);
    private readonly Bank? _route,_session;
    private readonly byte[] _originalRoute,_originalSession,_originalCombined;
    private readonly Dictionary<uint,bool> _linkOwners=new(),_knotOwners=new();
    private readonly HashSet<uint> _sharedKnots = new();
    private readonly Dictionary<uint, bool> _originalLayerBanks;
    public SurveyorTrackGraph20 Graph{get;}
    public SurveyorTrackBanks20(byte[] route,byte[] session)
    {
        _originalRoute=(byte[])route.Clone();_originalSession=(byte[])session.Clone();
        if (SurveyorTrackGraph20.HasHighlandTrackMarker98(_originalRoute))
        {
            if (!AuthoredRouteData.IsCanonicalEmptyTrack98(_originalSession))
                throw new InvalidDataException("Highland requires the exact empty session geometry bank.");
            _originalCombined = _originalRoute;
            _originalLayerBanks = new();
            Graph = new(_originalCombined, false);
            return;
        }
        var a=Read(route);var b=Read(session);_route=a.Bank;_session=b.Bank;
        // Both streams' reservation tails must be understood before their
        // allocation domains can share one allocator. Never ignore session-only
        // retained-history IDs when constructing a combined graph.
        CheckTail(_route.LinkTail,_route.LinkHeader,8);CheckTail(_route.KnotTail,_route.KnotHeader,4);
        CheckTail(_session.LinkTail,_session.LinkHeader,8);CheckTail(_session.KnotTail,_session.KnotHeader,4);
        foreach(uint id in a.Links.Keys)_linkOwners.Add(id,false);
        foreach(uint id in b.Links.Keys)if(!_linkOwners.TryAdd(id,true))throw new InvalidDataException("Route/session stretch IDs collide in the original global graph.");
        var knots = new Dictionary<uint, byte[]>(a.Knots);
        foreach (uint id in a.Knots.Keys) _knotOwners.Add(id, false);
        foreach (var (id, sessionRecord) in b.Knots)
        {
            if (knots.TryAdd(id, sessionRecord))
            {
                _knotOwners.Add(id, true);
                continue;
            }
            // TrackVertex selection ORs the flags of its incident links. A shared
            // vertex is one global identity, written by both archive modes.
            byte[] routeRecord = knots[id];
            if (NativeBytes.U32(routeRecord, 4) != 0x746b5678 ||
                !routeRecord.AsSpan().SequenceEqual(sessionRecord))
                throw new InvalidDataException("Conflicting original route/session track vertex " + id);
            _sharedKnots.Add(id);
        }
        _originalCombined=Write(_route,a.Links.Concat(b.Links).ToDictionary(p=>p.Key,p=>p.Value),knots);
        Graph=new(_originalCombined,false);
        _originalLayerBanks = Graph.LayerReferences("combined").ToDictionary(row => row.Id, row => row.Layer >= 128);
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
    private bool Owner(uint id,IReadOnlyDictionary<uint,bool> original,bool point=false)
        =>(point?Graph.IsCreatedPoint20(id):Graph.IsCreatedLink20(id))?(id&1)!=0:original.TryGetValue(id,out bool owner)?owner:(id&1)!=0;
    public byte[] SnapshotCombined()=>Graph.Snapshot();
    private bool LinkSession98(uint id, byte layer)
    {
        bool session = layer >= 128;
        if (!Graph.IsCreatedLink20(id) && _originalLayerBanks.TryGetValue(id, out bool originalLayer) && originalLayer == session)
            return _linkOwners[id];
        return session;
    }

    private int KnotBanks98(uint id, byte[] knot, IReadOnlyDictionary<uint, bool> liveLinks,
        IReadOnlySet<uint> transferred)
    {
        if (NativeBytes.U32(knot, 4) == 0x746b5678 && knot.Length == 61 && NativeBytes.U32(knot, 20) == 3)
        {
            int membership = 0;
            bool changed = false;
            for (int port = 0; port < 4; port++)
            {
                uint handle = NativeBytes.U32(knot, 40 + port * 5);
                if (liveLinks.TryGetValue(handle, out bool session))
                {
                    membership |= session ? 2 : 1;
                    changed |= transferred.Contains(handle);
                }
            }
            // ANG1 TRK mode 8 and 16 both emit a socket with live spans
            // in both banks, including a new session owner joined to route rail.
            if (changed || membership == 3) return membership;
        }
        if (_sharedKnots.Contains(id) && !Graph.IsCreatedPoint20(id)) return 3;
        return Owner(id, _knotOwners, true) ? 2 : 1;
    }

    public bool PointSession20(uint id)
    {
        if (Graph.IsHighlandSource98)
        {
            _ = Graph.PointPosition20(id);
            return false;
        }
        var graph = Read(Graph.Snapshot());
        if (!graph.Knots.TryGetValue(id, out var knot)) throw new KeyNotFoundException("Missing actual native point.");
        var owners = graph.Links.ToDictionary(row => row.Key,
            row => LinkSession98(row.Key, SurveyorTrackGraph20.ReadLayer98(row.Value)));
        return KnotBanks98(id, knot, owners, TransferredLinks98(owners)) == 2;
    }

    private HashSet<uint> TransferredLinks98(IReadOnlyDictionary<uint, bool> live)
        => live.Where(row => row.Value != Owner(row.Key, _linkOwners)).Select(row => row.Key).ToHashSet();
    public (byte[] Route,byte[] Session) Encode()
    {
        return Split(Graph.Encode());
    }
    public (byte[] Route,byte[] Session) Snapshot()=>Split(Graph.Snapshot());
    private (byte[] Route,byte[] Session) Split(byte[] bytes)
    {
        if (Graph.IsHighlandSource98)
        {
            if (!bytes.AsSpan().SequenceEqual(_originalRoute))
                throw new InvalidDataException("Highland track capture differs from its original partitioned route bank.");
            return (bytes, (byte[])_originalSession.Clone());
        }
        var union=Read(bytes);
        var linkOwners = union.Links.ToDictionary(row => row.Key,
            row => LinkSession98(row.Key, SurveyorTrackGraph20.ReadLayer98(row.Value)));
        var transferred = TransferredLinks98(linkOwners);
        var knotMembership = union.Knots.ToDictionary(row => row.Key,
            row => KnotBanks98(row.Key, row.Value, linkOwners, transferred));
        byte[] Export(bool session, Bank bank)
        {
            var links = union.Links.Where(row => linkOwners[row.Key] == session)
                .ToDictionary(row => row.Key, row => row.Value);
            int mask = session ? 2 : 1;
            var knots = union.Knots.Where(row => (knotMembership[row.Key] & mask) != 0)
                .ToDictionary(row => row.Key, row => row.Value);
            if (transferred.Count != 0)
                bank = bank with { LinkOrder = links.Keys.OrderBy(id => id).ToArray(),
                    KnotOrder = knots.Keys.OrderBy(id => id).ToArray() };
            return Write(bank, links, knots);
        }
        return (Export(false,_route!),Export(true,_session!));
    }
    public void ValidateSave(byte[] originalRoute,byte[] originalSession,byte[] currentRoute,byte[] currentSession)
    {
        if(!originalRoute.AsSpan().SequenceEqual(_originalRoute)||!originalSession.AsSpan().SequenceEqual(_originalSession))throw new InvalidOperationException("Two-bank save belongs to another original source.");
        Graph.ValidateSave(_originalCombined,Graph.Encode());var current=Encode();
        if(!currentRoute.AsSpan().SequenceEqual(current.Route)||!currentSession.AsSpan().SequenceEqual(current.Session))throw new InvalidDataException("Two-bank save is not the current canonical split generation.");
    }
    public IReadOnlyList<SurveyorLayerReference20> LayerReferences()
        => Graph.IsHighlandSource98 ? Graph.LayerReferences("route/mapfile.trk") :
            Graph.LayerReferences("combined").Select(r=>r with{RelativeFile=LinkSession98(r.Id,r.Layer)?"session/profile.trk":"route/mapfile.trk"}).ToArray();
}
#endif
