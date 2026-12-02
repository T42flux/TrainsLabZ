"""Claude, 2 December 2026: general Classic importer capabilities (IMPORTER-GENERAL98.md, Claude's rows).
Composes over r743 with fix13-delivery-20261124/compose_fix13.py. Each edit is skipped with a message where the base
already carries an equivalent change.

1. Rights text (census row 2). Every in-game Classic reader (ground textures, scenery and trackside, splines,
   bridges, passive vehicles, consists and the CDP package document) refused freeware whose licence names payware
   only to forbid it. ClassicRightsText98 replaces the two RestrictedText regexes at their existing call sites; the
   explicit payware/is-payware/payware-status/privileges/drm field checks are unchanged. The Windows host uses the
   same rule (import_local_kuid98.claims_restricted).
"""


def current(name):
    return source_path(name).read_text(encoding="utf-8-sig")


def edit_unless(name, done_marker, before, after):
    if done_marker is not None and done_marker in current(name):
        print(f"claude_importer_general98: {name} already has an equivalent change, skipped")
        return
    edit(name, before, after)


# ---- 1. Rights text --------------------------------------------------------------------------------------------
add("ClassicRightsText98.cs")
edit_unless("ClassicSourceGroundTextures98.cs", "ClassicRightsText98", '''    private static readonly Regex RestrictedText = new(@"\\bpayware\\b|\\bpaid content\\b|\\brequires purchase\\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
''', '''    // Claude, 2 Dec 2026: a licence that forbids payware use is not a payware claim (ClassicRightsText98).
    private static readonly ClassicRightsText98 RestrictedText = new();
''')
edit_unless("ClassicSourceConsists98.cs", "ClassicRightsText98", '''    private static readonly Regex RestrictedText = new(
        @"\\b(payware|paid content|requires purchase)\\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
''', '''    // Claude, 2 Dec 2026: a licence that forbids payware use is not a payware claim (ClassicRightsText98).
    private static readonly ClassicRightsText98 RestrictedText = new();
''')

# ---- 2. Trackside `extensions` ---------------------------------------------------------------------------------
# Script-only data (VSR signalling targets: 115 surveyor-only markers). The engine never reads it and the original
# config is retained in the package, so it is metadata to the reader. The host accepts the same field.
edit_unless("ClassicSourceTrackside98.cs", '"extensions"', '''            "thumbnails", "mesh-table", "kuid-table", "optional-kuid-table", "obsolete-table"
        };''', '''            "thumbnails", "mesh-table", "kuid-table", "optional-kuid-table", "obsolete-table",
            // Claude, 2 Dec 2026: script-only data (e.g. VSR signalling targets), retained in the original config.
            "extensions"
        };''')


def edits_unless(name, done_marker, *pairs):
    """Several edits to one file, all skipped together where the base already carries the change."""
    if done_marker in current(name):
        print(f"claude_importer_general98: {name} already has an equivalent change, skipped")
        return
    for before, after in pairs:
        edit(name, before, after)


