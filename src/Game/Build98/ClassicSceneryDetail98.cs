using System.Globalization;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Assets;

internal sealed class ClassicSceneryDetail98
{
    // ANG1 0x50e830, live-20261005T143916.055075Z. Each preset starts at
    // level zero except preset 2, which starts at one for multi-level bodies.
    private static readonly float[][][] Thresholds =
    [
        [[], [], []],
        [[50], [50], []],
        [[50, 200], [50, 100], [50]],
        [[50, 200, 500], [50, 100, 250], [50, 200]],
        [[50, 200, 500, 1000], [50, 100, 250, 500], [50, 200, 400]],
        [[50, 200, 500, 1000, 1500], [50, 100, 250, 500, 1000], [50, 200, 400, 750]],
    ];

    internal const int MaximumLevels = 6;
    internal const int Unselected = 255;

    internal sealed record Mesh(string Reference, int Levels);
    internal sealed record Part(int Levels, bool Night, Vector3 Min, Vector3 Max, bool NameMount)
    {
        internal bool Includes(int level) => level == Unselected || (Levels & (1 << level)) != 0;
    }

    internal int Count { get; }
    // IView3D 0x66a858 subtracts one from the 0x4fe910 maximum detail index.
    internal int PreviewLevel => Math.Max(Count - 2, 0);
    internal Part[] Parts { get; }
    private readonly float[] _dayRadii, _nightRadii;

    internal ClassicSceneryDetail98(int count, Part[] parts)
    {
        Count = count;
        Parts = parts;
        _dayRadii = Enumerable.Range(0, count + 1).Select(level => Radius(level, false)).ToArray();
        _nightRadii = Enumerable.Range(0, count + 1).Select(level => Radius(level, true)).ToArray();
    }

    // The bound refresh at 0x9c6790 takes half the diagonal of the union
    // of mounted child bounds (0x9f4220). Before the first switch all
    // auto-created day slots are mounted.
    private float Radius(int level, bool night)
    {
        int mask = level == Count ? (1 << Count) - 1 : 1 << level;
        bool any = false;
        Vector3 low = default, high = default;
        foreach (var part in Parts)
        {
            if ((part.Levels & mask) == 0 || part.Night && !night || part.Min == part.Max) continue;
            if (any)
            {
                low = Vector3.ComponentMin(low, part.Min);
                high = Vector3.ComponentMax(high, part.Max);
            }
            else
            {
                low = part.Min;
                high = part.Max;
                any = true;
            }
        }
        Vector3 span = high - low;
        float squared = span.Z * span.Z + span.X * span.X + span.Y * span.Y;
        return squared == 0 ? 0 : squared * (1f / MathF.Sqrt(squared)) * .5f;
    }

    internal int Advance(int prior, int preset, Vector3 origin, Vector3 eye, float minimumDistance, bool night)
    {
        // ANG1 0x50e93c halves the vertical delta and independently looks up
        // the observer minimum. Its near branch promotes only from a coarser level.
        Vector3 offset = origin - eye;
        offset.Y *= .5f;
        float squared = offset.Z * offset.Z + offset.X * offset.X + offset.Y * offset.Y;
        float distance = squared == 0 ? 0 : squared * (1f / MathF.Sqrt(squared));
        int active = prior == Unselected ? Count : prior;
        float radius = (night ? _nightRadii : _dayRadii)[active];
        int target = Select(preset, distance - radius);
        int minimum = Select(preset, minimumDistance - radius);
        return target >= minimum ? target : Math.Min(prior, minimum);
    }

    private int Select(int preset, float distance)
    {
        int level = preset == 2 && Count > 1 ? 1 : 0;
        foreach (float threshold in Thresholds[Count - 1][preset])
        {
            if (distance < threshold) break;
            level++;
        }
        return level;
    }

    internal static ClassicSceneryDetail98 Read(JsonElement row, IReadOnlyList<MeshData> parts, IReadOnlySet<int>? night)
    {
        int count = row.GetProperty("count").GetInt32();
        int[] masks = row.GetProperty("parts").EnumerateArray().Select(value => value.GetInt32()).ToArray();
        if (count is < 2 or > MaximumLevels || masks.Length != parts.Count ||
            masks.Any(mask => mask <= 0 || mask >= 1 << count) ||
            masks.Where((_, index) => night?.Contains(index) != true).Aggregate(0, (sum, mask) => sum | mask) != (1 << count) - 1)
            throw new InvalidDataException("Invalid imported scenery mesh detail slots.");
        int? namePart = row.TryGetProperty("namePart", out var name) ? name.GetInt32() : null;
        if (namePart is int named && ((uint)named >= (uint)parts.Count || night?.Contains(named) == true))
            throw new InvalidDataException("An imported scenery name requires its own day mesh detail slot.");
        return new(count, parts.Select((part, index) => new Part(masks[index], night?.Contains(index) == true,
            part.AabbMin, part.AabbMax, index == namePart)).ToArray());
    }
}

