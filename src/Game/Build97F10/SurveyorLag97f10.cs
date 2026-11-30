#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.Linq;
using OpenTK.Mathematics;

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    /// <summary>build97-fix10 "Surveyor very laggy on mobile" (SvLag97f10, British route editor, phone display policy, r97f10-17:
    /// Objects panel open 8.9 ms CPU + 8.1 MB garbage per frame on the desktop, ~8,100 draw calls). Main-thread profile:
    /// - the asset list read Palette every frame; Palette ran the full consistency guard Ready() -> Capture() (re-encodes and
    ///   SHA-256-hashes the whole native bundle: 19% of the frame, ~6 MB/frame) - now the full guard runs when the editor
    ///   revision changed or at most every 2 s (external-change detection kept), otherwise only the thread/fault checks;
    /// - the list re-built, re-named and re-sorted all 415 entries every frame - now the sorted rows are cached per
    ///   (list, mode, editor revision, palette size) and only the selection is re-marked each frame.</summary>
    public sealed partial class SurveyorEditorSession
    {
        // build97-fix10: train layer visibility was evaluated per vehicle part per frame through EffectiveFlags, which parses the
        // layer codec on every call (40% of the remaining Surveyor garbage). Flags are cached per layer-table instance (every
        // layer change installs a new table and bumps _layerRevision).
        private object? _flagsLayers97f10; private long _flagsRevision97f10 = -1;
        private readonly byte[] _flags97f10 = new byte[256]; private readonly bool[] _flagsKnown97f10 = new bool[256];
        private byte LayerFlagsCached97f10(byte slot)
        {
            if (!ReferenceEquals(_flagsLayers97f10, _layers) || _flagsRevision97f10 != (long)_layerRevision)
            { Array.Clear(_flagsKnown97f10); _flagsLayers97f10 = _layers; _flagsRevision97f10 = (long)_layerRevision; }
            if (!_flagsKnown97f10[slot]) { _flags97f10[slot] = _layers.EffectiveFlags(slot); _flagsKnown97f10[slot] = true; }
            return _flags97f10[slot];
        }
        private long _readyRevision97f10 = -1, _readyTicks97f10;
        private void ReadyRead97f10()
        {
            long now = Environment.TickCount64;
            if (_fault is null && !InStroke && _readyRevision97f10 == Revision && now - _readyTicks97f10 < 2000) { Thread(); return; }
            Ready(false);
            _readyRevision97f10 = Revision; _readyTicks97f10 = now;
        }
    }

    public sealed partial class SurveyorEditorDesktop
    {
        private string? _rowsSig97f10;
        private (string Key, string Name, Action Pick, bool Selected)[] _rowsBase97f10 = Array.Empty<(string, string, Action, bool)>();
        private (string Key, string Name, Action Pick, bool Selected)[] _rowsOut97f10 = Array.Empty<(string, string, Action, bool)>();

        private string? SelectedRowKey97f10(string com) => com switch
        {
            "OBJS" => SplineMode96 ? _trackAsset18?.ToString() : Asset?.ToString(),
            "TRKS" => TrackMode96 != 0 ? _trackside97?.ToString() : _trackAsset18?.ToString(),
            "TXTF" => _paintAsset18?.ToString(),
            "XLST" => _trainStock93?.ToString(),
            _ => null
        };

        /// <summary>The list rows (original names and order), built once per change; the selection is marked per frame.</summary>
        private (string Key, string Name, Action Pick, bool Selected)[] Rows97f10(string com, Func<(string Key, string Name, Action Pick, bool Selected)[]> build)
        {
            if (com == "XLST" && _trainConsistMode93) return build(); // consists: small list, unsorted, renamed in place
            int count = com switch
            {
                "OBJS" when !SplineMode96 => _editor.Palette.Count,
                "XLST" => _editor.NativeStockTypes97f10().Count,
                _ => 0
            };
            string sig = $"{com}|{SplineMode96}|{TrackMode96}|{_editor.Revision}|{count}|{TrackNames93 is null}";
            if (sig != _rowsSig97f10)
            {
                var rows = build();
                if (com is "OBJS" or "TRKS") rows = rows.Select(r => (r.Key, DisplayName97f10(r.Name), r.Pick, r.Selected)).ToArray();
                if (com is "OBJS" or "TRKS" or "XLST")
                    rows = rows.OrderBy(r => RawKuidName97f5(r.Name) ? 1 : 0).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Key, StringComparer.Ordinal).ToArray();
                _rowsBase97f10 = rows; _rowsSig97f10 = sig;
            }
            if (_rowsOut97f10.Length != _rowsBase97f10.Length) _rowsOut97f10 = new (string, string, Action, bool)[_rowsBase97f10.Length];
            string? selected = SelectedRowKey97f10(com);
            for (int i = 0; i < _rowsBase97f10.Length; i++)
            {
                var r = _rowsBase97f10[i];
                _rowsOut97f10[i] = (r.Key, r.Name, r.Pick, selected is not null && r.Key == selected);
            }
            return _rowsOut97f10;
        }
    }
}

