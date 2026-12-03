#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.Backend20;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Backend21;
using TrainzLab.Engine.Surveyor.LayerIntegration;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;
using TrainzLab.Engine.Surveyor.TerrainIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public readonly record struct SurveyorEditorActor(bool Session,uint Id);
public sealed record SurveyorEditorHit(SurveyorEditorActor Actor,float Distance,Vector3 Position);

/// <summary>One real Scene batch owner for BOTH original OBS banks. It replaces
/// route source occurrences once, then includes current session occurrences from
/// their own canonical source. Two independent publishers must not both replace
/// the same Hilux batches. Root constructs/disposes this on its current GL thread.</summary>
internal sealed partial class SurveyorEditorScene : IDisposable
{
    private readonly int _thread=Environment.CurrentManagedThreadId;
    private readonly Scene _scene;
    private readonly SurveyorS1Source _route,_session;
    private readonly SurveyorEditorTerrain _terrain;
    private readonly Scene.SurveyorOccurrenceClaims21 _occurrences21;
    private readonly Scene.SurveyorOriginalLayerVisibility26 _originalLayers26;
    private readonly HashSet<int> _meshIds;
    private SceneryBatch[] _published=Array.Empty<SceneryBatch>();
    private SceneryBatch[] _publishedNight97f11 = [];
    private Dictionary<SurveyorEditorActor, double> _classicSceneryStart98 = new();
    private Dictionary<SurveyorEditorActor, ClassicSceneryDetailInstance98> _classicEditorDetail98 = new();
    private void RequirePublishedScenery97f11()
    {
        if (_published.Any(b => !_scene.SceneryBatches.Contains(b)) ||
            _publishedNight97f11.Any(b => !_scene.NightSceneryBatches.Contains(b)))
            throw new InvalidOperationException("Another owner replaced editor batches.");
    }
    private SurveyorLayerDocument _layers;
    private bool _disposed;
    private long _routeGeneration=-1,_sessionGeneration=-1;
    private string _layersFingerprint="";
    private SurveyorSourcePacket20? _trackSource98;
    private List<TracksideInstance98> _tracksideInstances98 = new();
    private HashSet<SceneryBatch> _tracksideHeadingBatches98 = new();

    private sealed record TracksideInstance98(SceneryBatch Batch,int Slot,SurveyorNativeCoordinate Position,
        uint AuthoredYaw, NativeTracksideHeading98.Orientation PublishedOrientation,
        NativeTrackCoordinate Coordinate, bool FollowGradient);

