"""Supplier edits added with wq.py."""

edit('ClassicSourceTrackside98.cs', r'''            bool isSignal = kind == "mosignal", isSpeedboard = kind == "mospeedboard";
            // The original MOTrackside spec sets the restriction flag on tag presence.
            bool hasSpeed = !isSignal && config.ContainsKey("speedlimit");''',
    r'''            bool isSignal = kind == "mosignal", isSpeedboard = kind == "mospeedboard";
            bool isJunction = kind == "mojunction";
            // The original MOTrackside spec sets the restriction flag on tag presence.
            bool hasSpeed = !isSignal && !isJunction && config.ContainsKey("speedlimit");''')

edit('ClassicSourceTrackside98.cs', r'''                    (!isSignal || buffer) && field == "surveyor-only" ||
                    isSignal &&''',
    r'''                    (!isSignal && !isJunction || buffer) && field == "surveyor-only" ||
                    isJunction && field is ("mode0" or "mode1" or "soundscript") ||
                    isSignal &&''')

edit('ClassicSourceTrackside98.cs', r'''        internal static Dictionary<string, object> PortableRow(Owner owner, IReadOnlyList<string> meshes,''',
    r'''        internal static string[] ReadLegacyJunctionModes(Dictionary<string, object> config)
        {
            if (config.ContainsKey("mesh-table"))
                throw new InvalidDataException("A Classic junction mesh table needs its own mode reader.");
            string[] modes = [Mode("mode0"), Mode("mode1")];
            if (modes[0].Equals(modes[1], StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Classic junction modes must have distinct authored members.");
            return modes;

            string Mode(string field)
            {
                string? directory = Text(config, field);
                if (string.IsNullOrWhiteSpace(directory) || directory.Contains('/') || directory.Contains('\\'))
                    throw new InvalidDataException("Classic legacy junction needs an authored mode directory: " + field);
                return SourcePath(directory + "/" + directory + ".im");
            }
        }

        internal static Dictionary<string, object> PortableRow(Owner owner, IReadOnlyList<string> meshes,''')

edit('ClassicStaticScenery98.cs', r'''            if (kind is not (SceneryKind or "mospeedboard" or "mosignal"))
                throw new InvalidDataException("Native Classic static scenery preparation requires scenery or a supported trackside kind.");''',
    r'''            if (kind is not (SceneryKind or "mospeedboard" or "mosignal" or "mojunction"))
                throw new InvalidDataException("Native Classic static scenery preparation requires scenery or a supported trackside kind.");
            bool isJunction = kind == "mojunction";
#if !TRAINZLAB_SURVEYOR_90S1
            if (isJunction)
                throw new InvalidDataException("Classic junctions require the native junction placement runtime.");
#endif''')

edit('ClassicStaticScenery98.cs', r'''            return new(key, name, dependencies, rotation, ReadMeshReferences(config, trackside is not null), kind, trackside)
            {
                Night98 = trackside is null ? RawSceneryNight98.Read(config) : RawSceneryNight98.None,
                Sound98 = trackside is null ? RawScenerySound98.Read(configName, bytes, config) : null,''',
    r'''            var meshes = isJunction ? RawTrackside.ReadLegacyJunctionModes(config) : ReadMeshReferences(config, trackside is not null);
            var sound = trackside is null || isJunction ? RawScenerySound98.Read(configName, bytes, config) : null;
            if (isJunction) RawScenerySound98.RequireJunctionToggle(sound);
            return new(key, name, dependencies, rotation, meshes, kind, trackside)
            {
                Night98 = trackside is null ? RawSceneryNight98.Read(config) : RawSceneryNight98.None,
                Sound98 = sound,''')

edit('ClassicStaticScenery98.cs', r'''            var meshFiles = new List<string>();
            string kind = owner.Trackside is null ? SceneryKind : "trackside";''',
    r'''            var meshFiles = new List<string>();
            bool isJunction = owner.SourceKind == "mojunction";
            var modeStarts = isJunction ? new List<int>(2) : null;
            string kind = owner.Trackside is null ? SceneryKind : "trackside";''')

