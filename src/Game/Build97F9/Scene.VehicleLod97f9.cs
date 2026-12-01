using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    private const float LodOffset = 0.01f;
    private const float LodRadiusMargin = 5f;
    private static readonly Regex LodAssetId = new(@"-?\d+:-?\d+", RegexOptions.CultureInvariant);
    private readonly ConditionalWeakTable<ConsistInstance, LodSlot[]> _lodSlots = new();
    private Dictionary<string, LodDefinition[][]>? _lodDefinitions;

    private sealed record LodDefinition(float Threshold, int[] Meshes, int[] AvailableAlternates)
    {
        internal PreparedAttachmentLod98? AttachmentLod98 { get; init; }
    }
    private sealed record LodAttachment(ConsistDraw[] Parts, float Cutoff);
    private sealed record LodLevel(float Threshold, ConsistDraw[] Parts, int[] AlternateMeshes)
    {
        public ConsistDraw[]? AlternateDraws;
    }

    private sealed record LodSlot(LodLevel[] Levels, ConsistDraw Anchor, Vector3 Center, float Radius)
    {
        internal LodAttachment? AttachmentLod98 { get; init; }
        internal ConsistDraw? RigidAnchor98 { get; init; }
        public float[] Thresholds { get; } = Levels.Select(level => level.Threshold).ToArray();
        public int Selected = -1;
    }

    public int LodVehicles97f9 { get; private set; }
    public int LodLowered97f9 { get; private set; }

    private Dictionary<string, LodDefinition[][]> LoadLodDefinitions()
    {
        var definitions = new Dictionary<string, LodDefinition[][]>(StringComparer.Ordinal);
        string catalog = Path.Combine(Assets.AssetsDir, "catalog");
        if (!File.Exists(Path.Combine(catalog, "vehicle_visibility.json")))
            catalog = Path.Combine(Assets.AssetsDir, "local", "catalog");

        try
        {
            using var visibility = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(catalog, "vehicle_visibility.json")));
            var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var source in visibility.RootElement.GetProperty("sources").EnumerateArray())
                hashes[source.GetProperty("archive").GetString() + "|" + source.GetProperty("entry").GetString()] =
                    source.GetProperty("sha256").GetString()!;

            // The port already contains these meshes. Its fixed-detail exporter recorded the omitted parts.
            var alternates = new Dictionary<(string, string), int[]>();
            string inventoryPath = Path.Combine(catalog, "vehicle_lod_selection.json");
            if (File.Exists(inventoryPath))
            {
                using var inventory = JsonDocument.Parse(File.ReadAllBytes(inventoryPath));
                foreach (var vehicle in inventory.RootElement.GetProperty("vehicles").EnumerateArray())
                {
                    string id = vehicle.GetProperty("kuid").GetString()!;
                    foreach (var group in vehicle.GetProperty("omitted").EnumerateArray()
                        .Where(p => !p.GetProperty("bogey").GetBoolean() && p.TryGetProperty("sourceMeshSha256", out _)
                                    && p.GetProperty("yaw").GetSingle() == 0f
                                    && p.GetProperty("offset").EnumerateArray().All(x => x.GetSingle() == 0f))
                        .GroupBy(p => p.GetProperty("sourceMeshSha256").GetString()!))
                    {
                        int[] meshes = group.Select(p => p.GetProperty("meshId").GetInt32()).ToArray();
                        if (meshes.All(i => (uint)i < (uint)Assets.Meshes.Count)) alternates[(id, group.Key)] = meshes;
                    }
                }
            }

            foreach (var vehicle in visibility.RootElement.GetProperty("vehicles").EnumerateArray())
            {
                string id = vehicle.GetProperty("kuid").GetString()!;
                var geometry = vehicle.GetProperty("geometryParts").EnumerateArray()
                    .ToDictionary(p => p.GetProperty("ordinal").GetInt32(), p => p.GetProperty("meshId").GetInt32());
                var slots = new List<LodDefinition[]>();
                foreach (var slot in vehicle.GetProperty("slots").EnumerateArray())
                {
                    if (!slot.TryGetProperty("lodReferences", out var refs) || refs.GetArrayLength() < 2) continue;
                    var levels = new List<LodDefinition>();
                    foreach (var level in refs.EnumerateArray())
                    {
                        int[] meshes = level.GetProperty("currentParts").EnumerateArray().Select(p => geometry[p.GetInt32()]).ToArray();
                        int[] extras = hashes.TryGetValue(level.GetProperty("source").GetString()!, out string? hash)
                            && alternates.TryGetValue((id, hash), out int[]? found) ? found : [];
                        levels.Add(new(level.GetProperty("threshold").GetSingle(), meshes, extras));
                    }
                    slots.Add(levels.OrderBy(l => l.Threshold).ToArray());
                }
                if (slots.Count > 0) definitions.Add(id, slots.ToArray());
            }
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            DebugLog.Add(DebugSeverity.Warning, "vehicle-lod", "Could not load mesh detail catalogue: " + e.Message);
        }
        foreach (var vehicle in Assets.PreparedVehicles98)
        {
            if (vehicle.Lod.Length < 2) continue;
            var slot = vehicle.Lod.Select((level, index) => index == vehicle.Lod.Length - 1
                ? new LodDefinition(level.Threshold, level.Meshes, Array.Empty<int>()) { AttachmentLod98 = vehicle.AttachmentLod98 }
                : new LodDefinition(level.Threshold, Array.Empty<int>(), level.Meshes)).ToArray();
            definitions.Add(vehicle.Template.Kuid, new[] { slot });
        }
        return definitions;
    }

    private LodSlot[] BindLodSlots(ConsistInstance consist, ConsistInfo source, Dictionary<string, LodDefinition[][]> definitions)
    {
        var result = new List<LodSlot>();
        for (int vi = 0; vi < consist.VehicleCount && vi < source.Vehicles.Count; vi++)
        {
            var car = source.Vehicles[vi];
            string id = LodAssetId.Match(car.TraincarKuid ?? LodKuidByMesh97f10(car) ?? TrainPhysicsCatalog.Resolve(car.Name).Traincar).Value;
            if (!definitions.TryGetValue(id, out var slots)) continue;
            int start = consist.VehiclePartStarts[vi], count = consist.VehiclePartCounts[vi];
            if (car.Parts.Count != count) continue;
            if (id == "58422:100083")
            {
                var baggage = Assets.PreparedVehicles98.SingleOrDefault(vehicle => vehicle.Template.Kuid == id);
                foreach (var slot in baggage?.BogieLod98 ?? [])
                {
                    var high = slot.HighParts.Select(part => consist.Parts[start + part]).ToArray();
                    if (!car.Parts[slot.Anchor].IsBogey || car.Parts[slot.Anchor].BoneBinding is not null ||
                        !slot.HighParts.Select(part => car.Parts[part].MeshId).SequenceEqual(slot.Levels[^1].Meshes))
                        throw new InvalidDataException("A prepared baggage car lost a physical bogie LOD occurrence.");
                    var bogieLevels = slot.Levels.Select((level, index) => index == slot.Levels.Length - 1
                        ? new LodLevel(level.Threshold, high, [])
                        : new LodLevel(level.Threshold, [], level.Meshes)).ToArray();
                    result.Add(new(bogieLevels, high[0], (slot.Min + slot.Max) * .5f,
                        (slot.Max - slot.Min).Length * .5f + LodRadiusMargin)
                        { RigidAnchor98 = consist.Parts[start + slot.Anchor] });
                }
            }
            foreach (var slot in slots)
            {
                var levels = new List<LodLevel>();
                foreach (var definition in slot)
                {
                    var parts = new List<ConsistDraw>();
                    foreach (int mesh in definition.Meshes)
                    {
                        int hit = -1;
                        for (int p = 0; p < count; p++)
                        {
                            if (car.Parts[p].IsBogey || car.Parts[p].MeshId != mesh) continue;
                            if (hit >= 0) { hit = -1; break; }
                            hit = p;
                        }
                        if (hit < 0) break;
                        parts.Add(consist.Parts[start + hit]);
                    }
                    if (parts.Count != definition.Meshes.Length) continue;
                    if (parts.Count > 0 || definition.AvailableAlternates.Length > 0)
                        levels.Add(new(definition.Threshold, parts.ToArray(), definition.AvailableAlternates));
                }
                if (levels.Count < 2 || levels[^1].Threshold != slot[^1].Threshold || levels[^1].Parts.Length == 0) continue;
                var high = levels[^1].Parts;
                var anchor = high[0];
                if (levels.Any(l => l.Parts.Length == 0) && (anchor.LocalModel != Matrix4.Identity || high.Any(p => p.LocalModel != anchor.LocalModel))) continue;
                Vector3 min = anchor.LocalMin, max = anchor.LocalMax;
                foreach (var part in high)
                {
                    if (part.LocalModel != anchor.LocalModel) continue;
                    min = Vector3.ComponentMin(min, part.LocalMin);
                    max = Vector3.ComponentMax(max, part.LocalMax);
                }
                var binding = new LodSlot(levels.ToArray(), anchor, (min + max) * .5f, (max - min).Length * .5f + LodRadiusMargin);
                if (slot[^1].AttachmentLod98 is { } attachment)
                {
                    var children = Enumerable.Range(0, count)
                        .Where(p => car.Parts[p].IsBogey && attachment.Meshes.Contains(car.Parts[p].MeshId))
                        .Select(p => consist.Parts[start + p]).ToArray();
                    if (children.Length != attachment.Meshes.Length)
                        throw new InvalidDataException("A prepared vehicle lost an authored Cull attachment.");
                    binding = binding with { AttachmentLod98 = new(children, attachment.Cutoff) };
                }
                result.Add(binding);
            }
        }
        return result.ToArray();
    }

    internal static int SelectDetailLevel(float value, float[] thresholds, int current)
    {
        if (value - LodOffset <= thresholds[current])
        {
            while (current > 0 && value + LodOffset <= thresholds[current - 1]) current--;
        }
        else
        {
            while (++current < thresholds.Length - 1 && thresholds[current] <= value - LodOffset) { }
            current = Math.Min(current, thresholds.Length - 1);
        }
        return current;
    }

    // Keep the viewport division and depth multiplication in this order to preserve float rounding.
    internal static float ProjectDetailSize(float radius, float depth, float unitsPerDepth)
        => depth <= 0f ? 1f : MathF.Min(1f, radius / (unitsPerDepth * depth));

    internal void ApplyVehicleLod97f9(Vector3 eye, Vector3 forward, float focalPixels, float maxDimension)
    {
        LodVehicles97f9 = LodLowered97f9 = 0;
        LodDebugValue97f10 = 0;
        if (!(focalPixels > 0f) || !(maxDimension > 0f)) return;
        var definitions = _lodDefinitions ??= LoadLodDefinitions();
        if (definitions.Count == 0) return;
        float unitsPerDepth = (maxDimension * .5f) / focalPixels;

        for (int i = 0; i < Consists.Count; i++)
        {
            var consist = Consists[i];
            if (consist.Hidden) continue;
            if (!_lodSlots.TryGetValue(consist, out var slots))
            {
                ConsistInfo source;
                try { source = ConsistSource(i); }
                catch (InvalidDataException) { continue; }
                slots = BindLodSlots(consist, source, definitions);
                _lodSlots.Add(consist, slots);
            }
            foreach (var slot in slots)
            {
                LodVehicles97f9++;
                var transform = slot.RigidAnchor98 ?? slot.Anchor;
                float depth = Vector3.Dot(Vector3.TransformPosition(slot.Center, transform.Model) - eye, forward);
                float size = ProjectDetailSize(slot.Radius, depth, unitsPerDepth);
                if (size > LodDebugValue97f10)
                {
                    LodDebugValue97f10 = size;
                    LodDebugDepth97f10 = depth;
                    LodDebugRadius97f10 = slot.Radius;
                    LodDebugScale97f10 = 1f / unitsPerDepth;
                }
                int level = !LowEnd97f10.Enabled ? slot.Levels.Length - 1 : SelectDetailLevel(size, slot.Thresholds, slot.Selected < 0 ? slot.Levels.Length - 1 : slot.Selected);
                if (level < slot.Levels.Length - 1) LodLowered97f9++;
                if (level != slot.Selected)
                {
                    foreach (var candidate in slot.Levels)
                        foreach (var part in candidate.Parts) part.LodHidden = true;
                    foreach (var part in slot.Levels[level].Parts) part.LodHidden = false;
                    slot.Selected = level;
                }
                if (slot.AttachmentLod98 is { } attachment)
                {
                    bool hidden = LowEnd97f10.Enabled && size < attachment.Cutoff;
                    foreach (var part in attachment.Parts) part.LodHidden = hidden;
                }
                var selected = slot.Levels[level];
                if (selected.Parts.Length == 0 && !slot.Anchor.Hidden)
                {
                    slot.Anchor.LodAlternates = selected.AlternateDraws ??= selected.AlternateMeshes.Select(CreateAlternate).ToArray();
                    foreach (var draw in slot.Anchor.LodAlternates)
                    {
                        draw.Model = transform.Model;
                        draw.SourceInstanceModels = transform.SourceInstanceModels;
                        (draw.WorldMin, draw.WorldMax) = TransformAabb(draw.LocalMin, draw.LocalMax, draw.Model);
                    }
                }
                else slot.Anchor.LodAlternates = null;
            }
        }
    }

    private ConsistDraw CreateAlternate(int meshId)
    {
        var data = Assets.Meshes[meshId];
        return new()
        {
            Mesh = GetConsistMesh(meshId), Material = Materials[data.MaterialId], Name = "detail mesh", IsBogey = false,
            Model = Matrix4.Identity, LocalModel = Matrix4.Identity, LocalMin = data.AabbMin, LocalMax = data.AabbMax,
            WorldMin = data.AabbMin, WorldMax = data.AabbMax,
        };
    }
}