    private void RefreshTracksideHeading98(SurveyorSourcePacket20 track)
    {
        if (ReferenceEquals(_trackSource98,track)) return;
        var changes = new Dictionary<SceneryBatch,Dictionary<int,Matrix4>>();
        foreach (var slot in _tracksideInstances98)
        {
            var after = NativeTracksideHeading98.ResolveOrientation(track, slot.Coordinate, slot.AuthoredYaw, slot.FollowGradient);
            if (slot.PublishedOrientation == after) continue;
            var beforeFrame = slot.PublishedOrientation.Model(slot.Position);
            var afterFrame = after.Model(slot.Position);
            if (!changes.TryGetValue(slot.Batch,out var entries)) changes.Add(slot.Batch,entries=new());
            entries.Add(slot.Slot,Matrix4.Invert(beforeFrame) * afterFrame);
        }
        var next = changes.Keys.ToHashSet();
        _originalLayers26.RefreshTrackside98(track);
        foreach (var batch in _tracksideHeadingBatches98)
            if (!next.Contains(batch)) batch.SurveyorTracksideMoves98 = null;
        foreach (var (batch,entries) in changes) batch.SurveyorTracksideMoves98 = entries;
        _tracksideHeadingBatches98 = next;
        _trackSource98 = track;
    }
    internal SurveyorEditorScene(Scene scene,SurveyorS1Source route,SurveyorS1Source session,
        SurveyorSceneBindings originalRouteBindings,byte[] sceneOriginalRouteObs,SurveyorLayerDocument layers,SurveyorEditorTerrain terrain,SurveyorJunctionRecovery28? junctionRecovery28=null,
        Func<uint,uint,bool?>? bridgeSplitProof = null, byte[]? originalSessionObs = null,
        IReadOnlyList<Scene.RetainedSurveyorLayerOccurrence98>? retainedLayers = null)
    {
        _scene=scene;_route=route;_session=session;_layers=layers;_terrain=terrain;Context();
        if(!ReferenceEquals(route.Catalog,session.Catalog)||originalRouteBindings.ObsSha256!=NativeBytes.Hash(sceneOriginalRouteObs))throw new InvalidDataException("Editor banks, resource catalog and original Scene source do not match.");
        if (originalSessionObs is null) route.ValidateSceneBridgeDirectionReference98(sceneOriginalRouteObs, bridgeSplitProof);
        else SurveyorS1Source.ValidateLayerMergeObsReference98(route, session, sceneOriginalRouteObs,
            originalSessionObs, bridgeSplitProof);
        // The static Scene is joined to route source metadata. Session actors are
        // appended from the ACTUAL session OBS, never assigned invented sidecars.
        var claimed97=route.Catalog.ClaimedRouteActors97; // build97: the wide catalog decides which originals the editor takes over
        var mapped=originalRouteBindings.Actors.Where(a=>claimed97 is not null?claimed97.Contains(a.Key.Id):a.Actor.Tag==0x6d4f424a&&route.Catalog.Palette.Any(r=>r.Key==a.Actor.Asset)).ToArray();
        var placements=mapped.SelectMany(a=>a.PlacementIndices).ToHashSet();
        _meshIds=route.AdmittedMeshIds.ToHashSet();
        if(_meshIds.Any(id=>id<0||id>=scene.Assets.Meshes.Count))throw new InvalidDataException("Editor geometry absent from actual Scene catalog.");
        if(placements.Any(i=>i<0||i>=scene.Assets.Placements.Count||!_meshIds.Contains(scene.Assets.Placements[i].MeshId)))throw new InvalidDataException("Original placement mapping changed resource identity.");
        var names=_meshIds.Select(i=>scene.Assets.Meshes[i].Name).ToHashSet(StringComparer.Ordinal);
        if(names.Count!=_meshIds.Count&&claimed97 is null)throw new NotSupportedException("Editor catalog mesh names are ambiguous.");
        // Original mapping selects exact registered occurrences, not every use
        // of their shared body mesh. Read-only uses stay in the original batch.
        var claims28=placements.ToDictionary(i=>i,i=>scene.Assets.Placements[i].MeshId);
        if(junctionRecovery28 is not null)
            foreach(var claim28 in junctionRecovery28.SceneClaims28(scene.Assets,originalRouteBindings,sceneOriginalRouteObs,scene.Assets.Placements.Select(p=>p.MeshId).ToArray()))
                if(!claims28.TryAdd(claim28.Key,claim28.Value))throw new InvalidDataException("Two typed editor owners claim one original occurrence.");
        placements=claims28.Keys.ToHashSet();
        _occurrences21=scene.PrepareSurveyorOccurrences21(claims28);
        if(_occurrences21.ClaimedOccurrences!=placements.Count)throw new InvalidDataException("Actual original occurrence coverage differs.");
        _originalLayers26=scene.PrepareSurveyorOriginalLayers26(originalRouteBindings,route,session,_occurrences21,sceneOriginalRouteObs,retainedLayers);
        _originalDrawnScenery98.UnionWith(originalRouteBindings.Actors
            .Where(actor => actor.PlacementIndices.Length > 0).Select(actor => actor.Key.Id));
        if (retainedLayers is not null)
            foreach (var entry in retainedLayers.Where(entry => entry.Occurrence.PlacementIndices.Length > 0))
                (entry.Occurrence.Key.Session ? _originalProfileDrawnScenery98 : _originalDrawnScenery98)
                    .Add(entry.Occurrence.Key.Id);
        scene.SurveyorMissingScenery98 = ReadMissingScenery98;
        if (scene.Assets.LocalAddons98.SceneryNames98.Count > 0 ||
            scene.Assets.LocalAddons98.Trackside.Values.Any(entry => entry.WorldName98 is not null))
            scene.SurveyorWorldSignalNames98 = AppendWorldSignalNames98;
        // Session binds actual current-source terrain before initial publication21.
    }
    private void Context()
    {
        if(_disposed||Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Editor publication requires its live owning Scene thread.");
        if(string.IsNullOrEmpty(GL.GetString(StringName.Version)))throw new InvalidOperationException("Editor publication has no current GL context.");
    }
    internal bool IsCurrent=>!_disposed&&_routeGeneration==_route.Generation&&_sessionGeneration==_session.Generation&&_layersFingerprint==_layers.Fingerprint&&_terrain.IsCurrent;
    internal void RequireCurrent()
    {Context();if(!IsCurrent)throw new InvalidOperationException("Canonical editor source/layers have not completed Scene publication.");}
    internal void Publish(SurveyorLayerDocument layers, SurveyorSourcePacket20 track, bool keepCommittedTerrain = false)
    {
        Context();var route=_route.SceneData;var session=_session.SceneData;
        long routeGeneration=_route.Generation,sessionGeneration=_session.Generation;string fingerprint=layers.Fingerprint;
        if(route.Generation!=routeGeneration||session.Generation!=sessionGeneration)throw new InvalidOperationException("Stale editor CPU scene.");
        if (_routeGeneration==routeGeneration && _sessionGeneration==sessionGeneration &&
            _layersFingerprint==fingerprint)
        {
            RequirePublishedScenery97f11();
            using var update = keepCommittedTerrain ? null : _terrain.Prepare();
            update?.Commit();
            RefreshTracksideHeading98(track);
            return;
        }
        if (_layersFingerprint==fingerprint && ReferenceEquals(_trackSource98,track) && _terrain.IsCurrent &&
            TryPublishPlainPose98(route,session,layers)) return;
        foreach(var resource in _route.Catalog.Palette)resource.ValidateResolved();
        var staged = new List<SceneryBatch>();
        var stagedNight = new List<SceneryBatch>();
        var animations = new List<Scene.EditorAnimation97f11>();
        var starts = new Dictionary<SurveyorEditorActor, double>();
        double elapsed = _scene.SceneryAnimationElapsed97f11;
        using var stagedOwners21=new SurveyorOwnedResources21();
        try
        {
            var originalLayerUpdate26=_originalLayers26.Prepare(layers, track);
            var terrainUpdate = keepCommittedTerrain ? null : _terrain.Prepare();
            if (terrainUpdate is not null) stagedOwners21.Own(terrainUpdate);
            var tracksideSlots = new Dictionary<SurveyorEditorActor,List<(SceneryBatch Batch,int Slot)>>();
            var tracksideInstances = new List<TracksideInstance98>();
            var signalSlots = new Dictionary<SurveyorEditorActor, SurveyorSignalLamps98.Occurrence>();
            var poseSlots = new Dictionary<SurveyorS1Instance,(SceneryBatch Batch,int Slot)>(ReferenceEqualityComparer.Instance);
            var sceneryNameSlots = new List<SceneryNameSlot98>();
            var classicEditorDetail = new Dictionary<SurveyorEditorActor, ClassicSceneryDetailInstance98>();
            var detailMeshes = _scene.Assets.LocalAddons98.ClassicDetailMeshes98;
            var namedActors = new HashSet<SurveyorEditorActor>();
            var sceneryNames = _scene.Assets.LocalAddons98.SceneryNames98;
            var instances=route.Instances.Select(r=>(Session:false,Row:r))
                .Concat(session.Instances.Select(r=>(Session:true,Row:r)))
                .Where(item=>(layers.EffectiveFlags(item.Row.Layer)&4)==0);
            foreach (var group in instances.GroupBy(item => (item.Row.MeshId,item.Row.Night)))
            {
                if(!_meshIds.Contains(group.Key.MeshId))throw new InvalidDataException("Editor resource escaped its admitted Scene mesh owner.");
                var entries=group.ToArray();
                var rows=entries.Select(item=>item.Row).ToArray();
                MeshData mesh=rows[0].Geometry;
                if(!ReferenceEquals(mesh,_scene.Assets.Meshes[group.Key.MeshId])||rows.Any(r=>!ReferenceEquals(r.Geometry,mesh))||mesh.MaterialId<0||mesh.MaterialId>=_scene.Materials.Count)throw new InvalidDataException("Editor sources do not share the real Scene geometry/material catalog.");
                bool stream = _scene.Assets.MapId == NativeRouteContent111.Rosworth;
                var gpu=stagedOwners21.Own(_scene.CreatePlacedSceneryMesh98(group.Key.MeshId,mesh,rows.Length,stream));
                var batch = new SceneryBatch { Mesh=gpu, Material=_scene.Materials[mesh.MaterialId],
                    MeshName=mesh.Name, Models=rows.Select(r=>r.Model).ToArray(),
                    WorldMin=rows.Select(r=>r.Min).ToArray(), WorldMax=rows.Select(r=>r.Max).ToArray() };
                for (int i = 0; i < rows.Length; i++)
                {
                    if (detailMeshes.TryGetValue(group.Key.MeshId, out var detail))
                    {
                        var actor = new SurveyorEditorActor(entries[i].Session, rows[i].ActorId);
                        if (!classicEditorDetail.TryGetValue(actor, out var instance))
                        {
                            int prior = _classicEditorDetail98.TryGetValue(actor, out var previous) &&
                                ReferenceEquals(previous.Detail, detail.Detail) ? previous.Level : ClassicSceneryDetail98.Unselected;
                            classicEditorDetail.Add(actor, instance = new(detail.Detail, prior));
                        }
                        instance.Bind(batch, i, detail.Part);
                    }
                    if (rows[i].Animation97f11 is null && !_route.Catalog.TracksideTemplates97.ContainsKey(rows[i].Resource))
                        poseSlots.Add(rows[i],(batch,i));
                    if (!rows[i].Night && sceneryNames.TryGetValue(rows[i].Resource, out var sceneryStyle) &&
                        (!detailMeshes.TryGetValue(group.Key.MeshId, out var nameBody) || nameBody.Part.NameMount))
                    {
                        var actor = new SurveyorEditorActor(entries[i].Session, rows[i].ActorId);
                        if (namedActors.Add(actor)) sceneryNameSlots.Add(new(actor, sceneryStyle, batch, i));
                    }
                    if (_route.Catalog.TracksideTemplates97.TryGetValue(rows[i].Resource, out var tracksideTemplate))
                    {
                        var key = new SurveyorEditorActor(entries[i].Session,rows[i].ActorId);
                        if (!tracksideSlots.TryGetValue(key,out var slots)) tracksideSlots.Add(key,slots=[]);
                        slots.Add((batch,i));
                        var owner = key.Session ? _session : _route;
                        if (owner.TryTrackside97(key.Id, out var nativeActor, out _))
                        {
                            if (!rows[i].Night && (nativeActor.Tag == SurveyorTrackside97.Signal || tracksideTemplate.PassiveName98 is not null))
                                signalSlots.TryAdd(key, new(key, nativeActor.Asset, batch, i));
                            var actor = owner.TracksideActor97(key.Id);
                            var coordinate = owner.TracksideCoordinate98(key.Id);
                            bool followGradient = tracksideTemplate.FollowGradient98;
                            var orientation = NativeTracksideHeading98.ResolveOrientation(track, coordinate, actor.YawBits, followGradient);
                            var model = rows[i].Model * Matrix4.Invert(SurveyorWideCatalog97.ActorModel(actor)) *
                                orientation.Model(actor.Position);
                            if (rows[i].Animation97f11 is null)
                                tracksideInstances.Add(new(batch, i, actor.Position, actor.YawBits, orientation, coordinate, followGradient));
                            batch.Models[i] = model;
                            (batch.WorldMin[i], batch.WorldMax[i]) = SurveyorWideCatalog97.Bounds(mesh, model);
                        }
                    }
                    if (rows[i].Animation97f11 is { } part)
                    {
                        double start = 0;
                        if (part.Kin98 is { Moving: true })
                        {
                            var actor = new SurveyorEditorActor(entries[i].Session, rows[i].ActorId);
                            start = _classicSceneryStart98.GetValueOrDefault(actor, elapsed);
                            starts.TryAdd(actor, start);
                        }
                        Matrix4 model = part.Draw(rows[i].Model, elapsed - start);
                        animations.Add(new(batch, i, mesh, rows[i].Model, part, start));
                        batch.Models[i] = model;
                        (batch.WorldMin[i], batch.WorldMax[i]) = SurveyorWideCatalog97.Bounds(mesh, model);
                    }
                }
                (group.Key.Night ? stagedNight : staged).Add(batch);
            }
            if(_route.Generation!=routeGeneration||_session.Generation!=sessionGeneration||layers.Fingerprint!=fingerprint)throw new InvalidOperationException("Editor changed during actual GPU preparation.");
            _occurrences21.Verify();
            RequirePublishedScenery97f11();
            var next = _scene.SceneryBatches.Except(_published).Concat(staged).OrderBy(b=>b.Material.Id).ToArray();
            var nextNight = _scene.NightSceneryBatches.Except(_publishedNight97f11).Concat(stagedNight).OrderBy(b=>b.Material.Id).ToArray();
            var prepared = staged.ToArray();
            var preparedNight = stagedNight.ToArray();
            var retired = _published.Concat(_publishedNight97f11).ToArray();
            _scene.SceneryBatches.EnsureCapacity(next.Length);
            _scene.NightSceneryBatches.EnsureCapacity(nextNight.Length);
            terrainUpdate?.Commit();
            _occurrences21.Activate();originalLayerUpdate26.Commit();
            _scene.SceneryBatches.Clear();_scene.SceneryBatches.AddRange(next);
            _scene.NightSceneryBatches.Clear();_scene.NightSceneryBatches.AddRange(nextNight);
            _scene.SurveyorAnimations97f11 = animations;
            _scene.EditorClassicDetails98 = classicEditorDetail.Values.ToArray();
            _classicEditorDetail98 = classicEditorDetail;
            _classicSceneryStart98 = starts;
            _tracksideSlots98 = tracksideSlots;
            _plainPoseSlots98 = poseSlots;
            _sceneryNameSlots98 = sceneryNameSlots;
            _signalSlots98 = signalSlots.Values.ToArray();
            _tracksideInstances98 = tracksideInstances;
            _tracksideHeadingBatches98.Clear();
            _trackSource98 = track;
            _published = prepared;
            _publishedNight97f11 = preparedNight;
            _layers=layers;_layersFingerprint=fingerprint;_routeGeneration=routeGeneration;_sessionGeneration=sessionGeneration;
            stagedOwners21.TransferAll();using var retiredOwners21=new SurveyorOwnedResources21();foreach(var batch in retired)retiredOwners21.Own(batch.Mesh);
        }
        catch(Exception error){stagedOwners21.Abort(error);throw;}
    }
    internal SurveyorEditorHit? Pick(SurveyorWorldRay input,bool includeLocked=false)
        => PickAtView98(input,includeLocked,0,default,null);

    internal SurveyorEditorHit? PickAtView98(SurveyorWorldRay input,bool includeLocked,
        float toleranceSlope,Vector3 viewForward,SurveyorTerrainScene? terrain,float nearDepth = 0)
    {
        RequireCurrent();
        var ray = input.Normalized();
        float clippedDistance = 0;
        if (nearDepth > 0)
        {
            float alongView = Vector3.Dot(ray.Direction, viewForward);
            if (alongView <= 0) return null;
            // The perspective plane is at camera-forward depth. Off-centre rays
            // travel farther to reach it than the ray through the view centre.
            clippedDistance = nearDepth / alongView;
            ray = ray with { Origin = ray.Origin + ray.Direction * clippedDistance };
        }
        var viewExtent = new Vector3(MathF.Abs(viewForward.X), MathF.Abs(viewForward.Y), MathF.Abs(viewForward.Z));
        SurveyorEditorHit? best=null;
        SurveyorEditorActor nearestBounds=default;
        float nearestDistance=float.PositiveInfinity;
        foreach(var bank in new[]{(Session:false,Data:_route.SceneData),(Session:true,Data:_session.SceneData)})
        foreach(var row in bank.Data.Instances)
        {
            byte flags=_layers.EffectiveFlags(row.Layer);if((flags&4)!=0||(!includeLocked&&(flags&2)!=0)||row.Night)continue;
            if (_scene.Assets.LocalAddons98.ClassicDetailMeshes98.TryGetValue(row.MeshId, out var detail) &&
                _classicEditorDetail98.TryGetValue(new(bank.Session, row.ActorId), out var selected) &&
                !detail.Part.Includes(selected.Level)) continue;
            var model = row.Model;
            var bounds = (row.Min, row.Max);
            if (row.Animation97f11 is { } part)
            {
                double start = _classicSceneryStart98.GetValueOrDefault(new SurveyorEditorActor(bank.Session, row.ActorId));
                model = part.Draw(model, _scene.SceneryAnimationElapsed97f11 - start);
                bounds = SurveyorWideCatalog97.Bounds(row.Geometry, model);
            }
            var (min,max)=bounds;
            if (best is null && toleranceSlope>0)
            {
                float viewDepth = Vector3.Dot((min + max) * .5f - input.Origin, viewForward);
                // A box may cross the near plane with its centre behind it. Keep the
                // screen tolerance on its visible portion and skip wholly clipped boxes.
                float farDepth = viewDepth + Vector3.Dot((max - min) * .5f, viewExtent);
                float pad = farDepth >= nearDepth ? MathF.Min(2f, MathF.Max(nearDepth, viewDepth) * toleranceSlope) : 0;
                if (pad>0 && SurveyorWideCatalog97.RayBoxEntry98(ray.Origin,ray.Direction,min,max,pad,out float entry)
                    && entry<nearestDistance)
                {
                    nearestBounds=new(bank.Session,row.ActorId);
                    nearestDistance=entry;
                }
            }
            if(!SurveyorWideCatalog97.RayBoxEntry98(ray.Origin,ray.Direction,min,max,.05f,out float exactEntry)
                || exactEntry> (best?.Distance ?? float.PositiveInfinity))continue;
            var inverse=Matrix4.Invert(model);var origin=Vector3.TransformPosition(ray.Origin,inverse);var direction=Vector3.TransformVector(ray.Direction,inverse);var mesh=row.Geometry;
            Vector3 Vertex(uint vertex){int p=checked((int)vertex*MeshData.VertexStrideFloats);return new(mesh.Vertices[p],mesh.Vertices[p+1],mesh.Vertices[p+2]);}
            for(int i=0;i<mesh.Indices.Length;i+=3)
            {
                var a=Vertex(mesh.Indices[i]);var ab=Vertex(mesh.Indices[i+1])-a;var ac=Vertex(mesh.Indices[i+2])-a;var cross=Vector3.Cross(direction,ac);float determinant=Vector3.Dot(ab,cross);if(MathF.Abs(determinant)<1e-8f)continue;
                float inverseDet=1/determinant;var offset=origin-a;float u=Vector3.Dot(offset,cross)*inverseDet;if(u<0||u>1)continue;
                var q=Vector3.Cross(offset,ab);float v=Vector3.Dot(direction,q)*inverseDet;if(v<0||u+v>1)continue;
                float distance=Vector3.Dot(ac,q)*inverseDet;if(distance>=0&&(best is null||distance<best.Distance))best=new(new(bank.Session,row.ActorId),distance,ray.Origin+ray.Direction*distance);
            }
        }
        if (best is not null) return best with { Distance = best.Distance + clippedDistance };
        if (!float.IsFinite(nearestDistance)) return null;
        if (terrain?.Pick(ray) is { } ground && ground.Distance<nearestDistance) return null;
        return new(nearestBounds, nearestDistance + clippedDistance, ray.Origin + ray.Direction * nearestDistance);
    }
    public void Dispose()
    {
        if(_disposed)return;Context();
        try
        {
            RequirePublishedScenery97f11();
            _occurrences21.Verify();
            var next=_scene.SceneryBatches.Except(_published).OrderBy(b=>b.Material.Id).ToArray();_scene.SceneryBatches.EnsureCapacity(next.Length);
            EndTracksidePreview98();
            _originalLayers26.Dispose();_occurrences21.Dispose();
            _scene.SceneryBatches.Clear();_scene.SceneryBatches.AddRange(next);
            foreach (var batch in _publishedNight97f11) _scene.NightSceneryBatches.Remove(batch);
            _scene.SurveyorAnimations97f11 = [];
            _scene.EditorClassicDetails98 = [];
            _classicEditorDetail98.Clear();
            using var retired=new SurveyorOwnedResources21();
            foreach(var batch in _published.Concat(_publishedNight97f11)) retired.Own(batch.Mesh);
            _published = [];
            _publishedNight97f11 = [];
            // Terrain is borrowed here. Session owns and retires it separately,
            // even when this independent scenery retirement fails.
        }
        finally
        {
            if (ReferenceEquals(_scene.SurveyorWorldSignalNames98?.Target, this)) _scene.SurveyorWorldSignalNames98 = null;
            if (ReferenceEquals(_scene.SurveyorMissingScenery98?.Target, this)) _scene.SurveyorMissingScenery98 = null;
            _plainPoseSlots98.Clear();
            _disposed=true;
        }
    }

}
#endif
