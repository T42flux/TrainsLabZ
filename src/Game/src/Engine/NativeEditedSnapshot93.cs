using System.Collections.ObjectModel;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.Backend20;

namespace TrainzLab.Engine;

/// <summary>Successor to the frozen nineteen-source snapshot. Complete mixed
/// source ownership is explicit; narrow metadata-only replay remains available
/// but is no longer used to discard full native layer/vehicle/actor operations.</summary>
public sealed class NativeEditedSnapshot93
{
    private readonly Dictionary<string,byte[]> current;
    public IReadOnlyDictionary<string,string> CurrentHashes {get;}
    public IReadOnlyList<string> ChangedMembers {get;}
    public UserLayerMetadata93? LayerMetadata {get;}
    public NativeDomainBundle93 RemainingDomains93 {get;}
    public NativeTrackBank93 RouteTrack {get;}
    public NativeTrackBank93 SessionTrack {get;}
    public NativeJunctionBank93 RouteJunctions {get;}
    public NativeJunctionBank93 SessionJunctions {get;}
    public NativeEditedSnapshot93(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> edited,bool allowNewBookmark98=false)
        : this(original,edited,allowNewBookmark98,false) { }

    internal NativeEditedSnapshot93(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> edited,
        bool allowNewBookmark98,bool routeOnly98,bool admitInstalledBridges98=false)
    {
        const string companion="port/surveyor-board-construction-v1.bin";
        RemainingDomains93=new(original,edited,allowNewBookmark98,routeOnly98);current=edited.Where(p=>p.Key!=companion).ToDictionary(p=>p.Key,p=>(byte[])p.Value.Clone(),StringComparer.Ordinal);
        const string bookmark=SurveyorNativeBookmarks98.File;
        bool created=SurveyorNativeBookmarks98.AdmitNew(original,current,allowNewBookmark98);
        if(original.Count+(created?1:0)!=current.Count||original.Keys.Any(k=>!current.ContainsKey(k)))throw new InvalidDataException("Mixed native source must retain the complete original member set.");
        // Full layer semantics have their own real consumer. The earlier exact
        // metadata-only proof is retained unchanged when it genuinely applies.
        var physicalBase=created?new Dictionary<string,byte[]>(original,StringComparer.Ordinal) { [bookmark]=current[bookmark] }:original;
        try{LayerMetadata=UserLayerMetadata93.Prepare(physicalBase,current);}catch(NotSupportedException){LayerMetadata=null;}
        RouteTrack=new(original["route/mapfile.trk"],current["route/mapfile.trk"],false,RemainingDomains93,admitInstalledBridges98);
        SessionTrack=new(original["session/profile.trk"],current["session/profile.trk"],true,RemainingDomains93,admitInstalledBridges98);
        RouteJunctions=new(original["route/mapfile.obs"],current["route/mapfile.obs"],false);SessionJunctions=new(original["session/profile.obs"],current["session/profile.obs"],true);
        CurrentHashes=new ReadOnlyDictionary<string,string>(current.ToDictionary(p=>p.Key,p=>Hash(p.Value),StringComparer.Ordinal));ChangedMembers=original.Where(p=>!p.Value.AsSpan().SequenceEqual(current[p.Key])).Select(p=>p.Key).Concat(created ? new[]{bookmark} : Array.Empty<string>()).ToArray();
    }
    public byte[] Member(string key)=>(byte[])current[key].Clone();
    public IReadOnlyDictionary<string,byte[]> Capture()=>current.ToDictionary(p=>p.Key,p=>(byte[])p.Value.Clone(),StringComparer.Ordinal);
    internal static string Hash(byte[] bytes)=>NativeDomainBytes93.Hash(bytes);
}

public sealed class NativeTrackBank93
{
    private readonly byte[] bytes;
    public bool Session {get;}
    public IReadOnlyList<uint> AddedLinks {get;}
    public IReadOnlyList<uint> RetiredLinks {get;}
    public IReadOnlyList<uint> AddedKnots {get;}
    public IReadOnlyList<uint> RetiredKnots {get;}
    public SurveyorNativeTrack Current=>new(bytes);
    public byte[] Bytes()=>(byte[])bytes.Clone();
    public NativeTrackBank93(byte[] original,byte[] current,bool session,NativeDomainBundle93? combinedAuthority=null)
        : this(original,current,session,combinedAuthority,false) { }

