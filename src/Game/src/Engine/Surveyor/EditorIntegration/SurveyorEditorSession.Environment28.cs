#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Linq;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal readonly record struct SurveyorEnvironmentInputs98(object Route, long RouteGeneration,
    object Session, long SessionGeneration, object Layers, long LayerRevision)
{
    internal bool SameOwnersAndGenerations(SurveyorEnvironmentInputs98 other)
        => ReferenceEquals(Route, other.Route) && RouteGeneration == other.RouteGeneration &&
           ReferenceEquals(Session, other.Session) && SessionGeneration == other.SessionGeneration &&
           ReferenceEquals(Layers, other.Layers) && LayerRevision == other.LayerRevision;
}

public sealed partial class SurveyorEditorSession
{
    public void ToggleEffectiveLayerVisibility28(byte slot)
    {
        Ready();bool actualOverride=slot<64&&new SurveyorNativeLayers(_layers.Encode(2),2).Overrides.Any(o=>o.Slot==slot);
        if (slot < 64 && !_allowRoute && _allowSession)
        {
            // A session can hide a route layer through its own v2 visibility
            // table. The route's locked source bytes remain unchanged.
            var session = new SurveyorNativeLayers(_layers.Encode(2),2);
            if (session.Version == 2)
            {
                SetLayerVisible(slot,(_layers.EffectiveFlags(slot)&4)!=0,routeOverrideInSession:true);
                return;
            }
        }
        SetLayerVisible(slot,(_layers.EffectiveFlags(slot)&4)!=0,actualOverride);
    }
    SurveyorEnvironmentSnapshot28 ISurveyorEnvironmentSession28.CaptureEnvironment28()
    {
        Ready(false);
        var route = CaptureObs98(_route, ref _routeObsCheckpoint98);
        var session = CaptureObs98(_session, ref _sessionObsCheckpoint98);
        return new(_route.HistoryIdentity,_session.HistoryIdentity,route.Generation,session.Generation,Revision,
            (byte[])route.Bytes.Clone(),(byte[])session.Bytes.Clone(),_layers.Encode(1),_layers.Encode(2));
    }
    internal bool IsCurrentStockJunctionSoundMove98(uint id) => _route.WasDirectStockJunctionMoved98(id);

    internal bool HeldEnvironmentPublication98 => _heldEnvironmentPublication98;
    internal bool HeldPlainEnvironmentPublication98 => _heldPlainEnvironmentPublication98;
    internal bool ReleaseSplineEnvironment98 => _releaseSplineEnvironment98;

    internal SurveyorEditorActor? EnvironmentPlainPose98(SurveyorEnvironmentInputs98 before, SurveyorEnvironmentInputs98 current)
    {
        Thread();
        if (!_heldPlainEnvironmentPublication98 || !_scene.IsCurrent || Selection is not { } moved ||
            _strokeDomain != (moved.Session ? Domain.Session : Domain.Route) ||
            !ReferenceEquals(before.Route,current.Route) || !ReferenceEquals(before.Session,current.Session) ||
            !ReferenceEquals(before.Layers,current.Layers) || before.LayerRevision != current.LayerRevision)
            return null;

        var source=Source(moved.Session);
        long previous=moved.Session ? before.SessionGeneration : before.RouteGeneration;
        long changed=moved.Session ? current.SessionGeneration : current.RouteGeneration;
        bool unchangedOther=moved.Session ? before.RouteGeneration==current.RouteGeneration :
            before.SessionGeneration==current.SessionGeneration;
        // The S1 pose delta is created only after rewriting the one retained
        // Actor1 frame and checking its unchanged asset, layer and instance ownership.
        if (!unchangedOther || !source.StrokeOpen || source.Generation!=changed || changed-1!=previous ||
            source.SceneData.PlainPose98 is not { } delta || delta.PreviousGeneration!=previous ||
            delta.Previous.Length==0 || delta.Current.Length!=delta.Previous.Length)
            return null;
        for (int i=0;i<delta.Current.Length;i++)
            if (delta.Previous[i].ActorId!=moved.Id || delta.Current[i].ActorId!=moved.Id ||
                delta.Previous[i].Layer!=delta.Current[i].Layer)
                return null;
        return moved;
    }

    internal SurveyorEnvironmentInputs98 EnvironmentInputs98()
    {
        Thread();
        return new(_route.HistoryIdentity, _route.Generation, _session.HistoryIdentity, _session.Generation,
            _layers, _layerRevision);
    }

    void ISurveyorEnvironmentSession28.EnvironmentUpdateFailed28(Exception error)
    {
        Thread();_fault=_fault is null?error:new AggregateException("Editor environment update failed; retain prior source fault.",_fault,error);_retryPublication=true;
    }
}
#endif
