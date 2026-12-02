using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal sealed class HighlandSavedScenery98
{
    internal const string RouteMember = "route/mapfile.obs";
    internal const string ProfileMember = "session/profile.obs";
    internal const string ExpandedSceneSha = "9f1f74cfdd30789d54d71d8bbe051a53581ef19653c5d34241782ccc50d79e15";

    private readonly byte[] routeView;
    private readonly byte[] profileView;
    private readonly string sceneRoot;
    private readonly uint[] actors;
    internal UserScenerySoundPosePlan93? SoundPlan { get; }

    private HighlandSavedScenery98(string sceneRoot, byte[] routeView, byte[] profileView, uint[] actors,
        UserScenerySoundPosePlan93? soundPlan)
    {
        this.sceneRoot = sceneRoot;
        this.routeView = (byte[])routeView.Clone();
        this.profileView = (byte[])profileView.Clone();
        this.actors = actors;
        SoundPlan = soundPlan;
    }

    internal static HighlandSavedScenery98 Prepare(string sceneRoot, IReadOnlyDictionary<string, string> pins,
        IReadOnlyDictionary<string, byte[]> original, IReadOnlyDictionary<string, byte[]> edited)
    {
        string directory = Path.Combine(sceneRoot, "maps", HighlandProfile4Placement98.Map, SurveyorHighlandObsEditor98.SceneInputRoot98);
        byte[] ReadPinned(string name, int maximum, string? expected = null)
        {
            string path = Path.GetFullPath(Path.Combine(directory, name));
            UserSessionRegistry93.NoLinks(path);
            if (!pins.TryGetValue(path, out string? pin) || expected is not null && pin != expected)
                throw new InvalidDataException("Highland Driver scenery input is not pinned: " + name);
            return PreparedLocalVehicleStore98.Read(path, maximum, pin);
        }

        string receipt = Path.Combine(directory, "editor-scene.json");
        if (!pins.TryGetValue(receipt, out string? receiptPin) ||
            receiptPin is not (SurveyorHighlandObsEditor98.SceneInputSha98 or ExpandedSceneSha))
            throw new InvalidDataException("Highland Driver scenery requires a verified installed editor cohort.");
        using var proof = JsonDocument.Parse(ReadPinned("editor-scene.json", 8192, receiptPin));
        var source = proof.RootElement;
        if (source.GetProperty("schema").GetString() != "trainzlab-highland-surveyor-editor-scene/1" ||
            source.GetProperty("routeKuid").GetString() != HighlandProfile4Placement98.RouteKuid)
            throw new InvalidDataException("Highland Driver scenery provenance differs.");
        var members = source.GetProperty("members");
        byte[] originalView = ReadPinned("mapfile.obs", 64 * 1024, members.GetProperty("mapfile.obs").GetString()!);
        if (!originalView.AsSpan().SequenceEqual(original[RouteMember]) ||
            !original[ProfileMember].AsSpan().SequenceEqual(edited[ProfileMember]))
            throw new InvalidDataException("Highland Driver scenery changed another OBS cohort.");

        const string ownersFile = "placed-scene-owners.json";
        using var owners = JsonDocument.Parse(ReadPinned(ownersFile, 2 * 1024 * 1024, members.GetProperty(ownersFile).GetString()!));
        var movable = owners.RootElement.GetProperty("actors").EnumerateArray()
            .Where(row => row.TryGetProperty("positionWritable", out var allowed) && allowed.GetBoolean())
            .Select(row => row.GetProperty("id").GetUInt32()).ToHashSet();
        if (movable.Count != source.GetProperty("movableActors").GetInt32())
            throw new InvalidDataException("Highland Driver scenery has an incomplete move authority.");
        var sound = UserScenerySoundPosePlan93.TryOpenHighland98(sceneRoot);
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
        return new(sceneRoot, edited[RouteMember], edited[ProfileMember], edits.Select(edit => edit.Actor).ToArray(), sound);
    }

    internal IReadOnlyList<(int Placement, Vector3 Position)> Bind(SceneAssets assets, string originalBundle)
    {
        if (!string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(assets.AssetsDir)), sceneRoot, StringComparison.OrdinalIgnoreCase) ||
            assets.HighlandProfile498 is null)
            throw new InvalidDataException("Highland saved scenery belongs to another source scene or profile.");
        string profile = Path.Combine(originalBundle, "source", "session");
        UserSessionRegistry93.NoLinks(profile);
        var adapter = new SurveyorHighlandObsEditor98(assets, profile);
        var raw = adapter.CaptureOriginalMembers().ToDictionary(row => row.Key, row =>
        {
            string path = Path.Combine(originalBundle, "source", row.Key);
            UserSessionRegistry93.NoLinks(path);
            return PreparedLocalVehicleStore98.Read(path, 256 * 1024, NativeBytes.Hash(row.Value));
        }, StringComparer.Ordinal);
        adapter.RequireOriginalMembers(raw);
        var edits = adapter.CaptureMoves(routeView, profileView);
        if (!actors.SequenceEqual(edits.Select(row => row.Actor)) || adapter.SceneBindings98 is not { } bindings)
            throw new InvalidDataException("Highland saved translations differ from their loaded source actors.");
        return edits.SelectMany(edit => bindings.Actor(new(false, edit.Actor)).PlacementIndices
            .Select(index => (index, WorldPosition(edit.After)))).ToArray();
    }

    internal static Vector3 WorldPosition(SurveyorNativeCoordinate position)
    {
        uint sector = (uint)(ushort)position.SectorX | ((uint)(ushort)position.SectorY << 16);
        var (board, local) = NativeTerrainProjection.Normalize(sector, new(position.X, position.Y, position.Z));
        return new(local.X + (short)board * 720f, local.Z, -(local.Y + (short)(board >> 16) * 720f));
    }
}
