using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.Native;

// Claude, 2 Dec 2026 (IMPORTER-GENERAL98.md row 4): Classic scenery SoundScripts for every imported asset.
// The package keeps the asset definition in the route sound catalogue's own `original-placed-sound-scripts/1` asset
// form (classic_scenery_sounds98.sound_definition) and reads each sample from the original files the package already
// retains, so no audio is copied. ANG1GS MOSoundScript 0x1e3a70 picks each sample name from the sound container's
// key when binary32 trainz-build * 100 is below 250 or the value is empty, and from the value otherwise. A group on
// a named mesh attachment needs its original mesh frame and stays refused, as in the route catalogue loader.
// The Windows host builds the same definition (import_local_kuid98.scenery_sound).
namespace TrainzLab.Assets
{
    public static partial class ClassicSourceGroundTextures98
    {
        internal static class RawScenerySound98
        {
            private static readonly string[] Formats = [".wav", ".ogg", ".mp3"];

            internal sealed record Group(string Name, string[] Samples, JsonObject Parameters);

            internal sealed record Declaration(IReadOnlyList<Group> Groups, string? Attachment = null);

            internal static Declaration? Read(string configName, byte[] bytes, Dictionary<string, object> config,
                bool allowRigidAttachment = false)
            {
                if (!config.TryGetValue("soundscript", out var source)) return null;
                bool binary = configName.Equals("config.chump", StringComparison.OrdinalIgnoreCase);
                JsonObject block = binary ? BinaryBlock(bytes) : TextObject(source, 0);
                bool byKey = (int)(Build(config.GetValueOrDefault("trainz-build", 0)) * 100f) < 250;
                var groups = new List<Group>();
                string? rigidAttachment = null;
                foreach (var (name, value) in block)
                {
                    if (value is not JsonObject tags)
                        throw new InvalidDataException("Invalid Classic scenery SoundScript group: " + name);
                    if (tags["attachment"] is JsonValue attachment && attachment.TryGetValue(out string? frame) &&
                        frame.Length != 0)
                    {
                        if (!allowRigidAttachment || block.Count != 1 || tags.ContainsKey("trigger") ||
                            tags.ContainsKey("ambient") || frame.Length > 64 || frame.Contains('\0'))
                            throw new InvalidDataException("Classic scenery SoundScript requires an original mesh attachment frame: " + name);
                        rigidAttachment = frame;
                    }
                    var samples = new List<string>();
                    if (tags["sound"] is { } sounds)
                    {
                        if (sounds is not JsonObject table)
                            throw new InvalidDataException("Classic scenery SoundScript sample list must be a container: " + name);
                        foreach (var (key, chosenValue) in table)
                        {
                            string? text = chosenValue is JsonValue scalar && scalar.TryGetValue(out string? held) ? held : null;
                            string? chosen = byKey || chosenValue is null || text == "" ? key : text;
                            if (string.IsNullOrEmpty(chosen))
                                throw new InvalidDataException("Classic scenery SoundScript sample selector must be a filename: " + name);
                            samples.Add(SourcePath(chosen).ToLowerInvariant());
                        }
                    }
                    groups.Add(new(name, samples.ToArray(), tags));
                }
                return new(groups, rigidAttachment);
            }

            internal static void RequireJunctionToggle(Declaration? declaration)
            {
                if (declaration is null) return;
                if (declaration.Groups is not [var group] || group.Name != "toggle" ||
                    group.Parameters["trigger"] is not JsonValue trigger || !trigger.TryGetValue(out string? value) || value != "toggle" ||
                    group.Samples is not [var sample] || !sample.EndsWith(".wav", StringComparison.Ordinal) ||
                    group.Parameters.Any(pair => pair.Key is not ("trigger" or "distance" or "nostartdelay" or "repeat-delay" or "sound")))
                    throw new InvalidDataException("Classic junction needs one authored positional toggle WAV group.");
            }

