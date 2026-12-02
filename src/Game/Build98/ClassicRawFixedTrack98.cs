using System.Globalization;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    internal static class RawFixedTrack98
    {
        internal const string Kind = "fixedtrack";
        internal const uint ActorTag = 0x6d465854;
        internal const uint TrackFlags = 0x84;
        internal const string Schema = "trainzlab-classic-fixed-track-placement/1";
        // ANG1 0x4cca90 stores the squared default (0.1 m). 0x4c866c takes the first
        // existing actor knot inside that threshold when a fixed-track actor is added.
        internal const float WeldDistanceSquared = 0.1f * 0.1f;

        internal sealed record Track(SurveyorNativeKuid Resource, string[] Vertices);

        internal static Track[] ReadTracks(Dictionary<string, object> config)
        {
            foreach (var field in config.Keys)
                if (!Metadata.Contains(field) && field is not ("mesh-table" or "attached-track" or "light" or "rotstep") &&
                    !CheckUnrestrictedField("Classic fixed track", field, config[field]))
                    throw new InvalidDataException("Classic fixed-track field requires its own runtime support: " + field);
            if (config.TryGetValue("trainz-build", out object? declared) &&
                (!float.TryParse(System.Convert.ToString(declared, CultureInfo.InvariantCulture), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out float build) || !float.IsFinite(build) || build <= 0 || build > 3.8f))
                throw new InvalidDataException("Classic fixed-track source exceeds the supported Trainz 12 builds.");
            if (config.GetValueOrDefault("light", 1) is not (1 or "1"))
                throw new InvalidDataException("Classic fixed track needs its directional lighting mode.");
            if (config.GetValueOrDefault("mesh-table") is not Dictionary<string, object> { Count: > 0 } meshes ||
                meshes.Values.Any(value => value is not Dictionary<string, object> slot ||
                    slot.Keys.Any(key => key is not ("mesh" or "auto-create"))))
                throw new InvalidDataException("Classic fixed track needs rigid auto-created mesh slots.");
            if (config.GetValueOrDefault("attached-track") is not Dictionary<string, object> { Count: > 0 and <= 128 } declarations)
                throw new InvalidDataException("Classic fixed track needs authored attached-track slots.");

            return declarations.Values.Select(value =>
            {
                if (value is not Dictionary<string, object> track ||
                    track.Keys.Any(key => key is not ("track" or "vertices" or "useadjoiningtracktype")) ||
                    track.GetValueOrDefault("useadjoiningtracktype") is not (0 or "0") ||
                    track.GetValueOrDefault("vertices") is not Dictionary<string, object> { Count: 2 } vertices)
                    throw new InvalidDataException("Classic fixed-track slot needs two authored vertices and an explicit fixed track type.");
                string? start = Text(vertices, "0"), end = Text(vertices, "1");
                if (string.IsNullOrWhiteSpace(start) || string.IsNullOrWhiteSpace(end))
                    throw new InvalidDataException("Classic fixed track has an unnamed attachment vertex.");
                return new Track(Kuid(track.GetValueOrDefault("track")), [start, end]);
            }).ToArray();
        }

        internal static object Shape(SurveyorNativeKuid key, string name, Track[] tracks,
            IReadOnlyList<ClassicStaticIm98.Attachment> attachments, byte[] config)
        {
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
                float[] offset = frame[0].Position;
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

            var port = new int[knots.Count];
            var spans = tracks.Select((track, index) =>
            {
                int start = slots[2 * index], end = slots[2 * index + 1];
                if (start == end || port[start] >= 4 || port[end] >= 4)
                    throw new InvalidDataException("Classic fixed-track knots cannot carry the declared spans.");
                return new
                {
                    resource = new[] { track.Resource.PackedUser, track.Resource.Content }, flags = TrackFlags,
                    ports = new[] { new { slot = port[start]++, group = 0 }, new { slot = port[end]++, group = 0 } },
                    liveNodeAliases = new[] { new[] { 2 * index }, new[] { 2 * index + 1 } },
                };
            }).ToArray();
            return new
            {
                schema = Schema, configSha256 = configSha,
                shape = new
                {
                    kind = Kind, name, localSlots = slots, obs = Convert.ToHexString(Frame(key, slots, uses)),
                    orderedNodes = names.Select(node => new { name = node }), liveKnotMap = Enumerable.Range(0, knots.Count),
                    variants = new[] { new { config = new { archive = configSha }, nodes } },
                    sessionSpans = spans, placementArchive = configSha,
                },
            };
        }

        private static byte[] Frame(SurveyorNativeKuid key, int[] slots, List<uint> uses)
        {
            using var output = new MemoryStream();
            using var writer = new BinaryWriter(output);
            writer.Write(0u); // Replaced by the allocating OBS bank.
            writer.Write(ActorTag);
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
            writer.Write(0u); // MOFixedTrack wire version.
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
            uint extent = checked((uint)output.Length - 20);
            output.Position = 16;
            writer.Write(extent);
            return output.ToArray();
        }
    }
}
