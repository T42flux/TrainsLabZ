using System.Buffers.Binary;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    internal static partial class RawTrackside
    {
        internal sealed record NameStyle(string? Font, float? Size, float[]? Color);
        private static bool IsSignalLabelField98(string field) => field is "fontsize" or "fontcolor" or "font";

        private static NameStyle ReadSignalNameStyle98(Dictionary<string, object> config, byte[]? binary)
        {
            float? size = config.TryGetValue("fontsize", out var scale) ? Number(scale, "fontsize") : null;
            if (size < 0) throw new InvalidDataException("Classic signal fontsize must be nonnegative.");
            string? font = null;
            if (config.TryGetValue("font", out var family))
            {
                if (family is not string name || name.Length > 96 || name.Any(character =>
                    !char.IsAsciiLetterOrDigit(character) && character is not ('_' or '-' or ' ')))
                    throw new InvalidDataException("Classic signal font must be a bounded font family name.");
                font = name;
            }
            if (!config.TryGetValue("fontcolor", out var value)) return new(font, size, null);

            float[]? color = null;
            if (binary is null && value is string text)
                color = text.Split(',', StringSplitOptions.TrimEntries).Select(part => Number(part, "fontcolor")).ToArray();
            else if (binary is not null)
            {
                var field = new SurveyorNativeConfig(binary).Fields.Single(entry =>
                    entry.Name.Equals("fontcolor", StringComparison.OrdinalIgnoreCase));
                if (field.Kind is 1 or 2 && field.Value.Length == 12)
                    color = Enumerable.Range(0, 3).Select(index => field.Kind == 1
                        ? BinaryPrimitives.ReadInt32LittleEndian(field.Value.AsSpan(index * 4, 4))
                        : BinaryPrimitives.ReadSingleLittleEndian(field.Value.AsSpan(index * 4, 4))).ToArray();
            }
            if (!TracksideWorldName98.ValidColor(color))
                throw new InvalidDataException("Classic signal fontcolor must contain three finite RGB values in 0–255.");
            return new(font, size, color);
        }

        private static bool IsSignalNameAttachment98(string attachment)
        {
            const string prefix = "a.name";
            return attachment.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && attachment.Length > prefix.Length &&
                attachment.AsSpan(prefix.Length).IndexOfAnyExceptInRange('0', '9') == -1;
        }

        private static object PrepareSignalName98(NameStyle? style, List<TracksideWorldName98.Anchor> anchors)
        {
            if (style?.Font is not { } font || !font.Equals(TracksideWorldName98.Face, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Classic signal name attachment {anchors[0].Name} needs an available authored world font alias (received {style?.Font ?? "no alias"}).");
            if (style.Size is not { } size || style.Color is not { } color)
                throw new InvalidDataException("The authored world font needs explicit fontsize and fontcolor.");
            var effect = TracksideWorldName98.Create(size, color, anchors);
            return new { font, binding = "name", size, color,
                anchors = effect.Anchors.Select(anchor => new { name = anchor.Name, position = anchor.Position, orientation = anchor.Orientation }) };
        }
    }
}
