#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.Backend26;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

public sealed partial class ScenerySoundSystem
{
    private Dictionary<Instance,SurveyorExistingConsumerLayers26.Binding>? _editorLayers26;
    private bool _editorOwnerRetired26;
    private readonly Dictionary<Instance, OpenTK.Mathematics.Vector3> _editorOriginalSoundPositions97f11 = new();
    /// <summary>Attach only to already constructed original SoundScript owners.
    /// Caller publishes the matching source snapshot before the next sound tick.
    /// No voices are stopped/restarted/retimed by attachment or detachment.</summary>
    public IDisposable BindEditorLayers26(SurveyorExistingConsumerLayers26 actualOriginalSource)
    {
        if(_editorOwnerRetired26)throw new ObjectDisposedException(nameof(ScenerySoundSystem));
        if(_editorLayers26 is not null)throw new InvalidOperationException("Scenery sound visibility is already owned.");
        var bindings=new Dictionary<Instance,SurveyorExistingConsumerLayers26.Binding>();
        try
        {
            foreach(var instance in _instances)
            {
                if(IsDormantEditorSound26(instance.Asset.Kuid)||IsRecoveredJunctionSound28(instance))continue;
                var row=instance.OriginalRow26??throw new InvalidOperationException("Actual placed sound owner lacks original catalog provenance.");
                // Never derive native identity from event labels or world position.
                bindings.Add(instance,actualOriginalSource.Bind(row,SurveyorExistingConsumerLayers26.ConsumerKind.SoundScript));
            }
            foreach (var instance in bindings.Keys) _editorOriginalSoundPositions97f11.Add(instance, instance.Position);
            _editorLayers26=bindings;return new EditorLease26(this,bindings);
        }
        catch{foreach(var binding in bindings.Values)binding.Dispose();throw;}
    }
    /// <summary>fix2: the editor scene can come from a separate editor context (British builtin) whose
    /// source_scenery sidecar numbers scenery placements differently from the Driver sound catalogue
    /// (666 of 1,106 British rows). Take each placed owner's occurrence list from that sidecar row; the
    /// record identity (ID, offset, tag, full KUID) must agree, and Bind checks it against the OBS again.</summary>
    public int AdoptEditorSidecar26(byte[] actualSidecar) => AdoptEditorSidecar26(actualSidecar, null);

    internal int AdoptHighlandEditorSidecar98(byte[] actualSidecar, byte[] originalEditorObs)
    {
        if (_sourceAssets is not { MapId: HighlandProfile4Placement98.Map, HighlandStaticExpansion98: not null })
            throw new InvalidDataException("Highland sound binding requires the loaded original sound bank.");
        var owners = new SurveyorNativeRecords(originalEditorObs, 0, 9);
        if (owners.EndOffset != originalEditorObs.Length)
            throw new InvalidDataException("Highland sound binding has an unowned OBS suffix.");
        return AdoptEditorSidecar26(actualSidecar, owners.Records.ToDictionary(owner => owner.Id));
    }