            internal static JsonObject Definition(Declaration declaration, string name, Dictionary<string, byte[]> files,
                string kind = "scenery", ClassicStaticIm98.Attachment? attachment = null)
            {
                var rows = new JsonObject();
                foreach (var (path, bytes) in files.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                {
                    string extension = Path.GetExtension(path).ToLowerInvariant();
                    if (!Formats.Contains(extension)) continue;
                    string member = SourcePath(path);
                    string relative = member.ToLowerInvariant();
                    string digest = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                    if (rows.ContainsKey(relative))
                        throw new InvalidDataException("Ambiguous Classic scenery SoundScript member: " + relative);
                    rows[relative] = new JsonObject
                    {
                        ["file"] = digest + extension,
                        ["bytes"] = bytes.Length,
                        ["source"] = new JsonObject { ["sha256"] = digest, ["member"] = member },
                    };
                }
                var groups = new JsonObject();
                var missing = new JsonArray();
                foreach (var group in declaration.Groups)
                {
                    groups[group.Name] = new JsonObject
                    {
                        ["samples"] = new JsonArray(group.Samples.Select(sample => (JsonNode?)sample).ToArray()),
                        ["parameters"] = group.Parameters.DeepClone(),
                    };
                    foreach (string sample in group.Samples.Where(sample => !rows.ContainsKey(sample)))
                        missing.Add(new JsonObject { ["group"] = group.Name, ["sample"] = sample });
                }
                var result = new JsonObject
                {
                    ["name"] = name, ["kind"] = kind, ["groups"] = groups, ["files"] = rows, ["missingSamples"] = missing,
                };
                if (declaration.Attachment is { } frame)
                {
                    if (attachment is null || attachment.Name != frame)
                        throw new InvalidDataException("Classic scenery SoundScript is missing its authored day attachment: " + frame);
                    // ANG1 resolves the sample on first stream read and queues no buffer for
                    // an absent file. Retain the authored frame and the missing-sample record.
                    if (declaration.Groups[0].Samples.Length == 0)
                        throw new InvalidDataException("Classic scenery SoundScript has no attached sample declaration: " + frame);
                    result["attachmentPosition"] = new JsonArray(attachment.Position.Select(value => (JsonNode?)value).ToArray());
                }
                return result;
            }

            private static float Build(object value)
            {
                float build = value switch
                {
                    int number => number,
                    float number => number,
                    string text when float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) => number,
                    _ => float.NaN,
                };
                return float.IsFinite(build) && build is >= 0 and <= 100 ? build
                    : throw new InvalidDataException("Invalid Classic SoundScript trainz-build.");
            }

            private static JsonObject BinaryBlock(byte[] bytes)
            {
                var field = new SurveyorNativeConfig(bytes).Fields
                    .SingleOrDefault(field => field.Name.Equals("soundscript", StringComparison.OrdinalIgnoreCase));
                return field is { Kind: 0 } ? BinaryObject(Envelope(field.Value), 1)
                    : throw new InvalidDataException("Invalid Classic scenery SoundScript container.");
            }

            internal static JsonObject BinaryObject(byte[] chump, int depth)
            {
                if (depth > 8) throw new InvalidDataException("Classic scenery SoundScript nesting exceeds 8.");
                var result = new JsonObject();
                foreach (var field in new SurveyorNativeConfig(chump).Fields)
                {
                    string name = field.Name.ToLowerInvariant();
                    JsonNode? value = field.Kind switch
                    {
                        0 => BinaryObject(Envelope(field.Value), depth + 1),
                        1 when field.Value.Length % 4 == 0 => new JsonArray(Enumerable.Range(0, field.Value.Length / 4)
                            .Select(index => (JsonNode?)BitConverter.ToInt32(field.Value, index * 4)).ToArray()),
                        2 when field.Value.Length % 4 == 0 => new JsonArray(Enumerable.Range(0, field.Value.Length / 4)
                            .Select(index => (JsonNode?)Finite(BitConverter.ToSingle(field.Value, index * 4))).ToArray()),
                        3 => NativeText(field.Value),
                        // A sample entry with no value ("peel.wav" "") is an empty kind-5 tag; the host reads it as
                        // empty text, which selects the key (ANG1GS 0x1e3a70).
                        5 when field.Value.Length == 0 => "",
                        _ => throw new InvalidDataException("Classic scenery SoundScript field has an unsupported type: " + name),
                    };
                    if (name.Length == 0 || !result.TryAdd(name, value))
                        throw new InvalidDataException("Invalid or repeated Classic SoundScript field: " + name);
                }
                return result;
            }

            internal static JsonObject TextObject(object source, int depth)
            {
                if (depth > 8 || source is not Dictionary<string, object> container)
                    throw new InvalidDataException("Invalid Classic scenery SoundScript container.");
                var result = new JsonObject();
                foreach (var (name, value) in container)
                    result[name] = value switch
                    {
                        Dictionary<string, object> nested => TextObject(nested, depth + 1),
                        string text when depth == 1 && Numbers(text) is { } numbers => numbers,
                        string text => text,
                        int number => new JsonArray(number),
                        float number => new JsonArray(Finite(number)),
                        _ => throw new InvalidDataException("Classic scenery SoundScript field has an unsupported type: " + name),
                    };
                return result;
            }

