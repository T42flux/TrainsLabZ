using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static class ClassicStaticScenery98
{
    internal static SurveyorNativeKuid ValidateOwnerMetadata(string configName, byte[] bytes, SurveyorNativeKuid? expected = null) =>
        ClassicSourceGroundTextures98.RawScenery.ReadOwner(configName, bytes, expected).Key;

    internal static ClassicSourceGroundTextures98.Package ConvertOwner(Dictionary<string, byte[]> members,
        SurveyorNativeKuid? expected, string? downloadStationId, CancellationToken cancellation) =>
        ClassicSourceGroundTextures98.RawScenery.Convert(members, expected, downloadStationId, cancellation);
}

public static partial class ClassicSourceGroundTextures98
{
    internal static class RawScenery
    {
        private const string SceneryKind = "scenery";
        private static readonly string[] UnsupportedFields =
        [
            // Claude, 2 Dec 2026: nightmode and soundscript are read by RawSceneryNight98 and RawScenerySound98.
            "track", "track-lod-tree", "trackside", "bridgetrack", "attached-track",
            "snapgrid", "snapmode", "rotate-yz", "animation-loop-speed",
        ];
        private static readonly string[] UnsupportedMeshFields =
            ["anim", "animation-loop-speed", "att", "att-parent", "mesh-asset", "effects"];

        internal sealed record Owner(SurveyorNativeKuid Key, string Name, string[] Dependencies,
            double RotationRadians, IReadOnlyList<string> MeshReferences, string SourceKind, RawTrackside.Owner? Trackside)
        {
            internal RawSceneryNight98.Declaration Night98 { get; init; } = RawSceneryNight98.None;
            internal bool LegacyBody98 { get; init; }
            internal RawScenerySound98.Declaration? Sound98 { get; init; }
            internal RawScenerySmoke98.Definition[] Smoke98 { get; init; } = [];
            internal RawFixedTrack98.Track[] FixedTrack98 { get; init; } = [];
            internal (string? Mesh, ClassicSceneryActorNames98.Declaration Style)? ActorName98 { get; init; }
            internal SurveyorNativeKuid? MeshLibrary98 { get; init; }
            internal RawCrossingAnimation98.Declaration? CrossingAnimation98 { get; init; }
            internal IReadOnlyDictionary<int, RawSceneryAnimation98.Declaration> Animations98 { get; init; } =
                new Dictionary<int, RawSceneryAnimation98.Declaration>();
        }

