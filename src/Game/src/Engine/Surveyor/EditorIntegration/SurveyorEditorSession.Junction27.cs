#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorSession
{
    private SurveyorJunctionResource27? _junctionResource27;
    private SurveyorJunctionScene27? _junctionScene27;
    private Dictionary<SurveyorActorKey,SurveyorJunctionActor27> _junctionActors27=new();
    private SurveyorJunctionRecovery28? _junctionRecovery28;
    private bool _junctionDirectionMutation28;
    internal SurveyorJunctionRecovery28? JunctionRecovery28=>_junctionRecovery28;
    public IReadOnlyCollection<SurveyorJunctionView28> JunctionActors28{get{Ready(false);return _junctionActors27.Select(p=>new SurveyorJunctionView28(p.Key,p.Value.Knot,p.Value.Handle,p.Value.Layer,p.Value.Control.Direction,p.Value.RecordSha256)).ToArray();}}
    public IReadOnlyList<SurveyorProtectedJunction28> ProtectedJunctions28{get{Ready(false);return _junctionRecovery28?.Protected28()??Array.Empty<SurveyorProtectedJunction28>();}}
    private bool _automaticJunctions27=true,_junctionRefreshPending27;
    private string _junctionProviderFailure27="Actual route region/default MOJunctionSpec provider is not bound.";
    public bool HasJunctionFactory27=>_junctionResource27 is not null;
    public string JunctionFactoryStatus27=>HasJunctionFactory27?"Original route region MOJunctionSpec is bound.":_junctionProviderFailure27;
    internal void SetJunctionProviderUnavailable27(string actualFailure){Ready();if(HasJunctionFactory27)throw new InvalidOperationException("Cannot replace a live junction factory with an unsupported status.");_junctionProviderFailure27=actualFailure;}
    internal bool JunctionFactoryOwnerActive27=>!_disposed&&Environment.CurrentManagedThreadId==_thread;
    public IReadOnlyCollection<SurveyorJunctionView27> JunctionActors27{get{Ready(false);return _junctionActors27.Values.Select(a=>new SurveyorJunctionView27(a.Id,a.Knot,a.Handle,a.Layer,a.Control.Direction)).ToArray();}}
    public void SetAutomaticJunctions27(bool enabled){Ready(false);_automaticJunctions27=enabled;}
    public void SetAutomaticJunctions(bool enabled)=>SetAutomaticJunctions27(enabled);
    internal void BindJunctionFactory27(SurveyorJunctionResource27 resource)
    {
        Ready();if(_junctionResource27 is not null)throw new InvalidOperationException("Junction factory is already bound.");resource.RequireActive();
        if(_junctionRecovery28 is null)
        {
            var late=new SurveyorJunctionRecovery28(_actualScene18.Assets,resource,_route,_session);
            if(late.Current28().Count!=0)throw new InvalidOperationException("Cold junction occurrence recovery must precede original Scene adoption; supply the typed provider to the Session constructor.");
            _junctionRecovery28=late;
        }
        _junctionResource27=resource;
        _junctionScene27=_owners21.Own(new SurveyorJunctionScene27(_actualScene18,resource,_junctionRecovery28));PublishJunctions27();
    }
    private void BeginJunctionTrackStroke27()
    {
        Ready();_routeTrack18.BeginStroke();
        try{_route.BeginStroke();try{_session.BeginStroke();}catch{_route.CancelStroke();throw;}}catch{_routeTrack18.CancelStroke();throw;}
        _strokeBefore=_expected;_strokeSelection=Selection;_strokeDomain=Domain.TrackFactory27;
    }
    private void EndJunctionTrackStroke27()
    {
        var before=_strokeBefore??throw new InvalidOperationException("No grouped junction/track stroke.");var after=Capture();uint mask=0;
        if(!before.Route.AsSpan().SequenceEqual(after.Route))mask|=1;
        if(!before.Session.AsSpan().SequenceEqual(after.Session))mask|=2;
        if(!before.RouteTrack.AsSpan().SequenceEqual(after.RouteTrack)||!before.SessionTrack.AsSpan().SequenceEqual(after.SessionTrack))mask|=4;
        var committed=new HashSet<int>();
        try
        {
            _route.EndStroke();if((mask&1)!=0)committed.Add(1);
            _session.EndStroke();if((mask&2)!=0)committed.Add(2);
            _routeTrack18.EndStroke();if((mask&4)!=0)committed.Add(4);
        }
        catch(Exception error)
        {
            var failures=new List<Exception>{error};void Repair(Action a){try{a();}catch(Exception e){failures.Add(e);}}
            if(_routeTrack18.InStroke)Repair(_routeTrack18.CancelStroke);else if(committed.Contains(4))Repair(_routeTrack18.Undo);
            if(_session.StrokeOpen)Repair(_session.CancelStroke);else if(committed.Contains(2))Repair(_session.Undo);
            if(_route.StrokeOpen)Repair(_route.CancelStroke);else if(committed.Contains(1))Repair(_route.Undo);
            _fault=new AggregateException("Grouped junction/track commit failed; source compensation retained.",failures);_retryPublication=false;throw _fault;
        }
        if(mask!=0)
        {
            if(_cursor<_history.Count){_history.RemoveRange(_cursor,_history.Count-_cursor);_routeTrack18.DiscardRedo20();}
            byte[] trains=_trainLayers19.Encode(),profile=_profileTrains20.Encode();
            _history.Add(new(Domain.LayerWorld18,new(before.RouteLayers,before.SessionLayers,before.Fingerprint),new(after.RouteLayers,after.SessionLayers,after.Fingerprint),_strokeSelection,Selection,"Track/MOJunction factory",mask,trains,trains,profile,profile));_cursor++;
            if(_history.Count>64){_history.RemoveAt(0);_cursor--;}
        }
        _strokeDomain=null;_strokeBefore=null;_strokeSelection=null;Observe(after);
    }
    private void CancelJunctionTrackStroke27()
    {_routeTrack18.CancelStroke();_session.CancelStroke();_route.CancelStroke();}
    private void AuthorJunctionTrack27(string label,Action edit,params uint[] possibleJunctions)
        => AuthorJunctionTrack27(label, edit, possibleJunctions, null);

    private void AuthorJunctionTrack27(string label,Action edit,uint[] possibleJunctions,
        (uint Knot, Func<uint> Handle, byte Layer)? addDestination,
        (uint Knot, Func<uint> Handle, byte Layer)? moveDestination = null, Action? afterPoseSync = null)
    {
        bool opened=!InStroke;if(opened)BeginJunctionTrackStroke27();
        if(_strokeDomain!=Domain.TrackFactory27)throw new InvalidOperationException("Actual track/MOJunction transaction does not own this stroke.");
        try
        {
            var counts=possibleJunctions.Distinct().ToDictionary(p=>p,p=>_routeTrack18.PointPorts20(p).Count);
            edit();
            SynchronizeJunctionPoses28();
            afterPoseSync?.Invoke();
            if(_automaticJunctions27&&(Preferences93?.Values.AutomaticJunctionPlacement??true))
                foreach (var prior in counts.Where(p => p.Value < 3))
                {
                    int degree = _routeTrack18.PointPorts20(prior.Key).Count;
                    bool fromMove = moveDestination is { } move && move.Knot == prior.Key;
                    if (degree < 3 || (fromMove && degree != 3) || !IsRailSplineKnot98(prior.Key)) continue;
                    var added = addDestination is { } add && add.Knot == prior.Key
                        ? (add.Handle(), add.Layer) : ((uint Handle, byte Layer)?)null;
                    var moved = fromMove && moveDestination is { } join
                        ? (join.Handle(), join.Layer) : ((uint Handle, byte Layer)?)null;
                    CreateAutomaticJunction27(prior.Key, added, moved);
                }
            Observe(Capture());
            if (opened) EndJunctionTrackStroke27();
            if (!opened && moveDestination.HasValue) _splineMovePublicationPending98 = true;
            else Publish();
        }
        catch(Exception error)
        {
            // Whole open authoring gesture is the atomic unit. Never retain a
            // changed TRK with its requested factory actor omitted after failure.
            if(_strokeDomain==Domain.TrackFactory27&&_fault is null)
            {
                try{CancelJunctionTrackStroke27();var restored=Capture();if(restored.Fingerprint!=_strokeBefore!.Fingerprint)throw new InvalidDataException("Junction/track rollback fingerprint differs.");Selection=_strokeSelection;_strokeDomain=null;_strokeBefore=null;Observe(restored);Publish();}
                catch(Exception rollback){_fault=new AggregateException("Junction authoring and actual source rollback failed.",error,rollback);_retryPublication=false;throw _fault;}
            }
            throw;
        }
    }
    private List<(SurveyorActorKey Key, uint Handle)> JunctionsForPlainSplice98(uint first, uint second)
    {
        var retirements = new List<(SurveyorActorKey, uint)>();
        foreach (var frame in StockJunctionRows98())
        {
            if (frame.Handle != first && frame.Handle != second) continue;
            Destination(frame.Session, frame.Layer);
            retirements.Add((new(frame.Session, frame.Id), frame.Handle));
        }
        foreach (var (key, actor) in _junctionActors27)
        {
            if (actor.Handle != first && actor.Handle != second) continue;
            Destination(key.Session, actor.Layer);
            retirements.Add((key, actor.Handle));
        }
        return retirements;
    }

    private void CreateSpliceJunction98(uint point, uint handle, byte layer, bool forward)
    {
        if (_routeTrack18.PointPorts20(point).Count < 3 || !IsRailSplineKnot98(point)) return;
        var packet = _routeTrack18.CurrentSource20!;
        if (ProtectedJunctionAtKnot98(packet, point) is not null) return;
        var knots = packet.Source ?? throw new InvalidDataException("The replacement track has no source knot data.");
        foreach (var existing in _junctionRecovery28?.Current28() ?? [])
            if (packet.NativeCurves.TryGetValue(existing.Handle, out var curve) &&
                NativeJunctionDisplay.TryResolveKnot(knots, existing.Handle,
                    BitConverter.UInt32BitsToSingle(existing.DistanceBits), existing.Forward, curve.TraversalLength,
                    out uint occupied) && occupied == point)
                return;
        // 0x458c54 invokes 0x5f55fc on the new stretch. For an ordinary
        // stretch the start and end use distance zero and opposite facings.
        // The actor writer retains the constructor's zero yaw.
        var pose = JunctionPose28(handle, atEnd: !forward, forward: forward);
        Source(layer >= 128).CreateJunction27(pose.Position, 0, layer, handle, forward, 0);
    }

    private void CreateAutomaticJunction27(uint point, (uint Handle, byte Layer)? addedSpan,
        (uint Handle, byte Layer)? movedSpan)
    {
        var resource=_junctionResource27??throw new NotSupportedException(_junctionProviderFailure27);resource.RequireActive();
        var packet=_routeTrack18.CurrentSource20??throw new InvalidOperationException("Current native source packet is missing.");
        var source=packet.Source??throw new InvalidOperationException("Actual native source geometry is missing.");var knot=source.Knots[point];
        var ports=_routeTrack18.PointPorts20(point);if(ports.Count<3||ports.Count>4)throw new InvalidDataException("Automatic junction requires actual reciprocal source ports.");
        foreach (var bank in new[] { _route, _session })
        {
            var doc = bank.Snapshot();
            var bytes = doc.Encode();
            foreach (var row in doc.Records.Where(r => r.Tag == 0x6a6e4f62))
            {
                var lever = SurveyorJunctionWire25.Read(bytes.AsSpan(row.Offset, 20 + row.PayloadLength));
                if(packet.NativeCurves.TryGetValue(lever.Handle,out var existingCurve)&&NativeJunctionDisplay.TryResolveKnot(source,lever.Handle,BitConverter.UInt32BitsToSingle(lever.DistanceBits),lever.Forward,existingCurve.TraversalLength,out uint occupied)&&occupied==point)return; // Original saved-coordinate endpoint law, not world proximity.
            }
        }
        uint handle = addedSpan?.Handle ?? movedSpan?.Handle ?? ports[0].Handle;
        var owningLink = packet.Links[handle];
        bool atEnd = owningLink.End == point;
        // ANG1 Add supplies TrackCoordinate(new stretch, End) to the factory.
        // The coordinate faces forward even when its distance is the full span.
        if (!ports.Any(port => port.Handle == handle) ||
            (!atEnd && owningLink.Start != point) || (addedSpan.HasValue && !atEnd))
            throw new InvalidDataException("The junction factory has no reciprocal destination span.");
        bool forward = addedSpan.HasValue || !atEnd;
        uint distance = addedSpan.HasValue
            ? BitConverter.SingleToUInt32Bits(packet.NativeCurves[handle].TraversalLength)
            : 0;
        var pose = JunctionPose28(handle, atEnd, forward);
        byte layer = addedSpan?.Layer ?? movedSpan?.Layer ??
            _trackBanks20.LayerReferences().Single(r => r.Id == handle).Layer;
        Destination(layer >= 128, layer);
        Source(layer >= 128).CreateJunction27(pose.Position, pose.Yaw, layer, handle, forward, distance);
    }
    private void PublishJunctions27()
    {
        if(_junctionScene27 is null)return;
        var packet=_routeTrack18.CurrentSource20??throw new InvalidOperationException("Missing current native track source.");var source=packet.Source??(packet.Links.Count==0?TrainzLab.Assets.AuthoredRouteData.Empty97f1:throw new InvalidOperationException("Missing actual native controls."));
        var staged=new Dictionary<SurveyorActorKey,SurveyorJunctionActor27>();var knots=new HashSet<uint>();
        foreach(var frame in (_junctionRecovery28??throw new InvalidOperationException("Missing cold junction recovery owner.")).Current28())
            {
                if(!packet.NativeCurves.TryGetValue(frame.Handle,out var curve)||!NativeJunctionDisplay.TryResolveKnot(source,frame.Handle,BitConverter.UInt32BitsToSingle(frame.DistanceBits),frame.Forward,curve.TraversalLength,out uint point))throw new InvalidDataException("Recovered junction has no real current native attachment.");
                if(!knots.Add(point))throw new InvalidDataException("Typed junctions duplicate actual control-knot ownership.");
                var knot=source.Knots[point];if(knot.Handles.Count(h=>h!=uint.MaxValue)<3)throw new InvalidDataException("Recovered junction no longer has its actual source turnout ports.");
                foreach (var original in StockJunctionRows98())
                    if(!IsPassiveStockJunctionMove98(original)&&packet.NativeCurves.TryGetValue(original.Handle,out var originalCurve)&&NativeJunctionDisplay.TryResolveKnot(source,original.Handle,BitConverter.UInt32BitsToSingle(original.DistanceBits),original.Forward,originalCurve.TraversalLength,out uint occupied)&&occupied==point)throw new InvalidDataException("Typed recovery would replace an occupied protected original junction.");
                var p = frame.Position;
                var tangent = curve.Cache.SamplingCurve().PlanarTangentAt(
                    packet.Links[frame.Handle].End == point ? curve.TraversalLength : 0);
                // Existing saves can keep their recorded bytes while displaying the source-facing pose.
                float yaw = JunctionFacingYaw98(frame.Forward ? tangent : -tangent);
                var model=Matrix4.CreateRotationY(yaw)*Matrix4.CreateTranslation(new Vector3((float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y)));
                var lease=new SurveyorJunctionControlLease28();
                void Write(sbyte branch){lease.RequireMutation(_junctionDirectionMutation28&&JunctionFactoryOwnerActive27);_routeTrack18.WriteJunctionBranch27(point,branch);}
                var control=new NativeJunctionScriptControl(new(){Handles=knot.Handles,Groups=knot.Groups,Attached=()=>lease.Active&&JunctionFactoryOwnerActive27,
                    ReadBranch=()=>_routeTrack18.ReadJunctionBranch27(point),WriteBranch=Write,
                    CycleBranch=()=>Write(NativeJunctionBranch.Cycle(knot.Handles,knot.Groups,_routeTrack18.ReadJunctionBranch27(point))),
                    ContextReady=()=>true,Refresh=()=>_junctionRefreshPending27=true,
                    DeferBranch=_=>throw new InvalidOperationException("Editor has no deferred Driver branch owner."),HasManualJob=()=>false,
                    ReconcileManualJob=()=>throw new InvalidOperationException("Editor cannot create a Driver manual script job.")});
                var key=new SurveyorActorKey(frame.Session,frame.Id);staged.Add(key,new(frame.Session,frame.Id,point,frame.Handle,frame.Forward,frame.Layer,model,control,frame.NativeRecordSha256,lease));
            }
        try{_junctionScene27.Publish(staged.Values.ToArray(),slot=>_layers.EffectiveFlags(slot),source,_routeTrack18.ReadJunctionBranch27);_junctionActors27=staged;_junctionRefreshPending27=false;}
        catch{foreach(var actor in staged.Values)actor.Lease.Retire();throw;}
    }
    public bool SetJunctionDirection27(uint actorId,int direction)
    {
        Ready();var matches=_junctionActors27.Keys.Where(k=>k.Id==actorId).ToArray();if(matches.Length!=1)throw new InvalidOperationException("Junction ID is missing/ambiguous across native OBS banks; use its explicit source key.");return SetJunctionDirection28(matches[0],direction);
    }
    public bool SetJunctionDirection28(SurveyorActorKey key,int direction)
        => EditJunctionDirection28(key, actor => actor.Control.SetDirection(direction));

    internal IEnumerable<(SurveyorActorKey Key, uint Knot, byte Layer)> JunctionToggleTargets98()
    {
        Ready(false);
        var occupied = new HashSet<uint>();
        foreach (var (key, actor) in _junctionActors27)
            if (occupied.Add(actor.Knot)) yield return (key, actor.Knot, actor.Layer);
        if (_highlandJunctions98 is { } highland)
            foreach (var lever in highland.Targets.Values)
                if (occupied.Add(lever.Knot)) yield return (new(false, lever.Actor), lever.Knot, lever.Layer);
        var packet = _routeTrack18.CurrentSource20;
        if (packet?.Source is not { } route) yield break;
        foreach (var actor in StockJunctionRows98().OrderBy(row => Source(row.Session).UserTrackside97(row.Id)))
        {
            var key = new SurveyorActorKey(actor.Session, actor.Id);
            if (IsPassiveStockJunctionMove98(actor)) continue;
            if (!_junctionActors27.ContainsKey(key) && TryResolveStockJunctionKnot98(packet, route, actor, out uint knot) &&
                route.Knots[knot].Handles.Count(handle => handle != uint.MaxValue) >= 3 && occupied.Add(knot))
                yield return (key, knot, actor.Layer);
        }
    }

    internal bool CycleJunctionBranch28(SurveyorActorKey key)
    {
        Ready();
        if (HighlandJunctionTarget98(key) is { } highland)
        {
            if (!MayToggleJunction98(key, highland.Layer))
                throw new InvalidOperationException("That Highland lever is hidden, locked or outside the selected editor bank.");
            return _highlandJunctions98!.Cycle(key.Id, HighlandJunctionScope98());
        }
        if (!key.Session && !AllowsRouteEditing && AllowsSessionEditing)
            foreach (var target in JunctionToggleTargets98())
                if (target.Key==key)
                    return CycleProfileJunction98(key,target.Knot,target.Layer);
        if (_junctionActors27.ContainsKey(key))
            return EditJunctionDirection28(key, actor =>
            {
                actor.Lease.RequireMutation(_junctionDirectionMutation28 && JunctionFactoryOwnerActive27);
                return CycleTrackJunction98(actor.Knot);
            });
        // ANG1 TOGJ (0x4892f0) resolves the placed junction and checks its
        // layer. The branch lives in the track knot; the OBS actor stays intact.
        foreach (var target in JunctionToggleTargets98())
            if (target.Key == key)
                return EditJunctionTrack98(key.Session, target.Layer, () => CycleTrackJunction98(target.Knot));
        throw new KeyNotFoundException("No current Junction actor: " + key);
    }

    private bool CycleTrackJunction98(uint key)
    {
        var knot = _routeTrack18.CurrentSource20!.Source!.Knots[key];
        sbyte current = _routeTrack18.ReadJunctionBranch27(key);
        sbyte next = NativeJunctionBranch.Cycle(knot.Handles, knot.Groups, current);
        if (next == current) return false;
        _routeTrack18.WriteJunctionBranch27(key, next);
        _junctionRefreshPending27 = true;
        return true;
    }

    private bool EditJunctionDirection28(SurveyorActorKey key, Func<SurveyorJunctionActor27, bool> edit)
    {
        Ready();
        if (!_junctionActors27.TryGetValue(key, out var actor))
            throw new KeyNotFoundException("No typed Junction registry actor: " + key);
        return EditJunctionTrack98(key.Session, actor.Layer, () => edit(actor));
    }

    private bool EditJunctionTrack98(bool session, byte layer, Func<bool> edit)
    {
        Destination(session, layer);
        bool result = false;
        Change(Domain.Track18, "Original JunctionBase direction", () =>
        {
            _routeTrack18.BeginStroke();
            _junctionDirectionMutation28 = true;
            try
            {
                result = edit();
                _routeTrack18.EndStroke();
            }
            catch
            {
                if (_routeTrack18.InStroke) _routeTrack18.CancelStroke();
                throw;
            }
            finally { _junctionDirectionMutation28 = false; }
        });
        return result;
    }
}
#endif
