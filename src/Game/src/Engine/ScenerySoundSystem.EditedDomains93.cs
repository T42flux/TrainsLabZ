using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class ScenerySoundSystem
{
    private NativeRemainingScenePlan93? _editedDomainPlan93;
    private readonly Dictionary<NativeDomainKey93,Instance> _editedDomainSounds93=new();
    private readonly Dictionary<string,Instance> _editedDomainAliases93=new(StringComparer.Ordinal);
    private readonly Dictionary<int,Instance> _editedDomainJunctions93=new();
    private readonly HashSet<Instance> _editedDomainHiddenSounds93=new();
    public string? OriginalEditedDomainCatalogue93 {get;private set;}

    /// <summary>Cold-source adoption, before the first sound tick or saved voice
    /// restoration. Existing original samples/groups are reused with their actual
    /// logical native receiver; the original catalogue hash remains provenance.</summary>
    public void AdoptEditedDomains93(NativeRemainingScenePlan93 plan,byte[]? actualOriginalCatalogue93=null)
    {
        if(_editedDomainPlan93 is not null||_editedDomainSounds93.Count!=0||_editedDomainAliases93.Count!=0||_editedDomainHiddenSounds93.Count!=0||_sourceAssets?.NativeRemainingPlan93!=plan||_clock!=0||_admitted.Count!=0||_events.Count!=0||_voiceRecipes.Count!=0)throw new InvalidOperationException("Edited sound source adoption must precede sound ticking/continuation and use this exact actual scene.");
        var actualAssets=_sourceAssets!;
        byte[] original=actualOriginalCatalogue93??File.ReadAllBytes(Path.Combine(actualAssets.AssetsDir,"sounds","scenery",NativeRouteContent111.SceneryFile(actualAssets.MapId)));
        var proof=new NativeEditedSoundSource93(plan,actualAssets.MapId,original,actualAssets);
        if(proof.OriginalCatalogueHash!=_catalogSha256)throw new InvalidDataException("Edited sound adoption did not receive the actual originally loaded catalogue bytes.");
        var previous=_instances.ToDictionary(i=>i.Key,StringComparer.Ordinal);
        if(previous.Values.Any(i=>i.OriginalRow26 is null))throw new InvalidDataException("Cold edited sound adoption encountered an unaccounted dynamic owner.");
        var staged=new Dictionary<string,Instance>(StringComparer.Ordinal);var rows=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
        foreach(var expected in proof.Owners.Values)
        {
            if(!_assets.TryGetValue(expected.Kuid,out var asset)||asset.Kind=="mocrossing")throw new InvalidDataException("Actual loaded sound groups differ from the proven logical source.");
            var instance=previous.GetValueOrDefault(expected.Key)??NewInstance(asset,expected.Key,expected.Position,expected.PlacementIndices.ToArray());
            if(instance.Asset.Kuid!=expected.Kuid)throw new InvalidDataException("Actual retained sound owner has another source resource.");
            staged.Add(expected.Key,instance);
            using var row=JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(new{recordId=expected.NativeKey.Id,bank=expected.NativeKey.Member.StartsWith("session/",StringComparison.Ordinal)?"session":"route",kuid=expected.Kuid,position=new[]{expected.Position.X,expected.Position.Y,expected.Position.Z},placementIndices=expected.PlacementIndices}));rows.Add(expected.Key,row.RootElement.Clone());
        }
        // No playback is started. Commit only the exact staged logical receiver
        // set; missing original receivers are proven retirements, not new events.
        _instances.Clear();_instances.AddRange(staged.Values);
        foreach(var expected in proof.Owners.Values)
        {
            var instance=staged[expected.Key];instance.Position=expected.Position;instance.Indices=expected.PlacementIndices.ToArray();instance.OriginalRow26=rows[expected.Key];
            _editedDomainSounds93.Add(expected.NativeKey,instance);if(expected.Hidden)_editedDomainHiddenSounds93.Add(instance);
        }
        foreach(var pair in proof.Aliases)_editedDomainAliases93.Add(pair.Key,staged[pair.Value]);
        OriginalEditedDomainCatalogue93=proof.OriginalCatalogueHash;_catalogSha256=proof.CatalogueHash;_editedDomainPlan93=plan;
    }
    private bool IsEditedDomainSoundHidden93(Instance owner)=>_editedDomainHiddenSounds93.Contains(owner);
    private bool TryEditedDomainSoundEvent93(GslSoundEvent message)
    {
        string? key=message.SourceKey??message.Source;if(_editedDomainPlan93 is null||message.EventKind!="sound-script"||key is null||!_editedDomainAliases93.TryGetValue(key,out var instance))return false;
        if(message.AssetKuid!=instance.Asset.Kuid)throw new InvalidDataException("Native edited sound event names a different asset than its actual receiver.");
        if(_editedDomainHiddenSounds93.Contains(instance))return true;
        _events.TryAdd(key,instance);TriggerSceneryVoice11(instance,(message.Stop?"/":"")+message.Name);return true;
    }
    public void BindEditedJunctionSounds93(NativeTrackGraphContext graph)
    {
        var plan=_editedDomainPlan93??throw new InvalidOperationException("Native edited source sound owners must be adopted before graph binding.");
        if(_editedDomainJunctions93.Count!=0)throw new InvalidOperationException("Native edited junction sounds are already bound.");
        var staged=new Dictionary<int,Instance>();var seen=new HashSet<NativeDomainKey93>();
        foreach(var junction in graph.Junctions.Where(j=>!j.Source.TopologyOnly922))
        {
            var actor=NativeEditedJunctionSources93.Actor(plan,junction.Source);if(!seen.Add(actor.Key))throw new InvalidDataException("Two allocated primaries claim one native sound receiver.");
            if(junction.Source.Knot!=uint.MaxValue&&_editedDomainSounds93.TryGetValue(actor.Key,out var instance))staged.Add(junction.Source.Vertex,instance);
        }
        if(!seen.SetEquals(plan.Source.Obs.Actors.Values.Where(a=>a.Tag==0x6a6e4f62).Select(a=>a.Key)))throw new InvalidDataException("Allocated junction graph omitted a current native primary sound source.");
        foreach(var pair in staged)_editedDomainJunctions93.Add(pair.Key,pair.Value);
    }
    public bool TryEditedJunctionToggle93(int vertex,sbyte before,sbyte after)
    {
        if(!_editedDomainJunctions93.TryGetValue(vertex,out var instance))return false;
        if(before!=after&&!_editedDomainHiddenSounds93.Contains(instance)){_events.TryAdd(instance.Key,instance);TriggerSceneryVoice11(instance,"toggle");}return true;
    }
}