        internal static Owner ReadOwner(string configName, byte[] bytes, SurveyorNativeKuid? expected = null)
        {
            if (bytes.Length is 0 or > MiB || !IsConfig(configName))
                throw new InvalidDataException("Classic scenery needs an original config within 1 MiB.");
            var config = configName.Equals("config.chump", StringComparison.OrdinalIgnoreCase)
                ? BinaryConfig(bytes) : TextConfig(bytes);
            string? kind = Text(config, "kind")?.ToLowerInvariant();
            if (kind is not (SceneryKind or "mospeedboard" or "mosignal" or "mojunction" or RawFixedTrack98.Kind or RawFixedTrack98.Crossing))
                throw new InvalidDataException("Native Classic static scenery preparation requires scenery or a supported trackside kind.");
            bool isJunction = kind == "mojunction";
            bool isCrossing = kind == RawFixedTrack98.Crossing;
            bool hasCompoundTracks = isCrossing || kind == RawFixedTrack98.Kind;
#if !TRAINZLAB_SURVEYOR_90S1
            if (hasCompoundTracks)
                throw new InvalidDataException("Classic attached track requires native compound authoring.");
            if (isJunction)
                throw new InvalidDataException("Classic junctions require the native junction placement runtime.");
#endif
            foreach (var (field, value) in config)
                CheckUnrestrictedField("Classic scenery", field, value);
            if (new[] { "script", "class" }.Any(field => config.GetValueOrDefault(field) is not (null or "" or 0)))
                throw new InvalidDataException("Classic scenery script or runtime class requires its own port.");
            bool binary = configName.Equals("config.chump", StringComparison.OrdinalIgnoreCase);
            RawTrackside.Owner? trackside = null;
            if (isCrossing) _ = RawFixedTrack98.CrossingHeightLimits(config);
            var fixedTrack = hasCompoundTracks ? RawFixedTrack98.ReadTracks(config, isCrossing) : [];
            if (!hasCompoundTracks && (kind != SceneryKind || config.ContainsKey("trackside")))
                trackside = RawTrackside.Read(config, kind, binary ? bytes : null);
            else if (!hasCompoundTracks)
                foreach (string field in config.Keys)
                    if (UnsupportedFields.Contains(field))
                        throw new InvalidDataException("Classic scenery field requires its own runtime support: " + field);

            var key = OwnerKuid(config.GetValueOrDefault("kuid"), expected);
#if TRAINZLAB_SURVEYOR_90S1
            if (trackside is not null && TrainzLab.Engine.Surveyor.ManagedS1.SurveyorTrackside97.IsMark(key))
                throw new InvalidDataException("An installed Track Mark needs its dedicated native marker receiver.");
#endif
            string? authoredName = trackside is null
                ? FirstText(config, "username", "asset-filename")
                : FirstText(config, "username", "name") ?? Text(config, "asset-filename");
            string name = authoredName is { Length: > 0 } ? authoredName : key.ToString();
            if (name.Length is < 1 or > 512 || name.Contains('\0'))
                throw new InvalidDataException("Invalid Classic scenery name.");
            var dependencies = Dependencies(config, "kuid-table")
                .Concat(fixedTrack.Select(track => track.Resource.ToString())).Distinct(StringComparer.Ordinal).ToArray();
            _ = Dependencies(config, "optional-kuid-table");
            double rotation = Degrees(config.GetValueOrDefault("rotstep", 1)) * (Math.PI / 180);
            if (!float.IsFinite((float)rotation) || rotation < 0)
                throw new InvalidDataException("Invalid authored scenery rotation increment.");
            var smoke = RawScenerySmoke98.Read(configName, bytes, config);
#if !TRAINZLAB_SURVEYOR_90S1
            if (smoke.Length > 0)
                throw new InvalidDataException("Classic scenery smoke requires the placed scenery runtime.");
#endif
            if (trackside is not null && smoke.Length > 0)
                throw new InvalidDataException("Classic Track Object smoke requires an attached emitter owner.");
            bool ordinary = trackside is null && !hasCompoundTracks;
            (string? Mesh, ClassicSceneryActorNames98.Declaration Style)? actorName = null;
            SurveyorNativeKuid? meshLibrary = null;
            var animations = new Dictionary<int, RawSceneryAnimation98.Declaration>();
            var crossingAnimation = isCrossing ? RawCrossingAnimation98.Read(config) : null;
            var meshes = crossingAnimation is { } motion ? new[] { motion.Mesh } :
                isJunction ? RawTrackside.ReadLegacyJunctionModes(config, trackside!.SurveyorJunctionAttachment98) : ReadMeshReferences(config, trackside is not null, ordinary, out actorName, out meshLibrary, animations);
            var night = trackside is null ? RawSceneryNight98.Read(config, allowUnlinkedHome: meshLibrary.HasValue) : RawSceneryNight98.None;
            if (meshLibrary is { } library)
            {
                if (library.IsNullResource97f11 || library.User == key.User && library.Content == key.Content)
                    throw new InvalidDataException("Invalid Classic scenery model library identity.");
                if (night.References.Count != 0)
                    throw new InvalidDataException("Classic library scenery with a separate night mesh needs its own linked poses.");
                dependencies = dependencies.Append(library.ToString()).Distinct(StringComparer.Ordinal).ToArray();
            }
            if (crossingAnimation is not null && (night.References.Count != 0 || smoke.Length != 0))
                throw new InvalidDataException("Classic animated crossing needs separate bindings for night meshes and emitters.");
            if (ordinary && actorName is null && ClassicSceneryActorNames98.Legacy(config) is { } legacyName)
                actorName = (null, legacyName);
            if (animations.Count != 0 && (meshLibrary.HasValue || actorName.HasValue || smoke.Length != 0))
                throw new InvalidDataException("Classic animated scenery needs separate transforms for linked meshes and effects.");
            var sound = trackside is null || isJunction ? RawScenerySound98.Read(configName, bytes, config) : null;
            if (isJunction) RawScenerySound98.RequireJunctionToggle(sound);
            return new(key, name, dependencies, rotation, meshes, kind, trackside)
            {
                Night98 = night,
                LegacyBody98 = ordinary && !config.ContainsKey("mesh-table"),
                Sound98 = sound,
                Smoke98 = smoke,
                FixedTrack98 = fixedTrack,
                ActorName98 = actorName,
                MeshLibrary98 = meshLibrary,
                Animations98 = animations,
                CrossingAnimation98 = crossingAnimation
            };
        }

