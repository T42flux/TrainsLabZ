using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class ScenerySoundSystem
{
    private UserScenerySoundPosePlan93? userPosePlan93;
    private readonly int userPoseOwnerThread93=Environment.CurrentManagedThreadId;
    private Func<string,Vector3,bool>? userPoseVoiceRelocate93;
    public void BindUserPoseVoiceRelocator93(AudioEngine actualAudio,Func<string,Vector3,bool> actualRelocation)
    {
        if(Environment.CurrentManagedThreadId!=userPoseOwnerThread93||!ReferenceEquals(actualAudio,_audio))
            throw new InvalidOperationException("Sound pose relocator must belong to this actual audio owner/thread.");
        userPoseVoiceRelocate93=actualRelocation??throw new ArgumentNullException(nameof(actualRelocation));
    }
    // Same original parser helpers/constructor values as LoadEnvironment27.
    // Used only for comparison, never to replace the live group's source identity.
    internal static NativeSoundScriptOwner.Group ReadUserPoseGroup93(string name,System.Text.Json.JsonElement definition)
    {
        var tags=definition.GetProperty("parameters");var repeat=Pair(tags,"repeat-delay",0,0,true);
        var range=Pair(tags,"value-range",0,0,false);var distance=Pair(tags,"distance",50,150,false);
        return new(name,Text(tags,"trigger"),definition.GetProperty("samples").EnumerateArray().Select(v=>v.GetString()!).ToArray(),
            repeat.Item1,repeat.Item2,range.Item1,range.Item2,Number(tags,"volume",1),distance.Item1,distance.Item2,
            Number(tags,"ambient",0)==0,Number(tags,"nostartdelay",0)!=0,(int)Number(tags,"priority",1),Text(tags,"attachment"),Number(tags,"trigger-delay",0));
    }
    public UserScenerySoundPosePlan93? UserPosePlan93=>userPosePlan93;
    public bool UserPoseOwnerAlive93
    {
        get
        {
#if TRAINZLAB_SURVEYOR_90S1
            return !_editorOwnerRetired26&&_sourceAssets is not null;
#else
            return false;
#endif
        }
    }
    /// <summary>Source-joined relocation on the existing owner. No Play/Stop,
    /// new loop, random draw, sample substitution, gain/pitch/range/phase write.</summary>
    public int ApplyUserPosePlan93(UserScenerySoundPosePlan93 plan)
    {
#if TRAINZLAB_SURVEYOR_90S1
        ArgumentNullException.ThrowIfNull(plan);
        if(Environment.CurrentManagedThreadId!=userPoseOwnerThread93||_sourceAssets is null||_editorOwnerRetired26||_editorLayers26 is not null)
            throw new InvalidOperationException("Relocation requires the unleased live Driver sound owner's actual audio thread.");
        plan.RequireContinuationContext(_sourceAssets,_catalogSha256);plan.RequireSourceUnchanged();
        if(_audio.Enabled&&userPoseVoiceRelocate93 is null)
            throw new InvalidOperationException("Live positional relocation needs the actual AudioEngine teleport/reset service, not an inferred source velocity.");
        var staged=new List<(Instance Owner,Vector3 Before,Vector3 After,int[] BeforeIndices,System.Text.Json.JsonElement? BeforeRow,UserScenerySoundMove93 Move)>();
        var byKey=new Dictionary<string,Instance>(StringComparer.Ordinal);
        foreach(var move in plan.Moves)
        {
            var matches=_instances.Where(i=>i.Key==move.OwnerKey).ToArray();
            if(matches.Length!=1||matches[0].OriginalRow26 is not{}row)throw new InvalidDataException("No unique source-bound placed sound instance: "+move.OwnerKey);
            var instance=matches[0];var admitted=plan.RequireOwner(instance.Key,instance.Asset.Kuid,row,instance.Position,instance.Asset.Groups);
            staged.Add((instance,instance.Position,admitted.Position,instance.Indices,instance.OriginalRow26,admitted));byKey.Add(instance.Key,instance);
        }
        var liveRecipes=new List<UserScenerySoundVoice93>();
        // Read only the actual LIVE voices, including already-releasing siblings.
        // Stale recipes do not cause creation or ownership transfer.
        foreach(var voice in _audio.LiveVoices())
        {
            if(voice.Tag is not{}tag)continue;
            int release=tag.LastIndexOf(":release:",StringComparison.Ordinal);string original=release>=0?tag[..release]:tag;
            if(!_voiceRecipes.TryGetValue(original,out var recipe)||!byKey.TryGetValue(recipe.Owner,out var instance))continue;
            var groups=instance.Asset.Groups.Where(g=>g.Name==recipe.Group).ToArray();
            if(groups.Length!=1||!groups[0].Samples.Contains(recipe.Sample,StringComparer.Ordinal))throw new InvalidDataException("Moved sound voice lost its exact original group/clip recipe.");
            liveRecipes.Add(new(tag,recipe.Owner,recipe.Group,recipe.Sample,groups[0].Positional));
        }
        var voices=plan.VoiceUpdates(liveRecipes);
        var beforePositions=liveRecipes.Where(v=>v.Positional).ToDictionary(v=>v.Tag,v=>byKey[v.Owner].Position,StringComparer.Ordinal);
        try
        {
            foreach(var pair in staged)
            {pair.Owner.Position=pair.After;pair.Owner.Indices=pair.Move.PlacementIndices.ToArray();pair.Owner.OriginalRow26=pair.Move.ActualSourceRow;}
            foreach(var voice in voices)userPoseVoiceRelocate93!(voice.Tag,voice.Position);
            userPosePlan93=plan;plan.ConfirmActualOwner93(this);
        }
        catch
        {
            foreach(var pair in staged)
            {pair.Owner.Position=pair.Before;pair.Owner.Indices=pair.BeforeIndices;pair.Owner.OriginalRow26=pair.BeforeRow;}
            foreach(var voice in voices)userPoseVoiceRelocate93!(voice.Tag,beforePositions[voice.Tag]);
            throw;
        }
        return staged.Count;
#else
        throw new NotSupportedException("Paired scenery sound requires the compiled original provenance owner.");
#endif
    }
}
