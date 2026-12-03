using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static class ClassicSourceSplines98
{
    internal static SurveyorNativeKuid ValidateOwnerMetadata(string configName, byte[] bytes,
        SurveyorNativeKuid? expected = null) =>
        ClassicSourceGroundTextures98.RawSpline.ReadOwner(configName, bytes, expected).Key;

    internal static ClassicSourceGroundTextures98.Package ConvertOwner(Dictionary<string, byte[]> members,
        SurveyorNativeKuid? expected, string? downloadStationId, CancellationToken cancellation) =>
        ClassicSourceGroundTextures98.RawSpline.Convert(members, expected, downloadStationId, cancellation);
}

public static partial class ClassicSourceGroundTextures98
{
    internal static class RawSpline
    {
        private const string SplineKind = "track";
        private static readonly HashSet<string> Fields = new(StringComparer.Ordinal)
        {
            "kuid", "kind", "username", "description", "author", "contact-email", "contact-website",
            "license", "organisation", "trainz-build", "category-class", "category-era", "category-region",
            "category-keyword", "thumbnails", "thumbnail", "region", "name", "dsid", "folder-icon", "mini", "rgb",
            "kuid-table", "optional-kuid-table", "obsolete-table",
            "asset-filename", "length", "istrack", "isroad", "type", "upright", "is_silent", "grounded",
            "initiator", "divider", "terminator", "track", "mesh-table", "light", "script", "class",
            "width", "bendy", "repeats", "carrate", "traffic-speed", "casts_shadows", "shadows", "endlength",
            "invisible", "hidden", "secret", "isfreeway", "numlanes", "uncached_alphas", "visible-on-minimap",
            "chunky_mesh", "chunky_info", "bumpmap", "unit_mesh", "unit_mesh_distance",
        };
        private static readonly Regex ArchivalMetadata = new(@"^(?:category-(?:era|region)-[0-9]+|name-[a-z]{2,3})$",
            RegexOptions.CultureInvariant);
        private static readonly Regex DownloadStationId = new(@"^[0-9]{1,10}:-?[0-9]{1,10}$",
            RegexOptions.CultureInvariant);

        internal sealed record Owner(SurveyorNativeKuid Key, string Name, string[] Dependencies,
            string Class, string Type, float Length, int Upright, bool Silent, float? Grounded, bool River,
            bool Unlit, string Body, string? Initiator, string? Divider, string? Terminator, string? Dsid,
            ChunkySource98? Chunky, bool? VisibleOnMinimap, bool Invisible, bool RigidLegacy,
            bool FitLegacyBentRoadBody = false)
        {
            internal ClassicRoadTrafficDefinition98? Traffic { get; init; }
        }

        internal sealed record DistanceLod98(string Preview, float Period, ExternalSplineLodNode98 Tree,
            IReadOnlyDictionary<string, string> References, JsonElement SourceTrack)
        {
            internal float? LegacyUnitDistance { get; init; }
            internal string Role(string slot) => slot == Preview ? "body" : "lod/" + slot;
        }

        internal static bool IsExcludedFromStockListing98(string configName, byte[] bytes)
        {
            var config = configName == "config.chump" ? BinaryConfig(bytes) : TextConfig(bytes);
            return config.TryGetValue("privileges", out var flags) && flags is Dictionary<string, object> privileges &&
                privileges.ContainsKey("permit-listing") && Integer(privileges, "permit-listing") == 0;
        }

        internal static Owner ReadOwner(string configName, byte[] bytes, SurveyorNativeKuid? expected = null) =>
            ReadOwnerWithDistanceLod98(configName, bytes, expected, out _);

