using System.Buffers.Binary;
using System.Globalization;
using System.Text.RegularExpressions;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    internal static partial class RawTrackside
    {
        private static readonly HashSet<string> Metadata = new(StringComparer.Ordinal)
        {
            "kuid", "kind", "username", "name", "asset-filename", "description", "author", "contact-email",
            "contact-website", "license", "organisation", "trainz-build", "category-class", "category-era",
            "category-region", "category-keyword", "region", "type", "dsid", "folder-icon", "thumbnail",
            "thumbnails", "mesh-table", "kuid-table", "optional-kuid-table", "obsolete-table",
            // Claude, 2 Dec 2026: script-only data (e.g. VSR signalling targets), retained in the original config.
            "extensions"
        };
        private static readonly Regex LocalizedMetadata = new(
            @"\A(?:(?:username|description|name)-[a-z]{2,3}|category-(?:era|region)-[0-9]+)\z",
            RegexOptions.CultureInvariant);
        private static readonly string[] SignalFlags =
            ["overlap-track-circuited", "double-blocking", "always-controlled"];

        internal sealed record Signal((int Index, string Corona)[] Lamps, Dictionary<string, int[]> Aspects,
            Dictionary<string, float> Options)
        {
            internal bool LegacyMode0 { get; init; }
        }
        internal sealed record JunctionAttachment(string Mesh, string Effect, string Anchor, SurveyorNativeKuid Provider);
        internal sealed record BoundJunctionAttachment(SurveyorNativeKuid Provider, Matrix4 Local);

        internal sealed record Owner(float Offset, float? Speed, float? BufferSpeed, bool SurveyorOnly, Signal? Signal, NameStyle? Name)
        {
            internal bool AmbientOnly98 { get; init; }
            internal JunctionAttachment? SurveyorJunctionAttachment98 { get; init; }
            internal bool FollowGradient98 { get; init; }
            internal bool SignalTrigger98 { get; init; }
            internal bool AutoName98 { get; init; }
        }

        internal static Owner Read(Dictionary<string, object> config, string kind, byte[]? binary)
        {
            bool isSignal = kind == "mosignal", isSpeedboard = kind == "mospeedboard";
            bool isJunction = kind == "mojunction";
            // The original MOTrackside spec sets the restriction flag on tag presence.
            bool hasSpeed = !isSignal && !isJunction && config.ContainsKey("speedlimit");
            bool buffer = isSignal && config.ContainsKey("buffer-speed");
            bool signalTrigger = false;
            bool autoName = false;
            bool ambientOnly = false;
            if (config.TryGetValue("light", out var light))
            {
                // ANG1 MapObjectSpec reads the light tag at native 0x4d9d1c.
                float value = Number(light, "light");
                if (value is not (0 or 1))
                    throw new InvalidDataException("Classic Track Object light must be 0 or 1.");
                ambientOnly = value == 0;
            }
            foreach (var (field, value) in config)
            {
                if (Metadata.Contains(field) || LocalizedMetadata.IsMatch(field) || field == "trackside" ||
                    ClassicRightsText98.IsFlag(field) && CheckUnrestrictedField("Classic Track Object", field, value) ||
                    hasSpeed && field == "speedlimit" || buffer && field == "buffer-speed" ||
                    kind == "scenery" && !hasSpeed && field == "mesh-detail-level-count" ||
                    !isJunction && field is ("surveyor-only" or "follow-gradient") ||
                    isJunction && field is ("mode0" or "mode1" or "soundscript") ||
                    isSignal && (field is "signals" or "lights" or "overlap" || SignalFlags.Contains(field) || IsSignalLabelField98(field)))
                    continue;
                if (kind == "scenery" && !hasSpeed && field == "nightmode" && value is "lamp")
                    continue;
                // The legacy author's version is retained in the original config. KUID identity carries its own revision.
                if (isJunction && field == "version")
                {
                    _ = Number(value, field);
                    continue;
                }
                // Legacy CDP no-limit boards may carry a single zero-payload separator.
                // Keep it in the original config. Explicit crossing triggers have a separate runtime owner.
                if (isSpeedboard && !hasSpeed && field == "___" && binary is not null && value is "" or byte[] { Length: 0 } &&
                    new SurveyorNativeConfig(binary).Fields.Any(entry => entry.Name == "___" && entry.Kind == 5))
                    continue;
                if (kind == "scenery" && !hasSpeed && field == "autoname")
                {
                    // MapObjectSpec 0x4d9cc4 stores the auto-name flag for placement.
                    float enabled = Number(value, field);
                    if (enabled is not (0 or 1))
                        throw new InvalidDataException("Classic passive Track Object autoname must be 0 or 1.");
                    autoName = enabled == 1;
                    continue;
                }
                if (isSignal && field == "trigger")
                {
                    // ANG1 MapObjectSpec installs the 0x4000 contact bit from this integer flag.
                    float enabled = Number(value, "trigger");
                    if (enabled is not (0 or 1))
                        throw new InvalidDataException("Classic Signal trigger must be 0 or 1.");
                    signalTrigger = enabled == 1;
                    continue;
                }
                if (isSpeedboard && field == "trigger")
                    throw new InvalidDataException("An authored Classic crossing trigger needs its own runtime receiver.");
                if (field == "light" || isSignal && field == "function" && value is string function &&
                    function.Equals("TrackSignal", StringComparison.OrdinalIgnoreCase))
                    continue;
                throw new InvalidDataException("Classic Track Object field requires its own runtime support: " + field);
            }

            var label = isSignal ? ReadSignalNameStyle98(config, binary) : null;
            // ANG1 0x4bcb64 supplies zero when the trackside offset is absent.
            float offset = config.TryGetValue("trackside", out var authoredOffset) ? Number(authoredOffset, "trackside") : 0f;
            float? speed = null;
            if (hasSpeed)
            {
                speed = Number(config.GetValueOrDefault("speedlimit"), "speedlimit");
                if (speed <= 0)
                    throw new InvalidDataException("A Classic Track Object needs a positive authored speedlimit in metres per second.");
            }
            float? bufferSpeed = null;
            if (buffer)
            {
                bufferSpeed = Number(config["buffer-speed"], "buffer-speed");
                if (bufferSpeed <= 0)
                    throw new InvalidDataException("A Classic rail buffer needs a positive authored buffer-speed in metres per second.");
                if (config.ContainsKey("lights") || config.ContainsKey("signals"))
                    throw new InvalidDataException("A Classic buffer with authored signal lamps needs its own combined runtime support.");
            }
            bool surveyorOnly = false;
            if (config.TryGetValue("surveyor-only", out var visibility))
            {
                // ANG1 0x4da7d8 reads an independent Boolean with false as its default.
                float value = Number(visibility, "surveyor-only");
                if (value is not (0 or 1))
                    throw new InvalidDataException("Classic Track Object surveyor-only must be 0 or 1.");
                surveyorOnly = value == 1;
            }
            Signal? signal = isSignal ? ReadSignal(config, binary, buffer) : null;
            if (signalTrigger && (buffer || signal is not { LegacyMode0: false }))
                throw new InvalidDataException("A Classic Signal trigger needs an indexed non-buffer signal.");
            return new(offset, speed, bufferSpeed, surveyorOnly, signal, label)
            {
                SignalTrigger98 = signalTrigger,
                AutoName98 = autoName,
                AmbientOnly98 = ambientOnly,
                SurveyorJunctionAttachment98 = isJunction ? ReadSurveyorJunctionAttachment(config) : null,
                // ANG1 0x4baa6c tests the authored binary32 word for zero.
                FollowGradient98 = config.TryGetValue("follow-gradient", out var gradient) &&
                    BitConverter.SingleToUInt32Bits(Number(gradient, "follow-gradient")) != 0
            };
        }

        private static JunctionAttachment? ReadSurveyorJunctionAttachment(Dictionary<string, object> config)
        {
            if (config.GetValueOrDefault("mesh-table") is not Dictionary<string, object> slots ||
                !slots.Values.OfType<Dictionary<string, object>>().Any(slot => slot.ContainsKey("effects")))
                return null;
            if (slots.Count != 2 || config.ContainsKey("mode0") || config.ContainsKey("mode1"))
                throw new InvalidDataException("Classic junction attachment effects need two independent keyed modes.");

            var first = ReadMode("mode0");
            var second = ReadMode("mode1");
            if (first != second || !Dependencies(config, "kuid-table").Contains(first.Provider.ToString(), StringComparer.Ordinal))
                throw new InvalidDataException("Classic junction attachment modes need the same authored mesh, locator and declared provider.");
            return first;

            JunctionAttachment ReadMode(string role)
            {
                if (slots.GetValueOrDefault(role) is not Dictionary<string, object> slot ||
                    slot.Keys.Any(key => key is not ("mesh" or "auto-create" or "effects")) ||
                    Text(slot, "mesh") is not { Length: > 0 } mesh ||
                    Number(slot.GetValueOrDefault("auto-create", 0), "auto-create") != 1 ||
                    slot.GetValueOrDefault("effects") is not Dictionary<string, object> { Count: 1 } effects)
                    throw new InvalidDataException("Classic junction attachment mode needs an auto-created rigid mesh: " + role);
                var (name, value) = effects.Single();
                if (value is not Dictionary<string, object> effect ||
                    effect.Keys.Any(key => key is not ("kind" or "att" or "default-mesh" or "surveyor-only")) ||
                    Text(effect, "kind") != "attachment" || Text(effect, "att") is not { Length: > 0 } anchor ||
                    Number(effect.GetValueOrDefault("surveyor-only", 0), "surveyor-only") != 1)
                    throw new InvalidDataException("Classic junction attachment requires a Surveyor-only rigid child: " + name);
                return new(ResolveRelative(mesh, ""), name, anchor, Kuid(effect.GetValueOrDefault("default-mesh")));
            }
        }

        internal static BoundJunctionAttachment BindJunctionAttachment(JunctionAttachment attachment,
            IReadOnlyList<ClassicStaticIm98.Attachment> points)
        {
            if (points.Count != 1 || !string.Equals(points[0].Name, attachment.Anchor, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Classic junction child needs its one authored ATCH locator: " + attachment.Anchor);
            var point = points[0];
            var local = VehicleBoneCatalogue.ToRenderMatrix(Vector3.Zero, point.Orientation);
            local.Row3 = new(point.Position[0], point.Position[1], point.Position[2], 1f);
            if (!float.IsFinite(local.Determinant) || local.Determinant <= 1e-6f)
                throw new InvalidDataException("Classic junction child has an invalid ATCH basis: " + attachment.Anchor);
            return new(attachment.Provider, local);
        }

        internal static string[] ReadLegacyJunctionModes(Dictionary<string, object> config, JunctionAttachment? attachment)
        {
            // The two keyed modes retain distinct selection slots and can share one compiled drawable.
            if (attachment is not null) return [attachment.Mesh, attachment.Mesh];
            string[] modes;
            if (config.TryGetValue("mesh-table", out var table))
            {
                if (config.ContainsKey("mode0") || config.ContainsKey("mode1") ||
                    table is not Dictionary<string, object> { Count: 2 } slots)
                    throw new InvalidDataException("A Classic junction mesh table needs two independent named modes.");

                // ANG1 0x17bd50 builds rigid modes in the CHUMP child order (0x87a818).
                // Preserve the existing keyed mode order for installed portable packages.
                string[] roles = slots.ContainsKey("mode0") && slots.ContainsKey("mode1")
                    ? ["mode0", "mode1"] : slots.Keys.ToArray();
                modes = [MeshMode(slots, roles[0], 1), MeshMode(slots, roles[1], 0)];
            }
            else
            {
                modes = [Mode("mode0"), Mode("mode1")];
            }
            if (modes[0].Equals(modes[1], StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Classic junction modes must have distinct authored members.");
            return modes;

            static string MeshMode(Dictionary<string, object> slots, string role, int active)
            {
                if (slots.GetValueOrDefault(role) is not Dictionary<string, object> slot ||
                    slot.Keys.Any(key => key is not ("mesh" or "auto-create")) ||
                    Text(slot, "mesh") is not { } member || string.IsNullOrWhiteSpace(member) ||
                    Number(slot.GetValueOrDefault("auto-create", 0), "auto-create") != active)
                    throw new InvalidDataException("A Classic junction needs a rigid authored mesh-table mode: " + role);
                return ResolveRelative(member, "");
            }

            string Mode(string field)
            {
                string? directory = Text(config, field);
                if (string.IsNullOrWhiteSpace(directory) || directory.Contains('/') || directory.Contains('\\'))
                    throw new InvalidDataException("Classic legacy junction needs an authored mode directory: " + field);
                return SourcePath(directory + "/" + directory + ".im");
            }
        }

        internal static Dictionary<string, object> PortableRow(Owner owner, IReadOnlyList<string> meshes,
            List<ClassicStaticIm98.Attachment>? attachments, ClassicSourceSceneryMaterials98 materials)
        {
            var result = new Dictionary<string, object>
            {
                ["offset"] = owner.Offset,
                ["meshFiles"] = meshes
            };
            if (owner.Speed is { } speed) result.Add("speedMps", speed);
            if (owner.BufferSpeed is { } buffer) result.Add("bufferSpeedMps", buffer);
            if (owner.SurveyorOnly) result.Add("surveyorOnly", true);
            if (owner.SignalTrigger98) result.Add("signalTrigger", true);
            if (owner.AutoName98) result.Add("autoname", true);
            if (owner.FollowGradient98) result.Add("followGradient", true);
            if (owner.AmbientOnly98) result.Add("ambientOnly", true);
            if (owner.Signal is not { } signal) return result;

            var points = new Dictionary<int, ClassicStaticIm98.Attachment>();
            var names = new List<TracksideWorldName98.Anchor>();
            foreach (var point in attachments ?? [])
            {
                if (IsSignalNameAttachment98(point.Name))
                {
                    names.Add(new(point.Name, point.Position, point.Orientation));
                    continue;
                }
                if (signal.LegacyMode0)
                {
                    // ANG1 0x369858 resolves these three named frames independently in mode 0.
                    int policy = point.Name.ToLowerInvariant() switch
                    {
                        "a.red" => 0,
                        "a.orange" => 1,
                        "a.green" => 2,
                        _ => -1,
                    };
                    if (policy < 0 || !points.TryAdd(policy, point))
                        throw new InvalidDataException("A Classic legacy signal requires unique supported flare attachments.");
                    continue;
                }

                int index = point.Name.StartsWith("a.light", StringComparison.OrdinalIgnoreCase)
                    ? Index(point.Name[7..], 63, "lamp attachment") : -1;
                if (index < 0 || !points.TryAdd(index, point))
                    throw new InvalidDataException("A Classic signal needs a unique a.light attachment for each lamp.");
            }
            var lights = signal.Lamps.Select(lamp =>
            {
                if (!points.TryGetValue(lamp.Index, out var point))
                    throw new InvalidDataException("A Classic signal needs a matching a.light attachment for each declared lamp.");
                return new
                {
                    index = lamp.Index,
                    position = point.Position,
                    orientation = point.Orientation,
                    texture = materials.PrepareTracksideCorona(lamp.Corona)
                };
            }).ToArray();
            var portable = new Dictionary<string, object> { ["lights"] = lights, ["aspects"] = signal.Aspects, ["options"] = signal.Options };
            if (signal.LegacyMode0)
                portable.Add("legacyFlares", points.OrderBy(pair => pair.Key).Select(pair => new
                {
                    policy = pair.Key, position = pair.Value.Position, orientation = pair.Value.Orientation,
                }).ToArray());
            if (names.Count > 0) portable.Add("nameEffect", PrepareSignalName98(owner.Name, names));
            result.Add("signal", portable);
            return result;
        }

        private static Signal ReadSignal(Dictionary<string, object> config, byte[]? binary, bool buffer)
        {
            var options = ReadSignalOptions(config);
            if (buffer) return new([], new(StringComparer.Ordinal), options);
            // ANG1 0x36cc7c stores mode 0 when the lights table is absent. Half-defined indexed signals
            // still go through the explicit indexed table validation.
            if (!config.ContainsKey("lights") && !config.ContainsKey("signals"))
                return new([], new(StringComparer.Ordinal), options) { LegacyMode0 = true };
            if (config.GetValueOrDefault("lights") is not Dictionary<string, object> lamps || lamps.Count is < 1 or > 64 ||
                config.GetValueOrDefault("signals") is not Dictionary<string, object> states || states.Count is < 1 or > 16)
                throw new InvalidDataException("A Classic signal needs 1–64 authored lights and 1–16 authored aspects.");
            var declarations = lamps.Select(pair =>
            {
                int index = Index(pair.Key, 63, "lamp");
                if (pair.Value is not Dictionary<string, object> row || row.Count != 1 ||
                    Text(row, "corona") is not { } texture || string.IsNullOrWhiteSpace(texture))
                    throw new InvalidDataException("Classic signals support only a steady authored corona for each light.");
                return (Index: index, Corona: texture);
            }).ToArray();
            var authored = declarations.Select(lamp => lamp.Index).ToHashSet();
            var binaryMasks = binary is null ? null : BinaryMasks(binary);
            var aspects = new Dictionary<string, int[]>(StringComparer.Ordinal);
            foreach (var (name, value) in states)
            {
                _ = Index(name, 15, "aspect");
                if (value is not Dictionary<string, object> row || row.Count != 1 || !row.TryGetValue("light", out var raw))
                    throw new InvalidDataException("A Classic signal aspect needs one authored light mask.");
                int[] indices = binaryMasks is not null ? binaryMasks[name] : TextMask(raw);
                if (indices.Distinct().Count() != indices.Length || indices.Any(index => !authored.Contains(index)))
                    throw new InvalidDataException("A Classic signal aspect needs distinct authored light indices.");
                aspects.Add(name, indices);
            }

            return new(declarations, aspects, options);
        }

        private static Dictionary<string, float> ReadSignalOptions(Dictionary<string, object> config)
        {
            var options = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach (string field in SignalFlags.Prepend("overlap"))
            {
                if (!config.TryGetValue(field, out var value)) continue;
                float number = Number(value, field);
                if (field == "overlap" ? number < 0 : number is not (0 or 1))
                    throw new InvalidDataException("Invalid Classic signal overlap or rule flag: " + field);
                options.Add(field, number);
            }
            return options;
        }

        private static Dictionary<string, int[]> BinaryMasks(byte[] raw)
        {
            var top = new SurveyorNativeConfig(raw).Fields.Single(field => field.Name.Equals("signals", StringComparison.OrdinalIgnoreCase));
            var result = new Dictionary<string, int[]>(StringComparer.Ordinal);
            foreach (var state in new SurveyorNativeConfig(Envelope(top.Value)).Fields)
            {
                var fields = new SurveyorNativeConfig(Envelope(state.Value)).Fields;
                if (state.Kind != 0 || fields.Count != 1) throw BadMask();
                var mask = fields[0];
                if (!mask.Name.Equals("light", StringComparison.OrdinalIgnoreCase) || mask.Kind is not (1 or 2) ||
                    mask.Value.Length is < 4 or > 256 || mask.Value.Length % 4 != 0)
                    throw BadMask();
                int[] indices = new int[mask.Value.Length / 4];
                for (int i = 0; i < indices.Length; i++)
                {
                    var word = mask.Value.AsSpan(i * 4, 4);
                    if (mask.Kind == 1)
                    {
                        int index = BinaryPrimitives.ReadInt32LittleEndian(word);
                        if (index is < 0 or > 63) throw BadMask();
                        indices[i] = index;
                    }
                    else
                    {
                        float index = BinaryPrimitives.ReadSingleLittleEndian(word);
                        if (!float.IsFinite(index) || index is < 0 or > 63 || index != MathF.Truncate(index))
                            throw BadMask();
                        indices[i] = (int)index;
                    }
                }
                result.Add(state.Name, indices);
            }
            return result;
        }

        private static int[] TextMask(object raw)
        {
            if (raw is not string text) throw BadMask();
            string[] parts = text.Split(',', StringSplitOptions.TrimEntries);
            if (parts.Length is < 1 or > 64) throw BadMask();
            return parts.Select(part => int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out int index)
                    && index is >= 0 and <= 63 ? index : throw BadMask()).ToArray();
        }

        private static InvalidDataException BadMask() =>
            new("A Classic signal aspect needs 1–64 authored integral light indices in 0–63.");

        private static int Index(string text, int max, string role) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) &&
                value >= 0 && value <= max && text == value.ToString(CultureInfo.InvariantCulture) ? value :
                throw new InvalidDataException("Invalid Classic signal " + role + " index: " + text);

        private static float Number(object? value, string field)
        {
            float number = value switch
            {
                float real => real,
                int integer => integer,
                string text when float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float real) => real,
                _ => float.NaN
            };
            return float.IsFinite(number) ? number :
                throw new InvalidDataException("Classic Track Object needs a finite authored " + field + " number.");
        }
    }
}