# ---- 3. Scenery night meshes and SoundScripts (census rows 3 and 4) ---------------------------------------------
# RawSceneryNight98 and RawScenerySound98 read `nightmode`, the night mesh declarations and `soundscript` exactly as
# import_local_kuid98.scenery_night and scenery_sound do. The package keeps night parts after the day parts in
# meshes.bin (asset.json `nightMeshes`) and the SoundScript in the route catalogue's asset form (asset.json `sound`),
# with samples read from the original files the package already retains. LocalKuidAddons98 binds the night parts to
# the installed-scenery night owner (NightScenery98) and the SoundScript to Sounds98; the scenery sound system, the
# edited-route sound proof and the save continuation read Sounds98 beside the route catalogue, where they already
# accept the one installed Brick Building SoundScript.
add("ClassicSceneryNight98.cs")
add("ClassicScenerySound98.cs")
edits_unless("ClassicStaticScenery98.cs", "RawSceneryNight98", (
    """            "track", "track-lod-tree", "trackside", "bridgetrack", "nightmode", "attached-track",
            "snapgrid", "snapmode", "rotate-yz", "animation-loop-speed", "soundscript",
""", """            // Claude, 2 Dec 2026: nightmode and soundscript are read by RawSceneryNight98 and RawScenerySound98.
            "track", "track-lod-tree", "trackside", "bridgetrack", "attached-track",
            "snapgrid", "snapmode", "rotate-yz", "animation-loop-speed",
"""), (
    """            double RotationRadians, IReadOnlyList<string> MeshReferences, string SourceKind, RawTrackside.Owner? Trackside);
""", """            double RotationRadians, IReadOnlyList<string> MeshReferences, string SourceKind, RawTrackside.Owner? Trackside)
        {
            internal RawSceneryNight98.Declaration Night98 { get; init; } = RawSceneryNight98.None;
            internal RawScenerySound98.Declaration? Sound98 { get; init; }
        }
"""), (
    """            return new(key, name, dependencies, rotation, ReadMeshReferences(config, trackside is not null), kind, trackside);
""", """            return new(key, name, dependencies, rotation, ReadMeshReferences(config, trackside is not null), kind, trackside)
            {
                Night98 = trackside is null ? RawSceneryNight98.Read(config) : RawSceneryNight98.None,
                Sound98 = trackside is null ? RawScenerySound98.Read(configName, bytes, config) : null
            };
"""), (
    """            foreach (string reference in owner.MeshReferences)
            {
""", """            // Claude, 2 Dec 2026: authored night meshes follow the day parts (RawSceneryNight98).
            var nightParts98 = new List<int>();
            foreach (var (reference, night98) in owner.MeshReferences.Select(reference => (reference, false))
                         .Concat(owner.Night98.References.Select(reference => (reference, true))))
            {
"""), (
    """                    parts.Add((geometry, materialIndex, name));
""", """                    if (night98) nightParts98.Add(parts.Count);
                    parts.Add((geometry, materialIndex, name));
"""), (
    """            else
                description.Add("rotationRadians", owner.RotationRadians);
""", """            else
            {
                description.Add("rotationRadians", owner.RotationRadians);
                if (nightParts98.Count > 0)
                {
                    description.Add("nightMode", owner.Night98.Mode);
                    description.Add("nightMeshes", nightParts98);
                }
                if (owner.Sound98 is { } sound98)
                    description.Add("sound", RawScenerySound98.Definition(sound98, owner.Name, files));
            }
"""))
edits_unless("LocalKuidAddons98.cs", "LocalNightParts98", (
    """    internal readonly Dictionary<SurveyorNativeKuid, SurveyorS1Resource> NightScenery98 = new();
""", """    internal readonly Dictionary<SurveyorNativeKuid, SurveyorS1Resource> NightScenery98 = new();
    // Claude, 2 Dec 2026: imported scenery SoundScripts by the sound catalogue's version-less KUID.
    internal readonly Dictionary<string, LocalScenerySound98> Sounds98 = new(StringComparer.Ordinal);
"""), (
    """                    throw new InvalidDataException("Invalid scenery rotation step.");
                loaded.Scenery.Add(key, new(key, name, BitConverter.SingleToUInt32Bits(rotation),
""", """                    throw new InvalidDataException("Invalid scenery rotation step.");
#if TRAINZLAB_SURVEYOR_90S1
                // Claude, 2 Dec 2026: validate imported night parts and SoundScripts before any shared state changes.
                LocalNightParts98(row, localMeshes.Count);
                ReadLocalScenerySound98(row, root, key);
#endif
                loaded.Scenery.Add(key, new(key, name, BitConverter.SingleToUInt32Bits(rotation),
"""), (
    """                    AabbMin = mesh.AabbMin, AabbMax = mesh.AabbMax
                });
            }
        }
        foreach (var material in localMaterials)
""", """                    AabbMin = mesh.AabbMin, AabbMax = mesh.AabbMax
                });
            }
#if TRAINZLAB_SURVEYOR_90S1
            if (kind == "scenery")
            {
                BindLocalNightScenery98(row, key, loaded, meshes);
                BindLocalScenerySound98(row, root, key, loaded);
            }
#endif
        }
        foreach (var material in localMaterials)
"""))
edits_unless("ScenerySoundSystem.cs", "LocalScenerySounds98", (
    """            soundAssets = soundAssets.Append((InstalledBrickSound98.Kuid, brick));
""", """            soundAssets = soundAssets.Append((InstalledBrickSound98.Kuid, brick));
        // Claude, 2 Dec 2026: imported Classic scenery SoundScripts (IMPORTER-GENERAL98.md row 4).
        soundAssets = soundAssets.Concat(LocalScenerySounds98.Register(assets, audio, assetDefinitions));
"""))
edits_unless("NativeEditedSoundSource93.cs", "LocalScenerySounds98", (
    """#if TRAINZLAB_SURVEYOR_90S1
                if (sceneAssets is null || kuid != InstalledBrickSound98.Kuid ||
                    !pair.Value.PlacementIndices.Any(plan.Scenery.InstalledSceneryParts98.ContainsKey))
                    continue;
                installedBrick ??= InstalledBrickSound98.Read(sceneAssets);
                if (installedBrick is not { } definition) continue;
                asset = definition;
#else
""", """#if TRAINZLAB_SURVEYOR_90S1
                // Claude, 2 Dec 2026: an imported Classic scenery SoundScript (LocalScenerySounds98).
                if (sceneAssets is not null && LocalScenerySounds98.TryDefinition(sceneAssets, kuid, out var local98))
                    asset = local98;
                else
                {
                    if (sceneAssets is null || kuid != InstalledBrickSound98.Kuid ||
                        !pair.Value.PlacementIndices.Any(plan.Scenery.InstalledSceneryParts98.ContainsKey))
                        continue;
                    installedBrick ??= InstalledBrickSound98.Read(sceneAssets);
                    if (installedBrick is not { } definition) continue;
                    asset = definition;
                }
#else
"""))
edits_unless("ScenerySoundSystem.Continuation.cs", "LocalScenerySounds98", (
    """        {asset=brick;return true;}
#endif
""", """        {asset=brick;return true;}
        if(LocalScenerySounds98.TryDefinition(assets,kuid,out asset))return true;
#endif
"""))