        internal static Owner ReadOwnerWithDistanceLod98(string configName, byte[] bytes, SurveyorNativeKuid? expected,
            out DistanceLod98? distanceLod)
        {
            distanceLod = null;
            if (bytes.Length is 0 or > MiB || !IsConfig(configName))
                throw new InvalidDataException("Classic spline needs an original config within 1 MiB.");
            var config = configName.Equals("config.chump", StringComparison.OrdinalIgnoreCase)
                ? BinaryConfig(bytes) : TextConfig(bytes);
            string? kind = Text(config, "kind");
            if (string.Equals(kind, "bridge", StringComparison.OrdinalIgnoreCase))
            {
                var deck = RawBridge.ReadOwner(configName, bytes, expected);
                if (!deck.RigidRoadDeck)
                    throw new InvalidDataException("Classic bridge needs its compound spline receiver.");
                return new(deck.Key, deck.Name, deck.Dependencies, "road", deck.Type, deck.Length, deck.Upright,
                    deck.Silent, deck.Grounded ?? 0f, false, false, deck.Body!, null, null, null, deck.Dsid,
                    null, null, false, true);
            }
            if (!string.Equals(kind, SplineKind, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Native Classic spline preparation requires kind track.");

            foreach (var (field, value) in config)
                if (!CheckUnrestrictedField("Classic spline", field == "name" || field.StartsWith("name-", StringComparison.Ordinal)
                        ? "user" + field : field, value) &&
                    !Fields.Contains(field) && !ArchivalMetadata.IsMatch(field))
                    throw new InvalidDataException("Classic spline field requires its own runtime support: " + field);
            if (Active(config.GetValueOrDefault("script")) || Active(config.GetValueOrDefault("class")))
                throw new InvalidDataException("Classic spline script or runtime class requires its own port.");

            var key = OwnerKuid(config.GetValueOrDefault("kuid"), expected);
            string name = FirstText(config, "username", "asset-filename") ?? key.ToString();
            if (name.Length is < 1 or > 512 || name.Contains('\0'))
                throw new InvalidDataException("Invalid Classic spline name.");
            var dependencies = Dependencies(config, "kuid-table");
            _ = Dependencies(config, "optional-kuid-table");

            string type = Text(config, "type") ?? "";
            string normalizedType = type.Trim().ToLowerInvariant();
            bool modern = config.ContainsKey("track");
            var (rigidBody, initiator, divider, terminator) = modern
                ? ((string?)null, Reference(config, "initiator"), Reference(config, "divider"), Reference(config, "terminator"))
                : ReadRigidRoles(config);
            bool table = config.ContainsKey("mesh-table");
            bool rail = Integer(config, "istrack") != 0;
            bool road = Integer(config, "isroad") != 0 || normalizedType is "road" or "roads";
            bool explicitNonRail = config.ContainsKey("istrack") && !rail;
            int upright = Integer(config, "upright");
            bool defaultRigidEnd = !modern && !table && explicitNonRail && !road && normalizedType.Length == 0 &&
                !config.ContainsKey("asset-filename") && !config.ContainsKey("bendy") && upright == 1 &&
                initiator is null && divider is null && terminator is not null;
            // Original TrackSpec resolves default.im when this legacy body reference is omitted.
            if (defaultRigidEnd) rigidBody = "default.im";
            bool legacyNonRailBody = !modern && !table && explicitNonRail && rigidBody is not null;
            bool river = explicitNonRail && !road && normalizedType == "river";
            // The legacy Tunnel type label can accompany an ordinary TrackSpec. Runtime class comes from its flags.
            bool legacyTunnelLabel = normalizedType == "tunnel" && legacyNonRailBody &&
                config.ContainsKey("isroad") && Integer(config, "isroad") is 0 or 1 &&
                config.TryGetValue("bendy", out var tunnelBend) && Number(tunnelBend, "bendy") == 1f &&
                initiator is null && divider is null && terminator is null;
            if ((normalizedType is "bridge" or "bridges" or "tunnel" or "tunnels") && !legacyTunnelLabel || rail && road)
                throw new InvalidDataException("A compound or conflicting Classic spline declaration requires its own runtime support.");
            // Untyped nonroad TrackSpec uses its original rigid mode without a bendy tag.
            bool defaultRigid = legacyNonRailBody && !road && normalizedType.Length == 0 && !config.ContainsKey("bendy") &&
                initiator is null && divider is null && (terminator is null || defaultRigidEnd);
            string? splineClass = (rail, road, normalizedType) switch
            {
                (true, _, _) => "rail",
                (_, true, _) => "road",
                (_, _, "fence" or "fences") => "fence",
                (_, _, "foliage" or "tree" or "trees") => "trees",
                (_, _, "trackside" or "tracksides") => "other",
                (_, _, "") when (modern || table) && explicitNonRail => "other",
                _ when river || defaultRigid || initiator is not null || divider is not null || terminator is not null => "other",
                // A legacy TrackSpec with an empty type and omitted isroad can still own an ordinary rigid tSkt.
                // Nonrail legacy assets with bendy 1 may also carry a free-text type label.
                _ when legacyNonRailBody && config.TryGetValue("bendy", out var bendMode) &&
                    (Number(bendMode, "bendy"), normalizedType) is (1f, _) or (0f, "") => "other",
                _ => null,
            };
            if (splineClass is null)
                throw new InvalidDataException("Legacy spline class is not present in its source config.");
            int invisibleFlag = Integer(config, "invisible");
            bool legacyInvisibleRoad = invisibleFlag == 1 && splineClass == "road" && legacyNonRailBody &&
                Integer(config, "isroad") == 1 && config.TryGetValue("bendy", out var invisibleBend) &&
                Number(invisibleBend, "bendy") == 1f;
            if (invisibleFlag is not (0 or 1) || invisibleFlag == 1 && (splineClass != "rail" && !legacyInvisibleRoad ||
                modern || initiator is not null || divider is not null || terminator is not null))
                throw new InvalidDataException("Classic spline invisible flag requires a supported legacy spline without end roles.");
            bool invisible = invisibleFlag == 1;
            // The legacy content folder icon is asset metadata, independent of placement and drawing.
            if (Integer(config, "folder-icon") < 0)
                throw new InvalidDataException("Classic spline folder-icon must be a nonnegative integer.");
            ValidateLegacyOptions(config);
            bool? visibleOnMinimap = null;
            if (config.ContainsKey("visible-on-minimap"))
            {
                int visibility = Integer(config, "visible-on-minimap");
                if (visibility is not (0 or 1))
                    throw new InvalidDataException("Classic spline visible-on-minimap must be 0 or 1.");
                if (visibility == 1 && splineClass != "rail")
                    throw new InvalidDataException("Visible nonrail splines require their own minimap renderer.");
                visibleOnMinimap = visibility == 1;
            }
            var chunky = ReadChunkySource98(config, configName, bytes, splineClass, modern);
            if (chunky is not null && (initiator is not null || divider is not null || terminator is not null))
                throw new InvalidDataException("Classic ChunkyTrack cannot omit authored mesh role behavior.");

            string body;
            float length;
            if (modern)
            {
                if ((splineClass is "rail" or "other") && normalizedType.Length == 0)
                    distanceLod = ReadDistanceLod98(config);
                (body, length) = distanceLod is null ? ReadTrackTable(config) :
                    (distanceLod.References[distanceLod.Preview], distanceLod.Period);
                if (initiator is not null || divider is not null || terminator is not null)
                    throw new InvalidDataException("Single-leaf Classic track cannot combine a mesh table with legacy mesh roles.");
                if (config.TryGetValue("length", out var legacyLength) && Number(legacyLength, "length") != length)
                    throw new InvalidDataException("Classic spline declares different legacy and mesh-table lengths.");
            }
            else
            {
                body = rigidBody ?? (invisible ? "default.im" :
                    throw new InvalidDataException("Legacy spline has no authored body mesh reference."));
                length = Number(config.GetValueOrDefault("length"), "length");
            }
            if (length <= 0)
                throw new InvalidDataException("Classic spline needs a positive authored segment length.");
            bool rigidLegacy = defaultRigid || config.TryGetValue("bendy", out var bendy) && Number(bendy, "bendy") == 0f;
            bool hasEnds = initiator is not null || divider is not null || terminator is not null;
            bool rigidEnds = defaultRigidEnd || splineClass == "other" && legacyNonRailBody &&
                initiator is not null && terminator is not null && divider is null;
            bool rigidOther = splineClass == "other" && legacyNonRailBody &&
                (config.ContainsKey("isroad") || normalizedType.Length == 0 || rigidEnds);
            if (rigidLegacy && (splineClass != "road" && !rigidOther || modern ||
                chunky is not null || length < .1f || hasEnds && !rigidEnds))
                throw new InvalidDataException("Classic spline field requires its own runtime support: bendy");

            float? grounded = config.GetValueOrDefault("grounded") is { } height && height is not ""
                ? Number(height, "grounded") : splineClass == "road" ? 0f : null;
            if (rigidLegacy && ((grounded ?? 0f) != 0f || upright != 0 && !defaultRigidEnd))
                throw new InvalidDataException("Classic rigid spline grounded and upright behavior needs its own receiver.");
            if (config.ContainsKey("unit_mesh") || config.ContainsKey("unit_mesh_distance"))
            {
                if (modern || splineClass != "rail" || invisible || chunky is not null ||
                    initiator is not null || divider is not null || terminator is not null ||
                    upright != 0 || (grounded ?? 0f) != 0f || Integer(config, "bendy") != 1)
                    throw new InvalidDataException("Classic unit_mesh requires a capless bendy rail.");
                distanceLod = ReadLegacyUnitMesh98(config, body, length);
            }
            int light = Integer(config, "light", 1);
            // Original TrackSpec +0x110 selects the unlit instance flag independently of diffuse coverage.
            bool unlitFence = splineClass == "fence" && legacyNonRailBody && !rigidLegacy &&
                chunky is null && upright == 0 && (grounded ?? 0f) == 0 &&
                initiator is null && divider is null && terminator is null &&
                config.TryGetValue("bendy", out var fenceBend) && Number(fenceBend, "bendy") == 1f;
            if (light != 1 && !(light == 0 && (river || unlitFence)))
                throw new InvalidDataException("Classic spline light override requires its own runtime support outside the supported legacy surfaces.");
            string? dsid = Text(config, "dsid");
            if (!string.IsNullOrEmpty(dsid) && !DownloadStationId.IsMatch(dsid))
                throw new InvalidDataException("Invalid Classic spline download-station identity.");
            bool fitLegacyBentRoadBody = splineClass == "road" && legacyNonRailBody && upright == 0 &&
                initiator is null && divider is null && terminator is null &&
                config.TryGetValue("bendy", out var fitMode) && Number(fitMode, "bendy") == 1f;
            return new(key, name, dependencies, splineClass, type, length, upright,
                Integer(config, "is_silent") != 0, grounded, river, light == 0,
                body, initiator, divider, terminator, dsid, chunky, visibleOnMinimap, invisible, rigidLegacy,
                fitLegacyBentRoadBody)
            {
                Traffic = ReadRoadTraffic98(config, bytes, splineClass == "road"),
            };
        }

        internal static Package Convert(Dictionary<string, byte[]> members, SurveyorNativeKuid? expected,
            string? downloadStationId, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            string configName = members.Keys.FirstOrDefault(path => path.Equals("config.chump", StringComparison.OrdinalIgnoreCase))
                ?? members.Keys.FirstOrDefault(path => path.Equals("config.txt", StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException("Classic spline has no original config.chump or config.txt.");
            byte[] config = members[configName];
            var owner = ReadOwnerWithDistanceLod98(configName, config, expected, out var distanceLod);

            string original = OriginalFolder(owner.Key);
            string target = FormattableString.Invariant($"converted/{owner.Key.User}-{owner.Key.Content}-{owner.Key.Version}");
            var prepared = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            int total = 0;
            foreach (var (path, bytes) in members)
                Add(original + "/" + SourcePath(path), bytes);

            var geometry = owner.Unlit && distanceLod is null
                ? ClassicSourceSplineGeometry98.PrepareUnlit(members, owner.Name, owner.Body, owner.Initiator,
                    owner.Divider, owner.Terminator, MaximumPackageBytes - total, cancellation)
                : ClassicSourceSplineGeometry98.Prepare(members, owner.Name, owner.Body, owner.Initiator,
                    owner.Divider, owner.Terminator, MaximumPackageBytes - total, cancellation,
                    allowAuthoredWorldTerms: !owner.River && distanceLod is null, distanceLod: distanceLod,
                    allowDiffuseLighting: distanceLod is not null && owner.Class == "rail" && !owner.Unlit && !owner.River);
            foreach (var (path, bytes) in geometry.Textures)
                Add(path, bytes);

            object materials = geometry.Materials;
            if (owner.Unlit)
            {
                var rows = JsonSerializer.SerializeToNode(geometry.Materials)!.AsArray();
                foreach (var row in rows)
                    row!["unlitAlphaSurface"] = true;
                materials = rows;
            }
            var spline = new Dictionary<string, object?>
            {
                ["class"] = owner.Class, ["type"] = owner.Type, ["length"] = owner.Length,
                ["upright"] = owner.Upright, ["silent"] = owner.Silent, ["grounded"] = owner.Grounded,
                ["roles"] = geometry.Roles,
            };
            if (owner.RigidLegacy)
                spline.Add(owner.Class == "road" ? "legacyRigidRoad" : "legacyRigidOther",
                    new { config = configName, configSha256 = Hash(config) });
            if (distanceLod is not null)
                spline.Add("distanceLod", new { config = configName, configSha256 = Hash(config) });
            if (owner.Traffic is { } traffic)
                spline.Add("roadTraffic", traffic.PackageRow());
            if (owner.Invisible)
                spline.Add("invisibleInDriver", true);
            if (owner.VisibleOnMinimap is bool visibleOnMinimap)
                spline.Add("visibleOnMinimap", visibleOnMinimap);
            if (owner.Chunky is { } chunky)
            {
                var (atlas, sourceAtlas, pixels) = PrepareChunkyAtlas98(chunky.Atlas, members, cancellation,
                    requireBlendHint: chunky.NormalAtlas is not null);
                if (!prepared.ContainsKey(atlas))
                    Add(atlas, pixels);
                int ballast = geometry.Materials.Count;
                string texture = "addons/" + atlas;
                materials = geometry.Materials.Cast<object>().Concat(new[]
                {
                    new { id = ballast, name = owner.Name + "/ballast", texture, baseColor = new[] { 1, 1, 1, 1 }, doubleSided = false },
                    new { id = ballast + 1, name = owner.Name + "/rails", texture, baseColor = new[] { 1, 1, 1, 1 }, doubleSided = false },
                }).ToArray();
                var profile = new Dictionary<string, object> { ["config"] = configName, ["configSha256"] = Hash(config),
                    ["atlas"] = sourceAtlas, ["ballastMaterialId"] = ballast, ["railMaterialId"] = ballast + 1 };
                if (chunky.NormalAtlas is { } normal)
                {
                    var (normalTexture, normalSource, normalPixels) = PrepareChunkyAtlas98(normal, members, cancellation, normalMap: true);
                    if (!prepared.ContainsKey(normalTexture)) Add(normalTexture, normalPixels);
                    profile.Add("normalAtlas", normalSource);
                    profile.Add("normalTexture", "addons/" + normalTexture);
                }
                spline.Add("chunkyTrack", profile);
            }
            var description = new Dictionary<string, object>
            {
                ["kind"] = SplineKind,
                ["name"] = owner.Name,
                ["materials"] = materials,
                ["spline"] = spline,
            };
            if (downloadStationId is { Length: > 0 } transport && owner.Dsid is { Length: > 0 } authored && transport != authored)
                throw new InvalidDataException("Classic spline config and package declare different download-station identities.");
            if ((downloadStationId ?? owner.Dsid) is { Length: > 0 } dsid)
                description.Add("downloadStationId", dsid);
            Add(target + "/asset.json", JsonSerializer.SerializeToUtf8Bytes(description));
            Add(target + "/meshes.bin", geometry.Meshes);
            return CreatePreparedPackage(prepared,
                [new(owner.Key.User, owner.Key.Content, owner.Key.Version, owner.Name, SplineKind,
                    original, target, owner.Dependencies)]);

            void Add(string path, byte[] bytes)
            {
                cancellation.ThrowIfCancellationRequested();
                if (path.Length > 450 || bytes.Length > MaximumMember || prepared.Count >= MaximumMembers ||
                    bytes.Length > MaximumPackageBytes - total || !prepared.TryAdd(path, bytes))
                    throw new InvalidDataException("Classic spline member exceeds the portable limits: " + path);
                total += bytes.Length;
            }
        }

        private static void ValidateLegacyOptions(Dictionary<string, object> config)
        {
            // Both the stock and the prepared direct-mesh renderer use the authored mesh's lateral coordinates.
            if (config.TryGetValue("width", out var width) && Number(width, "width") < 0)
                throw new InvalidDataException("Classic spline width cannot be negative.");
            if (config.TryGetValue("bendy", out var bendy) && Number(bendy, "bendy") is not (0f or 1f))
                throw new InvalidDataException("Classic spline field requires its own runtime support: bendy");
            // The original TrackSpec reader (ANG1 native 0x5bb2f0) maps zero to one.
            if (config.TryGetValue("repeats", out var repeats) && Number(repeats, "repeats") is not (0f or 1f))
                throw new InvalidDataException("Classic spline field requires its own runtime support: repeats");
            // The legacy TrackSpec reader does not use the endlength tag consumed by BridgeSpec.
            if (config.TryGetValue("endlength", out var endLength) && Number(endLength, "endlength") != 0f &&
                config.ContainsKey("track"))
                throw new InvalidDataException("Classic spline field requires its own runtime support: endlength");
            foreach (string field in new[] { "casts_shadows", "shadows",
                         "hidden", "secret", "isfreeway", "numlanes" })
                Default(field, 0);
            if (Integer(config, "uncached_alphas") is not (0 or 1))
                throw new InvalidDataException("Invalid Classic spline alpha-cache flag.");

            void Default(string field, float neutral)
            {
                if (config.TryGetValue(field, out var value) && Number(value, field) != neutral)
                    throw new InvalidDataException("Classic spline field requires its own runtime support: " + field);
            }
        }

        private static DistanceLod98 ReadLegacyUnitMesh98(Dictionary<string, object> config, string body, float period)
        {
            string stem = Reference(config, "unit_mesh") ??
                throw new InvalidDataException("Classic unit_mesh needs its original mesh stem.");
            // MeshReducingTrackSpec reads this distance at 0x5bbf70, with 80 m as the default.
            float distance = Number(config.GetValueOrDefault("unit_mesh_distance", 80f), "unit_mesh_distance");
            if (distance <= 0f)
                throw new InvalidDataException("Classic unit_mesh_distance must be positive.");
            string low = ResolveRelative(stem + "/" + stem[(stem.LastIndexOf('/') + 1)..] + ".im", "");
            var references = new Dictionary<string, string>(StringComparer.Ordinal) { ["detail"] = body, ["unit"] = low };
            var tree = new ExternalSplineLodNode98(null, distance, null, null,
                new("detail", null, null, null, null, null), new("unit", null, null, null, null, null));
            return new("detail", period, tree, references, default) { LegacyUnitDistance = distance };
        }

        private static DistanceLod98? ReadDistanceLod98(Dictionary<string, object> config)
        {
            if (config.GetValueOrDefault("track") is not Dictionary<string, object> track ||
                track.GetValueOrDefault("track-lod-tree") is not Dictionary<string, object> root ||
                !root.ContainsKey("lod-distance"))
                return null;

            // SplineSpec29Mesh 0x1a5950 evaluates each distance branch independently.
            // A missing far child is empty. ANG1 0x1ae890 defaults subdivisions to one.
            if (track.Count != 2 || !track.TryGetValue("mesh-length", out var length) ||
                Number(length, "track/mesh-length") <= 0f ||
                config.GetValueOrDefault("mesh-table") is not Dictionary<string, object> { Count: >= 1 and <= 16 } table)
                throw new InvalidDataException("Distance LOD requires an authored period and no special track transforms.");
            var references = new Dictionary<string, string>(StringComparer.Ordinal);
            ExternalSplineLodNode98 tree = Parse(root, 0);
            if (references.Count != table.Count)
                throw new InvalidDataException("Every local distance LOD mesh-table slot must be referenced.");
            var preview = tree;
            while (preview.High is { } high) preview = high;
            return new(preview.Mesh ?? throw new InvalidDataException("Local track LOD has no close mesh."),
                Number(length, "track/mesh-length"), tree, references, JsonSerializer.SerializeToElement(track));

            ExternalSplineLodNode98 Parse(Dictionary<string, object> node, int depth)
            {
                if (depth > 8) throw new InvalidDataException("Local track distance LOD tree is too deep.");
                if (node.Count == 0) return new(null, null, null, null, null, null);
                if (node.Count == 1 && Text(node, "mesh") is { Length: > 0 } source)
                {
                    string slot = source.ToLowerInvariant();
                    if (table.GetValueOrDefault(slot) is not Dictionary<string, object> mesh ||
                        mesh.Keys.Any(key => key is not ("mesh" or "auto-create")) ||
                        mesh.ContainsKey("auto-create") && Integer(mesh, "auto-create") is not (0 or 1) ||
                        Reference(mesh, "mesh") is not { } member)
                        throw new InvalidDataException("Local track distance LOD leaf has no supported authored mesh.");
                    references.TryAdd(slot, member);
                    return new(slot, null, null, null, null, null);
                }
                if (node.Keys.Any(key => key is not ("lod-distance" or "subdivisions" or "high-detail" or "low-detail")) ||
                    !node.TryGetValue("lod-distance", out var cutoff) || Number(cutoff, "track/lod-distance") <= 0f ||
                    Integer(node, "subdivisions", 1) != 1 ||
                    node.GetValueOrDefault("high-detail") is not Dictionary<string, object> high ||
                    node.TryGetValue("low-detail", out var low) && low is not Dictionary<string, object>)
                    throw new InvalidDataException("Local track LOD branch requires a distance and one subdivision.");
                var far = low is Dictionary<string, object> child ? Parse(child, depth + 1) :
                    new ExternalSplineLodNode98(null, null, null, null, null, null);
                return new(null, Number(cutoff, "track/lod-distance"), null, 1, Parse(high, depth + 1), far);
            }
        }

        private static (string Body, float Length) ReadTrackTable(Dictionary<string, object> config)
        {
            const string crossSection = "adjust-cross-section-to-ground";
            const string previewSlot = "preview-mesh";
            if (config.GetValueOrDefault("track") is not Dictionary<string, object> track ||
                track.Keys.Any(field => field is not ("mesh-length" or "track-lod-tree" or crossSection)) ||
                track.GetValueOrDefault("track-lod-tree") is not Dictionary<string, object> { Count: 1 } tree ||
                !track.TryGetValue("mesh-length", out var length) || Text(tree, "mesh") is not { Length: > 0 } slot ||
                config.GetValueOrDefault("mesh-table") is not Dictionary<string, object> table ||
                table.GetValueOrDefault(slot.ToLowerInvariant()) is not Dictionary<string, object> mesh ||
                mesh.Keys.Any(field => field is not ("mesh" or "auto-create")) ||
                Reference(mesh, "mesh") is not { } reference)
                throw new InvalidDataException("Classic track needs a single track-lod-tree mesh leaf and one rigid mesh-table slot.");
            if (track.TryGetValue(crossSection, out var deformation) && Number(deformation, "track/" + crossSection) != 0f)
                throw new InvalidDataException("Classic track cross-section ground deformation requires its own runtime support.");
            int? autoCreate = mesh.ContainsKey("auto-create") ? Integer(mesh, "auto-create") : null;
            if (table.Count != 1 &&
                (table.Count != 2 || slot.Equals(previewSlot, StringComparison.OrdinalIgnoreCase) ||
                 table.GetValueOrDefault(previewSlot) is not Dictionary<string, object> preview ||
                 preview.Keys.Any(field => field is not ("mesh" or "auto-create")) ||
                 Reference(preview, "mesh") != reference ||
                 (preview.ContainsKey("auto-create") ? Integer(preview, "auto-create") : (int?)null) != autoCreate))
                throw new InvalidDataException("Classic track's extra mesh slot must be an identical preview mesh.");
            return (reference, Number(length, "track/mesh-length"));
        }

        internal static (string? Body, string? Initiator, string? Divider, string? Terminator)
            ReadRigidRoles(Dictionary<string, object> config)
        {
            var fields = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["default"] = "asset-filename", ["initiator"] = "initiator",
                ["divider"] = "divider", ["terminator"] = "terminator",
            };
            var roles = fields.ToDictionary(pair => pair.Key, pair => Reference(config, pair.Value), StringComparer.Ordinal);
            if (!config.TryGetValue("mesh-table", out var value))
                return (roles["default"], roles["initiator"], roles["divider"], roles["terminator"]);
            if (value is not Dictionary<string, object> table || table.Count == 0)
                throw new InvalidDataException("Classic rigid spline needs a passive mesh table.");
            foreach (var (slot, entry) in table)
            {
                if (!fields.ContainsKey(slot) || entry is not Dictionary<string, object> mesh ||
                    mesh.Keys.Any(field => field is not ("mesh" or "auto-create")) ||
                    Reference(mesh, "mesh") is not { } path)
                    throw new InvalidDataException("Classic rigid spline mesh-table role requires its own runtime support: " + slot);
                if (mesh.ContainsKey("auto-create") && Integer(mesh, "auto-create") is not (0 or 1))
                    throw new InvalidDataException("Invalid Classic rigid spline mesh-table auto-create flag.");
                if (roles[slot] is { } legacy && !legacy.Equals(path, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Classic rigid spline has conflicting references for role: " + slot);
                roles[slot] = path;
            }
            return (roles["default"], roles["initiator"], roles["divider"], roles["terminator"]);
        }

        internal static string? Reference(Dictionary<string, object> config, string field) =>
            Text(config, field) is { Length: > 0 } reference ? ResolveRelative(reference, "") : null;

        internal static bool Active(object? value) => value is not (null or "" or 0 or "0");

        internal static int Integer(Dictionary<string, object> config, string field, int fallback = 0) =>
            config.GetValueOrDefault(field, fallback) switch
            {
                int value => value,
                float value when value >= int.MinValue && (double)value <= int.MaxValue && value == MathF.Truncate(value) => (int)value,
                string text when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) => value,
                _ => throw new InvalidDataException("Classic spline requires an authored integer for " + field + "."),
            };

        internal static float Number(object? value, string field)
        {
            float number = value switch
            {
                int integer => integer,
                float real => real,
                string text when float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float real) => real,
                _ => float.NaN,
            };
            if (!float.IsFinite(number))
                throw new InvalidDataException("Classic spline requires a finite authored number for " + field + ".");
            return number;
        }
    }
}
