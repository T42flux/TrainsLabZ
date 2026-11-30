using System.Diagnostics;

namespace TrainzLab.Engine;

/// <summary>build97: while the Surveyor runs, fog is capped so the route stays visible from high cameras. The editor
/// used the session's Driver fog, which turned the whole view (and every area past the route's edge) into one flat
/// fog-coloured patch - light blue on British, peach on Outback. Distant haze is kept.</summary>
public sealed partial class Renderer
{
    internal const float EditorFogCap97 = 0.00018f;
    private long _editorFogUntil97;
    /// <summary>Called every Surveyor environment frame; expires half a second after the editor stops calling it.</summary>
    internal void MarkEditorFog97() => _editorFogUntil97 = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 2;
    private float EditorFog97(float density) => Stopwatch.GetTimestamp() < _editorFogUntil97 ? MathF.Min(density, EditorFogCap97) : density;
}
