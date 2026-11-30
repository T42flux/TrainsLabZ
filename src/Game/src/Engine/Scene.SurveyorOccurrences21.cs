#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    internal sealed record SurveyorOccurrence21(int Placement,SceneryBatch Batch,int Slot,MeshData Mesh,bool Night,bool Animated);
    private readonly Dictionary<int,SurveyorOccurrence21> _surveyorOccurrences21=new();
    private bool _surveyorOccurrencesSealed21;
    private SurveyorOccurrenceClaims21? _surveyorOccurrenceOwner21;
    private void RegisterSurveyorOccurrence21(int placement,SceneryBatch batch,int slot,MeshData mesh,bool night,bool animated)
    {
        if(_surveyorOccurrencesSealed21||placement<0||placement>=Assets.Placements.Count||slot<0||slot>=batch.Count||
            !ReferenceEquals(Assets.Meshes[Assets.Placements[placement].MeshId],mesh)||batch.MeshName!=mesh.Name||
            !_surveyorOccurrences21.TryAdd(placement,new(placement,batch,slot,mesh,night,animated)))
            throw new InvalidDataException("Actual Scene placement occurrence is missing, duplicate or from another source mesh.");
    }
    private void SealSurveyorOccurrences21()
    {
        if(_surveyorOccurrencesSealed21||_surveyorOccurrences21.Count!=Assets.Placements.Count)
            throw new InvalidDataException("Actual day/night/crossing Scene occurrence registration is incomplete.");
        _surveyorOccurrencesSealed21=true;
    }
    internal SurveyorOccurrenceClaims21 PrepareSurveyorOccurrences21(IReadOnlyDictionary<int,int> actualPlacementMeshes)
        =>new(this,actualPlacementMeshes);

    /// <summary>One exact original occurrence namespace replaced by current editor
    /// instances. Unclaimed occurrences keep their ORIGINAL batch/slot/animation
    /// lifetime even when sharing the same catalog mesh with an edited actor.</summary>
    internal sealed class SurveyorOccurrenceClaims21 : IDisposable
    {
        private readonly Scene _scene;
        private readonly int _thread=Environment.CurrentManagedThreadId;
        private readonly Dictionary<SceneryBatch,bool[]> _masks=new();
        private bool _active,_disposed;
        internal IReadOnlyList<SceneryBatch> Batches=>_masks.Keys.ToArray();
        internal int ClaimedOccurrences=>_masks.Values.Sum(mask=>mask.Count(v=>v));
        internal bool Replaces26(int placement)
        {
            Verify();return _scene._surveyorOccurrences21.TryGetValue(placement,out var occurrence)&&
                _masks.TryGetValue(occurrence.Batch,out var mask)&&mask[occurrence.Slot];
        }
        internal int PreservedSharedOccurrences=>_masks.Sum(p=>p.Value.Count(v=>!v));
        internal SurveyorOccurrenceClaims21(Scene scene,IReadOnlyDictionary<int,int> actualPlacementMeshes)
        {
            _scene=scene;
            if(!scene._surveyorOccurrencesSealed21||scene.SurveyorScenery is not null||scene._surveyorOccurrenceOwner21 is not null)
                throw new InvalidOperationException("The completed Scene does not have an exclusive editor occurrence namespace.");
            foreach(var requested in actualPlacementMeshes)
            {
                if(!scene._surveyorOccurrences21.TryGetValue(requested.Key,out var occurrence)||
                    requested.Value<0||requested.Value>=scene.Assets.Meshes.Count||!ReferenceEquals(scene.Assets.Meshes[requested.Value],occurrence.Mesh)||
                    !(occurrence.Night ? scene.NightSceneryBatches : scene.SceneryBatches).Contains(occurrence.Batch))
                    throw new InvalidDataException("Editable original placement lacks its actual Scene occurrence: "+requested.Key);
                if(!_masks.TryGetValue(occurrence.Batch,out var mask))_masks.Add(occurrence.Batch,mask=new bool[occurrence.Batch.Count]);
                if(mask[occurrence.Slot])throw new InvalidDataException("Two original placements claim one actual Scene slot.");
                mask[occurrence.Slot]=true;
            }
            if(ClaimedOccurrences!=actualPlacementMeshes.Count)throw new InvalidDataException("Original editor occurrence coverage differs.");
            Verify();
        }
        internal void Verify()
        {
            if(_disposed||Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Live editor occurrence owner thread required.");
            if(_scene._surveyorOccurrenceOwner21 is not null&&!ReferenceEquals(_scene._surveyorOccurrenceOwner21,this))throw new InvalidOperationException("Another owner replaced the original occurrence namespace.");
            foreach(var pair in _masks)
            {
                if((!_scene.SceneryBatches.Contains(pair.Key) && !_scene.NightSceneryBatches.Contains(pair.Key))||pair.Key.Count!=pair.Value.Length||
                    (_active?!ReferenceEquals(pair.Key.SurveyorReplacedSlots21,pair.Value):pair.Key.SurveyorReplacedSlots21 is not null))
                    throw new InvalidOperationException("Actual original Scene occurrence batch/claim changed outside its editor owner.");
            }
        }
        internal void Activate()
        {
            Verify();if(_active)return;
            foreach(var pair in _masks)pair.Key.SurveyorReplacedSlots21=pair.Value;
            _scene._surveyorOccurrenceOwner21=this;_active=true;
        }
        public void Dispose()
        {
            if(_disposed)return;Verify();
            foreach(var pair in _masks)pair.Key.SurveyorReplacedSlots21=null;
            if(ReferenceEquals(_scene._surveyorOccurrenceOwner21,this))_scene._surveyorOccurrenceOwner21=null;
            _active=false;_disposed=true;
        }
    }
}
#endif