    internal NativeTrackBank93(byte[] original,byte[] current,bool session,NativeDomainBundle93? combinedAuthority,
        bool admitInstalledBridges98)
    {
        Session=session;bytes=(byte[])current.Clone();
        if(combinedAuthority is not null)
        {
            string member=session?"session/profile.trk":"route/mapfile.trk";
            if(!combinedAuthority.Member(member).AsSpan().SequenceEqual(current)||combinedAuthority.OriginalHashes[member]!=NativeDomainBytes93.Hash(original))throw new InvalidDataException("Track bank does not belong to the actual combined native authority.");
        }
        if (original.AsSpan().StartsWith("HPT1"u8) || current.AsSpan().StartsWith("HPT1"u8))
        {
            if (session || !original.AsSpan().SequenceEqual(current))
                throw new InvalidDataException("Highland track ownership requires the retained route bank; junction selectors are saved separately.");
            _ = new SurveyorNativeTrack(bytes);
            AddedLinks = RetiredLinks = AddedKnots = RetiredKnots = Array.Empty<uint>();
            return;
        }
        if(combinedAuthority is null)_=new SurveyorTrackGraph20(current,session);
        var before=new SurveyorNativeTrack(original);var after=new SurveyorNativeTrack(current);
        AddedLinks=after.RawLinks.Select(r=>r.Id).Except(before.RawLinks.Select(r=>r.Id)).ToArray();RetiredLinks=before.RawLinks.Select(r=>r.Id).Except(after.RawLinks.Select(r=>r.Id)).ToArray();AddedKnots=after.RawKnots.Select(r=>r.Id).Except(before.RawKnots.Select(r=>r.Id)).ToArray();RetiredKnots=before.RawKnots.Select(r=>r.Id).Except(after.RawKnots.Select(r=>r.Id)).ToArray();
        foreach(var old in before.RawLinks)
        {
            var next=after.RawLinks.SingleOrDefault(r=>r.Id==old.Id);if(next is null)continue;
            if(old.Tag!=next.Tag||old.Asset!=next.Asset)throw new InvalidDataException("Surviving native link changed its resource/class identity.");
            byte[] a=Record(original,old),b=Record(current,next);bool composite=old.Tag==0x746b4272;int baseOffset=composite?28:24;
            int limit=composite?checked(53+NativeDomainBytes93.Extent(a,49,65535)):a.Length;
            int nextLimit=composite?checked(53+NativeDomainBytes93.Extent(b,49,65535)):b.Length;if(limit!=nextLimit)throw new InvalidDataException("Original native link label/opaque extent changed.");
            var restored=(byte[])a.Clone();b.AsSpan(0,limit).CopyTo(restored);a.AsSpan(16,4).CopyTo(restored.AsSpan(16,4));a.AsSpan(baseOffset,8).CopyTo(restored.AsSpan(baseOffset,8));
            uint flags=NativeDomainBytes93.U(restored,baseOffset+16),prior=NativeDomainBytes93.U(a,baseOffset+16);System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(restored.AsSpan(baseOffset+16,4),(flags&~0x20u)|(prior&0x20u));restored[baseOffset+20]=a[baseOffset+20];
            if(!restored.AsSpan().SequenceEqual(a))throw new InvalidDataException("Original native link changed fields not owned by actual Graph20 operations.");
        }
        var added = AddedLinks.ToHashSet();
        var links = after.RawLinks.ToDictionary(row => row.Id);
#if TRAINZLAB_SURVEYOR_90S1
        var owned = new Dictionary<uint, (byte Layer, uint Tag)>();
        if (combinedAuthority is not null && added.Count > 0)
        {
            string obsMember = session ? "session/profile.obs" : "route/mapfile.obs";
            var points = after.RawKnots.Select(row => row.Id).ToHashSet();
            foreach (var key in combinedAuthority.Obs.Added.Where(key => key.Member == obsMember))
            {
                var actor = combinedAuthority.Obs.Actors[key];
                if (!Surveyor.ManagedS1.SurveyorCompositeObs98.IsSupportedTag(actor.Tag)) continue;
                var (spans, vertices) = Surveyor.ManagedS1.SurveyorCompositeObs98.ReadOwners(actor.Record.Capture(), actor.Resource);
                var serializedPoints = new HashSet<uint>();
                foreach (uint id in spans)
                {
                    if (!added.Contains(id) || !links.TryGetValue(id, out var link) || !owned.TryAdd(id, (actor.Layer, actor.Tag)))
                        throw new InvalidDataException("Added compound OBS has a missing or multiply owned TRK row.");
                    byte[] wire = Record(current, link);
                    serializedPoints.Add(NativeDomainBytes93.U(wire, 24));
                    serializedPoints.Add(NativeDomainBytes93.U(wire, 28));
                }
                // The original stream can remap knot IDs from the live ring.
                if (serializedPoints.Count != vertices.Count || !serializedPoints.IsSubsetOf(points))
                    throw new InvalidDataException("Added compound spans do not have the original vertex ownership extent.");
            }
        }
#endif
#if TRAINZLAB_SURVEYOR_90S1
        var carried = new HashSet<uint>();
        foreach (var parent in after.RawLinks.Where(row => row.Tag == 0x746b4272 && added.Contains(row.Id)))
            ValidateAddedBridge97f11(parent,Record(current,parent),current,links,added,carried,admitInstalledBridges98);
#endif
        foreach (var row in after.RawLinks.Where(r => added.Contains(r.Id)))
        {
            byte[] b = Record(current, row);
#if TRAINZLAB_SURVEYOR_90S1
            if (row.Tag == 0x746b4272) continue;
            if (carried.Contains(row.Id) && !owned.ContainsKey(row.Id)) continue;
            if (owned.TryGetValue(row.Id, out var owner))
            {
                uint flags = NativeDomainBytes93.U(b, 40);
                bool fixedTrack = owner.Tag == TrainzLab.Assets.ClassicSourceGroundTextures98.RawFixedTrack98.ActorTag;
                if (!SurveyorTrackWire98.PlainWithEmptyLabel(b) || b[44] != owner.Layer ||
                    (fixedTrack ? flags != 0x84u : flags is not (0x54u or 0x94u)) ||
                    NativeDomainBytes93.U(b, 8) != NativeDomainBytes93.U(b, 32) ||
                    NativeDomainBytes93.U(b, 12) != NativeDomainBytes93.U(b, 36))
                    throw new InvalidDataException("Added native compound stretch differs from its OBS-owned topology.");
                continue;
            }
#endif
            if (!SurveyorTrackWire98.NewPlainStretch(b))
                throw new InvalidDataException("Added native link differs from actual plain constructor fields.");
        }
        foreach(var old in before.RawKnots)
        {
            var next=after.RawKnots.SingleOrDefault(r=>r.Id==old.Id);if(next is null)continue;byte[] a=Record(original,old),b=Record(current,next);if(a.Length!=b.Length)throw new InvalidDataException("Native point extent changed.");a.AsSpan(24,37).CopyTo(b.AsSpan(24,37));if(!a.AsSpan().SequenceEqual(b))throw new InvalidDataException("Original point changed class/resource/version fields.");
        }
        foreach(var row in after.RawKnots.Where(r=>AddedKnots.Contains(r.Id)))
        {byte[] b=Record(current,row);if(b.Length!=61||NativeDomainBytes93.U(b,8)!=0xfffffffe||NativeDomainBytes93.U(b,12)!=uint.MaxValue)throw new InvalidDataException("Added point differs from actual native constructor identity.");}
    }
#if TRAINZLAB_SURVEYOR_90S1
    private sealed record InstalledBridge98(SurveyorNativeKuid Asset, uint Flags, SurveyorNativeKuid[] Children);
    private readonly List<InstalledBridge98> installedBridges98 = [];

