using System.Globalization;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

/// <summary>
/// Claude, 2 Dec 2026 (IMPORTER-GENERAL98.md row 3): Classic scenery night meshes for every imported asset.
/// ANG1's case-sensitive nightmode reader 0x5103b4 (northbay-native-night-modes-r1.json) gives "home" mode 1 and
/// "lamp", "Home" and "HOME" mode 0; "constant" (2) and "car" (3) have no port renderer and stay refused. Night meshes
/// are the legacy <c>night</c> folder or mesh and the mesh-table slots naming a <c>night-mesh-base</c>, as the stock
/// scenery assembly marks them. Mode 255 ("none") never shows a night mesh and the day slots convert as before.
/// The Windows host applies the same rule (import_local_kuid98.scenery_night).
/// </summary>
public static partial class ClassicSourceGroundTextures98
{
    internal static class RawSceneryNight98
    {
        internal sealed record Declaration(string Mode, IReadOnlyList<string> References, string? LegacyAlias = null);

        internal static readonly Declaration None = new("none", []);

        internal static Declaration Read(Dictionary<string, object> config, bool allowUnlinkedHome = false)
        {
            string mode = Text(config, "nightmode") ?? "none";
            if (mode is not ("none" or "lamp" or "home" or "Home" or "HOME"))
                throw new InvalidDataException("Classic scenery night mode requires its own runtime support: " + mode);
            if (mode == "none") return None;
            var references = new List<string>();
            string? legacy = config.ContainsKey("night") ? Reference(config, "night") : null;
            if (config.GetValueOrDefault("mesh-table") is { } table)
            {
                if (table is not Dictionary<string, object> slots)
                    throw new InvalidDataException("Invalid Classic scenery mesh table.");
                foreach (var (slot, value) in slots)
                {
                    if (value is not Dictionary<string, object> mesh || !mesh.ContainsKey("night-mesh-base")) continue;
                    if (mesh.Keys.FirstOrDefault(key => key is not ("mesh" or "night-mesh-base")) is { } extra)
                        throw new InvalidDataException($"Classic scenery night slot {slot} field requires its own runtime owner: {extra}");
                    string? name = Text(mesh, "night-mesh-base");
                    if (slot == "default" || name is null || !slots.TryGetValue(name, out var day) ||
                        day is not Dictionary<string, object> baseSlot || baseSlot.ContainsKey("night-mesh-base") ||
                        !AutoCreated(baseSlot, name))
                        throw new InvalidDataException("Classic scenery night slot does not bind to an auto-created day slot: " + slot);
                    references.Add(Reference(mesh, "mesh"));
                }
            }
            if (references.Count == 0 && legacy is not null)
            {
                references.Add(legacy);
                legacy = null;
            }
            if (legacy is not null && references.Count != 1)
                throw new InvalidDataException("Classic scenery legacy night reference cannot identify a single linked slot.");
            // ANG1 0x8ec884 skips legacy night synthesis when a mesh-table exists.
            // The explicit slot reader marks a missing night-mesh-base as -1 at 0x17c6cc.
            if (references.Count == 0 && !config.ContainsKey("mesh-table") &&
                !(allowUnlinkedHome && (mode is "home" or "Home" or "HOME")))
                throw new InvalidDataException("Classic scenery night mode has no authored night mesh.");
            return new(mode, references, legacy);
        }

        private static string Reference(Dictionary<string, object> row, string field) =>
            Text(row, field) is { } value && !string.IsNullOrWhiteSpace(value) ? ResolveRelative(value, "") :
            throw new InvalidDataException("Classic scenery has no authored night mesh reference: " + field);

        private static bool AutoCreated(Dictionary<string, object> mesh, string slot) =>
            mesh.GetValueOrDefault("auto-create", slot == "default" ? 1 : 0) switch
            {
                int number => number != 0,
                string text when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) =>
                    number != 0,
                float number when float.IsFinite(number) => Math.Abs(number) >= 1,
                _ => throw new InvalidDataException("Invalid Classic scenery auto-create value: " + slot),
            };
    }
}

public static partial class AssetLoader
{
#if TRAINZLAB_SURVEYOR_90S1
    /// <summary>The validated night parts (indices into the package's meshes.bin) of an imported scenery row.</summary>
    private static HashSet<int>? LocalNightParts98(JsonElement row, int count)
    {
        if (!row.TryGetProperty("nightMeshes", out var night)) return null;
        string? mode = row.TryGetProperty("nightMode", out var authored) ? authored.GetString() : null;
        var parts = night.EnumerateArray().Select(part => part.GetInt32()).ToList();
        var declared = parts.ToHashSet();
        if (mode is not ("lamp" or "home" or "Home" or "HOME") || declared.Count == 0 || declared.Count != parts.Count ||
            declared.Count >= count || declared.Any(part => (uint)part >= (uint)count))
            throw new InvalidDataException("Invalid imported scenery night parts.");
        return declared;
    }

    /// <summary>
    /// Binds validated imported scenery parts to the installed Surveyor and Driver resource.
    /// </summary>
    private static void BindLocalAnimatedScenery98(HashSet<int>? night, Dictionary<int, ClassicSceneryBone98>? rigs,
        SurveyorNativeKuid key, LocalKuidAddons98 loaded, List<MeshData> meshes)
    {
        if (night is null && rigs is null) return;
        var entry = loaded.Scenery[key];
        var parts = entry.Meshes.Select(mesh => (mesh, meshes[mesh], Matrix4.Identity)).ToArray();
        var animations = entry.Meshes.Select((_, index) => new SurveyorSceneryPart97f11(night?.Contains(index) == true,
            Matrix4.Identity, null, 0, false) { Kin98 = rigs?.GetValueOrDefault(index) }).ToArray();
        var resource = SurveyorS1Resource.FromScenePrototype97(key, entry.Name, entry.YawStep, parts, animations);
        resource.BindAnimatedParts97f11(animations, previewBindPose98: rigs is not null);
        loaded.NightScenery98.Add(key, resource);
    }
#endif
}
