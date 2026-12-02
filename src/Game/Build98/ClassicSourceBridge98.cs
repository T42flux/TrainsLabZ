using System.Buffers.Binary;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static class ClassicSourceBridge98
{
    internal static SurveyorNativeKuid ValidateOwnerMetadata(string configName, byte[] bytes,
        SurveyorNativeKuid? expected = null) =>
        ClassicSourceGroundTextures98.RawBridge.ReadOwner(configName, bytes, expected).Key;

    internal static ClassicSourceGroundTextures98.Package ConvertOwner(Dictionary<string, byte[]> members,
        SurveyorNativeKuid? expected, string? downloadStationId, CancellationToken cancellation) =>
        ClassicSourceGroundTextures98.RawBridge.Convert(members, expected, downloadStationId, cancellation);
}

public static partial class ClassicSourceGroundTextures98
{
    internal static class RawBridge
    {
        private const string PortableKind = "track";
        private static readonly HashSet<string> KnownFields = new(StringComparer.Ordinal)
        {
            "kuid", "kind", "username", "description", "author", "contact-email", "contact-website",
            "license", "organisation", "trainz-build", "category-class", "category-era", "category-region",
            "category-keyword", "thumbnails", "thumbnail", "region", "name", "dsid", "rgb", "folder-icon",
            "kuid-table", "optional-kuid-table", "obsolete-table", "asset-filename", "type", "istrack", "isroad",
            "height", "length", "bridgetrack", "trackoffsets", "trackdirections", "istunnel", "endlength",
            "upright", "grounded", "is_silent", "initiator", "divider", "terminator", "bendy", "repeats",
            "carrate", "light", "casts_shadows", "uncached_alphas", "script", "class", "width", "mesh-table", "alias",
            "visible-on-minimap",
        };
        private static readonly Regex ArchivalField = new(@"^(?:category-(?:era|region)-[0-9]+|name-[a-z]{2,3})$",
            RegexOptions.CultureInvariant);
        private static readonly Regex DownloadStationId = new(@"^[0-9]{1,10}:-?[0-9]{1,10}$", RegexOptions.CultureInvariant);

        internal sealed record Owner(SurveyorNativeKuid Key, string Name, string Type, float Length, int Upright,
            bool Silent, float? Grounded, string? Body, string? Initiator, string? Divider, string? Terminator,
            string? Dsid, string[] Dependencies, LocalBridgeDefinition98 Bridge, float[] OffsetWords, float[] DirectionWords,
            SurveyorNativeKuid? Alias, IReadOnlySet<string> AliasThumbnails, bool RigidRoadDeck);

