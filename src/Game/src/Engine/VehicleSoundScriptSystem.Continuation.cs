using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class VehicleSoundScriptSystem
{
    /// <summary>The shared desktop SoundScript continuation carrier is used
    /// in a separate VehicleAudio field; no scenery admission state is mixed in.</summary>
    public ScenerySoundContinuation CaptureContinuation()
    {
        Reconcile();_audio.PollVoiceCompletions();
        var snapshot=new ScenerySoundContinuation{CatalogSha256=_catalogSha,Clock=Clock};
        foreach(var owner in _owners.Values.Where(o=>o.Generation>0))
        {
            ReleaseMissingVoiceOwners08(owner);
            var p=_position(owner.Car);
            snapshot.Owners.Add(new(){Key=owner.Car.SourceKey,Kuid=owner.Asset.Kuid,Position=[p.X,p.Y,p.Z],
                Generation=owner.Generation,Value=owner.Owner.Value,Groups=owner.Owner.Capture()});
        }
        foreach(var voice in _audio.LiveVoices().Where(v=>v.Tag?.StartsWith("vehicle-owner:",StringComparison.Ordinal)==true))
        {
            string tag=voice.Tag!;
            if(!_recipes.TryGetValue(BaseTag(tag),out var recipe))throw new InvalidDataException("Vehicle voice lost its original sample owner.");
            var playback=_audio.CaptureSoundScriptPlayback(tag)??throw new InvalidDataException("Vehicle voice disappeared during capture.");
            snapshot.Voices.Add(new(tag,recipe.Owner,recipe.Group,recipe.Sample,playback));
        }
        ValidateContinuation(_source,snapshot,Clock,_session.World);return snapshot;
    }
    public static void ValidateContinuation(SceneAssets assets,ScenerySoundContinuation? snapshot,double clock,TrainSim world)
    {
        if(snapshot is null)return; // Legacy desktop saves have no vehicle audio.
        var catalog=ReadAssets(assets,null,out string sha);
        if(snapshot.Version!=1||snapshot.CatalogSha256!=sha||!float.IsFinite(snapshot.Clock)||snapshot.Clock<0||snapshot.Clock>clock+.1||
            snapshot.NextAdmission!=0||snapshot.Admitted.Count!=0||snapshot.Events.Count!=0||snapshot.Owners.Count>10000||snapshot.Voices.Count>AudioEngine.MaxChannels)
            throw new InvalidDataException("Invalid vehicle SoundScript continuation or source fingerprint.");
        // A detached restore candidate still owns the verified pre-split rosters.
        // Once installed, use the same current manager membership as CaptureContinuation.
        var liveCars = world.NativeWorld is { } native
            ? native.Managers.SelectMany(manager => manager.Members)
            : world.Trains.Where(train => !train.Consumed).SelectMany(train => train.Vehicles);
        var cars = liveCars.Distinct().ToDictionary(car => car.SourceKey, StringComparer.Ordinal);
        var owners=new Dictionary<string,SceneryOwnerContinuation>(StringComparer.Ordinal);
        foreach(var owner in snapshot.Owners)
        {
            if(!owners.TryAdd(owner.Key,owner)||!cars.TryGetValue(owner.Key,out var car)||car.Spec.Traincar!=owner.Kuid||
                !catalog.TryGetValue(owner.Kuid,out var asset)||owner.Position.Length!=3||owner.Position.Any(v=>!float.IsFinite(v))||
                owner.Generation<1||owner.Generation>100000000||!float.IsFinite(owner.Value)||owner.Groups.Length!=asset.Groups.Length)
                throw new InvalidDataException("Saved vehicle SoundScript owner differs from the physical source car.");
            for(int i=0;i<owner.Groups.Length;i++)
            {
                var g=owner.Groups[i];
                if(g.Name!=asset.Groups[i].Name||!float.IsFinite(g.Pending)||g.Pending<0||
                    g.Voice is{} tag&&(!tag.StartsWith(Prefix(owner.Key)+g.Name+":",StringComparison.Ordinal)||tag.Length>1024))
                    throw new InvalidDataException("Saved vehicle SoundScript group differs from original content.");
            }
        }
        var tags=new HashSet<string>(StringComparer.Ordinal);
        foreach(var voice in snapshot.Voices)
        {
            if(!tags.Add(voice.Tag)||!owners.TryGetValue(voice.Owner,out var owner)||voice.Tag.Length>1024||
                !voice.Tag.StartsWith(Prefix(owner.Key)+voice.Group+":",StringComparison.Ordinal)||
                !catalog[owner.Kuid].Groups.Any(g=>g.Name==voice.Group&&g.Samples.Contains(voice.Sample,StringComparer.Ordinal)))
                throw new InvalidDataException("Saved vehicle voice is not an original owner/group recording.");
            AudioEngine.ValidateSoundScriptPlayback(voice.Playback);
            if (voice.Playback.Parked)
                throw new InvalidDataException("Vehicle audio has no parked continuation path.");
        }
        if(snapshot.Owners.SelectMany(o=>o.Groups).Any(g=>g.Voice is{} tag&&!tags.Contains(tag)))
            throw new InvalidDataException("Saved vehicle group has no matching physical voice.");
    }
    public void RestoreContinuation(ScenerySoundContinuation snapshot)
    {
        ValidateContinuation(_source,snapshot,Clock,_session.World);Reconcile();
        foreach(var owner in _owners.Values)owner.Owner.StopAll();
        _audio.StopVoiceFamily("vehicle-owner:");_recipes.Clear();
        foreach(var saved in snapshot.Owners)
        {
            var owner=_owners.Values.Single(o=>o.Car.SourceKey==saved.Key);
            owner.Generation=saved.Generation;owner.Owner.Restore(saved.Value,saved.Groups);
        }
        foreach(var voice in snapshot.Voices)
        {
            var owner=_owners.Values.Single(o=>o.Car.SourceKey==voice.Owner);var group=owner.Asset.Groups.Single(g=>g.Name==voice.Group);
            if(!_audio.Play(SampleId(owner.Asset.Kuid,voice.Sample),group.Positional ? _position(owner.Car) : null,
                voice.Playback.Gain,voice.Playback.Looping,voice.Tag,AudioEngine.VoiceClass.Driving,group.ReferenceDistance,
                group.Positional ? group.SourceMaximumDistance : AudioEngine.HornMaximumDistance,true,1))
                throw new InvalidDataException("Original saved vehicle recording could not be restored.");
            _audio.RestoreSoundScriptPlayback(voice.Tag,voice.Playback);
            _recipes[BaseTag(voice.Tag)]=new(voice.Owner,voice.Group,voice.Sample);
            if(group.RepeatMaximum>0&&BaseTag(voice.Tag)==voice.Tag)
            {string tag=voice.Tag;_audio.ObserveOneShotCompletion(tag,_=>owner.Owner.Completed(tag,Clock));}
        }
    }
}
