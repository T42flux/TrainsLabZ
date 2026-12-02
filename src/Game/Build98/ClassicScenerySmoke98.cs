using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine;
#endif

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    internal static class RawScenerySmoke98
    {
        internal static readonly Regex Field = new(@"^smoke[0-9]+$", RegexOptions.CultureInvariant);
        private static readonly Regex UnusedSmokeAnchor = new(@"^a\.smoke[0-9]+$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly HashSet<string> Supported = new(StringComparer.Ordinal)
        {
            "attachment", "mode", "color", "accel", "start", "period", "rate", "velocity",
            "lifetime", "minsize", "maxsize", "enabled",
        };

        internal sealed record Definition(int Index, string Attachment, string Mode, float[] Color, float[] Accel,
            float Start, float Period, float Rate, float Velocity, float Lifetime, float Minimum, float Maximum, bool Enabled);

        internal static Definition[] Read(string configName, byte[] bytes, Dictionary<string, object> config)
        {
            if (!config.Keys.Any(Field.IsMatch)) return [];
            var binary = configName.Equals("config.chump", StringComparison.OrdinalIgnoreCase)
                ? new SurveyorNativeConfig(bytes) : null;
            var definitions = new List<Definition>();
            foreach (var (name, source) in config)
            {
                if (!Field.IsMatch(name)) continue;
                if (!int.TryParse(name.AsSpan(5), NumberStyles.None, CultureInfo.InvariantCulture, out int index) ||
                    index >= 64 || name != "smoke" + index.ToString(CultureInfo.InvariantCulture))
                    throw Invalid(name, "invalid numbered identity");
                JsonObject parameters;
                if (binary is null) parameters = RawScenerySound98.TextObject(source, 1);
                else
                {
                    var field = binary.Fields.Single(entry => entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                    if (field.Kind != 0) throw Invalid(name, "requires an original configuration container");
                    parameters = RawScenerySound98.BinaryObject(Envelope(field.Value), 1);
                }
                if (parameters.Select(pair => pair.Key).FirstOrDefault(key => !Supported.Contains(key)) is { } unsupported)
                    throw Invalid(name, "unsupported parameter " + unsupported);
                string TextField(string tag) => parameters[tag] is JsonValue value && value.TryGetValue(out string? text) &&
                    !string.IsNullOrEmpty(text) ? text : throw Invalid(name, "missing text " + tag);
                float[] Values(string tag, int count, float[]? fallback = null)
                {
                    if (parameters[tag] is null && fallback is not null) return fallback;
                    if (parameters[tag] is not JsonArray values || values.Count != count)
                        throw Invalid(name, "requires " + count.ToString(CultureInfo.InvariantCulture) + " value(s) in " + tag);
                    return values.Select(value => value is JsonValue scalar &&
                        float.TryParse(scalar.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out float number) &&
                        float.IsFinite(number) ? number : throw Invalid(name, "invalid numeric value in " + tag)).ToArray();
                }
                string attachment = TextField("attachment"), mode = TextField("mode");
                bool timed = mode == "time";
                var color = Values("color", 4);
                var accel = Values("accel", 3, [0, 0, 0]);
                float start = Values("start", 1, timed ? [0] : null)[0];
                float period = Values("period", 1, timed ? [-1] : null)[0];
                float enabled = Values("enabled", 1, [1])[0];
                definitions.Add(Check(new(index, attachment, mode, color, accel, start, period,
                    Values("rate", 1)[0], Values("velocity", 1)[0], Values("lifetime", 1)[0],
                    Values("minsize", 1)[0], Values("maxsize", 1)[0], enabled != 0), enabled is 0 or 1));
            }
            return Numbered(definitions);
        }

        private static Definition[] Numbered(List<Definition> definitions)
        {
            Definition[] result = definitions.OrderBy(row => row.Index).ToArray();
            for (int i = 0; i < result.Length; i++)
                if (result[i].Index != i || i >= 64) throw Invalid("smoke", "noncontiguous numbered emitters");
            return result;
        }

        private static Definition Check(Definition row, bool enabledValid = true)
        {
            if (row.Mode is not ("time" or "timeofday") || !enabledValid || row.Attachment.Length is <= 2 or > 63 ||
                !row.Attachment.StartsWith("a.", StringComparison.OrdinalIgnoreCase) || row.Color.Length != 4 ||
                row.Accel.Length != 3 || row.Color.Any(channel => !float.IsFinite(channel) || channel is < 0 or > 255) ||
                row.Accel.Any(value => !float.IsFinite(value)) ||
                !float.IsFinite(row.Accel[0] * row.Accel[0] + row.Accel[1] * row.Accel[1]) ||
                !float.IsFinite(row.Start) || row.Start < 0 ||
                !float.IsFinite(row.Period) || (row.Mode == "timeofday" ? row.Start >= 1 || row.Period is <= 0 or > 1 :
                    row.Period <= 0 && row.Period != -1) || !float.IsFinite(row.Rate) || row.Rate < 0 ||
                !float.IsFinite(row.Velocity) || row.Velocity < 0 || !float.IsFinite(row.Lifetime) ||
                row.Lifetime <= 0 || !float.IsFinite(row.Minimum) || row.Minimum <= 0 || !float.IsFinite(row.Maximum) ||
                row.Maximum <= 0)
                throw Invalid("smoke" + row.Index, "unsupported ordinary timed emitter data");
            return row;
        }

        internal static object Bind(Definition[] definitions, List<ClassicStaticIm98.Attachment> anchors)
        {
            var requested = definitions.Select(row => row.Attachment).ToHashSet(StringComparer.OrdinalIgnoreCase);
            // Classic meshes can retain additional numbered smoke points with no
            // smoke container bound to them. Only config attachment names emit.
            if (anchors.Any(anchor => !requested.Contains(anchor.Name) && !UnusedSmokeAnchor.IsMatch(anchor.Name)))
                throw Invalid("smoke", "the source mesh declares an attachment with another runtime owner");
            return definitions.Select(row =>
            {
                var matches = anchors.Where(anchor => anchor.Name.Equals(row.Attachment, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (matches.Length != 1) throw Invalid("smoke" + row.Index, "requires one exact rigid attachment frame");
                var anchor = matches[0];
                _ = LocalFrame(anchor.Orientation, anchor.Position, row.Attachment);
                return new { index = row.Index, attachment = row.Attachment, mode = row.Mode,
                    color = row.Color, accel = row.Accel, start = row.Start, period = row.Period, rate = row.Rate,
                    velocity = row.Velocity, lifetime = row.Lifetime, minimum = row.Minimum, maximum = row.Maximum,
                    enabled = row.Enabled, orientation = anchor.Orientation, renderOffset = anchor.Position };
            }).ToArray();
        }

        private static Matrix4 LocalFrame(float[] orient, float[] offset, string attachment)
        {
            if (orient.Length != 9 || offset.Length != 3 || orient.Concat(offset).Any(value => !float.IsFinite(value)))
                throw Invalid(attachment, "invalid rigid attachment frame");
            Vector3 Render(int i) => new(orient[i], orient[i + 2], -orient[i + 1]);
            Vector3 right = Render(0), up = Render(6), back = -Render(3);
            float volume = Vector3.Dot(Vector3.Cross(right, up), back);
            if (!float.IsFinite(volume) || MathF.Abs(volume) < 1e-6f)
                throw Invalid(attachment, "degenerate rigid attachment frame");
            return new(new Vector4(right, 0), new Vector4(up, 0), new Vector4(back, 0), new Vector4(new(offset[0], offset[1], offset[2]), 1));
        }

#if TRAINZLAB_SURVEYOR_90S1
        internal static PlacedSceneryPfxCatalog27.Resource? ReadInstalled(JsonElement asset, SurveyorNativeKuid key)
        {
            if (!asset.TryGetProperty("smoke", out var rows)) return null;
            if (rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() is 0 or > 64)
                throw Invalid("smoke", "invalid installed emitter count");
            try { return ReadInstalledRows(rows, key); }
            catch (Exception error) when (error is KeyNotFoundException or InvalidOperationException or FormatException)
            {
                throw new InvalidDataException("Invalid installed Classic scenery smoke descriptor.", error);
            }
        }

        private static PlacedSceneryPfxCatalog27.Resource ReadInstalledRows(JsonElement rows, SurveyorNativeKuid key)
        {
            var definitions = new List<Definition>();
            var emitters = new List<PlacedSceneryPfxCatalog27.Emitter>();
            foreach (var row in rows.EnumerateArray())
            {
                float Number(string name) => row.GetProperty(name).GetSingle();
                float[] Values(string name, int count)
                {
                    var values = row.GetProperty(name);
                    if (values.GetArrayLength() != count) throw Invalid("smoke", "invalid installed " + name);
                    return values.EnumerateArray().Select(value => value.GetSingle()).ToArray();
                }
                var definition = Check(new(row.GetProperty("index").GetInt32(), row.GetProperty("attachment").GetString() ?? "",
                    row.GetProperty("mode").GetString() ?? "", Values("color", 4), Values("accel", 3), Number("start"),
                    Number("period"), Number("rate"), Number("velocity"), Number("lifetime"), Number("minimum"),
                    Number("maximum"), row.GetProperty("enabled").GetBoolean()));
                definitions.Add(definition);
                var frame = LocalFrame(Values("orientation", 9), Values("renderOffset", 3), definition.Attachment);
                var color = definition.Color;
                var accel = definition.Accel;
                // ANG1 0x27389c uses conesize (.2,.2,1), minrate 0, maxrate 20 and the default -1:6329 sprite.
                emitters.Add(new(definition.Index, definition.Attachment, definition.Mode, frame.Row3.Xyz,
                    Vector3.Normalize(-frame.Row2.Xyz), frame, new(color[0]/255, color[1]/255, color[2]/255, color[3]/255),
                    new(accel[0], accel[1], accel[2]), new(.2f, .2f, 1), 0, 20, [definition.Start], [definition.Period],
                    [definition.Rate], [definition.Velocity], [definition.Lifetime], [definition.Minimum], [definition.Maximum],
                    definition.Enabled));
            }
            _ = Numbered(definitions);
            return new(key, Hash(System.Text.Encoding.UTF8.GetBytes(rows.GetRawText())),
                emitters.OrderBy(emitter => emitter.ScriptIndex).ToArray());
        }
#endif

        private static InvalidDataException Invalid(string name, string reason) =>
            new($"Classic scenery {name}: {reason}.");
    }
}