    internal int AdoptNorthbayEditorSidecar98(byte[] actualSidecar, string mappingSha256)
    {
        if (_sourceAssets is not { MapId: NorthbayFreeDrive98.MapId } source ||
            !NativeBytes.Hash(actualSidecar).Equals(mappingSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Northbay sounds require the editor mapping pinned by the admitted descriptor.");
        string map = Path.Combine(source.AssetsDir, "maps", source.MapId);
        string originalMap = Path.Combine(map, "source_scenery.json");
        UserSessionRegistry93.NoLinks(originalMap);
        byte[] originalBytes = File.ReadAllBytes(originalMap);
        string originalHash = NativeBytes.Hash(originalBytes);
        bool shared = RouteCatalogues98.DeclaredFile(source.MapId, "scenerySounds") is not null;
        if (originalHash != "754c3db3b134aaf439f31937ba76f3ab0a440805e4b64b541069aa311c04ccbc" &&
            (!shared ||
             !NativeMapNameSource.Load(map).SourceHashes.TryGetValue("source_scenery.json", out var verified) ||
             originalHash != verified))
            throw new InvalidDataException("Northbay sounds require the exact original OBS8 placement mapping.");
        using var original = JsonDocument.Parse(originalBytes);
        var originalOwners = original.RootElement.GetProperty("records").EnumerateArray()
            .ToDictionary(row => row.GetProperty("recordId").GetUInt32());
        return AdoptEditorSidecar26(actualSidecar, null, originalOwners, remapEditorPlacements: shared);
    }

    private int AdoptEditorSidecar26(byte[] actualSidecar, IReadOnlyDictionary<uint, SurveyorNativeRecord>? highlandOwners,
        IReadOnlyDictionary<uint, JsonElement>? originalOwners = null, bool remapEditorPlacements = false)
    {
        if(_editorOwnerRetired26)throw new ObjectDisposedException(nameof(ScenerySoundSystem));
        if(_editorLayers26 is not null)throw new InvalidOperationException("Adopt the editor sidecar before binding visibility.");
        using var document=JsonDocument.Parse(actualSidecar);
        if(document.RootElement.GetProperty("schema").GetString()!="source-scenery/1")throw new InvalidDataException("Unknown source placement sidecar.");
        var rows=new Dictionary<uint,JsonElement>();
        foreach(var row in document.RootElement.GetProperty("records").EnumerateArray())
            if(!rows.TryAdd(row.GetProperty("recordId").GetUInt32(),row.Clone()))throw new InvalidDataException("Duplicate sidecar record.");
        int changed=0;
        foreach(var instance in _instances)
        {
            // A catalogue row with no sidecar record is left as is; Bind reports it.
            if(instance.OriginalRow26 is not{}catalogue)continue;
            uint id = catalogue.GetProperty("recordId").GetUInt32();
            if (highlandOwners is not null && !catalogue.TryGetProperty("recordOffset", out _))
            {
                // The source sound row has the full KUID and render occurrences.
                // Bind through the exact converted OBS record for its tag and offset.
                if (!highlandOwners.TryGetValue(id, out var owner) || !rows.TryGetValue(id, out var highland) ||
                    owner.Asset.ToString() != catalogue.GetProperty("kuid").GetString() ||
                    !highland.GetProperty("placementIndices").EnumerateArray().Select(value => value.GetInt32())
                        .SequenceEqual(instance.Indices))
                    throw new InvalidDataException("Highland sound has a different original actor or placement owner: " + id);
                instance.OriginalRow26 = highland;
                continue;
            }
            if (!rows.TryGetValue(id, out var sidecar)) continue;
            if (originalOwners is not null)
            {
                if (!originalOwners.TryGetValue(id, out var original) ||
                    original.GetProperty("recordOffset").GetInt32() != catalogue.GetProperty("recordOffset").GetInt32() ||
                    original.GetProperty("tag").GetString() != catalogue.GetProperty("tag").GetString() ||
                    original.GetProperty("kuid").GetString() != catalogue.GetProperty("kuid").GetString() ||
                    original.GetProperty("tag").GetString() != sidecar.GetProperty("tag").GetString() ||
                    original.GetProperty("kuid").GetString() != sidecar.GetProperty("kuid").GetString() ||
                    !original.GetProperty("placementIndices").EnumerateArray().Select(value => value.GetInt32()).SequenceEqual(instance.Indices))
                    throw new InvalidDataException("Northbay sound has a different original or editor actor: " + id);
                int[] editorPlacements = sidecar.GetProperty("placementIndices").EnumerateArray().Select(value => value.GetInt32()).ToArray();
                if (!editorPlacements.SequenceEqual(instance.Indices))
                {
                    if (!remapEditorPlacements)
                        throw new InvalidDataException("Northbay sound has a different editor occurrence set: " + id);
                    instance.Indices = editorPlacements;
                    changed++;
                }
                instance.OriginalRow26 = sidecar;
                continue;
            }
            bool legacyRosworth = sidecar.TryGetProperty("legacyRecordOffset", out var legacyOffset) &&
                _sourceAssets?.MapId == NativeRouteContent111.Rosworth;
            int expectedOffset = legacyRosworth ? legacyOffset.GetInt32() :
                sidecar.GetProperty("recordOffset").GetInt32();
            bool matchingTag = catalogue.TryGetProperty("tag", out var tag)
                ? tag.GetString() == sidecar.GetProperty("tag").GetString() : legacyRosworth;
            if (catalogue.GetProperty("recordOffset").GetInt32() != expectedOffset || !matchingTag ||
                catalogue.GetProperty("kuid").GetString() != sidecar.GetProperty("kuid").GetString())
                throw new InvalidDataException("Sound catalogue and editor sidecar disagree on a record's identity.");
            int[] indices=sidecar.GetProperty("placementIndices").EnumerateArray().Select(p=>p.GetInt32()).ToArray();
            if(!indices.SequenceEqual(instance.Indices))changed++;
            instance.Indices=indices;instance.OriginalRow26=sidecar;
        }
        return changed;
    }
    private sealed class EditorLease26 : IDisposable
    {
        private ScenerySoundSystem? _owner;
        private readonly Dictionary<Instance,SurveyorExistingConsumerLayers26.Binding> _bindings;
        internal EditorLease26(ScenerySoundSystem owner,Dictionary<Instance,SurveyorExistingConsumerLayers26.Binding> bindings){_owner=owner;_bindings=bindings;}
        public void Dispose(){if(_owner is {} owner){if(ReferenceEquals(owner._editorLayers26,_bindings))owner.DetachEditorLayers26();_owner=null;}}
    }
    private void DetachEditorLayers26()
    {
        if(_editorLayers26 is not {} bindings)return;
        foreach(var binding in bindings.Values)binding.Dispose();_editorLayers26=null;
        foreach (var (instance, position) in _editorOriginalSoundPositions97f11) instance.Position = position;
        _editorOriginalSoundPositions97f11.Clear();
    }
    private void RetireEditorLayers26(){DetachEditorLayers26();_editorOwnerRetired26=true;}
    private void UpdateEditorSoundPoses97f11()
    {
        if (_editorLayers26 is not { } bindings) return;
        foreach (var (instance, binding) in bindings)
        {
            var original = _editorOriginalSoundPositions97f11[instance];
            var position = binding.Current.EditedSoundTransform97f11 is { } transform
                ? OpenTK.Mathematics.Vector3.TransformPosition(original, transform) : original;
            if (position == instance.Position) continue;
            instance.Position = position;
            foreach (var (tag, recipe) in _voiceRecipes)
                if (recipe.Owner == instance.Key && instance.Asset.Groups.Any(g => g.Name == recipe.Group && g.Positional))
                    _audio.UpdateVoice(tag, position: position);
        }
    }
    private bool AutomaticSoundUpdate26(Instance instance)=>!IsDormantEditorSound26(instance.Asset.Kuid)&&!IsRecoveredJunctionSound28(instance)&&(_editorLayers26 is not {} bindings||!bindings.TryGetValue(instance,out var binding)||binding.Current.AutomaticSoundUpdate);
}
#endif
