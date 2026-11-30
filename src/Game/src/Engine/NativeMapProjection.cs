using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original IMiniMap zoom law, native ANG1 0x3b6b58 (Ghidra 0x3c6b58).
/// Bounds and single-precision operation order are independently executed against
/// the original ELF in artifacts/full-parity-20261023/ui/native-map-zoom.py.
/// Projection/input units are the desktop map adapter, not a claim about the
/// original device's DPI conversion or initial framing.</summary>
public static class NativeMapProjection
{
    public const float MinimumScale = 12f;
    public const float MaximumScale = 3840f;
    public static float Zoom(float scale, float delta)
    {
        if (!float.IsFinite(scale) || !float.IsFinite(delta))
            throw new ArgumentOutOfRangeException(nameof(scale));
        float step = scale / 12f + 12f;
        return Math.Clamp(scale + step * delta, MinimumScale, MaximumScale);
    }

    public static Vector2 Project(Vector2 world, Vector2 centre, Vector2 viewportCentre,
        float pixelsPerMetre) => viewportCentre + (world - centre) * pixelsPerMetre;
    public static Vector2 Unproject(Vector2 pixel, Vector2 centre, Vector2 viewportCentre,
        float pixelsPerMetre) => centre + (pixel - viewportCentre) / pixelsPerMetre;

    /// <summary>Complete original3c35b0 matrix, followed by28c014/28b650's
    /// 640x480 context. World points use the engine's X,Z domain; original
    /// planar coordinates are X,-Z. PixelDensity is the outer UI raster scale,
    /// separate from the original minimap's source scale multiplier (one).</summary>
    public static NativeMapView View(Vector2 centre,Vector2 viewport,float zoom,float heading,float pixelDensity)
        =>new(centre,viewport,zoom,heading,pixelDensity);

    /// <summary>3c70dc passes this size to3c6a20, which multiplies it by48.</summary>
    public static float JunctionHalfSize(float zoom)=>MathF.Max(.25f,(zoom-150f)/3690f)*800f*48f;
    /// <summary>3c70dc's signal scale1/1.5 and3b90d0's2400 factor.</summary>
    public static float SignalHalfSize(float zoom)=>((zoom-150f)/3690f>.25f?1.5f:1f)*2400f;
}

public readonly struct NativeMapView
{
    private readonly float a,b,c,d,tx,ty,pixelDensity;
    public float[] Matrix=>[a,b,0,0,c,d,0,0,0,0,1,0,tx,ty,0,1];

    public NativeMapView(Vector2 centre,Vector2 viewport,float zoom,float heading,float pixelDensity)
    {
        this.pixelDensity=pixelDensity;
        // Preserve the two separate original rotations: combining their angles
        // loses the source's single-precision near-zero values and phase.
        float cs=MathF.Cos(heading),sn=MathF.Sin(heading),
            quarterCs=MathF.Cos(1.57079637f),quarterSn=MathF.Sin(1.57079637f);
        float x0=cs,y0=.75f*sn,x1=-sn,y1=.75f*cs;
        a=(x0*quarterCs+x1*quarterSn)*-zoom;
        b=(y0*quarterCs+y1*quarterSn)*-zoom;
        c=(x1*quarterCs-x0*quarterSn)*zoom;
        d=(y1*quarterCs-y0*quarterSn)*zoom;
        float shiftX=centre.Y*c+(-centre.X)*a,shiftY=centre.Y*d+(-centre.X)*b;
        tx=viewport.X*320f+shiftX;
        ty=viewport.Y*240f+shiftY;
    }

    public Vector2 NativeProject(Vector2 world)
        =>new(tx+world.X*a-world.Y*c,ty+world.X*b-world.Y*d);
    public Vector2 NativeDirection(Vector2 world)
        =>new(world.X*a-world.Y*c,world.X*b-world.Y*d);
    // Original context's pre-snap float transform. The captured renderer also
    // enables a separate drawable-dependent pixel-snapping branch; that backend
    // policy is not inferred from this desktop renderer's texture path.
    public Vector2 ToPixels(Vector2 point)
        =>new(point.X*(1f/640f)*pixelDensity,point.Y*(1f/480f)*pixelDensity);
    public Vector2 Project(Vector2 world)=>ToPixels(NativeProject(world));
    public Vector2 Unproject(Vector2 pixel)
    {
        float x=pixel.X/pixelDensity*640f-tx,y=pixel.Y/pixelDensity*480f-ty;
        float det=a*d-b*c;
        return new((d*x-c*y)/det,(b*x-a*y)/det);
    }
    public MapSymbolQuad ToPixels(MapSymbolQuad quad)=>new(ToPixels(quad.TopLeft),ToPixels(quad.TopRight),
        ToPixels(quad.BottomRight),ToPixels(quad.BottomLeft));
}
