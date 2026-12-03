#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.Backend20;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Backend25;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.LayerIntegration;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.SceneIntegration;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    private SurveyorOriginalLayerVisibility26? _surveyorOriginalLayerOwner26;

    private Dictionary<int,Vector3>? _stockSignalTranslations98;

    private Dictionary<int,Vector3>? StockSignalTranslations98(TrainzLab.Assets.SceneAssets assets)
    {
        if (assets.NativeRemainingPlan93 is not null || assets.MapId != "outback-australia")
            return null;

        string directory = NativeEffectiveMetadata93.DirectoryFor(assets);
        using var source = System.Text.Json.JsonDocument.Parse(
            NativeEffectiveMetadata93.Read(assets, directory, "source_attachments.json"));
        var translations = new Dictionary<int,Vector3>();
        foreach (var row in source.RootElement.GetProperty("instances").EnumerateArray())
        {
            if (row.GetProperty("tag").GetString() != "bOgs") continue;
            int recordOffset = row.GetProperty("recordOffset").GetInt32();
            string? kuid = row.GetProperty("kuid").GetString();
            if ((recordOffset,kuid) is not ((47303,"-1:100630") or (48901,"-12:3456"))) continue;

            var saved = row.GetProperty("position");
            var baked = row.GetProperty("resolvedPosition");
            var difference = new Vector3(saved[0].GetSingle() - baked[0].GetSingle(),
                saved[1].GetSingle() - baked[1].GetSingle(), saved[2].GetSingle() - baked[2].GetSingle());
            foreach (var index in row.GetProperty("placementIndices").EnumerateArray())
                translations.Add(index.GetInt32(),difference);
        }
        return translations;
    }
    internal SurveyorOriginalLayerVisibility26 PrepareSurveyorOriginalLayers26(
        SurveyorSceneBindings originalBindings,SurveyorS1Source currentRoute,SurveyorS1Source currentProfile,
        SurveyorOccurrenceClaims21 claims,byte[] originalObs,
        IReadOnlyList<RetainedSurveyorLayerOccurrence98>? retainedLayers = null)
        =>new(this,originalBindings,currentRoute,currentProfile,claims,originalObs,retainedLayers);

    internal sealed record RetainedSurveyorLayerOccurrence98(SurveyorLayerOccurrence26 Occurrence, byte Layer);

    /// <summary>Current native layer visibility for exact original Scene slots.
    /// Does not replace geometry or own animation/FX/audio lifetime. All original
    /// identity joins are source sidecars, never positions, names or mesh-wide rules.</summary>
    internal sealed class SurveyorOriginalLayerVisibility26 : IDisposable
    {
        private readonly int _thread=Environment.CurrentManagedThreadId;
        private readonly Scene _scene;
        private readonly SurveyorS1Source _source, _profile;
        private readonly SurveyorOccurrenceClaims21 _claims;
        private readonly SurveyorLayerOccurrence26[] _bindings;
        private readonly IReadOnlyDictionary<uint, byte> _retainedLayers98;
        private readonly SceneryBatch[] _batches;
        private readonly Dictionary<uint, (TracksidePose98 Pose, (SceneryBatch Batch, int Slot, int Placement)[] Slots,
            bool FollowGradient)> _trackside98 = new();
        private readonly Dictionary<uint, NativeTracksideHeading98.Orientation> _initialHeadings98 = new();
        private Dictionary<uint,TracksidePose98> _currentTrackside98 = new();
        private IReadOnlyDictionary<int,Matrix4>? _donorFrames98;
        internal IReadOnlyList<Surveyor.EditorIntegration.SurveyorSignalLamps98.Occurrence> SignalLampSlots98 { get; }
        internal List<(uint Actor, TracksideWorldName98 Style, int Placement)> SceneryNameSlots98 { get; } = [];

        internal readonly record struct TracksidePose98(SurveyorNativeCoordinate Position,uint Yaw,NativeTrackCoordinate Coordinate);

        internal (SceneryBatch Batch,int Slot)[] TracksideSlots98(uint id)
            => _trackside98.TryGetValue(id,out var entry) ? entry.Slots.Select(slot => (slot.Batch, slot.Slot)).ToArray() : [];
        private Dictionary<SceneryBatch,bool[]?> _published=new();
        private bool _active,_disposed;
        internal SurveyorOriginalLayerVisibility26(Scene scene,SurveyorSceneBindings bindings,
            SurveyorS1Source source,SurveyorS1Source profile,SurveyorOccurrenceClaims21 claims,byte[] originalObs,
            IReadOnlyList<RetainedSurveyorLayerOccurrence98>? retainedLayers)
        {
            _scene=scene;_source=source;_profile=profile;_claims=claims;
            if(!scene._surveyorOccurrencesSealed21||scene._surveyorOriginalLayerOwner26 is not null)
                throw new InvalidOperationException("Original Scene layers already have an owner or lack sealed occurrences.");
            var original = bindings.LayerOccurrences26;
            var retained = retainedLayers ?? Array.Empty<RetainedSurveyorLayerOccurrence98>();
            _retainedLayers98 = retained.ToDictionary(row => row.Occurrence.Key.Id, row => row.Layer);
            if (original.Any(row => _retainedLayers98.ContainsKey(row.Key.Id)))
                throw new InvalidDataException("An original actor is registered with two layer owners.");
            _bindings=original.Concat(retained.Select(row => row.Occurrence)).ToArray();
            var placed=new HashSet<int>();
            foreach(var binding in _bindings)
            {
                if(binding.Key.Session)throw new NotSupportedException("The actual original Scene mapping belongs to the route source.");
                foreach(int index in binding.PlacementIndices)
                    if(!placed.Add(index)||!scene._surveyorOccurrences21.ContainsKey(index))
                        throw new InvalidDataException("Missing/duplicate original layer placement occurrence: "+index);
            }
            if(placed.Count!=scene._surveyorOccurrences21.Count)
                throw new InvalidDataException("Original layer mapping does not cover every actual day/night/animated Scene occurrence.");
            _batches=scene._surveyorOccurrences21.Values.Select(r=>r.Batch).Distinct().ToArray();
            var authored = new SurveyorNativeRecords(originalObs,0,9).Records.ToDictionary(row=>row.Id);
            var lampSlots = new List<Surveyor.EditorIntegration.SurveyorSignalLamps98.Occurrence>();
            foreach (var binding in _bindings)
            {
                if (!authored.TryGetValue(binding.Key.Id,out var row) ||
                    !TryTracksidePose98(originalObs, row, out var pose)) continue;
                var slots = binding.PlacementIndices.Select(i =>
                {
                    var occurrence = scene._surveyorOccurrences21[i];
                    return (occurrence.Batch, occurrence.Slot, i);
                }).ToArray();
                bool followGradient = scene.Assets.LocalAddons98.Trackside.TryGetValue(row.Asset, out var installed) &&
                    installed.Template.FollowGradient98;
                _trackside98.Add(binding.Key.Id, (pose, slots, followGradient));
                if (slots.Length > 0 && (row.Tag == SurveyorTrackside97.Signal || installed?.Template.PassiveName98 is not null))
                    lampSlots.Add(new(new(binding.Key.Session, binding.Key.Id), row.Asset, slots[0].Batch, slots[0].Slot));
            }
            SignalLampSlots98 = lampSlots.AsReadOnly();
            var names = scene.Assets.LocalAddons98.SceneryNames98;
            if (names.Count > 0)
                foreach (var binding in _bindings)
                    if (binding.Tag == ClassicSceneryActorNames98.MapObject && binding.PlacementIndices.Length > 0 &&
                        names.TryGetValue(binding.Asset, out var style))
                    {
                        int placement = scene.ClassicNamePlacement98(binding.PlacementIndices);
                        if (placement >= 0) SceneryNameSlots98.Add((binding.Key.Id, style, placement));
                    }
            if(_batches.Any(b=>b.SurveyorOriginalHiddenSlots26 is not null))
                throw new InvalidOperationException("Another owner has original Scene layer masks.");
            Verify();
        }
        private void Verify()
        {
            if(_disposed||Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Live original-layer owner thread required.");
            _claims.Verify();
            if(_scene._surveyorOriginalLayerOwner26 is not null&&!ReferenceEquals(_scene._surveyorOriginalLayerOwner26,this))
                throw new InvalidOperationException("Another editor owns original Scene layer visibility.");
            foreach(var batch in _batches)
            {
                if(!_scene.SceneryBatches.Contains(batch)&&!_scene.NightSceneryBatches.Contains(batch))
                    throw new InvalidOperationException("Original Scene layer batch retired outside its owner.");
                bool[]? expected=_active?_published[batch]:null;
                if(!ReferenceEquals(batch.SurveyorOriginalHiddenSlots26,expected))
                    throw new InvalidOperationException("Original Scene layer mask changed outside its owner.");
            }
        }
        internal Prepared Prepare(SurveyorLayerDocument layers, SurveyorSourcePacket20 track)
        {
            Verify();long generation=_source.Generation, profileGeneration=_profile.Generation;
            string fingerprint=layers.Fingerprint;
            byte[] currentObs = _source.Snapshot().Encode();
            var references=SurveyorObsLayerAuthority25.ReadAll(currentObs).ToDictionary(r=>r.Id);
            var poses = new Dictionary<uint,TracksidePose98>();
            foreach (var row in new SurveyorNativeRecords(currentObs,0,9).Records)
            {
                if (_trackside98.ContainsKey(row.Id) && TryTracksidePose98(currentObs, row, out var pose))
                    poses.Add(row.Id, pose);
            }
            if (_bindings.Any(binding => !references.ContainsKey(binding.Key.Id)))
            {
                byte[] profileObs = _profile.Snapshot().Encode();
                var profileRows = SurveyorObsLayerAuthority25.ReadAll(profileObs).ToDictionary(row => row.Id);
                var profileRecords = new SurveyorNativeRecords(profileObs,0,9).Records.ToDictionary(row => row.Id);
                foreach (var binding in _bindings)
                {
                    uint id = binding.Key.Id;
                    if (references.ContainsKey(id) || !profileRows.TryGetValue(id, out var current) ||
                        current.Layer < 128 || current.Asset != binding.Asset || current.Tag != binding.Tag) continue;
                    references.Add(id,current);
                    if (_trackside98.ContainsKey(id) && TryTracksidePose98(profileObs,
                        profileRecords[id], out var pose))
                        poses.Add(id,pose);
                }
            }
            var moves = TracksideMoves98(track,poses);
            var masks=_batches.ToDictionary(b=>b,b=>new bool[b.Count]);
            foreach(var binding in _bindings)
            {
                bool hidden;
                if (binding.Tag == 0x6a6e4f62 && _source.WasDirectStockJunctionRetired98(binding.Key.Id))
                    hidden=true;
                else if(references.TryGetValue(binding.Key.Id,out var current))
                {
                    if(current.Asset!=binding.Asset||current.Tag!=binding.Tag)
                        throw new InvalidDataException("Original Scene layer actor changed native tag/full resource identity.");
                    hidden=(layers.EffectiveFlags(current.Layer)&4)!=0;
                }
                else if (_retainedLayers98.TryGetValue(binding.Key.Id, out byte retainedLayer))
                    hidden = (layers.EffectiveFlags(retainedLayer)&4)!=0;
                else
                {
                    // Typed trackside deletion keeps original batch ownership but masks its slots.
                    if(!Surveyor.ManagedS1.SurveyorTrackside97.IsTrackside(binding.Tag) &&
                       !(binding.Tag == 0x6a6e4f62 && _source.WasSplicedJunctionRetired98(binding.Key.Id)) &&
                       binding.PlacementIndices.Any(i=>!_claims.Replaces26(i)))
                        throw new InvalidDataException("Unowned original Scene actor disappeared from current native source.");
                    hidden=true;
                }
                foreach(int index in binding.PlacementIndices)
                {
                    var occurrence=_scene._surveyorOccurrences21[index];
                    if(occurrence.Slot<0||occurrence.Slot>=occurrence.Batch.Count)
                        throw new InvalidOperationException("Original layer occurrence slot changed outside its owner.");
                    masks[occurrence.Batch][occurrence.Slot]=hidden;
                }
            }
            var prepared=masks.ToDictionary(p=>p.Key,p=>p.Value.Any(v=>v)?p.Value:(bool[]?)null);
            return new(this,layers,generation,profileGeneration,fingerprint,prepared,moves,poses);
        }

        private static bool TryTracksidePose98(byte[] obs, SurveyorNativeRecord row, out TracksidePose98 pose)
        {
            if (SurveyorS1Source.TryReadStockJunctionMotion98(obs,row,out var stock,out var stockCoordinate))
            {
                pose = new(stock.Position,stock.YawBits,stockCoordinate);
                return true;
            }
            if (SurveyorS1Source.TryBridgeJunctionAttachment98(obs, row, out int anchor, out int coordinate))
            {
                var c = new NativeTrackCoordinate(NativeBytes.I32(obs, coordinate + 4),
                    NativeBytes.F32(obs, coordinate + 8), NativeBytes.U32(obs, coordinate + 12) != 0);
                pose = new(SurveyorNativeCoordinate.Read(obs, anchor + 1), NativeBytes.U32(obs, anchor + 17), c);
                return true;
            }
            if (SurveyorTrackside97.IsTrackside(row.Tag) &&
                SurveyorTrackside97.TryPose(obs, row, out var position, out uint yaw, out _, out _, out _) &&
                SurveyorTrackside97.TryLayout(obs, row, out var layout))
            {
                var c = SurveyorTrackside97.Coordinate(obs, layout);
                pose = new(position, yaw, new(c.Handle, c.Distance, c.Forward));
                return true;
            }
            pose = default;
            return false;
        }

        private Dictionary<SceneryBatch,Dictionary<int,Matrix4>> TracksideMoves98(SurveyorSourcePacket20 track,
            Dictionary<uint,TracksidePose98> poses)
        {
            // This initial rail heading detects geometry-only edits. The source
            // placement frame below describes the transform actually baked into each slot.
            if (_initialHeadings98.Count == 0)
                foreach (var entry in _trackside98)
                {
                    var pose = entry.Value.Pose;
                    _initialHeadings98.Add(entry.Key, NativeTracksideHeading98.ResolveOrientation(
                        track, pose.Coordinate, pose.Yaw, entry.Value.FollowGradient));
                }

            var moves = new Dictionary<SceneryBatch,Dictionary<int,Matrix4>>();
            foreach (var (id,pose) in poses)
            {
                var old = _trackside98[id];
                var beforeHeading = _initialHeadings98[id];
                var afterHeading = NativeTracksideHeading98.ResolveOrientation(track, pose.Coordinate, pose.Yaw, old.FollowGradient);
                if (old.Pose == pose && beforeHeading == afterHeading) continue;

                _donorFrames98 ??= NativeTracksideHeading98.SourcePlacementFrames(_scene.Assets);
                var after = afterHeading.Model(pose.Position);
                foreach (var slot in old.Slots)
                {
                    if (!moves.TryGetValue(slot.Batch,out var slots)) moves.Add(slot.Batch,slots=new());
                    if (!_donorFrames98.TryGetValue(slot.Placement,out var before))
                        before = beforeHeading.Model(old.Pose.Position);
                    else if (_scene._stockSignalTranslations98?.TryGetValue(slot.Placement,out var stockTranslation) == true)
                        before *= Matrix4.CreateTranslation(stockTranslation);
                    slots.Add(slot.Slot,Matrix4.Invert(before) * after);
                }
            }
            return moves;
        }

        internal void RefreshTrackside98(SurveyorSourcePacket20 track)
        {
            Verify();
            var moves = TracksideMoves98(track,_currentTrackside98);
            foreach (var batch in _batches)
                batch.SurveyorTracksideMoves98 = moves.GetValueOrDefault(batch);
        }

        internal sealed class Prepared
        {
            private readonly SurveyorOriginalLayerVisibility26 _owner;
            private readonly SurveyorLayerDocument _layers;
            private readonly long _generation, _profileGeneration;
            private readonly string _fingerprint;
            private readonly Dictionary<SceneryBatch,bool[]?> _masks;
            private readonly Dictionary<SceneryBatch,Dictionary<int,Matrix4>> _moves;
            private readonly Dictionary<uint,TracksidePose98> _poses;
            private bool _committed;
            internal Prepared(SurveyorOriginalLayerVisibility26 owner,SurveyorLayerDocument layers,long generation,
                long profileGeneration, string fingerprint,Dictionary<SceneryBatch,bool[]?> masks,Dictionary<SceneryBatch,Dictionary<int,Matrix4>> moves,
                Dictionary<uint,TracksidePose98> poses)
            {_owner=owner;_layers=layers;_generation=generation;_profileGeneration=profileGeneration;_fingerprint=fingerprint;_masks=masks;_moves=moves;_poses=poses;}
            internal void Commit()
            {
                if(_committed)throw new InvalidOperationException("Original-layer visibility publication already committed.");
                _owner.Verify();
                if(_owner._source.Generation!=_generation||_owner._profile.Generation!=_profileGeneration||_layers.Fingerprint!=_fingerprint)
                    throw new InvalidOperationException("Original-layer visibility source changed during preparation.");
                // Every validation/allocation precedes this nonthrowing store set.
                foreach(var pair in _masks)
                {
                    pair.Key.SurveyorOriginalHiddenSlots26=pair.Value;
                    pair.Key.SurveyorTracksideMoves98=_moves.GetValueOrDefault(pair.Key);
                }
                _owner._currentTrackside98=_poses;
                _owner._published=_masks;_owner._scene._surveyorOriginalLayerOwner26=_owner;
                _owner._active=true;_committed=true;
            }
        }
        public void Dispose()
        {
            if(_disposed)return;Verify();
            foreach(var batch in _batches)
            {
                batch.SurveyorOriginalHiddenSlots26=null;
                batch.SurveyorTracksideMoves98=null;
            }
            if(ReferenceEquals(_scene._surveyorOriginalLayerOwner26,this))_scene._surveyorOriginalLayerOwner26=null;
            _published.Clear();_active=false;_disposed=true;
        }
    }
}
#endif
