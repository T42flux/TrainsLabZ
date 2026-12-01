"""Attach the authenticated installed Highland scenery cohort to its existing OBS12 editor owner."""

add("SurveyorHighlandObsEditor98.SceneInputs.cs")

edit("SurveyorHighlandObsEditor98.cs", """internal sealed class SurveyorHighlandObsEditor98""",
    """internal sealed partial class SurveyorHighlandObsEditor98""")

edit("SurveyorHighlandObsEditor98.cs", """        var scenery = new Dictionary<uint, Scenery>();
        byte[] layer""",
    """        string sceneDirectory = Path.Combine(map, SceneInputRoot98);
        var installed = Directory.Exists(sceneDirectory) ? ReadInstalledScenery98(assets, sceneDirectory) : ReadScopedScenery98(assets, map);
        _routeView = installed.View;
        EditableScenery = installed.Actors;
        TracksideActors = ReadTrackside(map, names, assets.AuthoredRoute!);
        ProfileReferences = ReadProfile(map, profileSourceDirectory);
    }

    private (byte[] View, IReadOnlyDictionary<uint, Scenery> Actors) ReadScopedScenery98(SceneAssets assets, string map)
    {
        var scenery = new Dictionary<uint, Scenery>();
        byte[] layer""")

edit("SurveyorHighlandObsEditor98.cs", """        _routeView = stream.ToArray();
        EditableScenery = scenery.ToFrozenDictionary();
        TracksideActors = ReadTrackside(map, names, assets.AuthoredRoute!);
        ProfileReferences = ReadProfile(map, profileSourceDirectory);""",
    """        return (stream.ToArray(), scenery.ToFrozenDictionary());""")

edit("SurveyorHighlandObsEditor98.cs", """            if (!owned.Add(move.Actor) || !EditableScenery.TryGetValue(move.Actor, out var actor) || actor.Source != move.Source ||""",
    """            if (!owned.Add(move.Actor) || !EditableScenery.TryGetValue(move.Actor, out var actor) || actor.Source != move.Source ||
                MovableActorIds98?.Contains(move.Actor) == false ||""")