        internal static Package Convert(Dictionary<string, byte[]> files, SurveyorNativeKuid? expected,
            string? downloadStationId, CancellationToken cancellation,
            (SurveyorNativeKuid Key, Dictionary<string, byte[]> Files)? library = null)
        {
            cancellation.ThrowIfCancellationRequested();
            var owner = files.TryGetValue("config.chump", out var binary) ? ReadOwner("config.chump", binary, expected) :
                files.TryGetValue("config.txt", out var text) ? ReadOwner("config.txt", text, expected) :
                throw new InvalidDataException("Classic scenery has no original config.chump or config.txt.");
            if (expected is { } key && owner.Key != key)
                throw new InvalidDataException("Classic scenery identity differs from its authored KUID: " + owner.Key);

            string original = OriginalFolder(owner.Key);
            string target = FormattableString.Invariant($"converted/{owner.Key.User}-{owner.Key.Content}-{owner.Key.Version}");
            var prepared = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            int total = 0;
            foreach (var (path, bytes) in files)
            {
                cancellation.ThrowIfCancellationRequested();
                Add(original + "/" + SourcePath(path), bytes);
            }

            var modelFiles = files;
            var portableDependencies = owner.Dependencies;
            if (owner.MeshLibrary98 is { } required)
            {
                if (library is not { } provider || provider.Key.User != required.User ||
                    provider.Key.Content != required.Content || provider.Key.Version < required.Version)
                    throw new InvalidDataException($"Classic scenery requires {required}. Import that model library dependency.");
                modelFiles = provider.Files;
                portableDependencies = portableDependencies.Append(provider.Key.ToString()).Distinct(StringComparer.Ordinal).ToArray();
            }

            var materials = new ClassicSourceSceneryMaterials98(modelFiles, cancellation);
            var signal = owner.Trackside?.Signal;
            bool hasIndexedLamps = signal is { Lamps.Length: > 0 };
            List<ClassicStaticIm98.Attachment>? lamps =
                hasIndexedLamps || signal is { LegacyMode0: true } ? [] : null;
            List<ClassicStaticIm98.Attachment>? smokeAnchors = owner.Smoke98.Length > 0 ? [] : null;
            List<ClassicStaticIm98.Attachment>? fixedAnchors = owner.FixedTrack98.Length > 0 ? [] : null;
            var nameAnchors = new List<ClassicStaticIm98.Attachment>();
            var meshFiles = new List<string>();
            bool isJunction = owner.SourceKind == "mojunction";
            var junctionAttachment = owner.Trackside?.SurveyorJunctionAttachment98;
            var modeStarts = isJunction ? new List<int>(2) : null;
            string kind = fixedAnchors is not null ? owner.SourceKind : owner.Trackside is null ? SceneryKind : "trackside";
            var parts = new List<(ClassicStaticIm98.Part Geometry, int MaterialIndex, string Name)>();
            long packedSize = 16;
            // Claude, 2 Dec 2026: authored night meshes follow the day parts (RawSceneryNight98).
            var nightParts98 = new List<int>();
            var animationRows = new List<RawSceneryAnimation98.Binding>();
            RawSceneryAnimation98.Binding? crossingAnimation = null;
            if (owner.Night98.LegacyAlias is { } legacy &&
                !string.Equals(ClassicStaticIm98.ResolveMember(modelFiles, legacy, kind),
                    ClassicStaticIm98.ResolveMember(modelFiles, owner.Night98.References[0], kind),
                    StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Classic scenery legacy and linked night references name different meshes.");
            var references = junctionAttachment is null ? owner.MeshReferences : owner.MeshReferences.Take(1);
            foreach (var (reference, night98, animation) in references.Select((reference, index) =>
                         (reference, false, owner.Animations98.GetValueOrDefault(index)))
                         .Concat(owner.Night98.References.Select(reference => (reference, true, (RawSceneryAnimation98.Declaration?)null))))
            {
                cancellation.ThrowIfCancellationRequested();
                bool legacyBody = !night98 && owner.LegacyBody98;
                string legacyIm = reference + ".im";
                // ANG1 0x8e5f48 writes the direct .im path for a legacy asset-filename.
                string member = legacyBody && modelFiles.ContainsKey(legacyIm) && modelFiles.ContainsKey(reference + ".pm")
                    ? legacyIm : ClassicStaticIm98.ResolveMember(modelFiles, reference, kind);
                modeStarts?.Add(parts.Count);
                if (hasIndexedLamps && Path.GetFileName(member).StartsWith("rail_end", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("A Classic rail-end signal requires its own buffer runtime support.");
                var anchors = night98 ? null : fixedAnchors ?? smokeAnchors ?? lamps;
                var actorName = !night98 && owner.ActorName98 is { } declaration &&
                    (declaration.Mesh is null || declaration.Mesh == reference) ? declaration.Style : null;
                List<ClassicStaticIm98.Attachment>? discovered = junctionAttachment is not null ||
                    (owner.Trackside is null && (anchors is null || actorName is not null)) ? [] : null;
                var bones = animation is null && owner.CrossingAnimation98 is null
                    ? null : new List<ClassicRigidImSkeleton98.Bone>();
                bool rigidSelector = kind == SceneryKind && ClassicStaticIm98.IsRigidSelectorReference(reference);
                if (rigidSelector && (animation is not null || anchors is not null || actorName is not null))
                    throw new InvalidDataException("Classic scenery LM selector effects or animation require the LOD runtime.");
                var geometryAnchors = rigidSelector ? new List<ClassicStaticIm98.Attachment>() : discovered ?? anchors;
                var geometries = ClassicStaticIm98.ReadBounded(modelFiles[member], member,
                    ClassicStaticIm98.MaximumMemberBytes, cancellation, geometryAnchors, bones: bones);
                if (rigidSelector && geometryAnchors is { Count: > 0 })
                    throw new InvalidDataException("Classic scenery LM selector attachments require the LOD runtime.");
                if (owner.CrossingAnimation98 is { } motion)
                    crossingAnimation = RawCrossingAnimation98.Bind(motion, files, bones!, geometries, parts.Count);
                if (animation is not null)
                    animationRows.Add(RawSceneryAnimation98.Bind(animation, files, bones!, geometries, parts.Count));
                if (junctionAttachment is not null)
                    _ = RawTrackside.BindJunctionAttachment(junctionAttachment, discovered!);
                else if (discovered is not null)
                    foreach (var anchor in discovered)
                    {
                        // In the legacy lamp assembly the linked night mesh supplies the light.
                        if (legacyBody && anchors is null && owner.Night98.Mode == "lamp" &&
                            anchor.Name.Equals("a.strlamp", StringComparison.Ordinal))
                            continue;
                        if (actorName?.Matches(anchor.Name) == true) nameAnchors.Add(anchor);
                        else if (anchors is not null) anchors.Add(anchor);
                        // ANG1 0x8e5d9c builds legacy name effects only from the day mesh.
                        else if (night98 && owner.ActorName98 is { } legacyName && legacyName.Mesh is null &&
                            nameAnchors.Any(day => day.Name.Equals(anchor.Name, StringComparison.Ordinal) &&
                                day.Position.AsSpan().SequenceEqual(anchor.Position) &&
                                day.Orientation.AsSpan().SequenceEqual(anchor.Orientation)))
                            continue;
                        else if (!RawScenerySmoke98.UnboundRigidLocator.IsMatch(anchor.Name))
                            throw new InvalidDataException($"Classic IM {member}: ATCH requires a separate attachment or skeletal receiver.");
                    }
                foreach (var geometry in geometries)
                {
                    var (materialIndex, materialName) = owner.Trackside is null
                        ? materials.AddScenery(geometry.Material.Span, member)
                        : materials.AddTrackside(geometry.Material.Span, member);
                    if (owner.Trackside is not null) meshFiles.Add(member.ToLowerInvariant());
                    string name = owner.Name + "/" + materialName;
                    packedSize += 20L + geometry.Vertices.Length * 4L + geometry.Indices.Length * 4L + Utf8.GetByteCount(name);
                    if (packedSize > MaximumMember || packedSize > MaximumPackageBytes - total)
                        throw new InvalidDataException("Classic scenery meshes exceed the portable byte limits.");
                    if (night98) nightParts98.Add(parts.Count);
                    parts.Add((geometry, materialIndex, name));
                }
            }
            if (parts.Count == 0)
                throw new InvalidDataException("Classic scenery has no drawable authored parts.");

            var description = new Dictionary<string, object>
            {
                ["kind"] = kind,
                ["name"] = owner.Name,
                ["materials"] = materials.Rows
            };
            if (owner.Trackside is { } trackside)
            {
                var tracksideRow = RawTrackside.PortableRow(trackside, meshFiles, lamps, materials);
                if (modeStarts is not null)
                {
                    int modeWidth = junctionAttachment is null ? modeStarts[1] : parts.Count;
                    if (modeWidth is < 1 or > 256 || (junctionAttachment is null && parts.Count != 2 * modeWidth))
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
            else
            {
                description.Add("rotationRadians", owner.RotationRadians);
                if (animationRows.Count != 0) description.Add("classicSceneryAnimation", animationRows);
                if (crossingAnimation is not null) description.Add(RawCrossingAnimation98.Field, crossingAnimation);
                if (owner.ActorName98 is { } actorName && (actorName.Mesh is not null || nameAnchors.Count > 0))
                {
#if TRAINZLAB_SURVEYOR_90S1
                    description.Add("classicNameEffect", ClassicSceneryActorNames98.Bind(actorName.Style, nameAnchors));
#else
                    throw new InvalidDataException("Classic scenery actor names require the placed scenery runtime.");
#endif
                }
                if (nightParts98.Count > 0)
                {
                    description.Add("nightMode", owner.Night98.Mode);
                    description.Add("nightMeshes", nightParts98);
                }
                if (owner.Sound98 is { } sound98)
                    description.Add("sound", RawScenerySound98.Definition(sound98, owner.Name, files));
                if (smokeAnchors is not null)
                    description.Add("smoke", RawScenerySmoke98.Bind(owner.Smoke98, smokeAnchors));
                if (fixedAnchors is not null)
                    description.Add(RawFixedTrack98.ManifestField(kind), RawFixedTrack98.Shape(owner.Key, owner.Name,
                        owner.FixedTrack98, fixedAnchors, binary ?? files["config.txt"], kind));
            }
            var missingTextures = materials.MissingTextures.ToArray();
            if (missingTextures.Length > 0) description.Add("missingTextures", missingTextures);
            foreach (var (path, png) in materials.Textures)
                Add(path, png);
            if (!string.IsNullOrEmpty(downloadStationId))
                description.Add("downloadStationId", downloadStationId);
            cancellation.ThrowIfCancellationRequested();
            Add(target + "/asset.json", JsonSerializer.SerializeToUtf8Bytes(description));
            if (packedSize > MaximumPackageBytes - total)
                throw new InvalidDataException("Classic scenery meshes exceed the portable byte limits.");
            Add(target + "/meshes.bin", ClassicStaticIm98.Pack(parts));
            return CreatePreparedPackage(prepared,
                [new(owner.Key.User, owner.Key.Content, owner.Key.Version, owner.Name, kind,
                    original, target, portableDependencies)]);

            void Add(string path, byte[] bytes)
            {
                if (path.Length > 450 || bytes.Length > MaximumMember || prepared.Count >= MaximumMembers ||
                    bytes.Length > MaximumPackageBytes - total || !prepared.TryAdd(path, bytes))
                    throw new InvalidDataException("Classic scenery member exceeds the portable limits: " + path);
                total += bytes.Length;
            }
        }

        private static IReadOnlyList<string> ReadMeshReferences(Dictionary<string, object> config, bool trackside,
            bool ordinary, out (string? Mesh, ClassicSceneryActorNames98.Declaration Style)? actorName,
            out SurveyorNativeKuid? meshLibrary, Dictionary<int, RawSceneryAnimation98.Declaration> animations)
        {
            actorName = null;
            meshLibrary = null;
            if (!config.TryGetValue("mesh-table", out var table))
            {
#if TRAINZLAB_SURVEYOR_90S1
                if (ordinary && RawSceneryAnimation98.Legacy(config) is { } animation)
                    animations.Add(0, animation);
#endif
                return [ReadReference(config, "asset-filename")];
            }
            if (table is not Dictionary<string, object> slots || slots.Count > MaximumMembers)
                throw new InvalidDataException("Invalid Classic scenery mesh table.");
            var result = new List<string>();
            foreach (var (slot, value) in slots)
            {
                if (value is not Dictionary<string, object> mesh)
                    throw new InvalidDataException("Invalid Classic scenery mesh slot: " + slot);
                if (trackside && mesh.Keys.Any(key => key is not ("mesh" or "auto-create")))
                    throw new InvalidDataException("A Classic Track Object needs passive mesh slots: " + slot);
                var auto = mesh.GetValueOrDefault("auto-create", slot == "default" ? 1 : 0);
                int active = auto switch
                {
                    int number => number,
                    string text when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) => number,
                    float number when float.IsFinite(number) => Math.Abs(number) >= 1 ? 1 : 0,
                    _ => throw new InvalidDataException("Invalid Classic scenery auto-create value: " + slot),
                };
                if (active == 0) continue;
                if (UnsupportedMeshFields.Any(field => (!ordinary || field is not ("effects" or "mesh-asset" or "anim" or "animation-loop-speed")) &&
                    mesh.ContainsKey(field)))
                    throw new InvalidDataException("Classic scenery attachment or animation requires its own runtime owner: " + slot);
                if (ordinary && RawSceneryAnimation98.Slot(mesh) is { } animation)
                {
#if TRAINZLAB_SURVEYOR_90S1
                    animations.Add(result.Count, animation);
#else
                    throw new InvalidDataException("Classic animated scenery requires the placed scenery runtime.");
#endif
                }
                SurveyorNativeKuid? provider = ordinary && mesh.TryGetValue("mesh-asset", out var link) ? Kuid(link) : null;
                if (result.Count > 0 && provider != meshLibrary)
                    throw new InvalidDataException("Classic scenery with models from several owners requires separate mesh bindings.");
                meshLibrary = provider;
                string meshReference = ReadReference(mesh, "mesh");
                if (ordinary && mesh.TryGetValue("effects", out var effects))
                {
                    if (actorName.HasValue)
                        throw new InvalidDataException("Classic scenery name frames on multiple mesh bodies need separate poses.");
                    actorName = (meshReference, ClassicSceneryActorNames98.Explicit(effects));
                }
                result.Add(meshReference);
            }
            if (result.Count == 0)
                throw new InvalidDataException("Classic scenery has no authored auto-created mesh.");
            return result;
        }

        private static string ReadReference(Dictionary<string, object> row, string field) =>
            Text(row, field) is { } value && !string.IsNullOrWhiteSpace(value) ? ResolveRelative(value, "") :
            throw new InvalidDataException("Classic scenery has no authored mesh reference: " + field);

        private static double Degrees(object value) => value switch
        {
            int number => number,
            float number => number,
            string text when double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) => number,
            _ => throw new InvalidDataException("Invalid authored scenery rotation increment."),
        };
    }
}