# ---- 4. In-game Classic intake parity with the host importer (IMPORTER-GENERAL98.md row 15) ---------------------
# ClassicSourceImports98.TryQueue (the Windows CDP inbox and the Android picker) refused real Trainz 12 CDPs that the
# host converts, for four shared reasons (probe: claude-import-census98/ingame-probe1):
# a. GEOM flags 4. The original GEOM loader (TrainzIndexedMeshDefinition::LoadChunk_GEOM, ang1gs 0x2c675c / native
#    0x2b675c) selects the primitive from flags & 0x1f: 0->5, 1->3, 2->4, 4->0, 8->1, 16->2, others fail. Every GEOM
#    in the original built-in meshes (7,928 chunks in 2,527 meshes of mobile-1/2/3, android-1, Base and prebuilt) uses
#    4 with triangle-list extents, as do the refused CDP meshes. ReadGeometry is shared by scenery, splines, bridges
#    and vehicles.
# b. Kind-5 tags with no payload (an empty `license`, a SoundScript sample with no value). The host decodes them as
#    empty text (chump_read), the form config.txt gives `""`; BinaryConfig kept the raw bytes, so the shared rights
#    check refused them as non-text. The original Soup type-5 reader was not traced; this is host parity.
# c. Numbered archival categories (category-region-0) in products, vehicles and ground textures. The bridge, spline
#    and trackside readers and the host already accept them; the shared rights check now does for the others.
# d. A CDP envelope obsolete-table. It repeats the assets' own obsolete-tables, which every Classic reader and the
#    host keep as passive metadata; entries no included asset declares are still refused.
edits_unless("ClassicStaticIm98.cs", "LoadChunk_GEOM", (
    """        if (reader.Word() != 0) throw Invalid(name, "Unsupported GEOM flags");
""", """        // Claude, 2 Dec 2026: the original GEOM loader (TrainzIndexedMeshDefinition::LoadChunk_GEOM, native 0x2b675c)
        // selects the primitive from flags & 0x1f; 0 and 4 are triangle lists. All original built-in meshes use 4.
        if ((reader.Word() & 0x1f) is not (0 or 4)) throw Invalid(name, "Unsupported GEOM flags");
"""))
edits_unless("ClassicSourceGroundTextureInput98.cs", "kind-5", (
    """                2 when field.Value.Length == 4 => BinaryPrimitives.ReadSingleLittleEndian(field.Value),
                _ => field.Value,
""", """                2 when field.Value.Length == 4 => BinaryPrimitives.ReadSingleLittleEndian(field.Value),
                // Claude, 2 Dec 2026: an empty kind-5 tag is empty text, as the host reader and config.txt `""` give.
                5 when field.Value.Length == 0 => "",
                _ => field.Value,
"""))
edits_unless("ClassicSourceTrackside98.cs", "value is \"\" or byte[]", (
    """field == "___" && binary is not null && value is byte[] { Length: 0 } &&""",
    """field == "___" && binary is not null && value is "" or byte[] { Length: 0 } &&"""))