    internal void RequireInstalledBridges98(TrainzLab.Assets.SceneAssets assets)
    {
        foreach (var row in installedBridges98)
        {
            string key = TrainzLab.Assets.LocalBridgeDefinition98.Wire(row.Asset);
            if (!assets.SplineAssets.TryGetValue(key, out var asset) ||
                (asset.LocalBridge98 is null && assets.RouteBridgeConstruction98(key) is null) ||
                BridgeGuideGeometry97f11.AuthoringPlan(assets, asset) is not { } plan ||
                plan.Flags != row.Flags || plan.Offsets.Length != row.Children.Length ||
                row.Children.Any(child => child != plan.Carried))
                throw new InvalidDataException("Added native bridge differs from its installed construction source: " + row.Asset);
        }
    }

    private void ValidateAddedBridge97f11(SurveyorNativeRecord row, byte[] parent, byte[] current,
        IReadOnlyDictionary<uint, SurveyorNativeRecord> links, IReadOnlySet<uint> added, HashSet<uint> children,
        bool admitInstalledBridges98)
    {
        static string Wire(SurveyorNativeKuid kuid) => $"{kuid.User}:{kuid.Content}";
        static uint Word(byte[] bytes, int offset) => NativeDomainBytes93.U(bytes, offset);
        static bool EmbeddedKuid(byte[] bytes, int offset, SurveyorNativeKuid kuid)
            => Word(bytes, offset) == kuid.Content && Word(bytes, offset + 4) == kuid.PackedUser;

        int countOffset=SurveyorTrackWire98.EmptyLabelEnd(parent,49);
        if (countOffset < 0 || countOffset >= parent.Length)
            throw new InvalidDataException("Added native bridge has an invalid lane table extent.");
        // Preserve the established built-in identity rule. Exact local revisions are checked against their installed source.
        bool stock = BridgeGuideGeometry97f11.TryNativeConstructor97f11(Wire(row.Asset), out var carried,
            out int laneCount, out uint flags);
        uint parentFlags = Word(parent,44);
        if (!stock && admitInstalledBridges98)
        {
            laneCount = parent[countOffset];
            flags = parentFlags & ~0x30u;
        }
        if ((!stock && !admitInstalledBridges98) || (!stock && flags is not (0u or 8u)) ||
            parent.Length != countOffset + 1 + 12 * laneCount || Word(parent, 20) != 3 || Word(parent, 24) != 6 ||
            !EmbeddedKuid(parent, 36, row.Asset) || (parentFlags & ~0x30u) != flags || parent[countOffset] != laneCount)
            throw new InvalidDataException("Added native bridge differs from its original constructor fields.");

        var installed = stock ? null : new SurveyorNativeKuid[laneCount];
        for (int lane = 0; lane < laneCount; lane++)
        {
            int offset = countOffset + 1 + lane * 12;
            uint start = Word(parent, offset), end = Word(parent, offset + 4), handle = Word(parent, offset + 8);
            if (!added.Contains(handle) || !children.Add(handle) || !links.TryGetValue(handle, out var carriedRow) ||
                carriedRow.Tag != 0x746b5374 || stock && Wire(carriedRow.Asset) != carried)
                throw new InvalidDataException("Added native bridge has a foreign or missing carried track.");
            if (installed is not null) installed[lane] = carriedRow.Asset;
            byte[] child = Record(current, carriedRow);
            uint physicalStart = Word(child,24), physicalEnd = Word(child,28);
            if (!SurveyorTrackWire98.NewPlainStretch(child,parentFlags) || !EmbeddedKuid(child,32,carriedRow.Asset) ||
                !((physicalStart == start && physicalEnd == end) || (physicalStart == end && physicalEnd == start) ||
                  (physicalStart == uint.MaxValue && physicalEnd == uint.MaxValue)) ||
                child[44] != parent[48])
                throw new InvalidDataException("Added native bridge has inconsistent carried track endpoints or layer.");
        }
        if (installed is not null) installedBridges98.Add(new(row.Asset, flags, installed));
    }
#endif
    private static byte[] Record(byte[] bytes,SurveyorNativeRecord row)=>bytes.AsSpan(row.Offset,20+row.PayloadLength).ToArray();
}
