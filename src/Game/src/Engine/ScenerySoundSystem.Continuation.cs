using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class ScenerySoundSystem
{
    private sealed record VoiceRecipe(string Owner,string Group,string Sample);
    private readonly Dictionary<string,VoiceRecipe> _voiceRecipes=new(StringComparer.Ordinal);
    private readonly HashSet<string> _liveVoiceRecipes98=new(StringComparer.Ordinal);
    private readonly List<string> _retiredVoiceRecipes98=[];

    private void PruneVoiceRecipes98()
    {
        if(_voiceRecipes.Count==0)return;
        _liveVoiceRecipes98.Clear();
        _audio.CollectSceneryRecipeTags98(_liveVoiceRecipes98);
        _retiredVoiceRecipes98.Clear();
        foreach(string tag in _voiceRecipes.Keys)
            if(!_liveVoiceRecipes98.Contains(tag))_retiredVoiceRecipes98.Add(tag);
        foreach(string tag in _retiredVoiceRecipes98)_voiceRecipes.Remove(tag);
        _retiredVoiceRecipes98.Clear();
    }

    private static bool TryContinuationAsset98(SceneAssets assets,JsonElement catalogue,string kuid,out JsonElement asset)
    {
        if(catalogue.TryGetProperty(kuid,out asset))return true;
#if TRAINZLAB_SURVEYOR_90S1
        if(kuid==InstalledBrickSound98.Kuid&&InstalledBrickSound98.Read(assets) is {} brick)
        {asset=brick;return true;}
        if(LocalScenerySounds98.TryDefinition(assets,kuid,out asset))return true;
#endif
        return false;
    }
    public ScenerySoundContinuation CaptureContinuation()
    {
        _audio.PollVoiceCompletions();
        var snapshot=new ScenerySoundContinuation{CatalogSha256=_catalogSha256,Clock=_clock,NextAdmission=_nextAdmission,
            Admitted=_admitted.Select(i=>i.Key).ToList(),Events=_events.ToDictionary(p=>p.Key,p=>p.Value.Key,StringComparer.Ordinal)};
        var instances=_instances.Concat(_events.Values).Distinct().ToArray();
        foreach(var instance in instances.Where(i=>i.Generation>0||_admitted.Contains(i)||_events.Values.Contains(i)))
        {
            ReleaseMissingSceneryVoices11(instance);
            snapshot.Owners.Add(new(){Key=instance.Key,Kuid=instance.Asset.Kuid,
                Position=[instance.Position.X,instance.Position.Y,instance.Position.Z],Generation=instance.Generation,
                Value=instance.Owner.Value,Groups=instance.Owner.Capture()});
        }
        var live=_audio.LiveVoices();
        var tags = live.Select(voice => voice.Tag).OfType<string>().Concat(_audio.ParkedTags97f13)
            .Where(tag => tag.StartsWith("scenery-owner:", StringComparison.Ordinal));
        foreach (string tag in tags)
        {
            int marker=tag.LastIndexOf(":release:",StringComparison.Ordinal);
            string original=marker>=0?tag[..marker]:tag;
            if(!_voiceRecipes.TryGetValue(original,out var recipe))
                throw new InvalidDataException("A scenery backend voice has no source sample owner.");
            var playback=_audio.CaptureSoundScriptPlayback(tag)??throw new InvalidDataException("Scenery voice disappeared during capture.");
            snapshot.Voices.Add(new(tag,recipe.Owner,recipe.Group,recipe.Sample,playback));
        }
        var retained=live.Select(v=>v.Tag is {} tag&&tag.Contains(":release:")?tag[..tag.LastIndexOf(":release:",StringComparison.Ordinal)]:v.Tag)
            .Concat(instances.SelectMany(i=>i.Owner.States).Select(s=>s.Voice)).OfType<string>().ToHashSet(StringComparer.Ordinal);
        foreach(string tag in _voiceRecipes.Keys.Where(k=>!retained.Contains(k)).ToArray())_voiceRecipes.Remove(tag);
        return snapshot;
    }

    /// <summary>Validate detached data against exact original source groups
    /// before the normal save loader commits the world or VM.</summary>
    public static void ValidateContinuation(SceneAssets assets,ScenerySoundContinuation? snapshot,double clock)
        =>ValidateContinuation(assets,snapshot,clock,null);
    public static void ValidateContinuation(SceneAssets assets,ScenerySoundContinuation? snapshot,double clock,
        UserScenerySoundPosePlan93? userPose) => ValidateContinuation(assets,snapshot,clock,userPose,null);

    internal static string? ValidateContinuation(SceneAssets assets,ScenerySoundContinuation? snapshot,double clock,
        UserScenerySoundPosePlan93? userPose,ClassicStaticScenerySaveCompatibility98.Proof? sceneryAppend)
    {
        if(snapshot is null)return null; // Legacy saves predate this PC audio owner.
        string path=Path.Combine(assets.AssetsDir,"sounds","scenery",NativeRouteContent111.SceneryFile(assets.MapId));
        byte[] bytes=File.ReadAllBytes(path);
        var editedSoundSource93=assets.NativeRemainingPlan93 is{}plan93?new NativeEditedSoundSource93(plan93,assets.MapId,bytes,assets):null;
        string currentHash=editedSoundSource93?.CatalogueHash??NativeJunctionSoundContinuation93.CatalogueHash(assets,bytes);
        bool sourceMatches=snapshot.CatalogSha256==currentHash ||
            (sceneryAppend is not null && editedSoundSource93 is null && userPose is null &&
                currentHash==PreparedLocalVehicleStore98.Hash(bytes) &&
                sceneryAppend.MatchesScenerySounds(assets.MapId,bytes,snapshot.CatalogSha256));
        if(snapshot.Version!=1||!sourceMatches||
            !float.IsFinite(snapshot.Clock)||snapshot.Clock<0||snapshot.Clock>clock+.1||
            !double.IsFinite(snapshot.NextAdmission)||snapshot.NextAdmission<0||snapshot.NextAdmission>snapshot.Clock+.21||
            snapshot.Owners.Count>10000||snapshot.Voices.Count(voice=>!voice.Playback.Parked)>AudioEngine.MaxChannels||
            snapshot.Admitted.Count>AmbientOwnerBudget)
            throw new InvalidDataException("Invalid scenery audio continuation or source fingerprint.");
        userPose?.RequireContinuationContext(assets,
            Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
        using var catalog=JsonDocument.Parse(bytes);var assetsByKuid=catalog.RootElement.GetProperty("assets");
        var placements=catalog.RootElement.GetProperty("placements").GetProperty(assets.MapId).EnumerateArray()
            .ToDictionary(p=>"placed:"+p.GetProperty("recordId").GetInt32(),p=>p,StringComparer.Ordinal);
        var owners=new Dictionary<string,SceneryOwnerContinuation>(StringComparer.Ordinal);
        var effectiveAssets=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
        foreach(var owner in snapshot.Owners)
        {
            if(string.IsNullOrEmpty(owner.Key)||owner.Key.Length>512||!owners.TryAdd(owner.Key,owner)||
                (!effectiveAssets.TryGetValue(owner.Kuid,out var asset)&&
                 !TryContinuationAsset98(assets,assetsByKuid,owner.Kuid,out asset))||owner.Position.Length!=3||
                owner.Position.Any(v=>!float.IsFinite(v))||owner.Generation<0||!float.IsFinite(owner.Value))
                throw new InvalidDataException("Invalid saved scenery owner identity/position.");
            effectiveAssets.TryAdd(owner.Kuid,asset);
            if(editedSoundSource93 is not null)editedSoundSource93.RequireOwner(owner);
            else
            {
                NativeJunctionSoundContinuation93.RequirePosition(assets,owner);
                if(owner.Key.StartsWith("placed:",StringComparison.Ordinal))
                {
                if(!placements.TryGetValue(owner.Key,out var placed)||placed.GetProperty("kuid").GetString()!=owner.Kuid)
                    throw new InvalidDataException("Saved scenery owner differs from its original placement.");
                var p=placed.GetProperty("position");
                Vector3 original=new(p[0].GetSingle(),p[1].GetSingle(),p[2].GetSingle());
                Vector3 expected=userPose?.ExpectedContinuationPosition(owner.Key,owner.Kuid,original)??original;
                if(!owner.Position.SequenceEqual(new[]{expected.X,expected.Y,expected.Z}))
                    throw new InvalidDataException("Saved scenery owner differs from its verified source/overlay placement.");
                }
            }
            string[] groups=asset.GetProperty("groups").EnumerateObject().Select(g=>g.Name).ToArray();
            if(owner.Groups.Length!=groups.Length||owner.Groups.Where((g,i)=>g.Name!=groups[i]||!float.IsFinite(g.Pending)||
                g.Voice is {} tag&&(!tag.StartsWith("scenery-owner:"+owner.Key+":"+g.Name+":",StringComparison.Ordinal)||tag.Length>1024)).Any())
                throw new InvalidDataException("Saved scenery group state differs from its original asset.");
        }
        if(snapshot.Admitted.Distinct(StringComparer.Ordinal).Count()!=snapshot.Admitted.Count||
            snapshot.Admitted.Any(k=>!owners.ContainsKey(k))||snapshot.Events.Any(p=>string.IsNullOrEmpty(p.Key)||p.Key.Length>512||!owners.ContainsKey(p.Value)))
            throw new InvalidDataException("Invalid saved scenery admission/event owner.");
        editedSoundSource93?.RequireEvents(snapshot.Events);
        var tags=new HashSet<string>(StringComparer.Ordinal);
        var parkedGroups = new HashSet<(string Owner, string Group)>();
        foreach(var voice in snapshot.Voices)
        {
            if(!tags.Add(voice.Tag)||!owners.TryGetValue(voice.Owner,out var owner)||
                !voice.Tag.StartsWith("scenery-owner:"+voice.Owner+":"+voice.Group+":",StringComparison.Ordinal)||voice.Tag.Length>1024||
                !effectiveAssets[owner.Kuid].GetProperty("groups").TryGetProperty(voice.Group,out var group)||
                !group.GetProperty("samples").EnumerateArray().Any(s=>s.GetString()==voice.Sample))
                throw new InvalidDataException("Saved scenery voice is not an original group recording.");
            AudioEngine.ValidateSoundScriptPlayback(voice.Playback);
            if (voice.Playback.Parked)
            {
                var parameters = group.GetProperty("parameters");
                if (Number(parameters, "ambient", 0) != 0 || Pair(parameters, "repeat-delay", 0, 0, true).Item2 > 0 ||
                    !parkedGroups.Add((voice.Owner, voice.Group)) ||
                    !owner.Groups.Any(state => state.Name == voice.Group && state.Voice == voice.Tag))
                    throw new InvalidDataException("Parked scenery loop has no unique saved positional loop owner.");
            }
        }
        return currentHash;
    }

    public void RestoreContinuation(ScenerySoundContinuation snapshot) => RestoreContinuation(snapshot,null);

    internal void RestoreContinuation(ScenerySoundContinuation snapshot,ClassicStaticScenerySaveCompatibility98.Proof? sceneryAppend)
    {
        if(ValidateContinuation(_sourceAssets!,snapshot,snapshot.Clock,userPosePlan93,sceneryAppend)!=_catalogSha256)
            throw new InvalidDataException("Scenery continuation catalogue changed.");
        foreach(var instance in _instances.Concat(_events.Values).Distinct())instance.Owner.StopAll();
        _audio.StopVoiceFamily("scenery-owner:");_admitted.Clear();_events.Clear();_voiceRecipes.Clear();
        var owners=_instances.ToDictionary(i=>i.Key,StringComparer.Ordinal);
        foreach(var saved in snapshot.Owners)
        {
            if(!owners.TryGetValue(saved.Key,out var instance))
            {
                if(_sourceAssets?.NativeRemainingPlan93 is not null)throw new InvalidDataException("Verified current sound receiver was not adopted by the real cold source owner.");
                instance=NewInstance(_assets[saved.Kuid],saved.Key,new(saved.Position[0],saved.Position[1],saved.Position[2]));owners.Add(saved.Key,instance);
            }
            instance.Generation=saved.Generation;instance.Owner.Restore(saved.Value,saved.Groups);
        }
        foreach(string key in snapshot.Admitted)_admitted.Add(owners[key]);
        foreach(var entry in snapshot.Events)_events.Add(entry.Key,owners[entry.Value]);
        _clock=snapshot.Clock;_nextAdmission=snapshot.NextAdmission;
        foreach(var voice in snapshot.Voices)
        {
            var instance=owners[voice.Owner];var group=instance.Asset.Groups.Single(g=>g.Name==voice.Group);
            string id="scenery:"+instance.Asset.Kuid+":"+voice.Sample;
            if (voice.Playback.Parked)
            {
                if (!group.Positional || group.RepeatMaximum > 0 || !_audio.RestoreParkedPlayback08(id, voice.Tag, instance.Position,
                    group.ReferenceDistance, group.SourceMaximumDistance, voice.Playback))
                    throw new InvalidDataException("Saved parked scenery recording could not be restored: " + id);
            }
            else
            {
                if(!_audio.Play(id,group.Positional?instance.Position:null,voice.Playback.Gain,voice.Playback.Looping,voice.Tag,
                    AudioEngine.VoiceClass.Driving,group.ReferenceDistance,
                    group.Positional?group.SourceMaximumDistance:AudioEngine.HornMaximumDistance,true,1))
                    throw new InvalidDataException("Saved scenery recording could not be restored: "+id);
                _audio.RestoreSoundScriptPlayback(voice.Tag,voice.Playback);
            }
            int marker=voice.Tag.LastIndexOf(":release:",StringComparison.Ordinal);
            _voiceRecipes[marker>=0?voice.Tag[..marker]:voice.Tag]=new(voice.Owner,voice.Group,voice.Sample);
            if(group.RepeatMaximum>0&&marker<0)
            {string tag=voice.Tag;_audio.ObserveOneShotCompletion(tag,_=>instance.Owner.Completed(tag,_clock));}
        }
    }
}
