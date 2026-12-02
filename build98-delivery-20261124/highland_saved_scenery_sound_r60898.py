"""Carry exact Highland attachment-free SoundScript positions with saved scenery edits."""

add("UserScenerySoundPosePlan.Highland98.cs")

edit("UserScenerySoundPosePlan93.cs",
     "public sealed class UserScenerySoundPosePlan93",
     "public sealed partial class UserScenerySoundPosePlan93")
edit("UserScenerySoundPosePlan93.cs",
     '''            throw new InvalidDataException("Actual SoundScript owner has no exact original config identity for "+kuid);
        foreach(var group in asset.GetProperty("groups").EnumerateObject())''',
     '''            throw new InvalidDataException("Actual SoundScript owner has no exact original config identity for "+kuid);
        return AdmitResourceGroups93(key, configSha256, asset);
    }
    private UserScenerySoundResource93 AdmitResourceGroups93(SurveyorNativeKuid key, string configSha256, JsonElement asset)
    {
        foreach(var group in asset.GetProperty("groups").EnumerateObject())''')
edit("UserScenerySoundPosePlan93.cs",
     '''        if(actualRow.GetProperty("recordId").GetUInt32()!=move.RecordId||actualRow.GetProperty("recordOffset").GetInt32()!=move.RecordOffset||
            actualRow.GetProperty("tag").GetString()!=move.Tag||actualRow.GetProperty("kuid").GetString()!=kuid||''',
     '''        bool recordMatches = MatchesHighlandOwnerRow98(actualRow, move) ||
            actualRow.TryGetProperty("recordOffset", out var offset) && offset.GetInt32() == move.RecordOffset &&
            actualRow.TryGetProperty("tag", out var tag) && tag.GetString() == move.Tag;
        if(actualRow.GetProperty("recordId").GetUInt32()!=move.RecordId||!recordMatches||actualRow.GetProperty("kuid").GetString()!=kuid||''')

edit("SurveyorHighlandObsEditor98.SceneInputs.cs",
     '''        SceneResourceNames98 = labels.ToFrozenDictionary();
        MovableActorIds98 = movable.ToFrozenSet();''',
     '''        if (assets.HighlandStaticExpansion98 is { SoundCatalogueSha256: UserScenerySoundPosePlan93.HighlandCatalogueSha98 } &&
            UserScenerySoundPosePlan93.TryOpenHighland98(assets.AssetsDir) is { } sounds)
            movable.UnionWith(sounds.AdmitHighlandActors98(ownership.RootElement, resources.RootElement, view).Keys);
        SceneResourceNames98 = labels.ToFrozenDictionary();
        MovableActorIds98 = movable.ToFrozenSet();''')

edit("HighlandSavedScenery98.cs",
     '''    private readonly uint[] actors;

    private HighlandSavedScenery98(string sceneRoot, byte[] routeView, byte[] profileView, uint[] actors)''',
     '''    private readonly uint[] actors;
    internal UserScenerySoundPosePlan93? SoundPlan { get; }

    private HighlandSavedScenery98(string sceneRoot, byte[] routeView, byte[] profileView, uint[] actors,
        UserScenerySoundPosePlan93? soundPlan)''')
edit("HighlandSavedScenery98.cs",
     "        this.actors = actors;",
     '''        this.actors = actors;
        SoundPlan = soundPlan;''')
edit("HighlandSavedScenery98.cs",
     '''        uint[] actors = SurveyorHighlandObsEditor98.ReviewMovePositions98(originalView, edited[RouteMember], movable)
            .Select(row => row.Actor).ToArray();
        if (actors.Length == 0)
            throw new InvalidDataException("Changed Highland scene has no admitted translations.");
        return new(sceneRoot, edited[RouteMember], edited[ProfileMember], actors);''',
     '''        var sound = UserScenerySoundPosePlan93.TryOpenHighland98(sceneRoot);
        IReadOnlyDictionary<uint, UserScenerySoundPosePlan93.HighlandSoundActor98>? paired = null;
        if (sound is not null)
        {
            const string resourcesFile = "resources/index.json";
            using var resources = JsonDocument.Parse(ReadPinned(resourcesFile, 64 * 1024, members.GetProperty(resourcesFile).GetString()!));
            paired = sound.AdmitHighlandActors98(owners.RootElement, resources.RootElement, originalView);
            movable.UnionWith(paired.Keys);
        }
        var edits = SurveyorHighlandObsEditor98.ReviewMovePositions98(originalView, edited[RouteMember], movable);
        if (edits.Count == 0)
            throw new InvalidDataException("Changed Highland scene has no admitted translations.");
        if (paired is not null)
            foreach (var edit in edits)
                if (paired.TryGetValue(edit.Actor, out var actor))
                    sound!.AddHighlandMove98(actor, edit.Before, edit.After);
        if (sound?.RequiresConsumer == true) sound.Seal();
        else sound = null;
        return new(sceneRoot, edited[RouteMember], edited[ProfileMember], edits.Select(edit => edit.Actor).ToArray(), sound);''')

edit("UserNativeEnvelopeAdmission93.cs",
     '''    internal HighlandSavedScenery98? HighlandScenery98 { get; init; }''',
     '''    internal HighlandSavedScenery98? HighlandScenery98 { get; init; }
    internal UserScenerySoundPosePlan93? ScenerySoundPlan98 => SceneryConversion?.SoundPlan ?? HighlandScenery98?.SoundPlan;''')
edit("UserSessionSourceCoordinator93.cs",
     '''        launch.AttachScenerySoundPlan93(Native.SceneryConversion?.SoundPlan);''',
     '''        launch.AttachScenerySoundPlan93(Native.ScenerySoundPlan98);''')
edit("UserSessionSourceCoordinator93.cs",
     '''        restore?.AttachScenerySoundPlan93(Native.SceneryConversion?.SoundPlan);''',
     '''        restore?.AttachScenerySoundPlan93(Native.ScenerySoundPlan98);''')
edit("TrainzLabWindow.UserScenerySound93.cs",
     '''    private UserScenerySoundPosePlan93? UserScenerySoundPlan93=>_activeUserSession93?.Native.SceneryConversion?.SoundPlan;''',
     '''    private UserScenerySoundPosePlan93? UserScenerySoundPlan93=>_activeUserSession93?.Native.ScenerySoundPlan98;''')