edits_unless("ClassicSourceGroundTextures98.cs", "category-(?:era|region)-[0-9]+$", (
    """        bool localized = Regex.IsMatch(name, @"^(?:username|description)-[a-z]{2,3}$", RegexOptions.CultureInvariant);
""", """        // Claude, 2 Dec 2026: numbered archival categories are passive metadata to every Classic reader and the host;
        // name-xx is localized text like username-xx and gets the same rights check.
        if (Regex.IsMatch(name, @"^category-(?:era|region)-[0-9]+$", RegexOptions.CultureInvariant)) return true;
        bool localized = Regex.IsMatch(name, @"^(?:username|description|name)-[a-z]{2,3}$", RegexOptions.CultureInvariant);
"""))
edits_unless("ClassicSourceConsists98.cs", "ReadOwnerObsolescence98", (
    """        ReadOnlySpan<byte> data, CancellationToken cancellation)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
""", """        ReadOnlySpan<byte> data, CancellationToken cancellation, HashSet<SurveyorNativeKuid>? obsolete = null)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
"""), (
    """                case "obsolete-table":
                    if (field.Kind != 0 || !field.Body.IsEmpty)
                        throw new InvalidDataException("The Classic CDP requests unsupported asset obsolescence.");
                    break;
""", """                case "obsolete-table":
                    if (field.Kind == 0 && field.Body.IsEmpty) break;
                    // Claude, 2 Dec 2026: the Classic CDP intake compares the envelope with its assets' own tables.
                    if (obsolete is null)
                        throw new InvalidDataException("The Classic CDP requests unsupported asset obsolescence.");
                    obsolete.UnionWith(ReadPackageKeyTable(field, 4096));
                    break;
"""), (
    """    private static HashSet<SurveyorNativeKuid> ReadPackageKeyTable(Frame field, int limit)
""", """    /// <summary>Claude, 2 Dec 2026: the KUIDs one CDP asset container's own obsolete-table names.</summary>
    internal static void ReadOwnerObsolescence98(ReadOnlySpan<byte> owner, HashSet<SurveyorNativeKuid> into)
    {
        while (!owner.IsEmpty)
        {
            var field = Next(owner);
            owner = owner[field.Encoded.Length..];
            if (field.Name == "obsolete-table" && !(field.Kind == 0 && field.Body.IsEmpty))
                into.UnionWith(ReadPackageKeyTable(field, 4096));
        }
    }

    private static HashSet<SurveyorNativeKuid> ReadPackageKeyTable(Frame field, int limit)
"""))
edits_unless("ClassicSourceImports98.Cdp.cs", "ReadOwnerObsolescence98", (
    """        var (contents, references) = ClassicSourceConsists98.ReadPackageEnvelope(body, cancellation);
        // Count and check owner frames before allocating any asset payload.
""", """        // Claude, 2 Dec 2026: the envelope's obsolete-table may only repeat its assets' own tables.
        var obsolete98 = new HashSet<TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid>();
        var ownerObsolete98 = new HashSet<TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid>();
        var (contents, references) = ClassicSourceConsists98.ReadPackageEnvelope(body, cancellation, obsolete98);
        // Count and check owner frames before allocating any asset payload.
"""), (
    """                throw new InvalidDataException("Invalid Classic CDP asset container or count.");
            remaining = remaining[frame.Encoded.Length..];
        }
        var budget = new SourceBudget();
""", """                throw new InvalidDataException("Invalid Classic CDP asset container or count.");
            if (obsolete98.Count != 0) ClassicSourceConsists98.ReadOwnerObsolescence98(frame.Body, ownerObsolete98);
            remaining = remaining[frame.Encoded.Length..];
        }
        // An asset's own obsolete-table is passive metadata to every Classic reader and the host importer. An envelope
        // entry that no included asset declares asks for obsolescence that has no receiver.
        if (!obsolete98.IsSubsetOf(ownerObsolete98))
            throw new InvalidDataException("The Classic CDP requests unsupported asset obsolescence.");
        var budget = new SourceBudget();
"""))
# e. An empty influence table. The original INFL loader (TrainzIndexedMeshDefinition::LoadChunk_INFL_SKEL, ang1gs
#    0x2c3b1c / native 0x2b3b1c) reads version 100 and a count and loads nothing when the count is 0. 1,953 of the
#    2,527 original built-in meshes carry exactly that 8-byte section, as do the refused CDP meshes. Influences in GEOM
#    are still refused by ReadGeometry, and a non-empty INFL still needs its skeletal receiver.
edits_unless("ClassicStaticIm98.cs", "LoadChunk_INFL_SKEL", (
    """        bool infoRead = false, lampsRead = false;
""", """        bool infoRead = false, lampsRead = false, emptyInfluences98 = false;
"""), (
    """                case "SKEL": case "INFL": case "ATCH":
""", """                // Claude, 2 Dec 2026: an empty influence table (INFL version 100, count 0) loads nothing in the original
                // (TrainzIndexedMeshDefinition::LoadChunk_INFL_SKEL, native 0x2b3b1c). Most original built-in meshes have one.
                case "INFL" when !emptyInfluences98 && section.Body.Length == 8 &&
                    BinaryPrimitives.ReadUInt64LittleEndian(section.Body.Span) == 100:
                    emptyInfluences98 = true;
                    break;
                case "SKEL": case "INFL": case "ATCH":
"""))
