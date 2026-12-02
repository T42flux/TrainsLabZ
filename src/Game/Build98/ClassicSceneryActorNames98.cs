using System.Globalization;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets
{
    internal static class ClassicSceneryActorNames98
    {
        internal const uint MapObject = 0x6d4f424a;
        internal sealed record Declaration(float Size, float[] Color, string[]? Attachments)
        {
            internal bool Matches(string name) => Attachments is null
                ? name.StartsWith("a.name", StringComparison.OrdinalIgnoreCase)
                : Attachments.Contains(name, StringComparer.OrdinalIgnoreCase);
        }

        private static readonly string[] EffectFields = ["kind", "att", "name", "fontsize", "fontcolor"];

        internal static Declaration? Legacy(Dictionary<string, object> config)
        {
            // ANG1 legacy conversion scans contiguous a.name frames on the asset-filename body.
            // The top-level name does not initialize the placed Actor1 string.
            if (config.ContainsKey("mesh-table") || config.GetValueOrDefault("name") is not string { Length: > 0 } ||
                !config.ContainsKey("fontsize") || !config.ContainsKey("fontcolor") || config.ContainsKey("font")) return null;
            return new(Number(config.GetValueOrDefault("fontsize")), Color(config), null);
        }

        internal static Declaration Explicit(object effects)
        {
            if (effects is not Dictionary<string, object> rows || rows.Count is < 1 or > 64)
                throw new InvalidDataException("Classic scenery needs a supported rigid actor-name effect table.");
            var attachments = new string[rows.Count];
            float size = 0;
            float[]? color = null;
            for (int index = 0; index < rows.Count; index++)
            {
                if (rows.GetValueOrDefault(index.ToString(CultureInfo.InvariantCulture)) is not Dictionary<string, object> row ||
                    row.Keys.Any(key => !EffectFields.Contains(key, StringComparer.OrdinalIgnoreCase)) ||
                    row.GetValueOrDefault("kind") is not string kind || !kind.Equals("name", StringComparison.OrdinalIgnoreCase) ||
                    row.GetValueOrDefault("name") is not string binding || !binding.Equals("name", StringComparison.OrdinalIgnoreCase) ||
                    row.GetValueOrDefault("att") is not string attachment)
                    throw new InvalidDataException("Classic scenery needs a supported rigid actor-name effect declaration.");
                float sourceSize = Number(row.GetValueOrDefault("fontsize"));
                float[] sourceColor = Color(row);
                if (!float.IsFinite(sourceSize) || sourceSize is <= 0 or > 256 ||
                    !TracksideWorldName98.ValidColor(sourceColor) ||
                    color is not null && (sourceSize != size || !sourceColor.SequenceEqual(color)))
                    throw new InvalidDataException("Classic scenery actor-name frames need the same supported authored size and RGB.");
                size = sourceSize;
                color = sourceColor;
                attachments[index] = attachment;
            }
            return new(size, color!, attachments);
        }

        internal static object Bind(Declaration declaration, List<ClassicStaticIm98.Attachment> anchors)
        {
            if (declaration.Attachments is { } named && (named.Length != anchors.Count ||
                !named.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(anchors.Select(anchor => anchor.Name))))
                throw new InvalidDataException("Classic scenery name effects require their authored rigid mesh frames.");
            var points = anchors.Select(anchor => new TracksideWorldName98.Anchor(anchor.Name, anchor.Position, anchor.Orientation)).ToList();
            var style = TracksideWorldName98.Create(declaration.Size, declaration.Color, points);
            return new { font = TracksideWorldName98.ClassicSwiss, binding = "name", size = declaration.Size,
                color = declaration.Color, anchors = style.Anchors.Select(point => new {
                    name = point.Name, position = point.Position, orientation = point.Orientation }).ToArray() };
        }

        internal static TracksideWorldName98? ReadPortable(JsonElement asset) =>
            asset.TryGetProperty("classicNameEffect", out var row) ? TracksideWorldName98.Read(row) : null;

        private static float[] Color(Dictionary<string, object> config) => config.GetValueOrDefault("fontcolor") switch
        {
            float[] native => native,
            string text => text.Split(',', StringSplitOptions.TrimEntries).Select(Number).ToArray(),
            _ => [],
        };

        private static float Number(object? value) => value switch
        {
            int integer => integer,
            float number => number,
            string text when float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) => parsed,
            _ => float.NaN,
        };
    }
}

#if TRAINZLAB_SURVEYOR_90S1
namespace TrainzLab.Engine.Surveyor.ManagedS1
{
    using System.Text;
    using TrainzLab.Engine.Surveyor.Backend25;

    public sealed partial class SurveyorS1Source
    {
        private static readonly UTF8Encoding ActorNameEncoding98 = new(false, true);

        internal string SceneryActorName98(uint id)
        {
            var row = ObsRow98(id);
            if (row.Tag != ClassicSceneryActorNames98.MapObject) return "";
            int field = SurveyorObsLayerAuthority25.Read(_bytes, row).LayerOffset + 1;
            int length = NativeBytes.Size(NativeBytes.U32(_bytes, field), 1024 * 1024);
            return ActorNameEncoding98.GetString(_bytes, field + 4, length - 1);
        }

        internal void SetSceneryActorProperties98(uint id, string name, byte layer)
        {
            Ready();
            Layer(layer);
            var actor = Actor(id);
            var row = ObsRow98(id);
            if (actor.Tag != ClassicSceneryActorNames98.MapObject || _bytes[row.PayloadOffset + 8] != 0)
                throw new NotSupportedException("The object name editor requires an ordinary unscripted MapObject record.");
            string previous = SceneryActorName98(id);
            if (name == previous && layer == actor.Layer) return;
            int field = SurveyorObsLayerAuthority25.Read(_bytes, row).LayerOffset + 1;
            var next = SurveyorNativeRecords.ReplaceActor1Name98(_bytes, row, field, ActorNameEncoding98.GetBytes(name + "\0"));
            next[field - 1] = layer;
            Apply(next, [id], "Scenery properties");
        }
    }
}

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorEditorSession
    {
        internal string SceneryActorName98(SurveyorEditorActor actor) => Source(actor.Session).SceneryActorName98(actor.Id);

        internal void SetSceneryActorProperties98(SurveyorEditorActor actor, string name, byte layer)
        {
            Ready();
            Editable(actor);
            Destination(actor.Session, layer);
            Change(actor.Session ? Domain.Session : Domain.Route, "Scenery properties",
                () => Source(actor.Session).SetSceneryActorProperties98(actor.Id, name, layer));
        }
    }

    internal sealed partial class SurveyorEditorScene
    {
        private readonly record struct SceneryNameSlot98(SurveyorEditorActor Actor, TracksideWorldName98 Style,
            SceneryBatch Batch, int Slot);
        private List<SceneryNameSlot98> _sceneryNameSlots98 = [];

        private void AppendSceneryActorNames98(List<WorldSignalNameDraw98> output)
        {
            foreach (var entry in _sceneryNameSlots98)
            {
                var (actor, style, batch, slot) = entry;
                if (batch.HiddenSlots89?[slot] == true) continue;
                var source = actor.Session ? _session : _route;
                WorldSignalNameDraw98.Append(output, source.SceneryActorName98(actor.Id), style, batch.Models[slot]);
            }
            foreach (var (actor, style, placement) in _originalLayers26.SceneryNameSlots98)
                if (_scene.LightingPlacementVisible98(placement))
                    WorldSignalNameDraw98.Append(output, _route.SceneryActorName98(actor), style,
                        _scene.LightingPlacementTransform(placement));
        }
    }
}
#endif