edit('ClassicStaticScenery98.cs', r'''                string member = ClassicStaticIm98.ResolveMember(files, reference, kind);
                if (lamps''',
    r'''                string member = ClassicStaticIm98.ResolveMember(files, reference, kind);
                modeStarts?.Add(parts.Count);
                if (lamps''')

edit('ClassicStaticScenery98.cs', r'''            if (owner.Trackside is { } trackside)
                description.Add("trackside", RawTrackside.PortableRow(trackside, meshFiles, lamps, materials));
            else''',
    r'''            if (owner.Trackside is { } trackside)
            {
                var tracksideRow = RawTrackside.PortableRow(trackside, meshFiles, lamps, materials);
                if (modeStarts is not null)
                {
                    int modeWidth = modeStarts[1];
                    if (modeWidth < 1 || parts.Count != 2 * modeWidth)
                        throw new InvalidDataException("Classic junction needs equal draw-part counts in both authored modes.");
                    tracksideRow.Add("junctionPartsPerMode", modeWidth);
                    if (owner.Sound98 is { } toggle)
                    {
                        var definition = RawScenerySound98.Definition(toggle, owner.Name, files, "mojunction");
                        if (definition["missingSamples"] is JsonArray { Count: > 0 })
                            throw new InvalidDataException("Classic junction is missing its authored toggle recording.");
                        description.Add("sound", definition);
                    }
                }
                description.Add("trackside", tracksideRow);
            }
            else''')

edit('ClassicScenerySound98.cs', r'''            internal static JsonObject Definition(Declaration declaration, string name, Dictionary<string, byte[]> files)
            {''',
    r'''            internal static void RequireJunctionToggle(Declaration? declaration)
            {
                if (declaration is null) return;
                if (declaration.Groups is not [var group] || group.Name != "toggle" ||
                    group.Parameters["trigger"]?.GetValue<string>() != "toggle" ||
                    group.Samples is not [var sample] || !sample.EndsWith(".wav", StringComparison.Ordinal) ||
                    group.Parameters.Any(pair => pair.Key is not ("trigger" or "distance" or "nostartdelay" or "repeat-delay" or "sound")))
                    throw new InvalidDataException("Classic junction needs one authored positional toggle WAV group.");
            }

            internal static JsonObject Definition(Declaration declaration, string name, Dictionary<string, byte[]> files,
                string kind = "scenery")
            {''')

edit('ClassicScenerySound98.cs', r'''                    ["name"] = name, ["kind"] = "scenery", ["groups"] = groups, ["files"] = rows, ["missingSamples"] = missing,''',
    r'''                    ["name"] = name, ["kind"] = kind, ["groups"] = groups, ["files"] = rows, ["missingSamples"] = missing,''')

edit('SurveyorManualJunctionWire98.cs', r'''        if (row.Tag != Tag || row.PayloadLength != 67 || !Supports(row.Asset) || bytes[row.PayloadOffset + 48] != 0)''',
    r'''        if (row.Tag != Tag || row.PayloadLength != 67 || bytes[row.PayloadOffset + 48] != 0)''')

edit('SurveyorManualJunctionWire98.cs', r'''        if (!Supports(new(frame.Content, frame.PackedUser)) || prefix.Length != 44 ||''',
    r'''        // The factory writes the same no-window wire for installed legacy junction resources.
        // Presence and type of a new owner are checked by the loaded palette and projection.
        if (new SurveyorNativeKuid(frame.Content, frame.PackedUser).IsNullResource97f11 || prefix.Length != 44 ||''')

edit('InstalledSignals98.cs', r'''        internal TrainzLab.Assets.LocalTrackSignal98? LocalSignal98 { get; init; }''',
    r'''        internal TrainzLab.Assets.LocalTrackSignal98? LocalSignal98 { get; init; }
        internal int[][]? JunctionModeParts98 { get; init; }''')

