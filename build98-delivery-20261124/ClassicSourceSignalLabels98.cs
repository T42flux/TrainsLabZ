using System.Buffers.Binary;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    internal static partial class RawTrackside
    {
        private static bool IsSignalLabelField98(string field) => field is "fontsize" or "fontcolor" or "font";

        private static void ValidateSignalLabelStyle98(Dictionary<string, object> config, byte[]? binary)
        {
            if (config.TryGetValue("fontsize", out var scale) && Number(scale, "fontsize") < 0)
                throw new InvalidDataException("Classic signal fontsize must be nonnegative.");
            if (config.TryGetValue("font", out var font) && (font is not string name || name.Length > 96 ||
                name.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('_' or '-' or ' '))))
                throw new InvalidDataException("Classic signal font must be a bounded font family name.");
            if (config.TryGetValue("fontcolor", out var color))
            {
                if (binary is null && color is string text)
                {
                    string[] parts = text.Split(',', StringSplitOptions.TrimEntries);
                    if (parts.Length == 3 && parts.All(part => ValidChannel(Number(part, "fontcolor")))) return;
                }
                else if (binary is not null)
                {
                    var field = new SurveyorNativeConfig(binary).Fields.Single(value =>
                        value.Name.Equals("fontcolor", StringComparison.OrdinalIgnoreCase));
                    if (field.Kind is 1 or 2 && field.Value.Length == 12 && Enumerable.Range(0, 3).All(index =>
                        ValidChannel(field.Kind == 1 ? BinaryPrimitives.ReadInt32LittleEndian(field.Value.AsSpan(index * 4, 4)) :
                            BinaryPrimitives.ReadSingleLittleEndian(field.Value.AsSpan(index * 4, 4))))) return;
                }
                throw new InvalidDataException("Classic signal fontcolor must contain three finite RGB values in 0–255.");
            }

            static bool ValidChannel(float value) => value is >= 0 and <= 255;
        }

        private static void RefuseActiveSignalName98(string attachment)
        {
            const string prefix = "a.name";
            if (attachment.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && attachment.Length > prefix.Length &&
                attachment.AsSpan(prefix.Length).IndexOfAnyExceptInRange('0', '9') == -1)
                throw new InvalidDataException("Classic signal has an authored name attachment and needs its world text renderer: " + attachment);
        }
    }
}
