using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original290de8 sends each lightning segment to287078 mode8.
/// Its camera-facing half-width is2, with UV0/1 running along the segment.
/// The desktop caller supplies its smooth camera basis in render coordinates.</summary>
public static class NativeWeatherGeometry116
{
    public static void WriteLightningSegment116(Span<Vector3> target, Vector3 start,
        Vector3 end, Vector3 cameraRight)
    {
        if (target.Length < 6) throw new ArgumentException("A lightning segment requires six triangle vertices.", nameof(target));
        Vector3 side = cameraRight * 2f;
        // Original quad vertex order: end+,start+,start-,end-. Original284710
        // indices0,1,2,0,2,3 pair with UV00,10,11,00,11,01.
        target[0] = end + side; target[1] = start + side; target[2] = start - side;
        target[3] = end + side; target[4] = start - side; target[5] = end - side;
    }
}
