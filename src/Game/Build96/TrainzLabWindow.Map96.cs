using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>build96 plan item 2: Map drawing like the original recording (Driver/Map/Screenrecorder-...-17-58-08-424):
/// track is a bright blue line one gauge (~1.5 m) wide — thinner than a pixel when zoomed out, where its partial
/// coverage over the board image gives the measured purple of the whole-route screenshots; trains are light-grey
/// individual cars (car width, small gaps between cars) with one label per consist; each 720 m baseboard image has a
/// thin light border.</summary>
public sealed partial class TrainzLabWindow
{
    private static readonly Vector4 MapTrackBlue96 = new(.1f, .1f, .93f, 1f), MapCarGrey96 = new(.84f, .84f, .84f, 1f);
    /// <summary>Screen pixels per world metre at the map centre (the Map is a uniform top-down scale).</summary>
    private float MapPixelsPerMetre96()
    {
        var c = MapView.Unproject(new Vector2(ShellUiW * .5f, ShellUiH * .5f));
        var a = MapView.Project(c); var b = MapView.Project(c + new Vector2(100, 0));
        float ppm = (b - a).Length / 100f;
        return float.IsFinite(ppm) && ppm > 0 ? ppm : .01f;
    }
    private static readonly Vector4 MapTrackPurple96 = new(71 / 255f, 43 / 255f, 136 / 255f, 1f);
    private void MapTrackLine96(Vector2 a, Vector2 b, float ppm)
    {
        // Zoomed out the original line is ~2.5 px at 1440 px height in the measured purple (blue over the board image);
        // once the gauge is wider than that it is the bright blue of the zoomed-in recording, one gauge wide.
        float minimum = MathF.Max(1.5f, ShellUiH / 600f), gauge = 1.5f * ppm;
        float t = Math.Clamp((gauge - minimum) / minimum, 0f, 1f);
        MapLine(a, b, MathF.Max(minimum, gauge), Vector4.Lerp(MapTrackPurple96, MapTrackBlue96, t));
    }
    private (Vector2 Start, Vector2 End, float Width) MapCarStroke98(Vector3 centre, Vector3 tangent,
        float length, float ppm)
    {
        float gap = MathF.Min(1.6f, length * .15f), drawn = MathF.Max(.5f, length - gap);
        var half = tangent * (drawn * .5f);
        return (MapProject(centre - half), MapProject(centre + half), MathF.Max(2f, 2.8f * ppm));
    }
    private void MapCar96(Vector3 centre, Vector3 tangent, float length, float ppm)
    {
        var stroke = MapCarStroke98(centre, tangent, length, ppm);
        MapLine(stroke.Start, stroke.End, stroke.Width, MapCarGrey96);
    }

    private static bool MapCarStrokeContains98(Vector2 point, Vector2 start, Vector2 end, float width)
    {
        var along = end - start;
        if (along.LengthSquared < .0001f) return false; // Same degenerate segment guard as MapLine.
        float length = along.Length;
        along /= length;
        var offset = point - start;
        float projection = Vector2.Dot(along, offset);
        return projection >= 0 && projection <= length &&
            MathF.Abs(along.X * offset.Y - along.Y * offset.X) <= width * .5f;
    }
    private void MapBoardBorders96(float ppm)
    {
        var edge = new Vector4(.88f, .9f, .9f, .55f);
        foreach (var tile in _mapTiles)
        {
            Vector2 a = MapProject(new(tile.X, 0, tile.Z)), b = MapProject(new(tile.X + tile.W, 0, tile.Z)),
                    c = MapProject(new(tile.X + tile.W, 0, tile.Z + tile.H)), d = MapProject(new(tile.X, 0, tile.Z + tile.H));
            MapLine(a, b, 1f, edge); MapLine(b, c, 1f, edge); MapLine(c, d, 1f, edge); MapLine(d, a, 1f, edge);
        }
    }
}
