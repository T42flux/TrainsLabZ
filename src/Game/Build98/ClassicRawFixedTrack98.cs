using System.Globalization;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    internal static class RawFixedTrack98
    {
        internal const string Kind = "fixedtrack";
        internal const string Crossing = "mocrossing";
        internal const uint ActorTag = 0x6d465854;
        internal const uint CrossingTag = 0x6f624372;
        internal const uint TrackFlags = 0x84;
        internal const uint AdjoiningCrossingFlags = 0x54;
        internal const uint FixedCrossingFlags = 0x94;
        internal const string CrossingSchema = "trainzlab-classic-rigid-crossing-placement/1";

        internal static string ManifestField(string kind) => kind switch
        {
            Crossing => "crossing", RawRotaryTurntable98.Kind => "turntable", _ => "fixedTrack"
        };

        internal static string PlacementSchema(string kind) => kind switch
        {
            Crossing => CrossingSchema, RawRotaryTurntable98.Kind => RawRotaryTurntable98.Schema, _ => Schema
        };

        internal static uint PlacementTag(string kind) => kind switch
        {
            Crossing => CrossingTag, RawRotaryTurntable98.Kind => RawRotaryTurntable98.ActorTag, _ => ActorTag
        };
        internal const string Schema = "trainzlab-classic-fixed-track-placement/1";
        // ANG1 0x4cca90 stores the squared default (0.1 m). 0x4c866c takes the first
        // existing actor knot inside that threshold when a fixed-track actor is added.
        internal const float WeldDistanceSquared = 0.1f * 0.1f;

        internal sealed record Track(SurveyorNativeKuid Resource, string[] Vertices)
        {
            internal uint Flags { get; init; } = TrackFlags;
        }

        internal readonly record struct HeightLimits(float Minimum, float Maximum)
        {
            internal bool AllowsSaved(float offset) => offset == 0 ||
                float.IsFinite(offset) && offset >= Minimum && offset <= Maximum;

            // ANG1 0x4cfad4 rounds the adjustment to centimetres before applying the spec limits.
            internal float Adjust(float offset) => Math.Clamp(MathF.Floor(offset / 0.01f + 0.5f) * 0.01f, Minimum, Maximum);
        }

        internal static HeightLimits? CrossingHeightLimits(Dictionary<string, object> config)
        {
            if (!config.TryGetValue("height-range", out object? authored)) return null;
            float minimum, maximum;
            if (authored is float[] { Length: 2 } binary)
                (minimum, maximum) = (binary[0], binary[1]);
            else if (authored is string text && text.Split(',') is [string low, string high] &&
                float.TryParse(low, NumberStyles.Float, CultureInfo.InvariantCulture, out minimum) &&
                float.TryParse(high, NumberStyles.Float, CultureInfo.InvariantCulture, out maximum))
            {
                // Legacy config.txt writes a comma-separated pair.
            }
            else throw new InvalidDataException("Classic crossing height-range requires two authored metre values.");
            if (!float.IsFinite(minimum) || !float.IsFinite(maximum) || minimum > maximum)
                throw new InvalidDataException("Invalid Classic crossing height-range limits.");
            return new(minimum, maximum);
        }

        internal static Track[] ReadTracks(Dictionary<string, object> config, bool crossing = false)
        {
            string owner = crossing ? "Classic rigid crossing" : "Classic fixed track";
            var legacyTracks = crossing ? RawCrossingAnimation98.ReadLegacy(config)?.LegacyTracks : null;
            foreach (var field in config.Keys)
                if (!Metadata.Contains(field) && field is not ("mesh-table" or "attached-track" or "light" or "rotstep") &&
                    !(crossing && field is ("type" or "category-keyword" or "height-range")) &&
                    !(legacyTracks is not null && field is ("mode0" or "asset-filename" or "track" or "road" or "soundscript")) &&
                    !CheckUnrestrictedField(owner, field, config[field]))
                    throw new InvalidDataException(owner + " field requires its own runtime support: " + field);
            if (config.TryGetValue("trainz-build", out object? declared) &&
                (!float.TryParse(System.Convert.ToString(declared, CultureInfo.InvariantCulture), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out float build) || !float.IsFinite(build) || build <= 0 || build > 3.8f))
                throw new InvalidDataException("Classic fixed-track source exceeds the supported Trainz 12 builds.");
            if (config.GetValueOrDefault("light", 1) is not (1 or "1"))
                throw new InvalidDataException("Classic fixed track needs its directional lighting mode.");
            if (legacyTracks is not null) return legacyTracks;
            if (config.GetValueOrDefault("mesh-table") is not Dictionary<string, object> { Count: > 0 } meshes ||
                meshes.Values.Any(value => value is not Dictionary<string, object> slot ||
                    slot.Keys.Any(key => key is not ("mesh" or "auto-create") && !(crossing && key is ("anim" or "effects")))))
                throw new InvalidDataException("Classic fixed track needs rigid auto-created mesh slots.");
            var animation = crossing ? RawCrossingAnimation98.Read(config) : null;
            if (animation is null && meshes.Values.OfType<Dictionary<string, object>>().Any(slot => slot.ContainsKey("effects")))
                throw new InvalidDataException("Classic crossing effect needs its own authored mesh receiver.");
            var tracks = ReadTrackDeclarations(config, owner, crossing ? FixedCrossingFlags : TrackFlags,
                allowAdjoining: crossing, defaultAdjoining: crossing ? 1 : null,
                singleFixed: animation is { Attachment: null });
            if (animation?.Attachment is not null && tracks is not [{ Flags: AdjoiningCrossingFlags }])
                throw new InvalidDataException("Classic attached crossing needs one adjoining rail span.");
            return tracks;
        }

        internal static Track[] ReadTrackDeclarations(Dictionary<string, object> config, string owner, uint fixedFlags,
            bool allowAdjoining, int? defaultAdjoining, bool singleFixed = false)
        {
            if (config.GetValueOrDefault("attached-track") is not Dictionary<string, object> { Count: > 0 and <= 128 } declarations)
                throw new InvalidDataException("Classic fixed track needs authored attached-track slots.");

            if (singleFixed && declarations.Count != 1)
                throw new InvalidDataException("Classic animated crossing needs one fixed rail slot.");
            return declarations.Values.Select(value =>
            {
                if (value is not Dictionary<string, object> track ||
                    track.Keys.Any(key => key is not ("track" or "vertices" or "useadjoiningtracktype")) ||
                    track.GetValueOrDefault("vertices") is not Dictionary<string, object> { Count: 2 } vertices)
                    throw new InvalidDataException(owner + " slot needs two authored vertices.");
                // ANG1 0x4c8e80 distinguishes adjoining (default) from fixed styles on MOCompound.
                object? useAdjoining = track.GetValueOrDefault("useadjoiningtracktype", defaultAdjoining);
                uint flags = useAdjoining switch
                {
                    0 or "0" => fixedFlags,
                    1 or "1" when allowAdjoining => AdjoiningCrossingFlags,
                    _ => throw new InvalidDataException(owner + " slot has an unsupported attached track type."),
                };
                if (singleFixed && flags != fixedFlags)
                    throw new InvalidDataException("Classic animated crossing needs its authored fixed rail provider.");
                string? start = Text(vertices, "0"), end = Text(vertices, "1");
                if (string.IsNullOrWhiteSpace(start) || string.IsNullOrWhiteSpace(end))
                    throw new InvalidDataException("Classic fixed track has an unnamed attachment vertex.");
                return new Track(Kuid(track.GetValueOrDefault("track")), [start, end]) { Flags = flags };
            }).ToArray();
        }

        internal static object Shape(SurveyorNativeKuid key, string name, Track[] tracks,
            IReadOnlyList<ClassicStaticIm98.Attachment> attachments, byte[] config, string kind = Kind)
        {
            bool crossing = kind == Crossing;
            string configSha = Hash(config);
            var names = tracks.SelectMany(track => track.Vertices).ToArray();
            var anchors = attachments.ToLookup(attachment => attachment.Name, StringComparer.OrdinalIgnoreCase);
            var nodes = new Dictionary<string, object[]>(StringComparer.Ordinal);
            var knots = new List<System.Numerics.Vector3>();
            var uses = new List<uint>();
            var slots = new int[names.Length];
            for (int index = 0; index < names.Length; index++)
            {
                var frame = anchors[names[index]].ToArray();
                if (frame.Length != 1)
                    throw new InvalidDataException("Missing or ambiguous Classic fixed-track attachment: " + names[index]);
                // The IM reader supplies renderer X/up/-north. Native graph offsets are east/north/up.
                float[] render = frame[0].Position;
                float[] offset = [render[0], -render[2], render[1]];
                var point = new System.Numerics.Vector3(offset[0], offset[1], offset[2]);
                nodes.TryAdd(names[index], [new { localPosition = offset }]);
                int slot = knots.FindIndex(existing => System.Numerics.Vector3.DistanceSquared(existing, point) < WeldDistanceSquared);
                if (slot < 0)
                {
                    slot = knots.Count;
                    knots.Add(point);
                    uses.Add(0);
                }
                slots[index] = slot;
                uses[slot]++;
            }

            if (crossing && uses.Any(count => count != 1))
                throw new InvalidDataException("Classic rigid crossing needs independent attachment endpoints.");

            var port = new int[knots.Count];
            var spans = tracks.Select((track, index) =>
            {
                int start = slots[2 * index], end = slots[2 * index + 1];
                if (start == end || port[start] >= 4 || port[end] >= 4)
                    throw new InvalidDataException("Classic fixed-track knots cannot carry the declared spans.");
                return new
                {
                    resource = new[] { track.Resource.PackedUser, track.Resource.Content }, flags = track.Flags,
                    ports = new[] { new { slot = port[start]++, group = 0 }, new { slot = port[end]++, group = 0 } },
                    liveNodeAliases = new[] { new[] { 2 * index }, new[] { 2 * index + 1 } },
                };
            }).ToArray();
            return new
            {
                schema = PlacementSchema(kind), configSha256 = configSha,
                shape = new
                {
                    kind, name, localSlots = slots, obs = Convert.ToHexString(Frame(key, slots, uses, kind)),
                    orderedNodes = names.Select(node => new { name = node }), liveKnotMap = Enumerable.Range(0, knots.Count),
                    variants = new[] { new { config = new { archive = configSha }, nodes } },
                    sessionSpans = spans, placementArchive = configSha,
                },
            };
        }

        private static byte[] Frame(SurveyorNativeKuid key, int[] slots, List<uint> uses, string kind)
        {
            using var output = new MemoryStream();
            using var writer = new BinaryWriter(output);
            writer.Write(0u); // Replaced by the allocating OBS bank.
            writer.Write(PlacementTag(kind));
            writer.Write(key.Content);
            writer.Write(key.PackedUser);
            writer.Write(0u); // Patched once the frame extent is known.
            writer.Write(4u); // MapObject4.
            writer.Write(0xff000000u);
            writer.Write((byte)0);
            writer.Write((byte)1);
            writer.Write(new byte[28]); // Native position and Euler words, stamped by Add.
            writer.Write((byte)128);
            writer.Write(1u); // The original empty NUL-terminated object label.
            writer.Write((byte)0);
            writer.Write(0u); // Native compound subclass wire version.
            writer.Write(slots.Length);
            foreach (int slot in slots) writer.Write(slot);
            writer.Write(slots.Length / 2);
            for (int index = 0; index < slots.Length / 2; index++) writer.Write(index);
            writer.Write(uses.Count);
            for (int index = 0; index < uses.Count; index++)
            {
                writer.Write(index);
                writer.Write(uses[index]);
            }
            if (kind == Crossing) writer.Write(uint.MaxValue); // Unassigned MOCrossing state object.
            uint extent = checked((uint)output.Length - 20);
            output.Position = 16;
            writer.Write(extent);
            return output.ToArray();
        }
    }
}
