using System;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.EditorIntegration;
#endif
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.ManagedS1;

/// <summary>Managed translation of original WorldList ID lanes. Constructor
/// 841948 seeds 0/1; 842598 scans occupied/reserved slots in steps of two;
/// 8423f0 restores explicit IDs; 8438dc/84340c release/lower free cursors.
/// The serialized container member is NOT an allocation cursor.</summary>
internal sealed class SurveyorS1Ids
{
    private readonly HashSet<uint> _occupied=new();private HashSet<uint> _reserved=new();
    private uint _even,_odd=1,_extent;
#if TRAINZLAB_SURVEYOR_90S1
    internal SurveyorS1Ids? Peer98 { private get; set; }
    private bool PeerOwns98(uint id) => Peer98 is { } peer &&
        (peer._occupied.Contains(id) || peer._reserved.Contains(id));
#endif
    internal void Restore(uint id)
    {
        if(id>=1000000||!_occupied.Add(id))throw new InvalidDataException("Invalid/colliding original ID.");
        if(id>=_extent)_extent=checked(id+1);
    }
    internal uint Allocate(byte layer)
    {
        // Original factory compares original byte c71b79 (63) against layer.
        bool odd=layer>63;uint id=odd?_odd:_even;
        while(_occupied.Contains(id)||_reserved.Contains(id)
#if TRAINZLAB_SURVEYOR_90S1
            || PeerOwns98(id)
#endif
            )id=checked(id+2);
        if(id>=1000000)throw new InvalidOperationException("S1 ID capacity exceeded.");
        if(id>=_extent)_extent=checked(_extent+2);
        if(odd)_odd=checked(id+2);else _even=checked(id+2);
        _occupied.Add(id);return id;
    }
    internal void Remove(uint id)
    {if(!_occupied.Remove(id))throw new InvalidOperationException("ID is not live.");if(!_reserved.Contains(id))Lower(id);}
    private void Lower(uint id){if((id&1)==0)_even=Math.Min(_even,id);else _odd=Math.Min(_odd,id);}
    internal void Reserve(IEnumerable<uint> ids)
    {var next=ids.ToHashSet();foreach(uint id in _reserved.Except(next))Lower(id);_reserved=next;}
}

/// <summary>One owning-thread canonical OBS source, actual creator/deleter,
/// byte-preserving wire writer and ordered S1 history. CPU scene publication is
/// prepared before commit. This does not impersonate a native VM/history owner.</summary>
public sealed partial class SurveyorS1Source : IDisposable
{
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly SurveyorS1Catalog _catalog;private readonly IDisposable _lease;
    private readonly SurveyorS1Ids _ids=new();
    private byte[] _bytes;private readonly byte[] _original;private bool _disposed;
    // Ordered records belong to the exact canonical bytes of this generation.
    // Only the OBS owner reads their offsets against its private backing bytes.
    private IReadOnlyList<SurveyorNativeRecord> _currentObsRows98;
    private IReadOnlyList<SurveyorNativeRecord>? _indexedObsRows98;
    private Dictionary<uint,SurveyorNativeRecord>? _obsRowIndex98;
    private readonly HashSet<uint> _createdIds=new();
    private readonly bool _routeBank97; // build97: this source is the route OBS the Scene draws
    private SurveyorS1ScenePublisher? _publisher;private bool _publicationRequired;private long _publishedGeneration=-1;
    private sealed record Edit(byte[] Before,byte[] After,uint[] Ids,string Label);
    private readonly List<Edit> _history=new();private int _cursor;
    private byte[]? _stroke;private readonly HashSet<uint> _strokeIds=new();
    public long Generation {get;private set;}
    public object HistoryIdentity {get;}=new object();
    public bool CanUndo=>_stroke is null&&_cursor>0;
    public bool CanRedo=>_stroke is null&&_cursor<_history.Count;
    public bool StrokeOpen=>_stroke is not null;
    public string OriginalSha256=>NativeBytes.Hash(_original);
    internal byte[] OriginalBytes()=>(byte[])_original.Clone();
    internal IEnumerable<int> AdmittedMeshIds=>_catalog.Palette.SelectMany(r=>r.Pieces.Select(p=>p.MeshId))
#if TRAINZLAB_SURVEYOR_90S1
        .Concat(_catalog.OriginalScenery98.Values.SelectMany(original => original.Parts.Select(part => part.MeshId)))
#endif
        ;
    internal SurveyorS1Catalog Catalog=>_catalog;
    public SurveyorS1SceneData SceneData {get;private set;}
    public SurveyorS1Source(byte[] originalObs,SurveyorS1Catalog catalog)
    {
        _catalog=catalog;_bytes=(byte[])originalObs.Clone();_original=(byte[])originalObs.Clone();var doc=Parse(_bytes);
        _routeBank97=catalog.RouteObsSha97 is{}routeSha97&&routeSha97==NativeBytes.Hash(originalObs);
        _currentObsRows98 = doc.Records;
        foreach(var record in _currentObsRows98)_ids.Restore(record.Id);
        SceneData=SurveyorS1SceneData.Build(doc,catalog,0,_routeBank97);
        _lease=catalog.Retain();
    }
    private void Ready(){if(_disposed)throw new ObjectDisposedException(nameof(SurveyorS1Source));if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("S1 edits require the owning Scene thread.");}
    private static SurveyorNativeRecords Parse(byte[] bytes)
    {var doc=new SurveyorNativeRecords(bytes,0,9);if(doc.EndOffset!=bytes.Length)throw new InvalidDataException("Trailing bytes outside original OBS container.");return doc;}
    public byte[] Encode(){Ready();if(StrokeOpen)throw new InvalidOperationException("Finish/cancel the edit before saving.");if(_publicationRequired&&(_publisher is null||_publishedGeneration!=Generation))throw new InvalidOperationException("Current S1 source has not completed actual Scene/GPU publication.");return (byte[])_bytes.Clone();}
    internal void AttachPublisher(SurveyorS1ScenePublisher publisher){Ready();if(_publisher is not null)throw new InvalidOperationException("S1 source already has a Scene publisher.");_publisher=publisher;_publicationRequired=true;_publishedGeneration=-1;}
    internal void ConfirmPublication(SurveyorS1ScenePublisher publisher,long generation){Ready();if(!ReferenceEquals(_publisher,publisher)||generation!=Generation)throw new InvalidOperationException("Foreign/stale Scene publication.");_publishedGeneration=generation;}
    internal void DetachPublisher(SurveyorS1ScenePublisher publisher){Ready();if(!ReferenceEquals(_publisher,publisher))throw new InvalidOperationException("Foreign Scene retirement.");_publisher=null;_publishedGeneration=-1;}
    public SurveyorNativeRecords Snapshot(){Ready();return Parse(_bytes);}
    internal byte[] CaptureBytes98()
    {
        Ready();
        return (byte[])_bytes.Clone();
    }
    public SurveyorNativeActor Actor(uint id)
    {
        Ready();
        return ActorFromSnapshot04(ObsRow98(id));
    }

