using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.SceneIntegration;

public readonly record struct SurveyorActorKey(bool Session,uint Id);
public sealed record SurveyorSceneActorBinding(SurveyorActorKey Key,SurveyorNativeActor Actor,int[] PlacementIndices);
#if TRAINZLAB_SURVEYOR_90S1
public sealed record SurveyorLayerOccurrence26(SurveyorActorKey Key,uint Tag,SurveyorNativeKuid Asset,int[] PlacementIndices);
#endif

/// <summary>Explicit join of ORIGINAL OBS stable IDs/resource keys and source
/// placement metadata. No nearest-position, name, mesh-index or GUID identity
/// inference. Unsupported actor payloads stay unbound with exact diagnostics.</summary>
public sealed class SurveyorSceneBindings
{
    public string ObsSha256 {get;}
    public string MappingSha256 {get;}
    private readonly Dictionary<SurveyorActorKey,SurveyorSceneActorBinding> _actors;
    private readonly Dictionary<int,SurveyorActorKey> _placements;
    private readonly byte[] _originalObs;
#if TRAINZLAB_SURVEYOR_90S1
    private readonly List<SurveyorLayerOccurrence26> _layerOccurrences26=new();
    public IReadOnlyList<SurveyorLayerOccurrence26> LayerOccurrences26=>_layerOccurrences26.Select(r=>r with{PlacementIndices=(int[])r.PlacementIndices.Clone()}).ToArray();
#endif
    private static SurveyorSceneActorBinding Copy(SurveyorSceneActorBinding a)=>a with{Actor=a.Actor with{TypeSpecificBytes=(byte[])a.Actor.TypeSpecificBytes.Clone()},PlacementIndices=(int[])a.PlacementIndices.Clone()};
    public IReadOnlyList<SurveyorSceneActorBinding> Actors=>_actors.Values.Select(Copy).ToArray();
    public IReadOnlyList<string> Unsupported {get;}
    public static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    public SurveyorSceneBindings(byte[] originalObs,byte[] sourceMapping,string obsSha256,string mappingSha256,bool session=false)
    {
        ObsSha256=Hash(originalObs);MappingSha256=Hash(sourceMapping);_originalObs=(byte[])originalObs.Clone();
        if(!string.Equals(ObsSha256,obsSha256,StringComparison.OrdinalIgnoreCase)||!string.Equals(MappingSha256,mappingSha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Original OBS/source-mapping fingerprint mismatch.");
        var original=new SurveyorNativeRecords(originalObs,0,9);if(original.EndOffset!=originalObs.Length)throw new InvalidDataException("Original OBS has unadmitted trailing structures.");
        var records=original.Records.ToDictionary(r=>r.Id);_actors=new();_placements=new();var unsupported=new List<string>();var seen=new HashSet<uint>();
#if TRAINZLAB_SURVEYOR_90S1
        var originalLayers26=TrainzLab.Engine.Surveyor.Backend25.SurveyorObsLayerAuthority25.ReadAll(originalObs).ToDictionary(r=>r.Id);
        var originalPlacements26=new HashSet<int>();
#endif
        using var doc=JsonDocument.Parse(sourceMapping);
        if(doc.RootElement.GetProperty("schema").GetString()!="source-scenery/1")throw new InvalidDataException("Unknown original source placement mapping.");
        foreach(var row in doc.RootElement.GetProperty("records").EnumerateArray())
        {
            uint id=row.GetProperty("recordId").GetUInt32();if(!seen.Add(id)||!records.TryGetValue(id,out var record))throw new InvalidDataException("Source placement maps a missing/duplicate original actor.");
            byte[] tag=BitConverter.GetBytes(record.Tag);string tagText=Encoding.ASCII.GetString(tag);
            // source_scenery/1 records the ORIGINAL signed packed user word
            // (build_v2_assets.py <Ii), including builtin -3/-12, not a guessed
            // sign interpretation of only its25-bit user portion. Preserve the
            // complete wire key/version while checking this exact sidecar ABI.
            string key=$"{unchecked((int)record.Asset.PackedUser)}:{record.Asset.Content}";
            if(row.GetProperty("recordOffset").GetInt32()!=record.Offset+4||row.GetProperty("tag").GetString()!=tagText||row.GetProperty("kuid").GetString()!=key)throw new InvalidDataException($"Source placement actor {id} tag/offset/KUID disagrees with original OBS ({key}).");
            int[] indices=row.GetProperty("placementIndices").EnumerateArray().Select(p=>p.GetInt32()).ToArray();
            if(indices.Any(i=>i<0)||indices.Distinct().Count()!=indices.Length)throw new InvalidDataException("Invalid source placement index list.");
#if TRAINZLAB_SURVEYOR_90S1
            var reference26=originalLayers26[id];
            if(reference26.Asset!=record.Asset||reference26.Tag!=record.Tag)throw new InvalidDataException("Original layer/placement identity mismatch.");
            foreach(int index26 in indices)if(!originalPlacements26.Add(index26))throw new InvalidDataException("Original layer placement maps two actors to one occurrence.");
            if(indices.Length>0)_layerOccurrences26.Add(new(new(session,id),record.Tag,record.Asset,(int[])indices.Clone()));
#endif
            SurveyorNativeActor actor;
            try{actor=original.ReadActor(id);}catch(NotSupportedException e){unsupported.Add($"actor {id}, tag {tagText}: {e.Message}");continue;}
            if(indices.Length==0){unsupported.Add($"actor {id}: no admitted mesh placements");continue;}
            var actorKey=new SurveyorActorKey(session,id);_actors.Add(actorKey,new(actorKey,actor,indices));
            foreach(int index in indices)if(!_placements.TryAdd(index,actorKey))throw new InvalidDataException("One mesh occurrence is mapped to two original actors.");
        }
        Unsupported=unsupported.ToArray();
    }
    public bool TryActor(int placementIndex,out SurveyorActorKey actor)=>_placements.TryGetValue(placementIndex,out actor);
    /// <summary>Admit reload of original-format POSE edits against the original
    /// geometry cohort. Restore ONLY proven pose fields in a scratch container;
    /// every other byte (IDs/class/resource/names/scripts/tails) must match.
    /// This is not arbitrary subclass/create/delete/native-reader admission.</summary>
    public void ValidateCompatiblePoseObjects(SurveyorNativeRecords editedObjects)
    {
        var restored=new SurveyorNativeRecords(editedObjects.Encode(),0,9);
        foreach(var binding in _actors.Values)
            restored.SetActorPose(binding.Key.Id,binding.Actor.Position,binding.Actor.YawBits,binding.Actor.Layer);
        if(!restored.Encode().AsSpan().SequenceEqual(_originalObs))throw new InvalidDataException("Saved original OBS changes more than admitted pose fields; source identity/opaque payloads are not guessed.");
    }
    public SurveyorSceneActorBinding Actor(SurveyorActorKey key)
    {return Copy(_actors[key]);}
}
