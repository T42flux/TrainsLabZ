using System.Globalization;
using System.Text.Json.Nodes;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    // The moving road world owns placement, event dispatch and fade history per occurrence.
    internal static class ClassicCarzAssetBinding98
    {
        internal enum SoundKind { TriggeredDaySingle, DayLoop, DaySingle }

        internal sealed record Sound(SoundKind Kind, string Id, string Member, string Sha256, ReadOnlyMemory<byte> Original,
            float ReferenceDistance, float MaximumDistance, float MinimumRepeatDelay, float MaximumRepeatDelay);
        internal sealed record Slot(string Name, string Member);
        internal sealed record Owner(SurveyorNativeKuid Key, string Name, SurveyorNativeKuid LibraryRequest,
            Slot Day, Slot Night, float TracksideOffset, float MinimumHeight, float MaximumHeight, bool AmbientOnly, Sound Audio);
        internal sealed record Part(ClassicStaticIm98.Part Geometry, ClassicSourceSceneryMaterials98.Row Material,
            ReadOnlyMemory<byte> Texture);
        internal sealed record Model(Slot Slot, string Sha256, IReadOnlyList<Part> Parts);
        internal sealed record Binding(Owner Owner, SurveyorNativeKuid Library, Model Day, Model Night);
        internal readonly record struct NightSelection(bool Active, bool? TransferTarget);

        internal static Owner ReadOwner(Dictionary<string, byte[]> files, SurveyorNativeKuid exact)
        {
            string name = files.ContainsKey("config.chump") ? "config.chump" : "config.txt";
            if (!files.TryGetValue(name, out var bytes) || bytes.Length is 0 or > MiB)
                throw new InvalidDataException("Moving Classic Carz requires its original config within 1 MiB.");
            var config = name == "config.chump" ? BinaryConfig(bytes) : TextConfig(bytes);
            foreach (var (field, value) in config)
            {
                if (CheckUnrestrictedField("Moving Classic Carz", field, value) ||
                    Metadata.Contains(field) && field is not ("rgb" or "texture" or "texture-variants") ||
                    field is "nightmode" or "light" or "trackside" or "height-range" or "mesh-table" or "soundscript")
                    continue;
                throw new InvalidDataException("Moving Classic Carz field requires its own receiver: " + field);
            }
            if (Text(config, "kind") != "scenery" || Text(config, "nightmode") != "car" ||
                OwnerKuid(config.GetValueOrDefault("kuid"), exact) != exact ||
                !float.TryParse(System.Convert.ToString(config.GetValueOrDefault("trainz-build"), CultureInfo.InvariantCulture),
                    NumberStyles.Float, CultureInfo.InvariantCulture, out float build) || !(build > 0 && build <= 3.8f) ||
                !float.IsFinite(build))
                throw new InvalidDataException("Moving Classic Carz requires an exact Classic scenery owner with car night mode.");
            string label = FirstText(config, "username", "name") ?? Text(config, "asset-filename") ?? exact.ToString();
            if (label.Length is < 1 or > 256 || label.Any(char.IsControl))
                throw new InvalidDataException("Invalid Moving Classic Carz name.");
            var light = config.GetValueOrDefault("light", 1);
            if (light is not (0 or "0" or 1 or "1"))
                throw new InvalidDataException("Moving Classic Carz light must be 0 or 1.");
            if (config.GetValueOrDefault("mesh-table") is not Dictionary<string, object> { Count: 2 } slots)
                throw new InvalidDataException("Moving Classic Carz requires exactly two linked slots.");
            var nightSlots = slots.Where(pair => pair.Value is Dictionary<string, object> slot && slot.ContainsKey("night-mesh-base")).ToArray();
            if (nightSlots is not [var nightSlot] || nightSlot.Value is not Dictionary<string, object> { Count: 3 } night ||
                Text(night, "night-mesh-base") is not { Length: > 0 } parent || parent == nightSlot.Key ||
                slots.GetValueOrDefault(parent) is not Dictionary<string, object> { Count: 3 } day ||
                day.GetValueOrDefault("auto-create") is not (1 or "1"))
                throw new InvalidDataException("Moving Classic Carz requires one visible day slot and its authored night child.");
            var request = Kuid(day.GetValueOrDefault("mesh-asset"));
            string dayMember = RigidMember(Text(day, "mesh")), nightMember = RigidMember(Text(night, "mesh"));
            if (dayMember.Equals(nightMember, StringComparison.OrdinalIgnoreCase) ||
                Kuid(night.GetValueOrDefault("mesh-asset")) != request ||
                !Dependencies(config, "kuid-table").SequenceEqual([request.ToString()]) ||
                Dependencies(config, "optional-kuid-table").Length != 0)
                throw new InvalidDataException("Moving Classic Carz slots must use different IMs from one declared library family.");
            float offset = ConfigNumbers(config, "trackside", 1)[0];
            float[] height = ConfigNumbers(config, "height-range", 2);
            if (height[0] > height[1]) throw new InvalidDataException("Invalid Moving Classic Carz height bounds.");
            var audio = ReadSound(files, exact, RawScenerySound98.Read(name, bytes, config));
            return new(exact, label, request, new(parent, dayMember), new(nightSlot.Key, nightMember), offset, height[0], height[1],
                light is 0 or "0", audio);
        }

        internal sealed class Library
        {
            private readonly ModelLibrary98.Owner owner;
            private readonly Dictionary<string, byte[]> files;
            private readonly ClassicSourceSceneryMaterials98 materials;
            private readonly Dictionary<string, (string Sha256, Part[] Parts)> models = new(StringComparer.OrdinalIgnoreCase);
            private readonly CancellationToken cancellation;

            internal Library(Dictionary<string, byte[]> files, SurveyorNativeKuid exact, CancellationToken cancellation = default)
            {
                string name = files.ContainsKey("config.chump") ? "config.chump" : "config.txt";
                if (!files.TryGetValue(name, out var bytes)) throw new InvalidDataException("Missing original Carz model library config.");
                owner = ModelLibrary98.ReadOwner(name, bytes, exact);
                if (owner.Dependencies.Length != 0 || owner.DefaultMesh is { } member && !files.ContainsKey(member))
                    throw new InvalidDataException("Carz model library requires its complete original local geometry and textures.");
                this.files = files;
                this.cancellation = cancellation;
                materials = new(files, cancellation);
            }

            internal Binding Bind(Owner car)
            {
                var request = car.LibraryRequest;
                if (owner.Key.User != request.User || owner.Key.Content != request.Content || owner.Key.Version < request.Version)
                    throw new InvalidDataException("Carz model library does not satisfy the original mesh-asset request.");
                return new(car, owner.Key, Read(car.Day), Read(car.Night));
            }

            private Model Read(Slot slot)
            {
                cancellation.ThrowIfCancellationRequested();
                if (models.TryGetValue(slot.Member, out var existing)) return new(slot, existing.Sha256, existing.Parts);
                string member = slot.Member;
                if (!files.TryGetValue(member, out var original))
                    throw new InvalidDataException("Missing original Moving Classic Carz IM: " + member);
                var attachments = new List<ClassicStaticIm98.Attachment>();
                var geometry = ClassicStaticIm98.Read(original, member, cancellation, attachments);
                if (attachments.Count != 0 || geometry.Any(part => part.Parent is not null || part.RigidInfluence))
                    throw new InvalidDataException("Moving Classic Carz requires an attachment-free rigid IM: " + member);
                var parts = new Part[geometry.Length];
                for (int i = 0; i < parts.Length; i++)
                {
                    var (index, _) = materials.AddTrackside(geometry[i].Material.Span, member);
                    var material = materials.Rows[index];
                    parts[i] = new(geometry[i], material, materials.Textures[material.Texture["addons/".Length..]]);
                }
                string sha256 = Hash(original);
                models.Add(slot.Member, (sha256, parts));
                return new(slot, sha256, parts);
            }
        }

        // ANG1 0x50ca28 sets the selection bit independently of 0x50c888's mounted-slot transfer.
        internal static NightSelection SelectNight(double hours, bool previouslyActive, bool dayVisible)
        {
            bool active = SurveyorLighting97f11.Phase(hours) is > .25f and < .75f;
            return new(active, dayVisible && active != previouslyActive ? active : null);
        }

        // ANG1 0x50c4bc transfers from the current opacity to the target over half a second.
        internal static float NightOpacity(float from, float elapsedSeconds, bool target) =>
            from + ((target ? 1f : 0f) - from) * Math.Clamp(elapsedSeconds * 2f, 0f, 1f);

        private static Sound ReadSound(Dictionary<string, byte[]> files, SurveyorNativeKuid key,
            RawScenerySound98.Declaration? declaration)
        {
            var group = declaration is { Groups: [var authored], Attachment: null } ? authored :
                throw new InvalidDataException("Moving Classic Carz requires one original positional SoundScript group.");
            var kind = (group.Name, group.Parameters.ContainsKey("trigger"), group.Parameters["trigger"]) switch
            {
                ("daysingle", true, JsonValue trigger) when trigger.TryGetValue(out string? tag) && tag == "carz" => SoundKind.TriggeredDaySingle,
                ("dayloop", false, null) => SoundKind.DayLoop,
                ("daysingle", false, null) => SoundKind.DaySingle,
                _ => throw new InvalidDataException("Unsupported Moving Classic Carz SoundScript trigger or group."),
            };
            if (group.Samples is not [var member] || !member.EndsWith(".wav", StringComparison.Ordinal) ||
                group.Parameters.Any(pair => pair.Key is not ("trigger" or "sound" or "distance" or "repeat-delay")) ||
                group.Parameters["distance"] is not JsonArray { Count: 2 } distance ||
                group.Parameters["repeat-delay"] is not JsonArray { Count: 2 } repeat)
                throw new InvalidDataException("Moving Classic Carz requires one original WAV with authored distance and delay ranges.");
            float reference = SoundNumber(distance[0]), maximum = SoundNumber(distance[1]);
            float minimumDelay = SoundNumber(repeat[0]), maximumDelay = SoundNumber(repeat[1]);
            if (reference <= 0 || reference > maximum || minimumDelay < 0 || minimumDelay > maximumDelay)
                throw new InvalidDataException("Invalid Moving Classic Carz SoundScript distance or delay ranges.");
            if (!files.TryGetValue(member, out var original))
                throw new InvalidDataException("Missing original Moving Classic Carz recording: " + member);
            _ = ClassicVehicleAudioBanks98.ReadSourcePcm(original, member, pcm16: false);
            return new(kind, $"carz:{key}:{member}", member, Hash(original), original, reference, maximum, minimumDelay, maximumDelay);
        }

        private static float SoundNumber(JsonNode? node)
        {
            if (node is JsonValue value)
            {
                if (value.TryGetValue(out int integer)) return integer;
                if (value.TryGetValue(out float real) && float.IsFinite(real)) return real;
            }
            throw new InvalidDataException("Invalid Moving Classic Carz SoundScript number.");
        }

        private static string RigidMember(string? name) => name is { Length: > 0 } && name.EndsWith(".im", StringComparison.OrdinalIgnoreCase)
            ? SourcePath(name) : throw new InvalidDataException("Moving Classic Carz requires an authored rigid IM.");

        private static float[] ConfigNumbers(Dictionary<string, object> config, string field, int count)
        {
            float[] numbers = config.GetValueOrDefault(field) switch
            {
                int whole => [whole],
                float real => [real],
                float[] array => array,
                string list => list.Split(',').Select(word =>
                    float.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out float real) ? real : float.NaN).ToArray(),
                _ => [],
            };
            if (numbers.Length != count || numbers.Any(value => !float.IsFinite(value)))
                throw new InvalidDataException("Invalid Moving Classic Carz config number list: " + field);
            return numbers;
        }
    }
}
