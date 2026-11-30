using System.Runtime.CompilerServices;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>build94 (user, 10 Nov 2026): editor-only markers, Driver track streaming and
/// structure bounds.
/// - Track marks / direction markers / triggers are Surveyor helpers: the original hides them in
///   Driver. Their batches are drawn only while the Surveyor owns the window.
/// - Scenes loaded for Driver (not for the editor) defer and compress their 720 m track/road chunks
///   again (Surveyor builds had compiled this out), so far track is not resident and is decoded on
///   workers as the camera approaches; editor loads keep the editable source geometry.
/// - Non-deferred structure meshes record their world bounds so Driver can skip the ones out of
///   view or beyond the track detail distance.</summary>
public sealed partial class Scene
{
    /// <summary>True while the Surveyor is the active shell state (set by the window).</summary>
    public static bool EditorMarkersVisible94;
    /// <summary>Set by the shell loader on its worker just before constructing an editor scene.</summary>
    [ThreadStatic] public static bool EditorLoad94;
    /// <summary>Driver scenes defer 720 m structure chunks (fix4-fix10 behaviour). Kill switch.</summary>
    public static bool DeferDriverStructures94 = System.Environment.GetEnvironmentVariable("TRAINZLAB_DEFER_STRUCTURES94") != "0";

    private static readonly ConditionalWeakTable<SceneryBatch, StrongBox<bool>> _editorMarker94 = new();
    public static bool IsEditorMarker94(SceneryBatch batch)
        => _editorMarker94.GetValue(batch, static b => new StrongBox<bool>(EditorMarkerName94(b.MeshName))).Value;
    internal static bool EditorMarkerName94(string meshName)
        => meshName.Contains("/*trackmark*", StringComparison.OrdinalIgnoreCase) ||
           meshName.Contains("/*trigger*", StringComparison.OrdinalIgnoreCase) ||
           meshName.StartsWith("Track mark/", StringComparison.OrdinalIgnoreCase) ||
           meshName.StartsWith("Track Direction Marker/", StringComparison.OrdinalIgnoreCase) ||
           meshName.StartsWith("Trigger/", StringComparison.OrdinalIgnoreCase);

    // Ground weight textures and the packed-atlas layout each one was built with, so a Surveyor
    // publication and its later restore always pair a weights texture with its own layout.
    private readonly ConditionalWeakTable<Texture2DArray, StrongBox<GroundWeightAtlas922>> _atlasOf94 = new();
    internal void RememberAtlas94(Texture2DArray weights, GroundWeightAtlas922 atlas) => _atlasOf94.AddOrUpdate(weights, new(atlas));
    internal GroundWeightAtlas922? AtlasOf94(Texture2DArray weights) => _atlasOf94.TryGetValue(weights, out var box) ? box.Value : null;

    private readonly ConditionalWeakTable<Mesh, StrongBox<(Vector3 Min, Vector3 Max)>> _structureBounds94 = new();
    private void RegisterStructureBounds94(Mesh mesh, float[] vertices)
    {
        if (vertices.Length < 8) return;
        var min = new Vector3(float.PositiveInfinity); var max = new Vector3(float.NegativeInfinity);
        for (int i = 0; i + 2 < vertices.Length; i += 8)
        {
            var p = new Vector3(vertices[i], vertices[i + 1], vertices[i + 2]);
            min = Vector3.ComponentMin(min, p); max = Vector3.ComponentMax(max, p);
        }
        if (float.IsFinite(min.X) && float.IsFinite(max.X)) _structureBounds94.AddOrUpdate(mesh, new((min, max)));
    }
    internal bool TryStructureBounds94(Mesh mesh, out Vector3 min, out Vector3 max)
    {
        if (_structureBounds94.TryGetValue(mesh, out var box)) { (min, max) = box.Value; return true; }
        min = max = default; return false;
    }
}