edit('LocalTrackside98.cs', r'''using TrainzLab.Engine.Surveyor.ManagedS1;''',
    r'''using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.EditorIntegration;''')

edit('LocalTrackside98.cs', r'''        // The original factory at 0x1b32b4 emits this frame for ordinary''',
    r'''        if (row.TryGetProperty("junctionPartsPerMode", out var modeSize))
        {
            int width = modeSize.GetInt32();
            if (width < 1 || width > 256 || meshCount != 2 * width || signal is not null ||
                row.TryGetProperty("speedMps", out _) || row.TryGetProperty("surveyorOnly", out _) ||
                row.TryGetProperty("bufferSpeedMps", out _))
                throw new InvalidDataException("A local junction requires two equally sized rigid modes and no signal, speed or visibility fields.");
            var modes = new[] { Enumerable.Range(meshStart, width).ToArray(), Enumerable.Range(meshStart + width, width).ToArray() };
            byte[] junctionFrame = SurveyorManualJunctionWire98.Create(key, 0, default, 0, 0, 0, true);
            return new(new(key, SurveyorManualJunctionWire98.Tag, name, false, junctionFrame, new(29, 1, 64, -1, 69))
            {
                InstalledOffset98 = offset,
                InstalledMeshes98 = modes[^1]
            }, new JsonObject
            {
                ["kuid"] = SurveyorTrackside97.Wire(key), ["tag"] = "bOnj", ["assetName"] = name,
                ["positionSource"] = "saved-track-coordinate-and-asset-offset"
            }, [])
            {
                MeshFiles98 = files,
                JunctionModeParts98 = modes
            };
        }

        // The original factory at 0x1b32b4 emits this frame for ordinary''')

edit('ClassicScenerySound98.cs', r'''        private static LocalScenerySound98? ReadLocalScenerySound98(JsonElement row, string root, SurveyorNativeKuid key)
        {
            if (!row.TryGetProperty("sound", out var sound)) return null;
            if (sound.GetProperty("kind").GetString() != "scenery" ||''',
    r'''        private static LocalScenerySound98? ReadLocalScenerySound98(JsonElement row, string root, SurveyorNativeKuid key,
            string kind = "scenery")
        {
            if (!row.TryGetProperty("sound", out var sound)) return null;
            if (sound.GetProperty("kind").GetString() != kind ||''')

edit('ClassicScenerySound98.cs', r'''                ["kind"] = "scenery",
                ["groups"] = JsonNode.Parse(sound.GetProperty("groups").GetRawText()),''',
    r'''                ["kind"] = kind,
                ["groups"] = JsonNode.Parse(sound.GetProperty("groups").GetRawText()),''')

edit('ClassicScenerySound98.cs', r'''            LocalKuidAddons98 loaded)
        {
            if (ReadLocalScenerySound98(row, root, key) is not { } sound) return;''',
    r'''            LocalKuidAddons98 loaded, string kind = "scenery")
        {
            if (ReadLocalScenerySound98(row, root, key, kind) is not { } sound) return;''')

edit('LocalKuidAddons98.cs', r'''        LocalTrackSignal98? localSignal = null;
#endif''',
    r'''        LocalTrackSignal98? localSignal = null;
        bool localJunction = false;
#endif''')

edit('LocalKuidAddons98.cs', r'''            if (trackside.TryGetProperty("signal", out var definition))
            {''',
    r'''            localJunction = trackside.TryGetProperty("junctionPartsPerMode", out _);
            if (localJunction)
                ReadLocalScenerySound98(row, root, key, "mojunction");
            if (trackside.TryGetProperty("signal", out var definition))
            {''')

edit('LocalKuidAddons98.cs', r'''                BindLocalScenerySound98(row, root, key, loaded);
            }
#endif''',
    r'''                BindLocalScenerySound98(row, root, key, loaded);
            }
            if (localJunction)
                BindLocalScenerySound98(row, root, key, loaded, "mojunction");
#endif''')