namespace TrainzLab.Engine
{
    /// <summary>build97-fix10: the Surveyor drew every track/road/fence segment of the route every frame (British: ~8,100 draw
    /// calls; the Driver draws ~250-380 under the phone policy). The editor publishes its spline meshes as new Mesh objects
    /// without registered bounds, and DrawStructures927 skipped culling whenever the Surveyor was open. Editor-staged meshes
    /// now register their bounds (from the vertices they are created from) and the Surveyor culls them by view and track
    /// distance like the Driver does.</summary>
    public sealed partial class Scene
    {
        internal Mesh Bounds97f10(Mesh mesh, float[] vertices) { RegisterStructureBounds94(mesh, vertices); return mesh; }
    }
}
#endif

#if TRAINZLAB_SURVEYOR_90S1
namespace TrainzLab.Engine
{
    /// <summary>build97-fix10: the editor published one GPU mesh per spline segment (British ~8,100; ~107 triangles each), so
    /// even culled the Surveyor issued 1,200-2,800 structure draws a frame. Segments are merged per material and 512 m cell
    /// at publication. Geometry, materials and the order inside each cell are unchanged.</summary>
    internal static class SplineMerge97f10
    {
        internal const float Cell = 512f;
        internal readonly record struct CellKey(int Material, int X, int Z);

        internal static CellKey Key(int material, float[] vertices)
        {
            double x = 0, z = 0;
            int count = Math.Max(1, vertices.Length / 8);
            for (int offset = 0; offset < vertices.Length; offset += 8)
            {
                x += vertices[offset];
                z += vertices[offset + 2];
            }
            return new(material, (int)Math.Floor(x / count / Cell), (int)Math.Floor(z / count / Cell));
        }

        internal static (float[] Vertices, uint[] Indices) MergeCell(
            IReadOnlyList<Surveyor.Backend20.SurveyorSourceMesh20> members)
        {
            if (members.Count == 1) return (members[0].Vertices, members[0].Indices);
            int vertexFloats = 0, indexCount = 0;
            foreach (var part in members)
            {
                vertexFloats += part.Vertices.Length;
                indexCount += part.Indices.Length;
            }
            var vertices = new float[vertexFloats];
            var indices = new uint[indexCount];
            int vertexOffset = 0, indexOffset = 0;
            foreach (var part in members)
            {
                uint baseVertex = (uint)(vertexOffset / 8);
                Array.Copy(part.Vertices, 0, vertices, vertexOffset, part.Vertices.Length);
                for (int k = 0; k < part.Indices.Length; k++)
                    indices[indexOffset + k] = part.Indices[k] + baseVertex;
                vertexOffset += part.Vertices.Length;
                indexOffset += part.Indices.Length;
            }
            return (vertices, indices);
        }
    }
}
#endif
