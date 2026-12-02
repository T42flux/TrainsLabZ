using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Backend21;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TerrainIntegration;

namespace TrainzLab.Engine;

internal sealed record RosworthEditorGeometry97f11(byte[] SourceDigest, SurveyorSourcePacket20 Packet,
    byte[] EditorTrack, byte[]? SplineInputs, RosworthEditorTerrain97f11? Terrain)
{
    internal static byte[]? CaptureSplineInputs98(SceneAssets assets)
    {
        using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(
            System.Security.Cryptography.HashAlgorithmName.SHA256);
        var meshIds = new SortedSet<int>();
        void Count(int value) => hash.AppendData(BitConverter.GetBytes(value));
        void Payload(byte[] bytes) { Count(bytes.Length); hash.AppendData(bytes); }
        void Text(string? value)
        {
            if (value is null) Count(-1);
            else Payload(System.Text.Encoding.UTF8.GetBytes(value));
        }
        void Word(float value) => Count(BitConverter.SingleToInt32Bits(value));
        void MeshRows(IReadOnlyList<SplineAssetMeshInfo> rows)
        {
            Count(rows.Count);
            foreach (var mesh in rows)
            {
                Count(mesh.MeshId);
                Word(mesh.LengthM);
                Text(mesh.File);
                meshIds.Add(mesh.MeshId);
            }
        }
        Count(assets.SplineAssets.Count);
        foreach (var (key,asset) in assets.SplineAssets.OrderBy(row => row.Key,StringComparer.Ordinal))
        {
            Text(key); Text(asset.Kuid); Text(asset.Class); Text(asset.SourceType); Text(asset.Username);
            Word(asset.SegmentLengthM);
            Count(asset.CarriedTrackContent.GetValueOrDefault()); Count(asset.CarriedTrackContent.HasValue ? 1 : 0);
            Word(asset.GroundedOffsetM.GetValueOrDefault()); Count(asset.GroundedOffsetM.HasValue ? 1 : 0);
            Text(asset.CarriedClass97f11);
            if (asset.LocalBridge98 is { } bridge) Text(bridge.SourceSha256);
            Count(asset.Spline ? 1 : 0); Count(asset.Upright);
            Count(asset.ChunkyTrack is null ? 0 : 1);
            if (asset.ChunkyTrack is { } chunky)
            {
                Word(chunky.Period);
                Count(chunky.RailMaterialId);
                Count(chunky.BallastMaterialId);
                Count(chunky.Profile.Length);
                hash.AppendData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(chunky.Profile.AsSpan()));
            }
            MeshRows(asset.Meshes);
            Count(asset.Roles.Count);
            foreach (var (role,rows) in asset.Roles)
            {
                Text(role);
                MeshRows(rows);
            }
        }
        if (meshIds.Any(id => id < 0 || id >= assets.Meshes.Count ||
            assets.Meshes[id].MaterialId < 0 || assets.Meshes[id].MaterialId >= assets.Materials.Count)) return null;
        var shades = SourceMaterialEffects96.BuildAuthoredShadeIndex98(assets);
        Count(shades.Companions.Count);
        foreach (var (parent,companions) in shades.Companions.OrderBy(row => row.Key))
        {
            Count(parent);
            Count(companions.Length);
            foreach (int id in companions) { Count(id); meshIds.Add(id); }
        }
        foreach (int id in meshIds)
        {
            var mesh = assets.Meshes[id];
            Count(id);
            Count(mesh.MaterialId);
            Text(mesh.Name);
            Text(assets.Materials[mesh.MaterialId].Name);
            Word(mesh.AabbMin.X); Word(mesh.AabbMin.Y); Word(mesh.AabbMin.Z);
            Word(mesh.AabbMax.X); Word(mesh.AabbMax.Y); Word(mesh.AabbMax.Z);
            Count(mesh.Vertices.Length);
            hash.AppendData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(mesh.Vertices.AsSpan()));
            Count(mesh.Indices.Length);
            hash.AppendData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(mesh.Indices.AsSpan()));
        }
        return hash.GetHashAndReset();
    }

    internal bool ProvesReorderedTrack98(byte[] composed)
    {
        if (EditorTrack.Length != composed.Length || NativeBytes.Hash(EditorTrack) != Packet.TrkSha256)
            return false;
        var editorLinks = new SurveyorNativeRecords(EditorTrack,0,2);
        var savedLinks = new SurveyorNativeRecords(composed,0,2);
        var editorKnots = new SurveyorNativeRecords(EditorTrack,editorLinks.EndOffset);
        var savedKnots = new SurveyorNativeRecords(composed,savedLinks.EndOffset);
        return editorKnots.EndOffset == EditorTrack.Length && savedKnots.EndOffset == composed.Length &&
            SameContainer(editorLinks,savedLinks,12) &&
            SameContainer(editorKnots,savedKnots,8) &&
            // Bridge roots/children apply their knot flags in source order.
            editorLinks.Records.Where(row => row.Tag == 0x746b4272u).Select(row => row.Id)
                .SequenceEqual(savedLinks.Records.Where(row => row.Tag == 0x746b4272u).Select(row => row.Id));

        bool SameContainer(SurveyorNativeRecords editor,SurveyorNativeRecords saved,int headerLength)
        {
            var a = editor.Records;
            var b = saved.Records;
            if (a.Count != b.Count || editor.ContainerOffset != saved.ContainerOffset || editor.EndOffset != saved.EndOffset)
                return false;
            int start = editor.ContainerOffset + 8 - headerLength;
            int leftTail = a.Count == 0 ? start + headerLength : a[^1].PayloadOffset + a[^1].PayloadLength;
            int rightTail = b.Count == 0 ? start + headerLength : b[^1].PayloadOffset + b[^1].PayloadLength;
            // The saved graph already passed both banks' plain-tail admission.
            // Match the complete framing and each opaque framed payload exactly.
            if (editor.EndOffset - leftTail != 24 || saved.EndOffset - rightTail != 24 ||
                !EditorTrack.AsSpan(start,headerLength).SequenceEqual(composed.AsSpan(start,headerLength)) ||
                !EditorTrack.AsSpan(leftTail,24).SequenceEqual(composed.AsSpan(rightTail,24)))
                return false;
            var byId = b.ToDictionary(row => row.Id);
            return a.All(row => byId.TryGetValue(row.Id,out var other) &&
                row.PayloadLength == other.PayloadLength &&
                EditorTrack.AsSpan(row.Offset,20+row.PayloadLength)
                    .SequenceEqual(composed.AsSpan(other.Offset,20+other.PayloadLength)));
        }
    }
}

