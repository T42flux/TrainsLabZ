#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Backend26;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal readonly record struct SurveyorEnvironmentFrame28(double Hours,Vector3 Wind,Vector3 Listener);
internal interface ISurveyorEnvironmentSounds28 : IDisposable
{
    int Owners {get;}
    IDisposable Bind(SurveyorExistingConsumerLayers26 actualRoute);
    void Tick(double hours,Vector3 listener);
}
internal interface ISurveyorEnvironmentHost28
{
    PlacedSceneryPfxCatalog27 Catalog {get;}
    byte[] OriginalObs {get;}
    byte[] Mapping {get;}
    string AudioPolicy {get;}
    Matrix4 Attachment(bool session,PlacedSceneryPfx27.Pose pose,PlacedSceneryPfxCatalog27.Emitter emitter);
    SurveyorEnvironmentFrame28 Advance(float seconds);
    ISurveyorEnvironmentSounds28? LoadSounds(ScenerySoundEnvironment27 application);
    IDisposable BindParticles(Func<IReadOnlyList<PlacedSceneryPfx27.DrawBatch>> actualProducer);
    void FinishAudio(float seconds);
}

internal sealed record SurveyorEnvironmentStatus28(bool Disposed,bool Suspended,long Publications,long Ticks,
    long SourceRevision,int RouteOwners,int SessionOwners,int Emitters,int VisibleEmitters,int LiveParticles,
    int DrawParticles,int SoundOwners,string AudioPolicy,double Hours,Vector3 Wind);