            // A config.txt number list ("5,50") as the binary reader's numeric array. Sample selectors stay text.
            private static JsonArray? Numbers(string text)
            {
                var parts = text.Split(',');
                if (parts.Length is 0 or > 16) return null;
                var values = new List<JsonNode?>();
                foreach (string part in parts)
                {
                    string token = part.Trim();
                    if (int.TryParse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int whole))
                        values.Add(whole);
                    else if (float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out float real) &&
                             float.IsFinite(real))
                        values.Add(real);
                    else
                        return null;
                }
                return new JsonArray(values.ToArray());
            }

            private static float Finite(float value) => float.IsFinite(value) ? value
                : throw new InvalidDataException("Classic scenery SoundScript value is not finite.");
        }
    }

    /// <summary>An imported scenery package's SoundScript, ready for the scenery sound system.</summary>
    internal sealed record LocalScenerySound98(SurveyorNativeKuid Key, JsonElement Definition,
        IReadOnlyList<(string Sample, string Path, string Sha256)> Samples, float[]? AttachmentPosition = null);

    public static partial class AssetLoader
    {
#if TRAINZLAB_SURVEYOR_90S1
        /// <summary>Validates the package's <c>sound</c> row; the runtime definition carries no file rows because
        /// <see cref="TrainzLab.Engine.LocalScenerySounds98"/> registers each sample from the retained original files.</summary>
        private static LocalScenerySound98? ReadLocalScenerySound98(JsonElement row, string root, SurveyorNativeKuid key,
            string kind = "scenery")
        {
            if (!row.TryGetProperty("sound", out var sound)) return null;
            if (sound.GetProperty("kind").GetString() != kind || sound.GetProperty("groups").ValueKind != JsonValueKind.Object ||
                sound.GetProperty("files").ValueKind != JsonValueKind.Object ||
                sound.GetProperty("missingSamples").ValueKind != JsonValueKind.Array)
                throw new InvalidDataException("Invalid imported scenery SoundScript.");
            var groups = sound.GetProperty("groups").EnumerateObject().ToArray();
            float[]? position = sound.TryGetProperty("attachmentPosition", out var point)
                ? point.EnumerateArray().Select(value => value.GetSingle()).ToArray() : null;
            if (position is not null && (kind != "scenery" || groups.Length != 1 ||
                position.Length != 3 || position.Any(value => !float.IsFinite(value))))
                throw new InvalidDataException("Invalid imported rigid scenery SoundScript attachment position.");
            foreach (var group in groups)
            {
                var parameters = group.Value.GetProperty("parameters");
                var clips = group.Value.GetProperty("samples");
                if (parameters.ValueKind != JsonValueKind.Object ||
                    clips.EnumerateArray().Any(sample => sample.ValueKind != JsonValueKind.String))
                    throw new InvalidDataException("Invalid imported scenery SoundScript group: " + group.Name);
                bool hasAttachment = parameters.TryGetProperty("attachment", out var attachment);
                if (hasAttachment && attachment.ValueKind != JsonValueKind.String)
                    throw new InvalidDataException("Invalid imported scenery SoundScript attachment: " + group.Name);
                string? frame = hasAttachment ? attachment.GetString() : null;
                if ((position is not null) != !string.IsNullOrEmpty(frame) || position is not null &&
                    (frame!.Length > 64 || frame.Contains('\0') || parameters.TryGetProperty("trigger", out _) ||
                     parameters.TryGetProperty("ambient", out _) || clips.GetArrayLength() == 0))
                    throw new InvalidDataException("Invalid imported rigid scenery SoundScript group: " + group.Name);
            }
            string folder = Path.GetFullPath(PortablePath98(root, PortableOriginalFolder98(key))).TrimEnd(Path.DirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            var samples = new List<(string, string, string)>();
            foreach (var file in sound.GetProperty("files").EnumerateObject())
            {
                var source = file.Value.GetProperty("source");
                string member = source.GetProperty("member").GetString() ?? "";
                string sha = source.GetProperty("sha256").GetString() ?? "";
                string path = Path.GetFullPath(Path.Combine(folder, member.Replace('/', Path.DirectorySeparatorChar)));
                if (member.Length == 0 || sha.Length != 64 || sha.Any(ch => !Uri.IsHexDigit(ch) || char.IsUpper(ch)) ||
                    !path.StartsWith(folder, StringComparison.OrdinalIgnoreCase) ||
                    file.Value.GetProperty("file").GetString() is not { } stored || !stored.StartsWith(sha, StringComparison.Ordinal))
                    throw new InvalidDataException("Invalid imported scenery SoundScript sample: " + file.Name);
                samples.Add((file.Name, path, sha));
            }
            var definition = new JsonObject
            {
                ["name"] = sound.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String ? name.GetString() : "",
                ["kind"] = kind,
                ["groups"] = JsonNode.Parse(sound.GetProperty("groups").GetRawText()),
                ["files"] = new JsonObject(),
                ["missingSamples"] = JsonNode.Parse(sound.GetProperty("missingSamples").GetRawText()),
            };
            using var document = JsonDocument.Parse(definition.ToJsonString());
            if (position is not null)
            {
                var present = samples.Select(sample => sample.Item1).ToHashSet(StringComparer.Ordinal);
                var expectedMissing = groups[0].Value.GetProperty("samples").EnumerateArray()
                    .Select(clip => clip.GetString()!).Where(clip => !present.Contains(clip)).ToArray();
                var missing = sound.GetProperty("missingSamples").EnumerateArray().ToArray();
                if (missing.Length != expectedMissing.Length || missing.Where((entry, index) =>
                        entry.GetProperty("group").GetString() != groups[0].Name ||
                        entry.GetProperty("sample").GetString() != expectedMissing[index]).Any())
                    throw new InvalidDataException("Imported rigid scenery SoundScript is missing its declared sample information.");
            }
            return new(key, document.RootElement.Clone(), samples, position);
        }

        /// <summary>Records a validated SoundScript under the catalogue's version-less KUID; the highest imported
        /// revision owns it, as one placed resource resolves to one sound definition.</summary>
        private static void BindLocalScenerySound98(JsonElement row, string root, SurveyorNativeKuid key,
            LocalKuidAddons98 loaded, string kind = "scenery")
        {
            if (ReadLocalScenerySound98(row, root, key, kind) is not { } sound) return;
            string kuid = TrainzLab.Engine.NativeDomainBytes93.Kuid(key);
            if (!loaded.Sounds98.TryGetValue(kuid, out var previous) || previous.Key.Version < key.Version)
                loaded.Sounds98[kuid] = sound;
        }
#endif
    }
}