edit('SurveyorManualJunctionTracksideCatalogue98.cs', r'''        internal int PassiveMeshId => ModeMeshIds[^1];
    }''',
    r'''        internal int PassiveMeshId => ModeMeshIds[^1];
        internal int[][]? LocalModeParts98 { get; init; }
    }''')

edit('SurveyorManualJunctionTracksideCatalogue98.cs', r'''            template = rows.FirstOrDefault(row => row.Key == key);
            return template is not null;''',
    r'''            template = rows.FirstOrDefault(row => row.Key == key);
            if (template is null && assets.LocalAddons98.Trackside.TryGetValue(key, out var entry) &&
                entry.JunctionModeParts98 is { } modes)
                template = new(key, entry.Template.Name, entry.Template.InstalledOffset98!.Value, [modes[0][0], modes[1][0]])
                {
                    LocalModeParts98 = modes
                };
            return template is not null;''')

edit('SurveyorManualJunctionTracksideCatalogue98.cs', r'''            return SurveyorS1Resource.FromScenePrototype97(junction.Key, junction.Name,
                0x3c8efa35, new[] { (initial, assets.Meshes[initial], Matrix4.Identity) });''',
    r'''            int[] parts = junction.LocalModeParts98?[0] ?? [initial];
            return SurveyorS1Resource.FromScenePrototype97(junction.Key, junction.Name, 0x3c8efa35,
                parts.Select(id => (id, assets.Meshes[id], Matrix4.Identity)).ToArray());''')

edit('NativeObsSceneProjection93.ManualJunction98.cs', r'''        int index = placements.Count;
        string bank = Bank(actor.Key);
        string kuid = NativeDomainBytes93.Kuid(actor.Resource);
        placements.Add(new() { MeshId = controlsPoint ? resource.PreviewMeshId : resource.PassiveMeshId, Position = position, YawDeg = yaw,
            Scale = 1, Name = $"native-junction:{bank}:{actor.Key.Id}", SourceAttached = true });
        records.Add(new JsonObject { ["bank"] = bank, ["recordOffset"] = actor.IdOffset + 4,
            ["recordId"] = actor.Key.Id, ["tag"] = "bOnj", ["kuid"] = kuid, ["placementIndices"] = Array([index]),
            ["manualModeMeshes98"] = new JsonArray(controlsPoint && resource.ModeMeshIds.Count > 1
                ? resource.ModeMeshIds.Select(mesh => (JsonNode?)JsonValue.Create(mesh)).ToArray() : []) });''',
    r'''        string bank = Bank(actor.Key);
        string kuid = NativeDomainBytes93.Kuid(actor.Resource);
        int[] meshes = resource.LocalModeParts98?[controlsPoint ? 0 : 1] ??
            [controlsPoint ? resource.PreviewMeshId : resource.PassiveMeshId];
        int[] indices = Enumerable.Range(placements.Count, meshes.Length).ToArray();
        foreach (int mesh in meshes)
            placements.Add(new() { MeshId = mesh, Position = position, YawDeg = yaw,
                Scale = 1, Name = $"native-junction:{bank}:{actor.Key.Id}", SourceAttached = true });
        var row = new JsonObject { ["bank"] = bank, ["recordOffset"] = actor.IdOffset + 4,
            ["recordId"] = actor.Key.Id, ["tag"] = "bOnj", ["kuid"] = kuid, ["placementIndices"] = Array(indices),
            ["manualModeMeshes98"] = new JsonArray(controlsPoint && resource.LocalModeParts98 is null && resource.ModeMeshIds.Count > 1
                ? resource.ModeMeshIds.Select(mesh => (JsonNode?)JsonValue.Create(mesh)).ToArray() : []) };
        if (controlsPoint && resource.LocalModeParts98 is { } modes)
            row.Add("manualModePartMeshes98", new JsonArray(modes.Select(mode => (JsonNode?)Array(mode)).ToArray()));
        records.Add(row);''')