    private SurveyorNativeRecord ObsRow98(uint id)
    {
        if (!ReferenceEquals(_indexedObsRows98,_currentObsRows98))
        {
            _obsRowIndex98=_currentObsRows98.ToDictionary(row=>row.Id);
            _indexedObsRows98=_currentObsRows98;
        }
        return _obsRowIndex98!.TryGetValue(id,out var row) ? row :
            throw new InvalidOperationException("No original record with stable ID " + id);
    }

#if TRAINZLAB_SURVEYOR_90S1
    internal IEnumerable<(uint Id, SurveyorNativeKuid Asset, string Name, SurveyorNativeCoordinate Position)> FindIndustryRows98()
    {
        Ready();
        foreach (var record in _currentObsRows98)
        {
            if (record.Tag != DriverIndustryRuntimeSource98.Tag ||
                !SurveyorNativeRecords.TryCommonPoseOffset97f11(record.Tag, _bytes, record.PayloadOffset,
                    record.PayloadLength, out int offset)) continue;
            int actor = record.PayloadOffset + offset;
            var position = SurveyorNativeCoordinate.Read(_bytes, actor + 1);
            if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z)) continue;
            int nameLength = (int)NativeBytes.U32(_bytes, actor + 30);
            string name = System.Text.Encoding.UTF8.GetString(_bytes, actor + 34, nameLength - 1);
            yield return (record.Id, record.Asset, name, position);
        }
    }
