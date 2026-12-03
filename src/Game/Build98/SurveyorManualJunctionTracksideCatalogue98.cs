#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.ManagedS1
{
    public sealed partial class SurveyorS1Resource
    {
        internal static bool HasManualJunctionGeometry98(MeshData mesh, string expected)
            => GeometryHash18(mesh) == expected;
    }
    internal sealed record SurveyorManualJunctionTracksideTemplate98(
        SurveyorNativeKuid Key, string Name, float LateralOffset,
        IReadOnlyList<int> ModeMeshIds)
    {
        internal int PreviewMeshId => ModeMeshIds[0];
        internal int PassiveMeshId => ModeMeshIds[^1];
        internal int[][]? LocalModeParts98 { get; init; }
    }

    internal static class SurveyorManualJunctionTracksideCatalogue98
    {
        private static readonly ConditionalWeakTable<SceneAssets, IReadOnlyList<SurveyorManualJunctionTracksideTemplate98>>
            ModelsByAssets = new();

        internal static bool TryGet98(SceneAssets assets, SurveyorNativeKuid key,
            [NotNullWhen(true)] out SurveyorManualJunctionTracksideTemplate98? template)
        {
            var rows = ModelsByAssets.GetValue(assets, owner => Read(owner.Meshes, owner.Materials.Count));
            template = rows.FirstOrDefault(row => row.Key == key);
            if (template is null && assets.LocalAddons98.Trackside.TryGetValue(key, out var entry) &&
                entry.JunctionModeParts98 is { } modes)
                template = new(key, entry.Template.Name, entry.Template.InstalledOffset98!.Value, [modes[0][0], modes[1][0]])
                {
                    LocalModeParts98 = modes
                };
            return template is not null;
        }

        internal static bool TryGetPassiveMesh98(SceneAssets assets, SurveyorNativeKuid key, out int meshId)
        {
            meshId = TryGet98(assets, key, out var junction) ? junction.PassiveMeshId : -1;
            return meshId >= 0;
        }

        internal static void Register98(List<SurveyorS1Resource> resources, HashSet<SurveyorNativeKuid> have,
            List<SurveyorTracksideTemplate97> templates, IReadOnlyList<MeshData> meshes)
        {
            foreach (var junction in Read(meshes))
            {
                byte[] record = SurveyorManualJunctionWire98.Create(junction.Key, 0, default, 0, 0, 0, true);
                var document = SurveyorTrackside97.Wrap(record);
                var row = document.Records.Single();
                if (!SurveyorTrackside97.TryLayout(document.Encode(), row, out var layout))
                    throw new InvalidDataException("Manual junction template does not match the native trackside layout.");
                templates.Add(new(junction.Key, row.Tag, junction.Name, false, record,
                    SurveyorTrackside97.Relative(layout, row))
                {
                    InstalledOffset98 = junction.LateralOffset,
                    InstalledMeshes98 = new[] { junction.PassiveMeshId }
                });
                if (!have.Add(junction.Key)) continue;
                int passive = junction.PassiveMeshId;
                resources.Add(SurveyorS1Resource.FromScenePrototype97(junction.Key, junction.Name,
                    0x3c8efa35, new[] { (passive, meshes[passive], Matrix4.Identity) }));
            }
        }

        internal static void AppendSurveyorAttachment98(
            ClassicSourceGroundTextures98.RawTrackside.BoundJunctionAttachment attachment,
            IReadOnlyDictionary<SurveyorNativeKuid, SurveyorGlobalPalette97f10.Entry> scenery,
            IReadOnlyList<MeshData> meshes, List<(int MeshId, MeshData Mesh, Matrix4 Local)> parts)
        {
            if (!scenery.TryGetValue(attachment.Provider, out var child) || child.Meshes.Length != 1 ||
                (uint)child.Meshes[0] >= (uint)meshes.Count)
                throw new InvalidOperationException("A junction's Surveyor attachment is missing its exact rigid scenery provider: " +
                    attachment.Provider);
            int meshId = child.Meshes[0];
            parts.Add((meshId, meshes[meshId], attachment.Local));
        }

        internal static SurveyorS1Resource AuthoredPreview98(SceneAssets assets, SurveyorManualJunctionTracksideTemplate98 junction)
        {
            int initial = junction.PreviewMeshId;
            int[] parts = junction.LocalModeParts98?[0] ?? [initial];
            var pieces = parts.Select(id => (id, assets.Meshes[id], Matrix4.Identity)).ToList();
            if (assets.LocalAddons98.Trackside.GetValueOrDefault(junction.Key)?.Template.SurveyorJunctionAttachment98 is { } attachment)
                AppendSurveyorAttachment98(attachment, assets.LocalAddons98.Scenery, assets.Meshes, pieces);
            return SurveyorS1Resource.FromScenePrototype97(junction.Key, junction.Name, 0x3c8efa35, pieces);
        }

        private static IReadOnlyList<SurveyorManualJunctionTracksideTemplate98> Read(
            IReadOnlyList<MeshData> meshes, int materialCount = int.MaxValue)
        {
            var result = new List<SurveyorManualJunctionTracksideTemplate98>();

            // The original Base and mobile-1 assets share these compiled mesh slots
            // across the main and alternate catalogues. Use the loaded geometry
            // fingerprint because a route assembly lists only some of these assets.
            Add(new(100553, uint.MaxValue), "Switch Lever", 2f,
                (292, "df4075b8161f2e5d3e8403ebef6a82000386574ae946c2e6331092e49b3fdbb1"),
                (967, "cff898acbdd5bc3a089004d1a4b89b40cfeaf10cd761378dd499efe6c890e574"));
            Add(new(28155, 46415), "Tside_Point_Motor_QR", 2.1f,
                (298, "f74bd86260fa7835fe3fdc0d035cf404c88ffe13e09fdb0547914614acce21c2"));
            return result.AsReadOnly();

            void Add(SurveyorNativeKuid key, string name, float offset, params (int Mesh, string Hash)[] modes)
            {
                foreach (var (id, hash) in modes)
                {
                    if ((uint)id >= (uint)meshes.Count ||
                        (uint)meshes[id].MaterialId >= (uint)materialCount ||
                        !SurveyorS1Resource.HasManualJunctionGeometry98(meshes[id], hash))
                        return;
                }

                var modeIds = Array.AsReadOnly(modes.Select(mode => mode.Mesh).ToArray());
                result.Add(new(key, name, offset, modeIds));
            }
        }
    }
}

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    using TrainzLab.Engine.Surveyor.ManagedS1;

    public sealed partial class SurveyorEditorSession
    {
        private readonly Dictionary<SurveyorNativeKuid, SurveyorS1Resource> _manualJunctionPreviews98 = new();

        internal bool TryManualJunctionTracksideTemplate98(SurveyorNativeKuid key,
            [NotNullWhen(true)] out SurveyorManualJunctionTracksideTemplate98? template)
            => SurveyorManualJunctionTracksideCatalogue98.TryGet98(_actualScene18.Assets, key, out template);

        private SurveyorS1Resource ManualJunctionPreview98(SurveyorManualJunctionTracksideTemplate98 junction)
        {
            if (!_manualJunctionPreviews98.TryGetValue(junction.Key, out var preview))
            {
                preview = SurveyorManualJunctionTracksideCatalogue98.AuthoredPreview98(_actualScene18.Assets, junction);
                _manualJunctionPreviews98.Add(junction.Key, preview);
            }
            return preview;
        }
    }
}
#endif
