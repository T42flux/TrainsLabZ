"""Supplier edits added with wq.py."""

edit('ClassicSourceSignalLabels98.cs', r'''using System.Buffers.Binary;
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
}''',
    r'''using System.Buffers.Binary;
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
}''')
add("TracksideWorldName98.cs")
add("WorldSignalNameDraw98.cs")

edit("ClassicSourceTrackside98.cs", '''        internal sealed record Owner(float Offset, float? Speed, float? BufferSpeed, bool SurveyorOnly, Signal? Signal);
''', '''        internal sealed record Owner(float Offset, float? Speed, float? BufferSpeed, bool SurveyorOnly, Signal? Signal, NameStyle? Name);
''')
edit("ClassicSourceTrackside98.cs", '''            if (isSignal) ValidateSignalLabelStyle98(config, binary);
''', '''            var label = isSignal ? ReadSignalNameStyle98(config, binary) : null;
''')
edit("ClassicSourceTrackside98.cs", '''            return new(offset, speed, bufferSpeed, surveyorOnly, isSignal ? ReadSignal(config, binary, buffer) : null);
''', '''            return new(offset, speed, bufferSpeed, surveyorOnly, isSignal ? ReadSignal(config, binary, buffer) : null, label);
''')
edit("ClassicSourceTrackside98.cs", '''            var points = new Dictionary<int, ClassicStaticIm98.Attachment>();
            foreach (var point in attachments ?? [])
            {
                RefuseActiveSignalName98(point.Name);
''', '''            var points = new Dictionary<int, ClassicStaticIm98.Attachment>();
            var names = new List<TracksideWorldName98.Anchor>();
            foreach (var point in attachments ?? [])
            {
                if (IsSignalNameAttachment98(point.Name))
                {
                    names.Add(new(point.Name, point.Position, point.Orientation));
                    continue;
                }
''')
edit("ClassicSourceTrackside98.cs", '''            result.Add("signal", new { lights, aspects = signal.Aspects, options = signal.Options });
''', '''            var portable = new Dictionary<string, object> { ["lights"] = lights, ["aspects"] = signal.Aspects, ["options"] = signal.Options };
            if (names.Count > 0) portable.Add("nameEffect", PrepareSignalName98(owner.Name, names));
            result.Add("signal", portable);
''')

edit("LocalTrackSignal98.cs", '''    internal sealed record Lamp(int Index, Vector3 Position, Vector3 Facing, string Texture);
''', '''    internal sealed record Lamp(int Index, Vector3 Position, Vector3 Facing, string Texture);
    internal TracksideWorldName98? WorldName98 { get; init; }
''')
edit("LocalTrackSignal98.cs", '''        return new(root, lamps.ToArray(), aspects, JsonSerializer.SerializeToElement(config));
''', '''        TracksideWorldName98? worldName = null;
        if (row.TryGetProperty("nameEffect", out var nameEffect))
        {
            if (buffer) throw new InvalidDataException("The local rail buffer has no authored name effect receiver.");
            worldName = TracksideWorldName98.Read(nameEffect);
        }
        return new(root, lamps.ToArray(), aspects, JsonSerializer.SerializeToElement(config)) { WorldName98 = worldName };
''')

edit("SurveyorEditorScene.cs", '''        // Session binds actual current-source terrain before initial publication21.
''', '''        if (scene.Assets.LocalAddons98.Trackside.Values.Any(entry => entry.LocalSignal98?.WorldName98 is not null))
            scene.SurveyorWorldSignalNames98 = AppendWorldSignalNames98;
        // Session binds actual current-source terrain before initial publication21.
''')
edit("SurveyorEditorScene.cs", '''            _plainPoseSlots98.Clear();
            _disposed=true;
''', '''            if (ReferenceEquals(_scene.SurveyorWorldSignalNames98?.Target, this)) _scene.SurveyorWorldSignalNames98 = null;
            _plainPoseSlots98.Clear();
            _disposed=true;
''')

edit("Renderer.cs", '''        DrawPortalLabels(scene, camera, viewProj);
''', '''#if TRAINZLAB_SURVEYOR_90S1
        if (!StructuresOnly) DrawWorldSignalNames98(scene, viewProj, frustum);
#endif
        DrawPortalLabels(scene, camera, viewProj);
''')
edit("Renderer.cs", '''    public void Dispose()
    {
        _openBaseboardEdges98?.Dispose();
''', '''    public void Dispose()
    {
#if TRAINZLAB_SURVEYOR_90S1
        ClearWorldSignalNameMeshes98();
#endif
        _openBaseboardEdges98?.Dispose();
''')
