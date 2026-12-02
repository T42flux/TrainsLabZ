using System.Collections.Frozen;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;
using RetainedSurveyorLayerOccurrence98 = TrainzLab.Engine.Scene.RetainedSurveyorLayerOccurrence98;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed partial class SurveyorHighlandObsEditor98
{
    internal const string SceneInputRoot98 = "surveyor-obs98";
    internal const string SceneInputSha98 = "6c570096a6ccbbab281f2287786fc89112204888b56dad0a74ae694f7e787509";
    internal SurveyorSceneBindings? SceneBindings98 { get; private set; }
    internal IReadOnlyDictionary<SurveyorNativeKuid, string>? SceneResourceNames98 { get; private set; }
    internal IReadOnlySet<uint>? MovableActorIds98 { get; private set; }
    internal IReadOnlyList<RetainedSurveyorLayerOccurrence98> RetainedLayers98 { get; private set; } =
        Array.Empty<RetainedSurveyorLayerOccurrence98>();

    private (byte[] View, IReadOnlyDictionary<uint, Scenery> Actors) ReadInstalledScenery98(SceneAssets assets, string directory)
    {
        const string supportTowerSceneSha = "9f1f74cfdd30789d54d71d8bbe051a53581ef19653c5d34241782ccc50d79e15";
        string expected = assets.Placements.Count == 1161 ? supportTowerSceneSha : SceneInputSha98;
        using var proof = JsonDocument.Parse(ReadMember(directory, "editor-scene.json", expected, 8192));
        var source = proof.RootElement;
        string? SourceText(string key) => source.GetProperty(key).GetString();
        if (SourceText("schema") != "trainzlab-highland-surveyor-editor-scene/1" ||
            SourceText("routeKuid") != HighlandProfile4Placement98.RouteKuid ||
            assets.Placements.Count != source.GetProperty("actualPlacements").GetInt32())
            throw new InvalidDataException("Highland editor scene inputs belong to another loaded scene.");
        var pins = source.GetProperty("members");
        string Pin(string name) => pins.GetProperty(name).GetString()!;
        byte[] view = ReadMember(directory, "mapfile.obs", Pin("mapfile.obs"), 64 * 1024);
        byte[] mapping = ReadMember(directory, "source_scenery.json", Pin("source_scenery.json"), 64 * 1024);
        using var ownership = JsonDocument.Parse(ReadMember(directory, "placed-scene-owners.json", Pin("placed-scene-owners.json"), 2 * 1024 * 1024));
        using var resources = JsonDocument.Parse(ReadMember(directory, "resources/index.json", Pin("resources/index.json"), 64 * 1024));
        _ = ReadMember(directory, "scenery_assembly.json", Pin("scenery_assembly.json"), 64 * 1024);

        var bindings = new SurveyorSceneBindings(view, mapping, Pin("mapfile.obs"), Pin("source_scenery.json"));
        var typed = bindings.Actors.ToDictionary(row => row.Key.Id);
        var scenery = new Dictionary<uint, Scenery>();
        var movable = new HashSet<uint>();
        var allIds = new HashSet<uint>();
        var allPlacements = new HashSet<int>();
        var retainedLayers = new List<RetainedSurveyorLayerOccurrence98>();
        int placedActors = 0;
        foreach (var row in ownership.RootElement.GetProperty("actors").EnumerateArray())
        {
            uint id = Word(row, "id");
            var origin = _actorOrigins[id];
            var record = _actors[id];
            var indices = row.GetProperty("indices").EnumerateArray().Select(value => value.GetInt32()).ToArray();
            if (!allIds.Add(id) || origin.Member != "route/" + row.GetProperty("sourceMember").GetString() ||
                origin.Offset != row.GetProperty("sourceOffset").GetInt32() || record.Asset.ToString() != row.GetProperty("sourceKuid").GetString() ||
                indices.Any(index => (uint)index >= (uint)assets.Placements.Count || !allPlacements.Add(index)))
                throw new InvalidDataException("Highland editor scene has stale source or placement ownership: " + id);
            if (indices.Length != 0) placedActors++;
            if (!typed.Remove(id, out var binding))
            {
                if (indices.Length != 0)
                {
                    byte[] sourceRecord = _members[origin.Member];
                    int offset = record.PayloadOffset;
                    bool compact = record.Tag == 0x6d6f6273; // sbom
                    if (!compact && (record.Tag is not (MapObject or 0x73674f62 or 0x74734f32 or 0x74744f62) ||
                        NativeBytes.U32(sourceRecord, offset) != 5))
                        throw new InvalidDataException("Highland layer occurrence lacks a proven MapObject5 owner: " + id);
                    int actorOffset = offset + (compact ? 0 : 10);
                    if (actorOffset + 33 >= offset + record.PayloadLength || sourceRecord[actorOffset] != 3)
                        throw new InvalidDataException("Highland layer occurrence lacks a proven Actor3 layer field: " + id);
                    var occurrence = new SurveyorLayerOccurrence26(new(false, id), record.Tag, record.Asset, indices);
                    retainedLayers.Add(new(occurrence, sourceRecord[actorOffset + 33]));
                }
                continue;
            }
            string name = row.GetProperty("name").GetString()!;
            byte[] raw = _members[origin.Member];
            int actor = record.PayloadOffset + (record.Tag == MapObject ? 10 : 0);
            var position = SurveyorNativeCoordinate.Read(raw, actor + 1);
            uint sector = (uint)(ushort)position.SectorX | ((uint)(ushort)position.SectorY << 16);
            var (board, local) = NativeTerrainProjection.Normalize(sector, new(position.X, position.Y, position.Z));
            var world = new Vector3(local.X + (short)board * 720f, local.Z, -(local.Y + (short)(board >> 16) * 720f));
            if (indices.Length == 0 || !indices.SequenceEqual(binding.PlacementIndices) || binding.Actor.Asset != record.Asset ||
                binding.Actor.Tag != record.Tag || binding.Actor.Position != position ||
                binding.Actor.YawBits != NativeBytes.U32(raw, actor + 17) || binding.Actor.Rotation1Bits != NativeBytes.U32(raw, actor + 21) ||
                binding.Actor.Rotation2Bits != NativeBytes.U32(raw, actor + 25) || binding.Actor.Layer != raw[actor + 33] ||
                indices.Any(index => assets.Placements[index].Position != world || assets.Placements[index].Name != name ||
                    (uint)assets.Placements[index].MeshId >= (uint)assets.Meshes.Count || assets.Placements[index].SourceAttached))
                throw new InvalidDataException("Highland typed scenery projection differs from its original live owner: " + id);
            if (row.GetProperty("positionWritable").GetBoolean()) movable.Add(id);
            scenery.Add(id, new(id, indices[0], name, origin));
        }
        if (typed.Count != 0 || bindings.Unsupported.Count != 0 || !allIds.SetEquals(RouteActorIds) ||
            allPlacements.Count != assets.Placements.Count || placedActors != source.GetProperty("placedActors").GetInt32() ||
            scenery.Count != source.GetProperty("sceneryActors").GetInt32() || movable.Count != source.GetProperty("movableActors").GetInt32())
            throw new InvalidDataException("Incomplete Highland editor scene or opaque owner coverage.");

        var labels = new Dictionary<SurveyorNativeKuid, string>();
        var indicesAssigned = new HashSet<uint>();
        foreach (var row in resources.RootElement.GetProperty("installedSceneModels").EnumerateObject())
        {
            var model = row.Value;
            var actors = model.GetProperty("actors").EnumerateArray().Select(value => value.GetUInt32()).ToArray();
            var key = _actors[actors.First()].Asset;
            string label = model.GetProperty("name").GetString()!;
            if (label.Length == 0 || model.GetProperty("sourceKuid").GetString() != key.ToString() ||
                actors.Any(id => !scenery.ContainsKey(id) || _actors[id].Asset != key || !indicesAssigned.Add(id)) || !labels.TryAdd(key, label))
                throw new InvalidDataException("Invalid Highland installed resource owner: " + row.Name);
        }
        if (indicesAssigned.Count != scenery.Count)
            throw new InvalidDataException("An original Highland scenery resource is unresolved.");
        SceneResourceNames98 = labels.ToFrozenDictionary();
        MovableActorIds98 = movable.ToFrozenSet();
        SceneBindings98 = bindings;
        RetainedLayers98 = retainedLayers.AsReadOnly();
        return (view, scenery.ToFrozenDictionary());
    }
}