#endif

    internal IReadOnlyList<SurveyorNativeActor> ActorsForTools04()
    {
        Ready();
        var result=new List<SurveyorNativeActor>();
        foreach(var row in _currentObsRows98)
        {
            try { result.Add(ActorFromSnapshot04(row)); }
            catch(Exception error) when(error is InvalidDataException or NotSupportedException or
                KeyNotFoundException or ArgumentException or InvalidOperationException) { }
        }
        return result;
    }

    // ANG1 startup 0x181f58 binds this exact stock scenery asset.
    internal static readonly SurveyorNativeKuid WorldOriginResource98 = new(60014, 44179);

    internal IEnumerable<(uint Id, SurveyorNativeCoordinate? Position)> WorldOriginMarkers98()
    {
        Ready();
        foreach (var row in _currentObsRows98)
        {
            if (row.Asset != WorldOriginResource98) continue;
            SurveyorNativeCoordinate? position = null;
            if (row.Tag is 0x6d4f424a or 0x6d6f6273)
            {
                try { position = SurveyorNativeRecords.ReadActorFrame98(_bytes, row).Position; }
                catch (Exception error) when (error is InvalidDataException or NotSupportedException or ArgumentException) { }
            }
            yield return (row.Id, position);
        }
    }

    private SurveyorNativeActor ActorFromSnapshot04(SurveyorNativeRecord row)
    {
        uint id=row.Id;
#if TRAINZLAB_SURVEYOR_90S1
        if(_catalog.ClaimedRouteActors97 is not null&&SurveyorTrackside97.IsTrackside(_bytes,row))
        {
            if(!UserTrackside97(id))throw new NotSupportedException("Original trackside objects stay as the route has them (the trigger radius tools edit marks).");
            return TracksideActor97(row);
        }
#endif
        var actor = SurveyorNativeRecords.ReadActorFrame98(_bytes,row);
        bool admitted = actor.Tag == 0x6d4f424a || actor.Tag == 0x6d6f6273 && _catalog.ClaimedRouteActors97 is not null;
#if TRAINZLAB_SURVEYOR_90S1
        admitted |= SurveyorCompositeObs98.IsSupportedTag(actor.Tag);
#endif
        if (!admitted) throw new NotSupportedException("The actor does not have a supported Surveyor edit owner.");
        _ = _catalog.Resolve(actor.Asset);
        ReadOnly97(id);
        return actor;
    }
    // build97: route originals the Scene keeps drawing (tilted, night or animated parts) stay read-only.
    private void ReadOnly97(uint id){if(_routeBank97&&_catalog.SceneRouteIds97 is{}scene&&scene.Contains(id)&&_catalog.ClaimedRouteActors97?.Contains(id)!=true)throw new NotSupportedException("This original object stays read-only in the Surveyor (tilted, night or animated parts).");}
    private static void Layer(byte layer){if(layer is >=64 and <128 or >=192)throw new ArgumentException("Not an original route/session layer slot.");}
    private static void Position(SurveyorNativeCoordinate p)
    {
        NativeBytes.Finite(p.X);NativeBytes.Finite(p.Y);NativeBytes.Finite(p.Z);
        if(p.X<0||p.X>=720||p.Y<0||p.Y>=720)throw new ArgumentException("Coordinate must already be normalized into its original sector.");
    }
    private static int RequireMembershipEnvelope98(byte[] bytes, SurveyorNativeRecords doc)
    {
        int end=doc.Records.Count==0?12:doc.Records.Max(r=>r.PayloadOffset+r.PayloadLength);
        // An opaque reserved-ID tail needs its own admission law, never discard it.
        if(bytes.Length-end!=24||NativeBytes.U32(bytes,end)!=uint.MaxValue||NativeBytes.U32(bytes,end+4)!=16||NativeBytes.U32(bytes,end+8)!=0xfeedceeb||NativeBytes.U32(bytes,end+12)!=5||NativeBytes.U32(bytes,end+16)!=doc.ContainerMember||NativeBytes.U32(bytes,end+20)!=uint.MaxValue)throw new NotSupportedException("Membership requires the proved original empty mode0 tail.");
        var records=doc.Records;uint? prior=null;
        foreach(var r in records){if(prior is {} p&&r.Id<=p)throw new NotSupportedException("Unsorted original membership needs its source order contract.");prior=r.Id;}
        return end;
    }
    private static byte[] WithMembership(byte[] bytes,uint id,byte[]? inserted)
    {
        var doc=Parse(bytes);
        int end=RequireMembershipEnvelope98(bytes,doc);
        using var output=new MemoryStream();output.Write(bytes,0,12);bool added=false,removed=false;
        foreach(var r in doc.Records)
        {
            if(inserted is not null&&!added&&id<r.Id){output.Write(inserted);added=true;}
            if(r.Id==id){if(inserted is not null)throw new InvalidOperationException("ID collision.");removed=true;continue;}
            output.Write(bytes,r.Offset,20+r.PayloadLength);
        }
        if(inserted is not null&&!added)output.Write(inserted);
        if(inserted is null&&!removed)throw new KeyNotFoundException("Missing source ID.");
        output.Write(bytes,end,bytes.Length-end);return output.ToArray();
    }
    private static byte[] Construct(uint id,SurveyorS1Resource resource,SurveyorNativeCoordinate p,uint yaw,byte layer)
        => Construct(id,resource.Key,p,yaw,layer);
    private static byte[] Construct(uint id,SurveyorNativeKuid key,SurveyorNativeCoordinate p,uint yaw,byte layer)
    {
        // 4dc558/182548/8692fc and both actual R15 snapshots: v4,
        // opaque black, empty script, common v1, zero pitch/roll, nonnull empty name.
        var row=new byte[64];NativeBytes.U32(row,0,id);NativeBytes.U32(row,4,0x6d4f424a);NativeBytes.U32(row,8,key.Content);NativeBytes.U32(row,12,key.PackedUser);NativeBytes.U32(row,16,44);
        NativeBytes.U32(row,20,4);NativeBytes.U32(row,24,0xff000000);row[29]=1;p.Bytes().CopyTo(row,30);NativeBytes.U32(row,46,yaw);row[58]=layer;NativeBytes.U32(row,59,1);return row;
    }
    public uint Create(SurveyorNativeKuid key,SurveyorNativeCoordinate position,uint yaw,byte layer)
    {
        Ready();Position(position);Layer(layer);var resource=_catalog.Resolve(key);uint snapped=resource.SnapYaw(yaw);
        // Validate tail/mesh/resource before touching the allocator.
        _=WithMembership(_bytes,uint.MaxValue,Construct(0,resource,position,snapped,layer));
        uint id=_ids.Allocate(layer);
        try{Apply(WithMembership(_bytes,id,Construct(id,resource,position,snapped,layer)),new[]{id},"Create");_createdIds.Add(id);return id;}
        catch{_ids.Remove(id);throw;}
    }
    public uint Duplicate(uint id,SurveyorNativeCoordinate position,byte? layer=null)
    {var actor=Actor(id);var payload=Parse(_bytes).Payload(id);if(_catalog.ClaimedRouteActors97 is null&&(payload.Length!=44||NativeBytes.U32(payload,4)!=0xff000000||actor.Rotation1Bits!=0||actor.Rotation2Bits!=0||NativeBytes.U32(payload,39)!=1||payload[43]!=0))throw new NotSupportedException("Duplicate requires the proved simple unnamed S1 constructor state.");return Create(actor.Asset,position,actor.YawBits,layer??actor.Layer);}
    public void Delete(uint id)
    {Ready();_=Actor(id);byte[] next=WithMembership(_bytes,id,null);Apply(next,new[]{id},"Delete");_ids.Remove(id);}
    public void SetPose(uint id,SurveyorNativeCoordinate position,uint? yaw=null,byte? layer=null)
    {
        Ready();Position(position);if(layer is {} slot)Layer(slot);var actor=Actor(id);var resource=_catalog.Resolve(actor.Asset);
        uint? snapped=yaw is uint word ? resource.SnapYaw(word) : null;
#if TRAINZLAB_SURVEYOR_90S1
        if (StrokeOpen && !layer.HasValue && actor.Tag is (0x6d4f424a or 0x6d6f6273) &&
            _catalog.ClaimedRouteActors97 is not null && !_catalog.TracksideTemplates97.ContainsKey(actor.Asset))
        {
            using var timing = TraceObjectDrag98 ? new LoadTiming("Surveyor object wire and CPU pose") : null;
            var row=ObsRow98(id);
            var next=SurveyorNativeRecords.RewriteHeldActorPose98(_bytes,row,position,snapped);
            if (ReferenceEquals(next,_bytes)) return;
            if (SceneData.TryWithPlainPose98(next,row,_catalog,_routeBank97) is { } scene)
            {
                _bytes=next;SceneData=scene;Generation++;
                if (_strokeIds.Add(id)) Reservations();
                return;
            }
        }
#endif
        var doc=Parse(_bytes);
        doc.SetActorPose(id,position,snapped,layer);Apply(doc.Encode(),new[]{id},"Pose/layer");
    }