/// <summary>One editor-owned environment. Production host below binds real Scene,
/// Renderer, camera, source content and AudioEngine. Snapshot bridge is read-only;
/// Session remains the only source/history/save mutator.</summary>
internal sealed class SurveyorEditorEnvironment28 : IDisposable
{
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly ISurveyorEnvironmentSession28 _editor;
    private readonly ISurveyorEnvironmentHost28 _host;
    private readonly ScenerySoundEnvironment27 _application;
    private PlacedSceneryPfx27? _route,_session;
    private SurveyorExistingConsumerLayers26? _soundLayers;
    private ISurveyorEnvironmentSounds28? _sounds;
    private IDisposable? _soundLease,_drawLease;
    private bool _subscribed,_disposed,_published;
    private long _publications,_ticks,_revision;
    private SurveyorEnvironmentInputs98? _lastInputs98;
    private long? _lastSoundEpoch98;
    internal int HeldEnvironmentReuses98 { get; private set; }
    internal int PlainPoseEnvironmentReuses98 { get; private set; }
    internal int SplineReleaseEnvironmentReuses98 { get; private set; }
    private double _hours;
    private Vector3 _wind;
    internal SurveyorEditorEnvironment28(ISurveyorEnvironmentSession28 editor,ISurveyorEnvironmentHost28 actualHost,ScenerySoundEnvironment27 actualApplication)
    {
        _editor=editor;_host=actualHost;_application=actualApplication;
        try
        {
            var snapshot=editor.CaptureEnvironment28();
            _route=new(snapshot.RouteIdentity,actualHost.OriginalObs,actualHost.Mapping,NativeBytes.Hash(actualHost.OriginalObs),NativeBytes.Hash(actualHost.Mapping),actualHost.Catalog,actualApplication.BorrowSharedRandom());
            _session=new(snapshot.SessionIdentity,snapshot.SessionObs,NativeBytes.Hash(snapshot.SessionObs),actualHost.Catalog,actualApplication.BorrowSharedRandom());
            _sounds=actualHost.LoadSounds(actualApplication);
            if(_sounds is not null)
            {
                _soundLayers=new(snapshot.RouteIdentity,actualHost.OriginalObs,actualHost.Mapping,NativeBytes.Hash(actualHost.OriginalObs),NativeBytes.Hash(actualHost.Mapping));
                _soundLease=_sounds.Bind(_soundLayers);
            }
            Publish();
            _drawLease=actualHost.BindParticles(ReadDraws28);
            editor.PublicationCompleted90+=Publish;_subscribed=true;
        }
        catch(Exception error)
        {
            try{Dispose();}catch(Exception cleanup){throw new AggregateException("Editor environment adoption/cleanup failed.",error,cleanup);}throw;
        }
    }
    private void Ready(){if(_disposed)throw new ObjectDisposedException(nameof(SurveyorEditorEnvironment28));if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Editor environment requires its owning Scene thread.");}
    private void Publish()
    {
        Ready();
        var concrete = _editor as SurveyorEditorSession;
        using var timing=SurveyorS1Source.TraceObjectDrag98 && concrete is { HeldPlainEnvironmentPublication98: true }
            ? new LoadTiming("Surveyor object environment callback") : null;
        var inputs = concrete?.EnvironmentInputs98();
        bool reuseSpline = false, reusePlainPose = false, reuseRelease = false;
        SurveyorExistingConsumerLayers26.RetainedGeneration98 retainedSound = default;
        SurveyorExistingConsumerLayers26.Prepared? releaseSound = null;
        if (_published && concrete is not null && _host is SurveyorEnvironmentHost28 && !_editor.HasFault &&
            inputs is { } current && _lastInputs98 is { } prior && _lastSoundEpoch98 == _soundLayers?.PublicationEpoch98)
        {
            bool same = prior.SameOwnersAndGenerations(current);
            reuseSpline = concrete.HeldEnvironmentPublication98 && same;
            if (concrete.ReleaseSplineEnvironment98 && same)
            {
                releaseSound = _soundLayers?.PrepareUnchangedRepublish98(current.Route,current.RouteGeneration);
                reuseRelease = _soundLayers is null || releaseSound is not null;
            }
            if (!reuseSpline && !reuseRelease && concrete.EnvironmentPlainPose98(prior,current) is { } moved &&
                !(moved.Session ? _session!.OwnsPlacedEmitter98(current.Session,moved.Id) :
                    _route!.OwnsPlacedEmitter98(current.Route,moved.Id)))
                reusePlainPose = _soundLayers is null ||
                    _soundLayers.TryRetainUnchangedBindings98(current.Route,prior.RouteGeneration,
                        current.RouteGeneration,moved.Session ? null : moved.Id,out retainedSound);
        }
        _published = false;
        if (reuseSpline || reusePlainPose || reuseRelease)
        {
            // Both banks validate current animation frames before either swaps.
            // Exact source generations and layer ownership preserve their poses and visibility.
            var routeFrames = _route!.PrepareHeldAttachmentFrames98((p,e) => _host.Attachment(false,p,e));
            var sessionFrames = _session!.PrepareHeldAttachmentFrames98((p,e) => _host.Attachment(true,p,e));
            _route.Commit(routeFrames);
            _session.Commit(sessionFrames);
            if (reusePlainPose)
            {
                _soundLayers?.CommitRetainedGeneration98(retainedSound);
                _lastInputs98 = inputs;
                _lastSoundEpoch98 = _soundLayers?.PublicationEpoch98;
                PlainPoseEnvironmentReuses98++;
            }
            else if (reuseRelease)
            {
                if (releaseSound is not null) _soundLayers!.Commit(releaseSound);
                _lastInputs98 = inputs;
                _lastSoundEpoch98 = _soundLayers?.PublicationEpoch98;
                SplineReleaseEnvironmentReuses98++;
            }
            else HeldEnvironmentReuses98++;
            _revision = concrete!.Revision;
            _publications++;
            _published = true;
            return;
        }
        var snapshot=_editor.CaptureEnvironment28();var layers=snapshot.Layers();
        var route=_route!.Prepare(snapshot.RouteIdentity,snapshot.RouteObs,layers.EffectiveFlags,(p,e)=>_host.Attachment(false,p,e));
        var session=_session!.Prepare(snapshot.SessionIdentity,snapshot.SessionObs,layers.EffectiveFlags,(p,e)=>_host.Attachment(true,p,e));
        var sound=_soundLayers?.Prepare(snapshot.RouteIdentity,snapshot.RouteObs,snapshot.RouteGeneration,layers.EffectiveFlags,
            _editor is SurveyorEditorSession editor ? editor.IsCurrentStockJunctionSoundMove98 : null);
        // All callback/data failures occur above before any owner swaps state.
        _route.Commit(route);_session.Commit(session);if(sound is not null)_soundLayers!.Commit(sound);
        _lastInputs98 = inputs;
        _lastSoundEpoch98 = _soundLayers?.PublicationEpoch98;
        _revision=snapshot.Revision;_publications++;_published=true;
    }
    internal void ApplyPreviewImmediately97f11()
    {
        Ready();
        if (_published && !_editor.HasFault && _host is SurveyorEnvironmentHost28 actual)
            actual.ApplyPreviewImmediately97f11();
    }

    internal void Tick(float actualSeconds)
    {
        Ready();if(!float.IsFinite(actualSeconds)||actualSeconds<0)throw new ArgumentOutOfRangeException(nameof(actualSeconds));
        if(!_published||_editor.HasFault)return;
        try
        {
        var frame=_host.Advance(actualSeconds);_hours=frame.Hours;_wind=frame.Wind;
        _route!.RefreshAnimationFrames28((p,e)=>_host.Attachment(false,p,e));
        _session!.RefreshAnimationFrames28((p,e)=>_host.Attachment(true,p,e));
        double phase=ScenerySoundEnvironment27.NativeDayPhase(frame.Hours);
        _route.Advance(actualSeconds,phase,frame.Wind);_session.Advance(actualSeconds,phase,frame.Wind);
        _sounds?.Tick(frame.Hours,frame.Listener);_host.FinishAudio(actualSeconds);_ticks++;
        }
        catch(Exception error){_editor.EnvironmentUpdateFailed28(error);throw;}
    }
    private IReadOnlyList<PlacedSceneryPfx27.DrawBatch> ReadDraws28()
    {
        Ready();if(!_published||_editor.HasFault)return Array.Empty<PlacedSceneryPfx27.DrawBatch>();
        return _route!.DrawBatches().Concat(_session!.DrawBatches()).ToArray();
    }
    internal SurveyorEnvironmentStatus28 Status28
    {
        get
        {
            if(_disposed)return new(true,false,_publications,_ticks,_revision,0,0,0,0,0,0,0,_host.AudioPolicy,_hours,_wind);
            Ready();var states=_route!.Capture().Concat(_session!.Capture()).ToArray();
            return new(false,!_published||_editor.HasFault,_publications,_ticks,_revision,_route.Owners,_session.Owners,states.Length,states.Count(s=>s.Visible),_route.LiveParticles+_session.LiveParticles,ReadDraws28().Sum(b=>b.Particles.Count),_sounds?.Owners??0,_host.AudioPolicy,_hours,_wind);
        }
    }
    public void Dispose()
    {
        if(_disposed)return;Ready();var errors=new List<Exception>();
        void Retire(Action action){try{action();}catch(Exception error){errors.Add(error);}}
        if(_subscribed){_editor.PublicationCompleted90-=Publish;_subscribed=false;}
        // Always detach the renderer and source subscriptions BEFORE real owners.
        Retire(()=>_drawLease?.Dispose());_drawLease=null;
        Retire(()=>_soundLease?.Dispose());_soundLease=null;
        Retire(()=>_sounds?.Dispose());_sounds=null;
        Retire(()=>_soundLayers?.Dispose());_soundLayers=null;
        Retire(()=>_session?.Dispose());_session=null;Retire(()=>_route?.Dispose());_route=null;
        _published=false;_disposed=true;if(errors.Count!=0)throw new AggregateException("Editor environment retirement failed.",errors);
    }
}
#endif
