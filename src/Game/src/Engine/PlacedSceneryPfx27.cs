#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.Backend25;

namespace TrainzLab.Engine;

/// <summary>Actual placed MapObject particle owner, not a vehicle proxy. The
/// original ordinary/no-steam-physics emitter/birth/update branches are lifted
/// separately from actual renderer raster/texture acceptance.</summary>
public sealed partial class PlacedSceneryPfx27 : IDisposable
{
    public sealed record Identity(object Source,uint RecordId,uint Tag,SurveyorNativeKuid Asset);
    public sealed record Pose(Identity Owner,SurveyorNativeCoordinate Position,uint Yaw,uint Pitch,uint Roll,byte Layer);
    public delegate Matrix4 AttachmentFrame(Pose actualPose,PlacedSceneryPfxCatalog27.Emitter authoredEmitter);
    private sealed class EmitterOwner
    {
        internal required Identity Identity;internal required PlacedSceneryPfxCatalog27.Emitter Definition;
        internal Matrix4 Frame;internal Pose? Pose28;internal bool Visible,Enabled;internal bool? Override;
        internal bool Imported98;
        internal float Credit,Age;internal long Emitted;
    }
    private sealed class Particle
    {
        internal required EmitterOwner Owner;internal Vector3 Position,Velocity;internal Vector4 Color;
        internal float Age,Life,Size,SizeSlope,AlphaSlope,Rotation,Spin;
    }
    private sealed record Publication(Matrix4 Frame,bool Visible,Pose Pose28);
    public sealed class Prepared
    {
        private readonly PlacedSceneryPfx27 _owner;private readonly long _epoch;
        private readonly Publication[] _rows;
        private readonly EmitterOwner[]? _owners98;
        private Prepared(PlacedSceneryPfx27 owner,long epoch,Publication[] rows,EmitterOwner[]? owners)
        { _owner=owner; _epoch=epoch; _rows=rows; _owners98=owners; }
        internal static Prepared Create(PlacedSceneryPfx27 owner,long epoch,object rows,object? owners=null) =>
            new(owner,epoch,(Publication[])rows,(EmitterOwner[]?)owners);
        internal void Apply(PlacedSceneryPfx27 owner)
        {
            if(!ReferenceEquals(owner,_owner)||owner._epoch!=_epoch)throw new InvalidOperationException("Foreign/stale placed-PFX publication.");
            if (_owners98 is { } next)
            {
                var retained = next.ToHashSet();
                owner._particles.RemoveAll(particle => !retained.Contains(particle.Owner));
                owner._emitters.Clear();
                owner._emitters.AddRange(next);
            }
            for(int i=0;i<_rows.Length;i++){owner._emitters[i].Frame=_rows[i].Frame;owner._emitters[i].Visible=_rows[i].Visible;owner._emitters[i].Pose28=_rows[i].Pose28;}
        }
    }
    public sealed record DrawBatch(string TexturePath,IReadOnlyList<EngineSmokeParticle> Particles);
    public sealed record EmitterState(Identity Owner,int ScriptIndex,double Credit,long Emitted,bool Visible,bool Enabled,int LiveParticles);
    private readonly object _source;private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly NativeOriginalRandom _random;private readonly string _texture;
    private readonly List<EmitterOwner> _emitters=new();private readonly List<Particle> _particles=new();
    private long _epoch;private bool _published,_disposed;
    public int Owners=>_emitters.Select(e=>e.Identity.RecordId).Distinct().Count();
    public int Emitters=>_emitters.Count;
    public int LiveParticles {get{Ready();return _particles.Count;}}
    /// <summary>Native-only source owner for profile/new-source OBS without a
    /// converted-mesh sidecar. Native stable IDs/full keys/poses and the audited
    /// original configuration/ATCH data remain the authority; no fake indices.</summary>
    public PlacedSceneryPfx27(object actualSourceIdentity,byte[] originalObs,string obsSha256,PlacedSceneryPfxCatalog27 catalog,NativeOriginalRandom actualParticleRandom)
    {
        _source=actualSourceIdentity??throw new ArgumentNullException(nameof(actualSourceIdentity));_random=actualParticleRandom??throw new ArgumentNullException(nameof(actualParticleRandom));_texture=catalog.TexturePath;
        if(NativeBytes.Hash(originalObs)!=obsSha256)throw new InvalidDataException("Placed-PFX native source provenance mismatch.");
        var doc=new SurveyorNativeRecords(originalObs,0,9);if(doc.EndOffset!=originalObs.Length)throw new InvalidDataException("Unowned OBS suffix.");
        foreach(var record in doc.Records)
        {
            if(!catalog.Resources.TryGetValue(record.Asset,out var resource))continue;
            _=SurveyorObsLayerAuthority25.Read(originalObs,record);var identity=new Identity(_source,record.Id,record.Tag,record.Asset);
            foreach(var definition in resource.Emitters.OrderBy(e=>e.ScriptIndex))_emitters.Add(new(){Identity=identity,Definition=definition,Enabled=definition.Enabled});
        }
        _pinnedEmitters98 = _emitters.Count;
        _importedResources98 = catalog.ImportedResources98?.Where(pair => !catalog.Resources.ContainsKey(pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        _importedTexture98 = catalog.ImportedTexture98;
    }
    public PlacedSceneryPfx27(object actualSourceIdentity,byte[] originalObs,byte[] actualMapping,string obsSha256,string mappingSha256,PlacedSceneryPfxCatalog27 catalog,NativeOriginalRandom actualParticleRandom)
        :this(actualSourceIdentity,originalObs,obsSha256,catalog,actualParticleRandom)
    {
        if(NativeBytes.Hash(actualMapping)!=mappingSha256)throw new InvalidDataException("Placed-PFX sidecar provenance mismatch.");
        var doc=new SurveyorNativeRecords(originalObs,0,9);if(doc.EndOffset!=originalObs.Length)throw new InvalidDataException("Unowned OBS suffix.");var records=doc.Records.ToDictionary(r=>r.Id);
        var mapped=new HashSet<uint>();var placements=new HashSet<int>();
        using var mapping=JsonDocument.Parse(actualMapping);if(mapping.RootElement.GetProperty("schema").GetString()!="source-scenery/1")throw new InvalidDataException("Unknown original scenery mapping.");
        foreach(var row in mapping.RootElement.GetProperty("records").EnumerateArray())
        {
            uint id=row.GetProperty("recordId").GetUInt32();if(!mapped.Add(id)||!records.TryGetValue(id,out var record))throw new InvalidDataException("Missing/duplicate original PFX map object.");
            if(row.GetProperty("recordOffset").GetInt32()!=record.Offset+4||row.GetProperty("tag").GetString()!=Encoding.ASCII.GetString(BitConverter.GetBytes(record.Tag))||row.GetProperty("kuid").GetString()!=$"{unchecked((int)record.Asset.PackedUser)}:{record.Asset.Content}")throw new InvalidDataException("PFX map object offset/tag/full wire KUID differs from original.");
            foreach(var index in row.GetProperty("placementIndices").EnumerateArray())if(index.GetInt32()<0||!placements.Add(index.GetInt32()))throw new InvalidDataException("Ambiguous original PFX placement index.");
        }
        // A catalogued native PFX actor cannot disappear merely because its
        // conversion sidecar omitted the actor or emitted no mesh occurrence.
        if(records.Values.Any(r=>catalog.Resources.ContainsKey(r.Asset)&&!mapped.Contains(r.Id)))throw new InvalidDataException("Unmapped actual native PFX owner.");
        _preparedRouteSmoke98 = catalog.PreparedRouteSmoke98;
        if (_preparedRouteSmoke98 is { Count: > 0 })
        {
            _emitters.RemoveAll(owner => _preparedRouteSmoke98.TryGetValue(owner.Identity.RecordId, out var route) &&
                route.Matches(owner.Identity.Tag, owner.Identity.Asset));
            _pinnedEmitters98 = _emitters.Count;
        }
    }
    private void Ready(){if(_disposed)throw new ObjectDisposedException(nameof(PlacedSceneryPfx27));if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Placed PFX owner thread required.");}
    public Prepared Prepare(object actualSourceIdentity,byte[] currentObs,Func<byte,byte> effectiveFlags,AttachmentFrame actualAttachmentFrame)
    {
        Ready();if(!ReferenceEquals(_source,actualSourceIdentity))throw new InvalidOperationException("Foreign placed-PFX source.");ArgumentNullException.ThrowIfNull(effectiveFlags);ArgumentNullException.ThrowIfNull(actualAttachmentFrame);
        var rows=new SurveyorNativeRecords(currentObs,0,9);if(rows.EndOffset!=currentObs.Length)throw new InvalidDataException("Unowned current OBS suffix.");
        var records=rows.Records.ToDictionary(r=>r.Id);
        var next=ReadImportedEmitterOwners98(rows.Records);
        IReadOnlyList<EmitterOwner> owners=next is null ? _emitters : next;
        var states=new Publication[owners.Count];long epoch=_epoch;
        for(int i=0;i<owners.Count;i++)
        {
            var owner=owners[i];if(!records.TryGetValue(owner.Identity.RecordId,out var record)||record.Asset!=owner.Identity.Asset||record.Tag!=owner.Identity.Tag)throw new InvalidDataException("Placed PFX owner disappeared or changed resource/class.");
            var reference=SurveyorObsLayerAuthority25.Read(currentObs,record);int common=reference.LayerOffset-29;
            var pose=new Pose(owner.Identity,reference.Position,NativeBytes.U32(currentObs,common+17),NativeBytes.U32(currentObs,common+21),NativeBytes.U32(currentObs,common+25),reference.Layer);
            Matrix4 frame=actualAttachmentFrame(pose,owner.Definition);Validate(frame);if(Vector3.TransformVector(new Vector3(0,0,-1),frame).LengthSquared<1e-12f)throw new InvalidDataException("Degenerate actual attachment direction.");states[i]=new(frame,(effectiveFlags(reference.Layer)&4)==0,pose);
        }
        Ready();if(epoch!=_epoch)throw new InvalidOperationException("Placed PFX changed during preparation.");return Prepared.Create(this,epoch,states,next);
    }
    public void Commit(Prepared prepared){Ready();prepared.Apply(this);_epoch++;_published=true;}
    private static void Validate(Matrix4 value)
    {foreach(var row in new[]{value.Row0,value.Row1,value.Row2,value.Row3})if(!float.IsFinite(row.X)||!float.IsFinite(row.Y)||!float.IsFinite(row.Z)||!float.IsFinite(row.W))throw new InvalidDataException("Nonfinite actual PFX attachment frame.");}
    /// <summary>Exact existing S1 yaw-only body law, plus original ATCH +Y axis.
    /// Animated/pitch/roll owners bind their real current source bone frame via
    /// AttachmentFrame instead of guessing an Euler order or resetting a clock.</summary>
    public static Matrix4 StaticYawAttachment(Pose pose,PlacedSceneryPfxCatalog27.Emitter emitter)
    {
        if(pose.Pitch!=0||pose.Roll!=0)throw new NotSupportedException("Use the actual original pitch/roll attachment-frame consumer.");
        var p=pose.Position;var world=new Vector3((float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y));
        return emitter.LocalFrame*Matrix4.CreateRotationY(BitConverter.UInt32BitsToSingle(pose.Yaw))*Matrix4.CreateTranslation(world);
    }
    public void SetEmissionEnabled(object actualSourceIdentity,uint recordId,int originalScriptIndex,bool? originalOverride)
    {
        Ready();if(!ReferenceEquals(actualSourceIdentity,_source))throw new InvalidOperationException("Foreign PFX receiver.");var owner=_emitters.Single(e=>e.Identity.RecordId==recordId&&e.Definition.ScriptIndex==originalScriptIndex);owner.Override=originalOverride;_epoch++;
    }
    public void Advance(float elapsedSeconds,double nativeDayFraction,Vector3 actualWorldWind)
    {
        Ready();if(!_published)throw new InvalidOperationException("Publish actual placed PFX source/attachments before advancing.");if(!float.IsFinite(elapsedSeconds)||elapsedSeconds<0||!double.IsFinite(nativeDayFraction))throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        if(!float.IsFinite(actualWorldWind.X)||!float.IsFinite(actualWorldWind.Y)||!float.IsFinite(actualWorldWind.Z))throw new ArgumentException("Invalid actual environment wind.");
        foreach(var particle in _particles)
        {
            particle.Age=NativeSceneryParticleMath27.Add(particle.Age,elapsedSeconds);
            if(particle.Age>=particle.Life)continue;
            var accel=particle.Owner.Definition.Acceleration;
            float windScale=MathF.Sqrt(NativeSceneryParticleMath27.Add(NativeSceneryParticleMath27.Multiply(accel.X,accel.X),NativeSceneryParticleMath27.Multiply(accel.Y,accel.Y)));
            NativeSceneryParticleMath27.Integrate(ref particle.Position,ref particle.Velocity,new Vector3(0,accel.Z,0),actualWorldWind,windScale,elapsedSeconds);
            particle.Size=NativeSceneryParticleMath27.Add(particle.Size,NativeSceneryParticleMath27.Multiply(elapsedSeconds,particle.SizeSlope));
            particle.Color.W=Math.Clamp(NativeSceneryParticleMath27.Add(particle.Color.W,NativeSceneryParticleMath27.Multiply(elapsedSeconds,particle.AlphaSlope)),0,1);
            particle.Rotation=NativeSceneryParticleMath27.Add(particle.Rotation,NativeSceneryParticleMath27.Multiply(elapsedSeconds,particle.Spin));
        }
        _particles.RemoveAll(p=>p.Age>=p.Life);
        foreach(var owner in _emitters)
        {
            var d=owner.Definition;owner.Age=NativeSceneryParticleMath27.Add(owner.Age,elapsedSeconds);
            // Native27389c timeofday = mode3, scale1/offset.5/loop1.
            int window=PlacedSceneryPfxCatalog27.ActiveWindow(d,d.Mode=="timeofday"?(float)nativeDayFraction+.5f:owner.Age);
            if(!owner.Visible||!(owner.Override??owner.Enabled))continue;
            if(window<0){owner.Credit=0;continue;} // Native275d28 clears its fraction outside every authored interval.
            int count=NativeSceneryParticleMath27.EmissionCount(ref owner.Credit,elapsedSeconds,PlacedSceneryPfxCatalog27.At(d.Rate,window),d.MinimumRate,d.MaximumRate,_random.NextWord());
            if(count==0)continue;
            float step=NativeSceneryParticleMath27.Divide(elapsedSeconds,(float)count);var origin=Vector3.TransformPosition(Vector3.Zero,owner.Frame);
            for(int i=0;i<count;i++)
            {
                var birth=NativeSceneryParticleMath27.Create(d,window,owner.Frame,_random);
                origin=new Vector3(NativeSceneryParticleMath27.Add(origin.X,NativeSceneryParticleMath27.Multiply(birth.Velocity.X,step)),NativeSceneryParticleMath27.Add(origin.Y,NativeSceneryParticleMath27.Multiply(birth.Velocity.Y,step)),NativeSceneryParticleMath27.Add(origin.Z,NativeSceneryParticleMath27.Multiply(birth.Velocity.Z,step)));
                _particles.Add(new(){Owner=owner,Position=origin,Velocity=birth.Velocity,Color=d.Color,Life=birth.Lifetime,Size=birth.StartSize,SizeSlope=NativeSceneryParticleMath27.Divide(NativeSceneryParticleMath27.Add(birth.EndSize,-birth.StartSize),birth.Lifetime),AlphaSlope=NativeSceneryParticleMath27.Divide(-d.Color.W,birth.Lifetime),Rotation=birth.Angle,Spin=birth.Spin});owner.Emitted++;
            }
        }
        _epoch++;
    }
    public IReadOnlyList<EmitterState> Capture(){Ready();return _emitters.Select(e=>new EmitterState(e.Identity,e.Definition.ScriptIndex,e.Credit,e.Emitted,e.Visible,e.Override??e.Enabled,_particles.Count(p=>ReferenceEquals(p.Owner,e)))).ToArray();}
    /// <summary>Lossless chunking for the EXISTING EngineSmokeParticle renderer
    /// input. Never evict particles or steal/overwrite the vehicle producer.</summary>
    public IReadOnlyList<DrawBatch> DrawBatches(int actualRendererBatchCapacity=4096)
    {
        Ready();if(actualRendererBatchCapacity<=0)throw new ArgumentOutOfRangeException(nameof(actualRendererBatchCapacity));var particles=new List<EngineSmokeParticle>();
        List<EngineSmokeParticle>? imported = _importedTexture98 is null ? null : new();
        foreach(var particle in _particles)
        {
            if(!particle.Owner.Visible)continue;
            var destination = imported is not null && particle.Owner.Imported98
                ? imported : particles;
            destination.Add(new(particle.Position,particle.Size,particle.Color,particle.Rotation));
        }
        var stockBatches = particles.Chunk(actualRendererBatchCapacity).Select(rows=>new DrawBatch(_texture,Array.AsReadOnly(rows)));
        return (imported is null ? stockBatches : stockBatches.Concat(imported.Chunk(actualRendererBatchCapacity)
            .Select(rows=>new DrawBatch(_importedTexture98!,Array.AsReadOnly(rows))))).ToArray();
    }
    public void Dispose(){Ready();_particles.Clear();_emitters.Clear();_disposed=true;}
}
#endif