#if TRAINZLAB_SURVEYOR_90S1
    public TrainzLab.Engine.Surveyor.Backend25.SurveyorObsLayerAuthority25.Reference ExistingLayerReference18(uint id)
    {Ready();var doc=Parse(_bytes);return TrainzLab.Engine.Surveyor.Backend25.SurveyorObsLayerAuthority25.Read(_bytes,doc.Records.Single(r=>r.Id==id));}
    public void ExistingLayerOnly18(uint id,byte layer)=>ExistingLayersOnly18(new[]{id},layer);
    public void ExistingLayersOnly18(IReadOnlyCollection<uint> ids,byte layer)
    {
        Ready();var next=TrainzLab.Engine.Surveyor.Backend25.SurveyorObsLayerAuthority25.Rewrite(_bytes,ids,layer);
        Apply(next,ids.ToArray(),"Existing actors: layer only");
    }

    private const string RouteObsMember98="route/mapfile.obs";
    private const string ProfileObsMember98="session/profile.obs";

    internal static void BindLayerMergeObsPeers98(SurveyorS1Source route,SurveyorS1Source profile)
    {
        route.Ready();profile.Ready();
        if(ReferenceEquals(route,profile))throw new ArgumentException("Two canonical OBS owners are required.");
        route._ids.Peer98=profile._ids;
        profile._ids.Peer98=route._ids;
    }

    internal sealed class LayerMergeObsPlan98
    {
        private readonly SurveyorS1Source _route,_profile;
        private readonly byte[] _routeBefore,_profileBefore,_routeAfter,_profileAfter;
        private readonly uint[] _routeIds,_profileIds;
        private readonly IReadOnlyList<JunctionBankTransfer98> _routeJunctions,_profileJunctions;
        internal IReadOnlyDictionary<NativeDomainKey93,NativeDomainKey93> RelocatedActors {get;}
        internal bool RouteChanged => _routeIds.Length!=0;
        internal bool ProfileChanged => _profileIds.Length!=0;

        internal LayerMergeObsPlan98(SurveyorS1Source route,SurveyorS1Source profile,
            byte[] routeAfter,byte[] profileAfter,uint[] routeIds,uint[] profileIds,
            Dictionary<NativeDomainKey93,NativeDomainKey93> relocated,
            IReadOnlyList<JunctionBankTransfer98> routeJunctions,IReadOnlyList<JunctionBankTransfer98> profileJunctions)
        {
            _route=route;_profile=profile;_routeBefore=route._bytes;_profileBefore=profile._bytes;
            _routeAfter=routeAfter;_profileAfter=profileAfter;_routeIds=routeIds;_profileIds=profileIds;
            _routeJunctions=routeJunctions;_profileJunctions=profileJunctions;
            RelocatedActors=new System.Collections.ObjectModel.ReadOnlyDictionary<NativeDomainKey93,NativeDomainKey93>(relocated);
        }

        internal void ApplyRoute() => ApplyBank(_route,_routeBefore,_routeAfter,_routeIds,_routeJunctions);
        internal void ApplyProfile() => ApplyBank(_profile,_profileBefore,_profileAfter,_profileIds,_profileJunctions);

        private static void ApplyBank(SurveyorS1Source owner,byte[] before,byte[] after,uint[] ids,
            IReadOnlyList<JunctionBankTransfer98> junctions)
        {
            owner.Ready();
            if(ids.Length==0)return;
            if(!owner.StrokeOpen||!owner._bytes.AsSpan().SequenceEqual(before))
                throw new InvalidOperationException("OBS merge requires the unchanged source in its owning stroke.");
            owner.Apply(after,ids,"Merge original OBS layers",transfersMembership98:true);
            foreach (var junction in junctions) owner.AdoptJunctionBankTransfer98(junction);
        }
    }

    internal static LayerMergeObsPlan98 PlanLayerMergeObs98(SurveyorS1Source route,SurveyorS1Source profile,
        IReadOnlyList<ushort> transfer,IReadOnlyList<ushort> compaction,
        Func<NativeObsActor93,byte,byte>? afterTransfer=null,
        Func<NativeObsActor93,byte,bool>? proveCompositeMove=null)
    {
        route.Ready();profile.Ready();
        if(ReferenceEquals(route,profile)||route.StrokeOpen||profile.StrokeOpen)
            throw new InvalidOperationException("Plan the OBS merge before opening its two owning source strokes.");
        if(transfer.Count!=256||compaction.Count!=256)throw new ArgumentException("Original merge maps have 256 slots.");
        var routeBank=ReadObsMergeBank98(RouteObsMember98,route._bytes);
        var profileBank=ReadObsMergeBank98(ProfileObsMember98,profile._bytes);
        var routeFrames=new Dictionary<uint,byte[]>();
        var profileFrames=new Dictionary<uint,byte[]>();
        var routeChanged=new HashSet<uint>();
        var profileChanged=new HashSet<uint>();
        var relocated=new Dictionary<NativeDomainKey93,NativeDomainKey93>();
        var routeJunctions=new List<JunctionBankTransfer98>();
        var profileJunctions=new List<JunctionBankTransfer98>();

        foreach(var actor in routeBank.Values.Concat(profileBank.Values))
        {
            byte layer=checked((byte)transfer[actor.Layer]);
            Layer(layer);
            layer=afterTransfer?.Invoke(actor,layer)??layer;
            Layer(layer);
            if(compaction[layer]==ushort.MaxValue)throw new InvalidDataException("OBS actor still refers to a retired merge layer.");
            layer=checked((byte)compaction[layer]);
            Layer(layer);
            if(layer!=actor.Layer && NativeObsPopulation93.OwnsCompositeTracks98(actor.Tag) &&
                proveCompositeMove?.Invoke(actor,layer)!=true)
                throw new NotSupportedException("Moving this original crossing or turntable requires its internal track layer transfer.");
            bool wasRoute=actor.Key.Member==RouteObsMember98;
            bool isRoute=layer==actor.Layer ? wasRoute : layer<64;
            byte[] frame=ObsMergeFrame98(actor,layer);
            if(wasRoute!=isRoute)
            {
                // A stable numeric ID denotes one live original actor. A collision
                // cannot be repaired by minting a new ID or replacing another record.
                var otherBank=wasRoute?profileBank:routeBank;
                if(otherBank.ContainsKey(actor.Key.Id))
                    throw new InvalidDataException("Cross-bank OBS merge would collide with stable actor "+actor.Key.Id+".");
                var owner=wasRoute?route:profile;
                var prior=wasRoute?profile:route;
                if(actor.Tag==0x6a6e4f62 &&
                    owner.PrepareJunctionBankTransfer98(prior,actor.Key.Id,frame) is { } junction)
                    (isRoute?routeJunctions:profileJunctions).Add(junction);
                relocated.Add(actor.Key,new(isRoute?RouteObsMember98:ProfileObsMember98,actor.Key.Id));
            }
            if(layer!=actor.Layer || wasRoute!=isRoute)
            {
                (wasRoute?routeChanged:profileChanged).Add(actor.Key.Id);
                (isRoute?routeChanged:profileChanged).Add(actor.Key.Id);
            }
            (isRoute?routeFrames:profileFrames).Add(actor.Key.Id,frame);
        }
        return new(route,profile,
            WriteObsMergeBank98(route._bytes,routeBank,routeFrames,routeChanged),
            WriteObsMergeBank98(profile._bytes,profileBank,profileFrames,profileChanged),
            routeChanged.ToArray(),profileChanged.ToArray(),relocated,routeJunctions,profileJunctions);
    }

    private static Dictionary<uint,NativeObsActor93> ReadObsMergeBank98(string member,byte[] bytes) =>
        NativeObsPopulation93.ReadBank93(member,bytes).ToDictionary(actor=>actor.Key.Id);

    private static byte[] ObsMergeFrame98(NativeObsActor93 actor,byte layer)
    {
        byte[] frame=actor.Record.Capture();
        frame[actor.LayerRecordOffset93]=layer;
        return frame;
    }

    private static byte[] WriteObsMergeBank98(byte[] original,
        IReadOnlyDictionary<uint,NativeObsActor93> originalRows,
        IReadOnlyDictionary<uint,byte[]> rows,IReadOnlyCollection<uint> changed)
    {
        if(changed.Count==0)return original;
        if(originalRows.Count==rows.Count&&changed.All(id=>originalRows.ContainsKey(id)&&rows.ContainsKey(id)))
        {
            byte[] result=(byte[])original.Clone();
            foreach(uint id in changed)rows[id].CopyTo(result,originalRows[id].IdOffset);
            return result;
        }
        int end=RequireMembershipEnvelope98(original,Parse(original));
        using var output=new MemoryStream();
        output.Write(original,0,12);
        foreach(var pair in rows.OrderBy(row=>row.Key))output.Write(pair.Value);
        output.Write(original,end,original.Length-end);
        return output.ToArray();
    }

    internal static void ValidateLayerMergeObsSave98(SurveyorS1Source route,SurveyorS1Source profile,
        byte[] originalRoute,byte[] originalProfile,byte[] currentRoute,byte[] currentProfile)
    {
        route.Ready();profile.Ready();
        if(!route._original.AsSpan().SequenceEqual(originalRoute)||!profile._original.AsSpan().SequenceEqual(originalProfile)||
            !route.Encode().AsSpan().SequenceEqual(currentRoute)||!profile.Encode().AsSpan().SequenceEqual(currentProfile))
            throw new InvalidOperationException("OBS merge save is not the current canonical source pair.");
        if(route.SceneData.Generation!=route.Generation||profile.SceneData.Generation!=profile.Generation)
            throw new InvalidOperationException("OBS merge save requires the current CPU scene generations.");
        ValidateLayerMergeObsPair98(route,profile,originalRoute,originalProfile,currentRoute,currentProfile,true,null);
    }

    internal static void ValidateLayerMergeObsReference98(SurveyorS1Source route,SurveyorS1Source profile,
        byte[] originalRoute,byte[] originalProfile,Func<uint,uint,bool?>? bridgeSplitProof)
    {
        route.Ready();profile.Ready();
        ValidateLayerMergeObsPair98(route,profile,originalRoute,originalProfile,route._bytes,profile._bytes,false,bridgeSplitProof);
    }

    private static void ValidateLayerMergeObsPair98(SurveyorS1Source route,SurveyorS1Source profile,
        byte[] originalRoute,byte[] originalProfile,byte[] currentRoute,byte[] currentProfile,
        bool requireCreatorProvenance,Func<uint,uint,bool?>? bridgeSplitProof)
    {
        var beforeRoute=ReadObsMergeBank98(RouteObsMember98,originalRoute);
        var beforeProfile=ReadObsMergeBank98(ProfileObsMember98,originalProfile);
        var afterRoute=ReadObsMergeBank98(RouteObsMember98,currentRoute);
        var afterProfile=ReadObsMergeBank98(ProfileObsMember98,currentProfile);
        var routeFrames=afterRoute.ToDictionary(pair=>pair.Key,pair=>pair.Value.Record.Capture());
        var profileFrames=afterProfile.ToDictionary(pair=>pair.Key,pair=>pair.Value.Record.Capture());
        var changed=new HashSet<uint>();

        void Normalize(IReadOnlyDictionary<uint,NativeObsActor93> ownBefore,
            IReadOnlyDictionary<uint,NativeObsActor93> otherBefore,
            IReadOnlyDictionary<uint,NativeObsActor93> ownAfter,
            IReadOnlyDictionary<uint,NativeObsActor93> otherAfter,
            Dictionary<uint,byte[]> ownFrames,Dictionary<uint,byte[]> otherFrames,
            SurveyorS1Source owner,SurveyorS1Source otherOwner,bool routeBank)
        {
            foreach(var actor in otherAfter.Values)
            {
                uint id=actor.Key.Id;
                if(ownAfter.ContainsKey(id)||otherBefore.ContainsKey(id))continue;
                byte layer;
                if(ownBefore.TryGetValue(id,out var original))
                {
                    if(!NativeObsPopulation93.SameLayerMergeActor98(original,actor)||
                        (actor.Layer<64)==routeBank)
                        throw new InvalidDataException("Cross-bank OBS replacement changed actor identity: "+actor.Key);
                    layer=original.Layer;
                }
                else
                {
                    if(!requireCreatorProvenance||!owner._createdIds.Contains(id)||otherOwner._createdIds.Contains(id))continue;
                    layer=actor.Layer;
                }
                otherFrames.Remove(id);
                ownFrames.Add(id,ObsMergeFrame98(actor,layer));
                changed.Add(id);
            }
        }

        Normalize(beforeRoute,beforeProfile,afterRoute,afterProfile,routeFrames,profileFrames,route,profile,true);
        Normalize(beforeProfile,beforeRoute,afterProfile,afterRoute,profileFrames,routeFrames,profile,route,false);
        byte[] routeValidation=WriteObsMergeBank98(currentRoute,afterRoute,routeFrames,changed);
        byte[] profileValidation=WriteObsMergeBank98(currentProfile,afterProfile,profileFrames,changed);
        route.ValidateDelta(originalRoute,routeValidation,requireCreatorProvenance,bridgeSplitProof);
        profile.ValidateDelta(originalProfile,profileValidation,requireCreatorProvenance,bridgeSplitProof);
    }