edit('NativeObsSceneProjection93.ManualJunction98.cs', r'''            ["yaw"] = yaw, ["placementIndices"] = Array([index]) });
        return new(actor,position,yaw,coordinate,[index],hidden);''',
    r'''            ["yaw"] = yaw, ["placementIndices"] = Array(indices) });
        return new(actor,position,yaw,coordinate,indices,hidden);''')

edit('NativeJunctionVisualCatalogue89.cs', r'''            if (record.TryGetProperty("manualModeMeshes98",out var manualModes))''',
    r'''#if TRAINZLAB_SURVEYOR_90S1
            if (record.TryGetProperty("manualModePartMeshes98", out var installedModes))
            {
                var authored = assets?.LocalAddons98.Trackside.Where(pair => pair.Value.JunctionModeParts98 is not null &&
                    NativeDomainBytes93.Kuid(pair.Key) == kuid).Select(pair => pair.Value).SingleOrDefault();
                var parts = record.GetProperty("placementIndices").EnumerateArray().Select(part => part.GetInt32()).ToArray();
                int[][] partModes = installedModes.EnumerateArray()
                    .Select(mode => mode.EnumerateArray().Select(part => part.GetInt32()).ToArray()).ToArray();
                int localOffset = record.GetProperty("recordOffset").GetInt32();
                if (authored?.JunctionModeParts98 is not { } validModes || partModes.Length != 2 ||
                    !validModes[0].SequenceEqual(partModes[0]) || !validModes[1].SequenceEqual(partModes[1]) ||
                    parts.Length != partModes[0].Length || partModes[0].Length != partModes[1].Length ||
                    !attached.TryGetValue((Bank(record), localOffset), out var localAttachment) ||
                    localAttachment.GetProperty("kuid").GetString() != kuid)
                    throw new InvalidDataException("A local Junction's model modes differ from its exact installed parts.");
                uint actor = record.GetProperty("recordId").GetUInt32();
                uint handle = localAttachment.GetProperty("resolvedHandle").GetUInt32();
                float distance = localAttachment.GetProperty("resolvedDistance").GetSingle();
                bool forward = localAttachment.GetProperty("resolvedForward").GetBoolean();
                for (int i = 0; i < parts.Length; i++)
                    result.Add(parts[i], new(actor, parts[i], handle, distance, forward, [partModes[0][i], partModes[1][i]]));
                continue;
            }
#endif
            if (record.TryGetProperty("manualModeMeshes98",out var manualModes))''')

edit('ClassicSourceImports98.cs', r'''            return IsRouteOwner(kind) || kind is "groundtexture" or "consist" or "scenery" or "track" or "bridge" or "mospeedboard" or "mosignal" ||''',
    r'''            return IsRouteOwner(kind) || kind is "groundtexture" or "consist" or "scenery" or "track" or "bridge" or "mospeedboard" or "mosignal" or "mojunction" ||''')

edit('ClassicSourceImports98.cs', r'''            "scenery" or "mospeedboard" or "mosignal" => ClassicStaticScenery98.ValidateOwnerMetadata(configName, config, expected),''',
    r'''            "scenery" or "mospeedboard" or "mosignal" or "mojunction" => ClassicStaticScenery98.ValidateOwnerMetadata(configName, config, expected),''')

edit('ClassicSourceImports98.cs', r'''            "scenery" or "mospeedboard" or "mosignal" => ClassicStaticScenery98.ConvertOwner(files, key, downloadStationId, cancellation),''',
    r'''            "scenery" or "mospeedboard" or "mosignal" or "mojunction" => ClassicStaticScenery98.ConvertOwner(files, key, downloadStationId, cancellation),''')

edit('ClassicStaticScenery98.cs', r'''                    if (modeWidth < 1 || parts.Count != 2 * modeWidth)''',
    r'''                    if (modeWidth is < 1 or > 256 || parts.Count != 2 * modeWidth)''')

edit('ClassicScenerySound98.cs', r'''                    group.Parameters["trigger"]?.GetValue<string>() != "toggle" ||''',
    r'''                    group.Parameters["trigger"] is not JsonValue trigger || !trigger.TryGetValue(out string? value) || value != "toggle" ||''')