internal sealed class RosworthEditorTerrain97f11
{
    private readonly TerrainBoards97f1 _boards;
    private readonly string _sourceTerrainHash;
    private readonly (int H, int V, int VertexStart, int VertexCount, int IndexStart)[] _sections;
    private readonly (int Handle, int X, int Y, int Z, int Radius)[] _pits;

    internal RosworthEditorTerrain97f11(SurveyorTerrainInputs21 input, TerrainBoards97f1 boards)
    {
        _boards = boards;
        _sourceTerrainHash = SurveyorTerrainSurface.TerrainHash(input.Snapshot.Terrain);
        _sections = input.Snapshot.Terrain.Sections.Select(Section).ToArray();
        _pits = input.Pits.Select(Pit).ToArray();
    }

    // The parent packet has already authenticated the identical curves and GND.
    // Match the driver mesh and ordered pit inputs without retaining the editor.
    internal TerrainBoards97f1? Match(SceneAssets assets, TerrainData terrain)
    {
        if (!_sections.SequenceEqual(terrain.Sections.Select(Section)) ||
            _sourceTerrainHash != SurveyorTerrainSurface.TerrainHash(terrain) ||
            !_pits.SequenceEqual(TurntableRecord.LoadFromMap(assets).Select(Pit))) return null;
        return _boards;
    }

    private static (int, int, int, int, int) Section(SectionInfo section) =>
        (section.H, section.V, section.VertexStart, section.VertexCount, section.IndexStart);

    private static (int, int, int, int, int) Pit(TurntableRecord table) =>
        (table.DeckHandle, BitConverter.SingleToInt32Bits(table.Pivot.X),
            BitConverter.SingleToInt32Bits(table.Pivot.Y), BitConverter.SingleToInt32Bits(table.Pivot.Z),
            BitConverter.SingleToInt32Bits(table.RingRadiusM));
}

public sealed partial class TrainzLabWindow
{
    private RosworthEditorGeometry97f11? _closedRosworthGeometry97f11;
}