        internal static Owner ReadOwner(string configName, byte[] bytes, SurveyorNativeKuid? expected = null)
        {
            if (bytes.Length is 0 or > MiB || !IsConfig(configName))
                throw new InvalidDataException("Classic bridge needs an original config within 1 MiB.");
            bool binary = configName.Equals("config.chump", StringComparison.OrdinalIgnoreCase);
            var config = binary ? BinaryConfig(bytes) : TextConfig(bytes);
            if (!string.Equals(Text(config, "kind"), "bridge", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Classic bridge preparation requires kind bridge.");
            foreach (var (field, value) in config)
                if (!CheckUnrestrictedField("Classic bridge", field == "name" || field.StartsWith("name-", StringComparison.Ordinal)
                        ? "user" + field : field, value) && !KnownFields.Contains(field) && !ArchivalField.IsMatch(field))
                    throw new InvalidDataException("Classic bridge field requires its own runtime support: " + field);
            if (RawSpline.Active(config.GetValueOrDefault("script")) || RawSpline.Active(config.GetValueOrDefault("class")))
                throw new InvalidDataException("Classic bridge script or runtime class requires its own port.");

            var key = OwnerKuid(config.GetValueOrDefault("kuid"), expected);
            string name = FirstText(config, "username", "asset-filename") ?? key.ToString();
            if (name.Length is < 1 or > 512 || name.Contains('\0'))
                throw new InvalidDataException("Invalid Classic bridge name.");
            var dependencies = Dependencies(config, "kuid-table");
            _ = Dependencies(config, "optional-kuid-table");
            SurveyorNativeKuid? alias = config.TryGetValue("alias", out var aliasValue) ? Kuid(aliasValue) : null;
            if (alias == key)
                throw new InvalidDataException("Classic bridge cannot alias its own geometry.");
            if (alias is { } geometryOwner)
                dependencies = dependencies.Append(geometryOwner.ToString()).Distinct(StringComparer.Ordinal)
                    .OrderBy(value => value, StringComparer.Ordinal).ToArray();
            string? dsid = Text(config, "dsid");
            if (dsid is { Length: > 0 } && !DownloadStationId.IsMatch(dsid))
                throw new InvalidDataException("Invalid Classic bridge download-station identity.");

            float length = RawSpline.Number(config.GetValueOrDefault("length"), "length");
            float height = RawSpline.Number(config.GetValueOrDefault("height", 0), "height");
            if (length <= 0f)
                throw new InvalidDataException("Classic bridge needs a positive authored segment length.");
            float endLength = RawSpline.Number(config.GetValueOrDefault("endlength", 0), "endlength");
            if (endLength < 0f)
                throw new InvalidDataException("Classic bridge endlength cannot be negative.");
            float bendy = RawSpline.Number(config.GetValueOrDefault("bendy", 1), "bendy");
            // BridgeSpec calls the original TrackSpec reader, which normalizes zero repeats to one.
            if (config.TryGetValue("repeats", out var repeats) && RawSpline.Number(repeats, "repeats") is not (0f or 1f))
                throw new InvalidDataException("Classic bridge field requires its own runtime support: repeats");
            Default("carrate", 0f);
            Default("light", 1f);
            bool? castsShadows = null;
            if (config.ContainsKey("casts_shadows"))
            {
                int flag = RawSpline.Integer(config, "casts_shadows");
                if (flag is not (0 or 1))
                    throw new InvalidDataException("Classic bridge casts_shadows must be 0 or 1.");
                castsShadows = flag == 1;
            }
            if (config.TryGetValue("width", out var width) && RawSpline.Number(width, "width") < 0f)
                throw new InvalidDataException("Classic bridge width cannot be negative.");
            if (RawSpline.Integer(config, "uncached_alphas") is not (0 or 1))
                throw new InvalidDataException("Invalid Classic bridge alpha-cache flag.");

            var offsetWords = LaneWords(config, binary ? bytes : null, "trackoffsets");
            var directionWords = LaneWords(config, binary ? bytes : null, "trackdirections");
            var offsets = offsetWords.Where(offset => offset != 0f).ToArray();
            var carried = ReadCarried(config.GetValueOrDefault("bridgetrack"), dependencies);
            if (offsets.Length > 0)
            {
                if (carried == key) throw new InvalidDataException("Classic bridge cannot carry its own deck.");
                dependencies = dependencies.Append(carried.ToString()).Distinct(StringComparer.Ordinal)
                    .OrderBy(value => value, StringComparer.Ordinal).ToArray();
            }

            var (body, initiator, divider, terminator) = RawSpline.ReadRigidRoles(config);
            if (body is null && alias is null)
                throw new InvalidDataException("Classic bridge has no authored body mesh reference.");
            if (alias.HasValue && (castsShadows == false || divider is not null))
                throw new InvalidDataException("Classic bridge alias has unsupported shadow or divider overrides.");
            if (endLength > 0f && (initiator is null || terminator is null || divider is not null))
                throw new InvalidDataException("Classic bridge endlength needs both authored end roles and no divider.");
            bool? isTrack = Flag("istrack"), isRoad = Flag("isroad");
            bool? visibleOnMinimap = null;
            if (config.ContainsKey("visible-on-minimap"))
            {
                if (RawSpline.Integer(config, "visible-on-minimap") != 1 || isTrack != true || isRoad == true ||
                    offsets.Length == 0)
                    throw new InvalidDataException("Classic bridge minimap visibility requires its own runtime support.");
                visibleOnMinimap = true;
            }
            bool isTunnel = Flag("istunnel") == true;
            string type = Text(config, "type") ?? "";
            int upright = RawSpline.Integer(config, "upright");
            string normalizedType = type.Trim().ToLowerInvariant();
            // A childless road BridgeSpec saves as tSkt (ANG1 0x608cc4).
            // Its rigid body chord cells reopen through the ordinary road receiver.
            bool rigidRoadDeck = bendy == 0f && isTrack == false && RawSpline.Integer(config, "isroad") == 1 &&
                normalizedType is ("bridge" or "bridges") && !isTunnel && alias is null && height < 0f &&
                upright == 0 && endLength == 0f && length >= .1f && castsShadows != false &&
                initiator is null && divider is null && terminator is null &&
                !config.ContainsKey("bridgetrack") && offsetWords.Length == 0 && directionWords.Length == 0;
            bool legacyRailEndCells = bendy == 0f && !rigidRoadDeck;
            // TrackBridge seats the parent deck once. Its carried rails retain their own signed offsets.
            bool supportedRailOffsets = offsets.Length == 1 || offsets.Length == 2 && offsets[0] == -offsets[1];
            if (bendy is not (0f or 1f) || legacyRailEndCells && (isTrack != true || isRoad == true || isTunnel ||
                height >= 0f || endLength <= 0f || length < .1f || !supportedRailOffsets || alias.HasValue || upright != 0 ||
                normalizedType is not ("bridge" or "bridges")))
                throw new InvalidDataException("Classic bridge field requires its own runtime support: bendy");
            var bridge = new LocalBridgeDefinition98(height, carried, offsets, isTrack, isRoad, isTunnel,
                Hash(bytes), endLength, castsShadows, legacyRailEndCells, visibleOnMinimap);
            float? grounded = config.TryGetValue("grounded", out var grounding) ? RawSpline.Number(grounding, "grounded") : null;
            return new(key, name, type, length, upright,
                RawSpline.Integer(config, "is_silent") != 0, grounded,
                body, initiator, divider, terminator, dsid, dependencies, bridge, offsetWords, directionWords,
                alias, alias.HasValue ? ReadAliasThumbnails(config) : new HashSet<string>(), rigidRoadDeck);

            bool? Flag(string field) => config.ContainsKey(field) ? RawSpline.Integer(config, field) != 0 : null;

            void Default(string field, float neutral)
            {
                if (config.TryGetValue(field, out var value) && RawSpline.Number(value, field) != neutral)
                    throw new InvalidDataException("Classic bridge field requires its own runtime support: " + field);
            }
        }

        private static IReadOnlySet<string> ReadAliasThumbnails(Dictionary<string, object> config)
        {
            var images = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (RawSpline.Reference(config, "thumbnail") is { } legacy) Add(legacy);
            if (config.TryGetValue("thumbnails", out var value))
            {
                if (value is not Dictionary<string, object> table)
                    throw new InvalidDataException("Invalid Classic bridge alias thumbnail table.");
                foreach (var entry in table.Values)
                {
                    if (entry is not Dictionary<string, object> row || RawSpline.Reference(row, "image") is not { } image)
                        throw new InvalidDataException("Invalid Classic bridge alias thumbnail.");
                    Add(image);
                }
            }
            return images;

            void Add(string image)
            {
                if (Path.GetExtension(image).ToLowerInvariant() is not (".jpg" or ".jpeg" or ".png"))
                    throw new InvalidDataException("Unsupported Classic bridge alias thumbnail: " + image);
                images.Add(image);
            }
        }

        internal static void RequireAliasMembers(Owner owner, IEnumerable<string> members)
        {
            foreach (string member in members)
                if (!IsConfig(member) && !owner.AliasThumbnails.Contains(member))
                    throw new InvalidDataException("Classic bridge alias member requires its own override support: " + member);
        }

        private static SurveyorNativeKuid ReadCarried(object? value, IReadOnlyCollection<string> dependencies)
        {
            // BridgeSpec 0x5d9028–0x5d903c supplies built-in content 15 when bridgetrack is absent.
            if (value is null) return new(15, uint.MaxValue);
            int content;
            if (value is int legacy) content = legacy;
            else if (value is not string text || !int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out content))
                return Kuid(value);
            if (content <= 0) throw new InvalidDataException("Invalid Classic bridge carried resource.");
            var key = new SurveyorNativeKuid((uint)content, uint.MaxValue);
            if (dependencies.Count != 0 && !dependencies.Contains(key.ToString()))
                throw new InvalidDataException("Classic bridge built-in carried resource disagrees with its KUID table.");
            return key;
        }

        private static float[] LaneWords(Dictionary<string, object> config, byte[]? binary, string key)
        {
            if (!config.TryGetValue(key, out var value)) return [];
            // BridgeSpec indexes directions in the authored array before discarding either signed zero offset.
            if (binary is not null)
            {
                var field = new SurveyorNativeConfig(binary).Fields.Single(field =>
                    field.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
                if (field.Kind is not (1 or 2) || field.Value.Length % 4 != 0 || field.Value.Length / 4 > byte.MaxValue)
                    throw new InvalidDataException("Invalid Classic bridge lane words: " + key);
                var words = new float[field.Value.Length / 4];
                for (int i = 0; i < words.Length; i++)
                {
                    var word = field.Value.AsSpan(4 * i, 4);
                    words[i] = field.Kind == 1 ? BinaryPrimitives.ReadInt32LittleEndian(word) : BinaryPrimitives.ReadSingleLittleEndian(word);
                    if (!float.IsFinite(words[i])) throw new InvalidDataException("Nonfinite Classic bridge lane word: " + key);
                }
                return words;
            }
            if (value is not string text) throw new InvalidDataException("Invalid Classic bridge lane words: " + key);
            var tokens = text.Split(',', byte.MaxValue + 1, StringSplitOptions.TrimEntries);
            if (tokens.Length > byte.MaxValue) throw new InvalidDataException("Too many Classic bridge lane words: " + key);
            return tokens.Select(token => RawSpline.Number(token, key)).ToArray();
        }

        internal static Package Convert(Dictionary<string, byte[]> members, SurveyorNativeKuid? expected,
            string? downloadStationId, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            var owner = members.TryGetValue("config.chump", out var binary) ? ReadOwner("config.chump", binary, expected) :
                members.TryGetValue("config.txt", out var text) ? ReadOwner("config.txt", text, expected) :
                throw new InvalidDataException("Classic bridge has no original config.chump or config.txt.");
            if (owner.RigidRoadDeck)
                return RawSpline.Convert(members, expected, downloadStationId, cancellation);
            if (downloadStationId is { Length: > 0 } transport && owner.Dsid is { Length: > 0 } authored && transport != authored)
                throw new InvalidDataException("Classic bridge config and package declare different download-station identities.");

            string original = OriginalFolder(owner.Key);
            string target = FormattableString.Invariant($"converted/{owner.Key.User}-{owner.Key.Content}-{owner.Key.Version}");
            var prepared = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            int total = 0;
            foreach (var (path, bytes) in members) Add(original + "/" + SourcePath(path), bytes);
            if (owner.Alias.HasValue) RequireAliasMembers(owner, members.Keys);
            var geometry = owner.Alias.HasValue ? null : ClassicSourceSplineGeometry98.Prepare(members, owner.Name, owner.Body!,
                owner.Initiator, owner.Divider, owner.Terminator, MaximumPackageBytes - total, cancellation);
            if (geometry is not null)
                foreach (var (path, bytes) in geometry.Textures) Add(path, bytes);
            var bridge = new Dictionary<string, object?>
            {
                ["sourceSha256"] = owner.Bridge.SourceSha256, ["height"] = owner.Bridge.Height,
                ["endLength"] = owner.Bridge.EndLength, ["castsShadows"] = owner.Bridge.CastsShadows,
                ["carried"] = owner.Bridge.Carried.ToString(), ["trackoffsets"] = owner.OffsetWords,
                ["trackdirections"] = owner.DirectionWords, ["istrack"] = owner.Bridge.IsTrack,
                ["isroad"] = owner.Bridge.IsRoad, ["istunnel"] = owner.Bridge.IsTunnel,
            };
            if (owner.Alias is { } alias) bridge.Add("alias", alias.ToString());
            var description = new Dictionary<string, object>
            {
                ["kind"] = PortableKind,
                ["name"] = owner.Name,
                ["materials"] = geometry?.Materials ?? [],
                ["spline"] = new
                {
                    @class = "bridge", type = owner.Type, length = owner.Length, upright = owner.Upright,
                    silent = owner.Silent, grounded = owner.Grounded,
                    roles = geometry?.Roles ?? new Dictionary<string, List<ClassicSourceSplineGeometry98.Piece>>(),
                    bridge,
                },
            };
            if ((downloadStationId ?? owner.Dsid) is { Length: > 0 } dsid) description["downloadStationId"] = dsid;
            Add(target + "/asset.json", JsonSerializer.SerializeToUtf8Bytes(description));
            Add(target + "/meshes.bin", geometry?.Meshes ?? AssetLoader.EmptyBridgeAliasMeshBank98.ToArray());
            return CreatePreparedPackage(prepared,
                [new(owner.Key.User, owner.Key.Content, owner.Key.Version, owner.Name, PortableKind,
                    original, target, owner.Dependencies)]);

            void Add(string path, byte[] bytes)
            {
                cancellation.ThrowIfCancellationRequested();
                if (path.Length > 450 || bytes.Length > MaximumMember || prepared.Count >= MaximumMembers ||
                    bytes.Length > MaximumPackageBytes - total || !prepared.TryAdd(path, bytes))
                    throw new InvalidDataException("Classic bridge member exceeds the portable limits: " + path);
                total += bytes.Length;
            }
        }
    }
}

internal sealed record LocalBridgeDefinition98(float Height, SurveyorNativeKuid Carried, float[] Offsets,
    bool? IsTrack, bool? IsRoad, bool IsTunnel, string SourceSha256, float EndLength = 0f,
    bool? CastsShadows = null, bool UsesLegacyRailEndCells = false, bool? VisibleOnMinimap = null)
{
    internal uint Flags => Height > 0f ? 8u : 0u;

    internal static string Wire(SurveyorNativeKuid key) =>
        FormattableString.Invariant($"{unchecked((int)key.PackedUser)}:{key.Content}");
}