#endif
    private void Apply(byte[] next,uint[] ids,string label,bool transfersMembership98=false)
    {
        var doc=Parse(next);
        var scene=SurveyorS1SceneData.Build(doc,_catalog,checked(Generation+1),_routeBank97);
        if(next.AsSpan().SequenceEqual(_bytes))return;
        var rows = doc.Records;
        if(transfersMembership98) RestoreMembership98(rows);
        if(_stroke is null)
        {if(_cursor<_history.Count)_history.RemoveRange(_cursor,_history.Count-_cursor);_history.Add(new(_bytes,next,ids,label));_cursor++;}
        else foreach(uint id in ids)_strokeIds.Add(id);
        _bytes=next;_currentObsRows98=rows;SceneData=scene;Generation++;Reservations();
    }
#if TRAINZLAB_SURVEYOR_90S1
    private IReadOnlySet<uint>? _retainedActorIds98;

    internal void BindRetainedActorIds98(IReadOnlySet<uint> ids)
    {
        Ready();
        if (_retainedActorIds98 is not null || ids.Any(id => id >= 1000000))
            throw new InvalidDataException("Invalid retained OBS actor membership.");
        _retainedActorIds98 = ids.ToHashSet();
        Reservations();
    }
#endif
    private void Reservations()=>_ids.Reserve(_history.SelectMany(h=>h.Ids).Concat(_strokeIds)
#if TRAINZLAB_SURVEYOR_90S1
        .Concat(_directStockJunctionRetirements98.Keys)
        .Concat(_retainedActorIds98 is { } retained ? retained : Array.Empty<uint>())
#endif
        );
    public void BeginStroke(){Ready();if(StrokeOpen)throw new InvalidOperationException("An edit is already open.");_stroke=_bytes;_strokeIds.Clear();}
    internal static readonly bool TraceObjectDrag98 =
        Environment.GetEnvironmentVariable("TRAINZLAB_TRACE_SURVEYOR_OBJECT_DRAG98") == "1";

    public void EndStroke()
    {
        using var timing = TraceObjectDrag98 ? new LoadTiming("Surveyor object bank commit") : null;
        Ready();var before=_stroke??throw new InvalidOperationException("No open edit.");
        if(!before.AsSpan().SequenceEqual(_bytes)){if(_cursor<_history.Count)_history.RemoveRange(_cursor,_history.Count-_cursor);_history.Add(new(before,_bytes,_strokeIds.ToArray(),"Stroke"));_cursor++;}
        _stroke=null;_strokeIds.Clear();Reservations();
    }
    private void RestoreMembership98(IReadOnlyList<SurveyorNativeRecord> rows)
    {
        var old=_currentObsRows98.Select(r=>r.Id).ToHashSet();
        var current=rows.Select(r=>r.Id).ToHashSet();
        if(current.Any(id=>id>=1000000))throw new InvalidDataException("OBS stable ID exceeds S1 capacity.");
        foreach(uint id in old.Except(current))_ids.Remove(id);
        foreach(uint id in current.Except(old))_ids.Restore(id);
    }
    private void Restore(byte[] next)
    {
        var doc=Parse(next);var scene=SurveyorS1SceneData.Build(doc,_catalog,checked(Generation+1),_routeBank97);
        var rows = doc.Records;
        RestoreMembership98(rows);
        _bytes=next;_currentObsRows98=rows;SceneData=scene;Generation++;
    }
    public void CancelStroke(){Ready();var before=_stroke??throw new InvalidOperationException("No open edit.");Restore(before);_stroke=null;_strokeIds.Clear();Reservations();}
    public void Undo()
    {
        Ready();
        if(!CanUndo)throw new InvalidOperationException("No undo at this boundary.");
        var edit=_history[_cursor-1];
        Restore(edit.Before);
        _cursor--;
#if TRAINZLAB_SURVEYOR_90S1
        if (edit.Label==DirectStockJunctionDeleteLabel98) _activeDirectStockJunctionRetirements98.Remove(edit.Ids.Single());
#endif
    }
    public void Redo()
    {
        Ready();
        if(!CanRedo)throw new InvalidOperationException("No redo at this boundary.");
        var edit=_history[_cursor];
        Restore(edit.After);
        _cursor++;
#if TRAINZLAB_SURVEYOR_90S1
        if (edit.Label==DirectStockJunctionDeleteLabel98) _activeDirectStockJunctionRetirements98.Add(edit.Ids.Single());
#endif
    }
    public void ClearHistory(){Ready();if(StrokeOpen)throw new InvalidOperationException("Finish/cancel the edit first.");_history.Clear();_cursor=0;Reservations();}
    /// <summary>Narrow R16 save admission, not a generic bypass for R6. Checks
    /// this exact source generation, original envelope/tail, every unknown byte,
    /// removed resource identity and the real constructor provenance of additions.</summary>
    public void ValidateSave(byte[] original,byte[] edited)
    {
        Ready();if(!original.AsSpan().SequenceEqual(_original)||!edited.AsSpan().SequenceEqual(Encode()))throw new InvalidOperationException("Save is not this canonical S1 source/current generation.");
        ValidateDelta(original,edited,true);
        if(SceneData.Generation!=Generation)throw new InvalidOperationException("S1 CPU scene is not the current source generation.");
    }
    internal void ValidateSceneReference(byte[] original) => ValidateSceneBridgeReference98(original, null);
    internal void ValidateSceneBridgeReference98(byte[] original, Func<uint,uint,bool>? bridgeSplitProof)
        => ValidateSceneBridgeDirectionReference98(original, bridgeSplitProof is null ? null :
            (previous, successor) => bridgeSplitProof(previous, successor) ? false : null);
    internal void ValidateSceneBridgeDirectionReference98(byte[] original, Func<uint,uint,bool?>? bridgeSplitProof)
    {Ready();ValidateDelta(original,_bytes,false,bridgeSplitProof);}
    private void ValidateDelta(byte[] original,byte[] edited,bool requireCreatorProvenance, Func<uint,uint,bool?>? bridgeSplitProof = null)
    {
        var before=Parse(original);var after=Parse(edited);
        var beforeRows=before.Records.ToDictionary(r=>r.Id);var afterRows=after.Records.ToDictionary(r=>r.Id);
        if(!original.AsSpan(0,12).SequenceEqual(edited.AsSpan(0,12)))throw new InvalidDataException("Original S1 container header changed.");
        byte[] restored=(byte[])edited.Clone();var oldIds=before.Records.Select(r=>r.Id).ToHashSet();var newIds=after.Records.Select(r=>r.Id).ToHashSet();
        foreach(uint id in newIds.Except(oldIds))
        {
            if(requireCreatorProvenance&&!_createdIds.Contains(id))throw new InvalidDataException("Added S1 ID has no real creator provenance.");
#if TRAINZLAB_SURVEYOR_90S1
            if (SurveyorCompositeObs98.IsSupportedTag(afterRows[id].Tag))
            {
                var compound = afterRows[id];
                var compoundResource = _catalog.Resolve(compound.Asset);
                compoundResource.ValidateResolved();
                if (compoundResource.CrossingHeightLimits98 is not null &&
                    !compoundResource.AllowsCrossingHeight98(compound.Tag, after.ReadActor(id).Rotation2Bits))
                    throw new InvalidDataException("The saved crossing exceeds its authored height range.");
                _ = SurveyorCompositeObs98.OwnedSpans(edited.AsSpan(compound.Offset, 20 + compound.PayloadLength).ToArray(), compound.Asset);
                restored = WithMembership(restored, id, null);
                continue;
            }
            if(SurveyorCameraRecord98.ValidateNew(edited,afterRows[id]) ||
                ValidateCreatedJunction27(edited,afterRows[id],requireCreatorProvenance))
            {restored=WithMembership(restored,id,null);continue;}
#endif
#if TRAINZLAB_SURVEYOR_90S1
            if(_catalog.ClaimedRouteActors97 is not null&&SurveyorTrackside97.IsTrackside(edited,afterRows[id]))continue; // build97: trackside law below
#endif
            var actor=after.ReadActor(id);
            Position(actor.Position);Layer(actor.Layer);NativeBytes.Finite(BitConverter.UInt32BitsToSingle(actor.YawBits));
            var r=afterRows[id];
            SurveyorNativeKuid constructorKey;
#if TRAINZLAB_SURVEYOR_90S1
            // A cold authenticated save can carry a lost body. Its full
            // JBOm record still has to match the ordinary creator below;
            // creating or otherwise resolving an asset stays resource-owned.
            if (!requireCreatorProvenance && _catalog.ClaimedRouteActors97 is not null && r.Tag == 0x6d4f424a &&
                MissingSceneryOccurrence98.IsOrdinary(r.Tag, r.Asset) && !_catalog.TryResolve97(actor.Asset, out _))
                constructorKey = actor.Asset;
            else
#endif
            {
                var resource = _catalog.Resolve(actor.Asset);
                resource.ValidateResolved();
                constructorKey = resource.Key;
            }
            byte[] expected=Construct(id,constructorKey,actor.Position,actor.YawBits,actor.Layer);
            bool matchesConstructor = edited.AsSpan(r.Offset, 20 + r.PayloadLength).SequenceEqual(expected);
#if TRAINZLAB_SURVEYOR_90S1
            if (!matchesConstructor)
                matchesConstructor = MatchesNamedSceneryConstructor98(expected, edited, r);
#endif
            if(!matchesConstructor)throw new InvalidDataException("Added actor changed unproved constructor/script/name/color fields.");
            restored=WithMembership(restored,id,null);
        }
        foreach(uint id in oldIds.Except(newIds))
        {
#if TRAINZLAB_SURVEYOR_90S1
            if (SurveyorCompositeObs98.IsSupportedTag(beforeRows[id].Tag))
            {
                var compound = beforeRows[id];
                _catalog.Resolve(compound.Asset).ValidateResolved();
                byte[] frame = original.AsSpan(compound.Offset, 20 + compound.PayloadLength).ToArray();
                _ = SurveyorCompositeObs98.OwnedSpans(frame, compound.Asset);
                restored = WithMembership(restored, id, frame);
                continue;
            }
            if(SurveyorCameraRecord98.TryRead(original,beforeRows[id],out _) ||
                ValidateRemovedJunction28(original,beforeRows[id],requireCreatorProvenance))
            {var originalRow28=beforeRows[id];restored=WithMembership(restored,id,original.AsSpan(originalRow28.Offset,20+originalRow28.PayloadLength).ToArray());continue;}
#endif
#if TRAINZLAB_SURVEYOR_90S1
            if(_catalog.ClaimedRouteActors97 is not null&&SurveyorTrackside97.IsTrackside(original,beforeRows[id]))continue; // build97: trackside law below
#endif
            var actor=before.ReadActor(id);if(actor.Tag!=0x6d4f424a&&!(actor.Tag==0x6d6f6273&&_catalog.ClaimedRouteActors97 is not null))throw new NotSupportedException("Deleted actor is outside S1 scope.");_=_catalog.Resolve(actor.Asset);
            var row=beforeRows[id];restored=WithMembership(restored,id,original.AsSpan(row.Offset,20+row.PayloadLength).ToArray());
        }
#if TRAINZLAB_SURVEYOR_90S1
        if(_catalog.ClaimedRouteActors97 is not null)restored=TracksideDelta97(original,edited,restored,oldIds,newIds,requireCreatorProvenance); // build97
#endif
#if TRAINZLAB_SURVEYOR_90S1
        restored=NormalizeStockJunctionMoves98(original,edited,restored,beforeRows,afterRows);
        restored=NormalizeSceneryNameEdits98(original,beforeRows,restored);
#endif
        var restore=Parse(restored);
        foreach(uint id in oldIds.Intersect(newIds))
        {
            var row=beforeRows[id];
            var current = afterRows[id];
            if (row.PayloadLength == current.PayloadLength &&
                original.AsSpan(row.Offset, 20 + row.PayloadLength).SequenceEqual(edited.AsSpan(current.Offset, 20 + current.PayloadLength)))
                continue;
            bool supportsPose = row.Tag == 0x6d4f424a || row.Tag == 0x6d6f6273 && _catalog.ClaimedRouteActors97 is not null;
#if TRAINZLAB_SURVEYOR_90S1
            supportsPose |= SurveyorCompositeObs98.IsSupportedTag(row.Tag);
#endif
            if (!supportsPose || !_catalog.TryResolve97(row.Asset, out var resource)) continue;
            SurveyorNativeActor actor;try{actor=before.ReadActor(id);}catch(NotSupportedException){continue;} // build97: opaque originals must stay byte-identical
            restore.SetActorPose(id,actor.Position,actor.YawBits,actor.Layer);
#if TRAINZLAB_SURVEYOR_90S1
            if (resource.CrossingHeightLimits98 is not null && resource.AllowsCrossingHeight98(row.Tag, actor.Rotation2Bits))
            {
                if (!resource.AllowsCrossingHeight98(current.Tag, after.ReadActor(id).Rotation2Bits))
                    throw new InvalidDataException("The saved crossing exceeds its authored height range.");
                restore.SetRigidCrossingHeightOffset98(id, actor.Rotation2Bits);
            }
#endif
        }
        byte[] normalized=restore.Encode();
#if TRAINZLAB_SURVEYOR_90S1
        var surviving=restore.Records.ToDictionary(r=>r.Id);
        foreach(var row in before.Records)
        {
            if(!newIds.Contains(row.Id))continue;
            var current=surviving[row.Id];
            if(row.PayloadLength==current.PayloadLength&&original.AsSpan(row.Offset,20+row.PayloadLength).SequenceEqual(normalized.AsSpan(current.Offset,20+current.PayloadLength)))continue;
            // Admitted ordinary actors have already had pose restored above.
            // Every other surviving original may change ONLY its proved layer.
            if(NormalizeKnownJunction28(original,row,normalized,current))continue;
            SurveyorCameraRecord98.NormalizePose(original,row,normalized,current);
            NormalizeDetachedMoveActor98(original,row,normalized,current);
            NormalizeBridgeJunctionAttachment98(original,row,normalized,current,requireCreatorProvenance,bridgeSplitProof);
            TrainzLab.Engine.Surveyor.Backend25.SurveyorObsLayerAuthority25.NormalizeRecordLayer(original,row,normalized,current);
        }
#endif
        if(!normalized.AsSpan().SequenceEqual(original))throw new InvalidDataException("S1 save changes original opaque/resource/type-specific bytes.");
    }
    public void Dispose(){Ready();if(StrokeOpen||_publisher is not null)throw new InvalidOperationException("Cancel/finish the edit and retire its Scene publisher before disposal.");_lease.Dispose();_disposed=true;}
}
