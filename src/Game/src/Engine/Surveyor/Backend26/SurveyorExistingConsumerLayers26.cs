#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.Backend25;

namespace TrainzLab.Engine.Surveyor.Backend26;

/// <summary>One actual OBS source's readonly consumer provenance and atomic
/// visibility snapshot. This never owns geometry, voices, emitters or clocks.
/// Root commits only with its complete occurrence/Scene publication.</summary>
public sealed class SurveyorExistingConsumerLayers26 : IDisposable
{
    public enum ConsumerKind { SoundScript, AnimatedScenery }
    private sealed record Original(SurveyorNativeRecord Record,int[] Placements);
    public sealed record State(uint Id,uint Tag,SurveyorNativeKuid Asset,byte Layer,byte EffectiveFlags,long SourceGeneration)
    {
        internal OpenTK.Mathematics.Matrix4? EditedSoundTransform97f11 { get; init; }
        public bool VisualVisible=>(EffectiveFlags&4)==0;
        // MapObject4d9260 gates automatic sound update on world-node activity.
        // Events4d4168/4dce58 do not. Neither path destroys voices on layer hide.
        public bool AutomaticSoundUpdate=>VisualVisible;
        // Mesh update50ce34 is AFTER the node-gated block, not frozen on hide.
        public bool AnimationAdvances=>true;
    }
    public sealed class Binding : IDisposable
    {
        private SurveyorExistingConsumerLayers26? _owner;
        public uint Id {get;}
        public ConsumerKind Kind {get;}
        public object SourceIdentity {get;}
        internal Binding(SurveyorExistingConsumerLayers26 owner,uint id,ConsumerKind kind){_owner=owner;Id=id;Kind=kind;SourceIdentity=owner._identity;}
        public State Current=>Owner().Current(Id);
        private SurveyorExistingConsumerLayers26 Owner()=>_owner??throw new ObjectDisposedException(nameof(Binding));
        public void Dispose(){if(_owner is {} owner){owner.Release(this);_owner=null;}}
    }
    public sealed class Prepared
    {
        internal readonly SurveyorExistingConsumerLayers26 Owner;
        internal readonly long Epoch;
        internal readonly Dictionary<uint,State> Rows;
        internal readonly long SourceGeneration;
        internal Prepared(SurveyorExistingConsumerLayers26 owner,long epoch,Dictionary<uint,State> rows,long sourceGeneration)
        {Owner=owner;Epoch=epoch;Rows=rows;SourceGeneration=sourceGeneration;}
    }
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly object _identity;
    private readonly byte[] _originalObs;
    private readonly SurveyorNativeRecords _originalRecords97f11;
    private readonly Dictionary<uint,Original> _original=new();
    private readonly HashSet<Binding> _bindings=new();
    private Dictionary<uint,State>? _current;
    private long _epoch;
    private long _currentSourceGeneration98;
    private bool _disposed;
    public string OriginalObsSha256 {get;}
    public string MappingSha256 {get;}
    public SurveyorExistingConsumerLayers26(object actualSourceIdentity,byte[] originalObs,byte[] originalMapping,string expectedObsSha256,string expectedMappingSha256)
    {
        _identity=actualSourceIdentity??throw new ArgumentNullException(nameof(actualSourceIdentity));
        _originalObs=(byte[])originalObs.Clone();
        OriginalObsSha256=NativeBytes.Hash(originalObs);MappingSha256=NativeBytes.Hash(originalMapping);
        if(OriginalObsSha256!=expectedObsSha256||MappingSha256!=expectedMappingSha256)throw new InvalidDataException("Consumer source/mapping provenance mismatch.");
        var doc=new SurveyorNativeRecords(originalObs,0,9);if(doc.EndOffset!=originalObs.Length)throw new InvalidDataException("Unowned OBS suffix.");
        _originalRecords97f11 = doc;
        var records=doc.Records.ToDictionary(r=>r.Id);var placements=new HashSet<int>();
        using var mapping=JsonDocument.Parse(originalMapping);
        if(mapping.RootElement.GetProperty("schema").GetString()!="source-scenery/1")throw new InvalidDataException("Unknown source placement sidecar.");
        foreach(var row in mapping.RootElement.GetProperty("records").EnumerateArray())
        {
            uint id=row.GetProperty("recordId").GetUInt32();if(!records.TryGetValue(id,out var record)||_original.ContainsKey(id))throw new InvalidDataException("Missing/duplicate original consumer record.");
            ValidateIdentity(row,record);
            int[] indices=row.GetProperty("placementIndices").EnumerateArray().Select(p=>p.GetInt32()).ToArray();
            if(indices.Any(p=>p<0)||indices.Distinct().Count()!=indices.Length||indices.Any(p=>!placements.Add(p)))throw new InvalidDataException("Ambiguous original consumer occurrence.");
            _=SurveyorObsLayerAuthority25.Read(originalObs,record);_original.Add(id,new(record,indices));
        }
    }
    private static void ValidateIdentity(JsonElement row,SurveyorNativeRecord record)
    {
        // source-scenery/1 uses SIGNED FULL PACKED USER, including revision bits.
        string wire=$"{unchecked((int)record.Asset.PackedUser)}:{record.Asset.Content}";
        if(row.GetProperty("recordId").GetUInt32()!=record.Id||row.GetProperty("recordOffset").GetInt32()!=record.Offset+4||row.GetProperty("tag").GetString()!=Encoding.ASCII.GetString(BitConverter.GetBytes(record.Tag))||row.GetProperty("kuid").GetString()!=wire)throw new InvalidDataException("Consumer native ID/tag/offset/full wire KUID mismatch.");
    }
    private void Ready(){if(_disposed)throw new ObjectDisposedException(nameof(SurveyorExistingConsumerLayers26));if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Consumer publication requires owning thread.");}
    public Binding Bind(JsonElement actualConsumerRow,ConsumerKind kind)
    {
        Ready();if(!Enum.IsDefined(kind))throw new ArgumentOutOfRangeException(nameof(kind));
        uint id=actualConsumerRow.GetProperty("recordId").GetUInt32();if(!_original.TryGetValue(id,out var original))throw new InvalidDataException("Consumer is not from this original OBS source.");
        ValidateIdentity(actualConsumerRow,original.Record);
        if(!original.Placements.SequenceEqual(actualConsumerRow.GetProperty("placementIndices").EnumerateArray().Select(p=>p.GetInt32())))throw new InvalidDataException("Consumer occurrence set differs from original sidecar.");
        if(_bindings.Any(b=>b.Id==id&&b.Kind==kind))throw new InvalidOperationException("Original consumer already has its visibility owner.");
        if(_current is not null&&!_current.ContainsKey(id))throw new InvalidOperationException("Publish this existing consumer's current source before binding it.");
        var binding=new Binding(this,id,kind);_bindings.Add(binding);_epoch++;return binding;
    }
    public Prepared Prepare(object actualSourceIdentity,byte[] currentObs,long sourceGeneration,Func<byte,byte> actualEffectiveFlags,
        Func<uint,bool>? authorisesStockJunctionMove = null)
    {
        Ready();if(!ReferenceEquals(_identity,actualSourceIdentity)||sourceGeneration<0)throw new InvalidOperationException("Foreign source/generation.");
        ArgumentNullException.ThrowIfNull(actualEffectiveFlags);long epoch=_epoch;
        var live=SurveyorObsLayerAuthority25.ReadAll(currentObs).ToDictionary(r=>r.Id);var rows=new Dictionary<uint,State>();
        var boundIds=_bindings.Select(b=>b.Id).ToHashSet();
        var soundIds=_bindings.Where(b=>b.Kind==ConsumerKind.SoundScript).Select(b=>b.Id).ToHashSet();
        var currentRecords = new SurveyorNativeRecords(currentObs,0,9);
        var records=currentRecords.Records.ToDictionary(r=>r.Id);
        byte[] scratch=(byte[])currentObs.Clone();
        // All surviving original sidecar records get a snapshot; required bound
        // consumers may not disappear. Ordinary unbound editable records may.
        foreach(var pair in _original)
        {
            uint id=pair.Key;var original=pair.Value.Record;
            if(!live.TryGetValue(id,out var current))
            {if(boundIds.Contains(id)){var gone97=SurveyorObsLayerAuthority25.Read(_originalObs,original);rows.Add(id,new(id,original.Tag,original.Asset,gone97.Layer,4,sourceGeneration));}continue;} // build97: deleted -> hidden
            if(current.Tag!=original.Tag||current.Asset!=original.Asset)throw new InvalidDataException("Existing consumer class/full KUID changed.");
            OpenTK.Mathematics.Matrix4? soundTransform = null;
            if (boundIds.Contains(id))
            {
                var currentRecord = records[id];
                bool movedStockJunction = original.Tag == 0x6a6e4f62 && authorisesStockJunctionMove?.Invoke(id) == true;
                if (movedStockJunction &&
                    ManagedS1.SurveyorS1Source.TryReadStockJunctionMotion98(_originalObs,original,out var sourceJunction,out _) &&
                    ManagedS1.SurveyorS1Source.TryReadStockJunctionMotion98(currentObs,currentRecord,out var movedJunction,out _))
                {
                    var oldPoint = sourceJunction.Position;
                    var movedPoint = movedJunction.Position;
                    var offset = new OpenTK.Mathematics.Vector3(
                        (movedPoint.SectorX-oldPoint.SectorX)*720f+movedPoint.X-oldPoint.X,
                        movedPoint.Z-oldPoint.Z,
                        -((movedPoint.SectorY-oldPoint.SectorY)*720f+movedPoint.Y-oldPoint.Y));
                    soundTransform = OpenTK.Mathematics.Matrix4.CreateTranslation(offset);
                }
                else if (original.Tag == 0x6d4f424a && soundIds.Contains(id) &&
                    (currentRecord.PayloadLength != original.PayloadLength || !_originalObs.AsSpan(original.Offset, 20 + original.PayloadLength)
                        .SequenceEqual(currentObs.AsSpan(currentRecord.Offset, 20 + currentRecord.PayloadLength))) &&
                    TryOrdinaryActor97f11(_originalRecords97f11, id) is { } before &&
                    TryOrdinaryActor97f11(currentRecords, id) is { } after &&
                    (before.Position != after.Position || before.YawBits != after.YawBits))
                {
                    SurveyorNativeRecords.NormalizeOrdinaryActorPose97f11(_originalObs, original, scratch, currentRecord);
                    soundTransform = OpenTK.Mathematics.Matrix4.Invert(ManagedS1.SurveyorWideCatalog97.ActorModel(before)) *
                        ManagedS1.SurveyorWideCatalog97.ActorModel(after);
                }
                if (!movedStockJunction || soundTransform is null)
                    SurveyorObsLayerAuthority25.NormalizeRecordLayer(_originalObs,original,scratch,currentRecord);
            }
            byte flags=actualEffectiveFlags(current.Layer);
            rows.Add(id,new(id,current.Tag,current.Asset,current.Layer,flags,sourceGeneration)
                { EditedSoundTransform97f11 = soundTransform });
        }
        Ready();if(epoch!=_epoch)throw new InvalidOperationException("Consumer owner changed during publication preparation.");
        return new(this,epoch,rows,sourceGeneration);
    }
    private static SurveyorNativeActor? TryOrdinaryActor97f11(SurveyorNativeRecords records, uint id)
    {
        try { return records.ReadActor(id); }
        catch (NotSupportedException) { return null; }
    }

    internal Prepared? PrepareUnchangedRepublish98(object source,long sourceGeneration)
    {
        Ready();
        if (!ReferenceEquals(source,_identity) || _current is null || sourceGeneration!=_currentSourceGeneration98)
            return null;
        // Publish a new snapshot with the same exact rows and current source generation.
        var rows=new Dictionary<uint,State>(_current.Count);
        foreach (var pair in _current)
            rows.Add(pair.Key,pair.Value with { SourceGeneration=sourceGeneration });
        return new(this,_epoch,rows,sourceGeneration);
    }

    internal long PublicationEpoch98 { get { Ready(); return _epoch; } }

    public void Commit(Prepared prepared)
    {
        Ready();if(!ReferenceEquals(prepared.Owner,this)||prepared.Epoch!=_epoch)throw new InvalidOperationException("Stale/foreign consumer publication.");
        _current=prepared.Rows;_currentSourceGeneration98=prepared.SourceGeneration;_epoch++;
    }

    internal readonly record struct RetainedGeneration98(SurveyorExistingConsumerLayers26 Owner, long Epoch, long Generation);

    internal bool TryRetainUnchangedBindings98(object source, long priorGeneration, long currentGeneration,
        uint? editedRouteActor, out RetainedGeneration98 retained)
    {
        Ready();
        retained=default;
        if (!ReferenceEquals(_identity,source) || _current is null || _currentSourceGeneration98!=priorGeneration ||
            (editedRouteActor is uint id ? currentGeneration-1!=priorGeneration || _bindings.Any(binding=>binding.Id==id) :
                currentGeneration!=priorGeneration))
            return false;
        retained=new(this,_epoch,currentGeneration);
        return true;
    }

    internal void CommitRetainedGeneration98(RetainedGeneration98 retained)
    {
        Ready();
        if (_current is null || !ReferenceEquals(retained.Owner,this) || retained.Epoch!=_epoch)
            throw new InvalidOperationException("Stale/foreign retained consumer publication.");
        _currentSourceGeneration98=retained.Generation;
        _epoch++;
    }

    private State Current(uint id)
    {
        Ready();
        if (_current is null || !_current.TryGetValue(id,out var state))
            throw new InvalidOperationException("Consumer has no completed current publication.");
        if (state.SourceGeneration!=_currentSourceGeneration98)
            _current[id]=state=state with { SourceGeneration=_currentSourceGeneration98 };
        return state;
    }
    private void Release(Binding binding){Ready();if(!_bindings.Remove(binding))throw new InvalidOperationException("Foreign consumer binding release.");_epoch++;}
    public void Dispose(){Ready();if(_bindings.Count!=0)throw new InvalidOperationException("Detach actual consumer leases before retiring source visibility.");_current=null;_disposed=true;}
}
#endif