public static partial class ClassicSourceGroundTextures98
{
    internal static class RawSceneryDetail98
    {
        internal sealed record Declaration(int Count, ClassicSceneryDetail98.Mesh[] Day,
            ClassicSceneryDetail98.Mesh[] Night, string Mode, int NameSlot,
            ClassicSceneryActorNames98.Declaration? Name);

        internal static Declaration? Read(Dictionary<string, object> config)
        {
            int count = Number(config, "mesh-detail-level-count", 1);
            if (count is 0 or 1) return null;
            if (count is < 2 or > ClassicSceneryDetail98.MaximumLevels ||
                config.GetValueOrDefault("mesh-table") is not Dictionary<string, object> { Count: > 1 and <= 64 } table ||
                config.ContainsKey("night") || config.ContainsKey("autoanimation"))
                throw new InvalidDataException("Classic scenery needs a bounded authored mesh detail table.");

            string mode = Text(config, "nightmode") ?? "none";
            if (mode is not ("lamp" or "home" or "Home" or "HOME" or "none"))
                throw new InvalidDataException("Classic scenery mesh detail night mode needs its own receiver: " + mode);

            int all = (1 << count) - 1;
            var day = new Dictionary<string, ClassicSceneryDetail98.Mesh>(StringComparer.Ordinal);
            var children = new List<(string Reference, int Levels, string Parent)>();
            int nameSlot = -1;
            ClassicSceneryActorNames98.Declaration? nameEffect = null;
            foreach (var (name, value) in table)
            {
                if (value is not Dictionary<string, object> fields ||
                    fields.Keys.Any(key => key is not ("mesh" or "lod-level" or "auto-create" or "night-mesh-base" or "effects")) ||
                    Text(fields, "mesh") is not { Length: > 0 } reference ||
                    !reference.EndsWith(".im", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Classic scenery mesh detail requires passive rigid IM slots: " + name);

                reference = ResolveRelative(reference, "");
                int level = Number(fields, "lod-level", ClassicSceneryDetail98.Unselected);
                if (level != ClassicSceneryDetail98.Unselected && (level < 0 || level >= count))
                    throw new InvalidDataException("Classic scenery mesh detail slot has an undeclared level: " + name);
                int levels = level == ClassicSceneryDetail98.Unselected ? all : 1 << level;
                if (fields.ContainsKey("night-mesh-base"))
                {
                    if (fields.ContainsKey("effects") || Text(fields, "night-mesh-base") is not { Length: > 0 } parent ||
                        Number(fields, "auto-create", 0) is not (0 or 1))
                        throw new InvalidDataException("Classic scenery mesh detail night slot has no valid day parent: " + name);
                    children.Add((reference, levels, parent));
                }
                else if (Number(fields, "auto-create", 0) == 1)
                {
                    if (fields.TryGetValue("effects", out var effects))
                    {
                        if (nameEffect is not null)
                            throw new InvalidDataException("Classic scenery names on separate detail bodies require separate effect declarations.");
                        nameEffect = ClassicSceneryActorNames98.Explicit(effects);
                        nameSlot = day.Count;
                    }
                    day.Add(name, new(reference, levels));
                }
                else
                    throw new InvalidDataException("Classic scenery mesh detail needs auto-created day slots: " + name);
            }

            if (day.Values.Aggregate(0, (sum, mesh) => sum | mesh.Levels) != all)
                throw new InvalidDataException("Classic scenery mesh detail day slots do not cover the authored level count.");
            var night = new List<ClassicSceneryDetail98.Mesh>();
            foreach (var (reference, levels, parent) in children)
            {
                if (!day.TryGetValue(parent, out var mesh) || (levels & mesh.Levels) == 0)
                    throw new InvalidDataException("Classic scenery mesh detail night slot has no active authored day parent: " + parent);
                if (mode != "none") night.Add(new(reference, levels & mesh.Levels));
            }

            return new(count, day.Values.ToArray(), night.ToArray(), mode, nameSlot, nameEffect);
        }

        private static int Number(Dictionary<string, object> row, string field, int fallback) =>
            row.GetValueOrDefault(field, fallback) switch
            {
                int value => value,
                string text when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) => value,
                _ => throw new InvalidDataException("Invalid Classic scenery mesh detail number: " + field),
            };
    }
}