edit('LocalKuidAddons98.cs', r'''            if (localJunction)
                ReadLocalScenerySound98(row, root, key, "mojunction");''',
    r'''            if (localJunction)
                RequireLocalJunctionSource98(row, trackside, root, key, name, packagePreview);''')

edit('LocalTrackside98.cs', r'''    private static InstalledSignals98.Entry ReadLocalTrackside98(JsonElement row, SurveyorNativeKuid key,''',
    r'''    private static void RequireLocalJunctionSource98(JsonElement asset, JsonElement row, string root,
        SurveyorNativeKuid key, string name, bool packagePreview)
    {
        string original = PortablePath98(root, PortableOriginalFolder98(key));
        string configPath = Path.Combine(original, "config.chump");
        if (!File.Exists(configPath)) configPath = Path.Combine(original, "config.txt");
        byte[] config = PreparedLocalVehicleStore98.Read(configPath, 1024 * 1024);
        var owner = ClassicSourceGroundTextures98.RawScenery.ReadOwner(Path.GetFileName(configPath), config, key);
        int width = row.GetProperty("junctionPartsPerMode").GetInt32();
        if (owner.SourceKind != "mojunction" || owner.Trackside is not { } trackside ||
            owner.Name != name || width is < 1 or > 256 ||
            BitConverter.SingleToInt32Bits(trackside.Offset) != BitConverter.SingleToInt32Bits(row.GetProperty("offset").GetSingle()))
            throw new InvalidDataException("The local junction descriptor differs from its original owner.");
        var files = row.GetProperty("meshFiles").EnumerateArray().Select(file => file.GetString()).ToArray();
        if (files.Length != width * 2 || !files.Take(width).All(file =>
                string.Equals(file, owner.MeshReferences[0], StringComparison.OrdinalIgnoreCase)) ||
            !files.Skip(width).All(file => string.Equals(file, owner.MeshReferences[1], StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("The local junction mode parts differ from their original file references.");
        bool ambientOnly = row.TryGetProperty("ambientOnly", out var light) && light.GetBoolean();
        if (row.TryGetProperty("unlit", out _) || trackside.AmbientOnly98 != ambientOnly)
            throw new InvalidDataException("The local junction lighting differs from its authored light value.");
        var sound = ReadLocalScenerySound98(asset, root, key, "mojunction");
        if (owner.Sound98 is null && sound is null) return;
        if (owner.Sound98 is null || sound is null ||
            sound.Definition.GetProperty("missingSamples").GetArrayLength() != 0)
            throw new InvalidDataException("The local junction SoundScript differs from its original owner.");
        var toggle = owner.Sound98.Groups.Single();
        var groups = sound.Definition.GetProperty("groups");
        var prepared = groups.GetProperty(toggle.Name);
        if (groups.EnumerateObject().Count() != 1 ||
            !prepared.GetProperty("samples").EnumerateArray().Select(sample => sample.GetString()).SequenceEqual(toggle.Samples) ||
            !JsonNode.DeepEquals(JsonNode.Parse(prepared.GetProperty("parameters").GetRawText()), toggle.Parameters))
            throw new InvalidDataException("The local junction toggle policy differs from its authored SoundScript.");
        if (packagePreview)
        {
            string sample = toggle.Samples.Single();
            var sources = sound.Samples.Where(item => item.Sample == sample).ToArray();
            if (sources.Length != 1 || !sources[0].Path.Equals(Path.GetFullPath(PortablePath98(original, sample)),
                    StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The local junction toggle recording differs from its original member.");
            _ = PreparedLocalVehicleStore98.Read(sources[0].Path, 16 * 1024 * 1024, sources[0].Sha256);
        }
    }

    private static InstalledSignals98.Entry ReadLocalTrackside98(JsonElement row, SurveyorNativeKuid key,''')

edit('ClassicStaticScenery98.cs', r'''using System.Text.Json;''',
    r'''using System.Text.Json;
using System.Text.Json.Nodes;''')