#if TRAINZLAB_SURVEYOR_90S1
namespace TrainzLab.Engine
{
    using TrainzLab.Assets;

    /// <summary>Imported scenery SoundScripts beside the route's own sound catalogue. The route catalogue and the
    /// installed Brick Building keep precedence for their KUIDs.</summary>
    internal static class LocalScenerySounds98
    {
        private const int MaximumSample = 16 * 1024 * 1024;

        internal static IEnumerable<(string Name, JsonElement Value)> Register(SceneAssets assets, AudioEngine audio,
            JsonElement catalogue)
        {
            var result = new List<(string, JsonElement)>();
            foreach (var (kuid, sound) in assets.LocalAddons98.Sounds98.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                if (catalogue.TryGetProperty(kuid, out _) || kuid == InstalledBrickSound98.Kuid) continue;
                foreach (var (sample, path, sha) in sound.Samples)
                {
                    string id = "scenery:" + kuid + ":" + sample;
                    byte[]? bytes = null;
                    try
                    {
                        if (File.Exists(path)) bytes = PreparedLocalVehicleStore98.Read(path, MaximumSample, sha);
                    }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
                    {
                        audio.Stub(id, "imported recording differs from its package: " + error.Message);
                        continue;
                    }
                    audio.RegisterLocalScenerySample98(id, bytes);
                }
                result.Add((kuid, sound.Definition));
            }
            return result;
        }

        internal static bool TryDefinition(SceneAssets assets, string kuid, out JsonElement definition)
        {
            if (assets.LocalAddons98.Sounds98.TryGetValue(kuid, out var sound))
            {
                definition = sound.Definition;
                return true;
            }
            definition = default;
            return false;
        }
    }

    public sealed partial class AudioEngine
    {
        /// <summary>An imported scenery sample, held in memory like the other prepared local recordings.</summary>
        internal void RegisterLocalScenerySample98(string id, byte[]? bytes)
        {
            if (bytes is null || DecodeWav(bytes) is null)
            {
                Stub(id, bytes is null ? "imported recording absent from its package" : "imported recording is not a supported WAV");
                return;
            }
            if (_preparedWaves98.TryGetValue(id, out var previous))
            {
                if (!previous.AsSpan().SequenceEqual(bytes))
                    throw new InvalidDataException("Imported scenery sample changed while loaded: " + id);
                return;
            }
            if (_files.ContainsKey(id) || _logical.ContainsKey(id))
                throw new InvalidDataException("Imported scenery sample conflicts with a registered clip: " + id);
            _preparedWaves98.Add(id, bytes);
            _files.Add(id, id);
            _gains[id] = 1;
            _logical[id] = id;
        }
    }
}
#endif
