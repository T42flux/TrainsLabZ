using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original minimap frame selection and oriented quad, from complete
/// native 0x3c6a20/0x3b90d0 executions. Physical viewport scale is supplied by
/// the desktop map adapter, not inferred from the artwork's pixel dimensions.</summary>
public static class NativeMapSymbol
{
    /// <summary>Complete original virtual GetName fallbacks35e088/4bce00/
    /// 362d00/36fe44. Original printf uses signed32-bit decimal identities.</summary>
    public static string FallbackName(NativeMapNameFamily family,ulong flags,uint identity)
    {
        string id=unchecked((int)identity).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return family switch
        {
            NativeMapNameFamily.Junction=>"Junction "+id,
            NativeMapNameFamily.Turntable=>"Turntable "+id.PadLeft(2),
            NativeMapNameFamily.Trackside when(flags&0x10000)!=0=>"Trackmark "+id,
            NativeMapNameFamily.Trackside when(flags&0x4000)!=0=>"Trigger "+id,
            _=>""
        };
    }

    /// <summary>Original 0x3c5a24 category priority, from the object's complete
    /// +0x18 word. These are Map display categories, not scanner classifications.
    /// Vehicle labels have their separate consist owner in 0x3bc3f0.</summary>
    public static int LabelOption(ulong flags)
    {
        if((flags&0x10000)!=0)return 4;
        if((flags&0x1000)!=0)return 2;
        if((flags&0x20000)!=0)return 1;
        if((flags&0x4000)!=0)return 3;
        if((flags&0x80000)!=0)return 7;
        if((flags&0x40000)!=0)return -1;
        return 8;
    }

    /// <summary>The source trackside gate is strict at zoom250. Industry and
    /// generic named-object labels use their own options and the outer zoom50
    /// gate instead. A caller must supply a real category binding.</summary>
    public static bool TracksideLabelVisible(float zoom,bool categoryEnabled,bool labelsEnabled)
        =>zoom>250&&categoryEnabled&&labelsEnabled;

    /// <summary>Original3c5a24 font scale before640/480 context composition.
    /// The live source3c35b0 supplies density640 at its unit parent scale.</summary>
    public static float LabelScale(float zoom,float sourceDensity)
        =>Math.Clamp(((zoom-100f)/3840f)*1.5f,.15f,.3f)*sourceDensity;

    /// <summary>Complete label-admission predicate of the original collection
    /// phase. optionBits uses the ten visible Map display option indices.</summary>
    public static bool LabelVisible(float zoom,ulong flags,int optionBits)
    {
        if(!(zoom>50)||((uint)flags&0x80000000)==0)return false;
        int option=LabelOption(flags);
        if(option<0)return false;
        bool enabled=(optionBits&(1<<option))!=0;
        return option is 1 or 2 or 3 or 4
            ?TracksideLabelVisible(zoom,enabled,(optionBits&(1<<5))!=0):enabled;
    }

    /// <param name="displayCode">The lever-local code, including its authored
    /// forward flip (NativeJunctionDisplay.TryCode already applies that flip).</param>
    public static string JunctionSprite(int positionCount,int displayCode)
        => displayCode switch
        {
            0 => positionCount==3?"hud_map_junction_left.png":"hud_map_junction_2_left.png",
            2 => positionCount==3?"hud_map_junction_right.png":"hud_map_junction_2_right.png",
            _ => "hud_map_junction_up.png"
        };

    // The trackside parent passes Signal+0x3e0 (native driving policy) directly
    // as frame0/1/2. Lamp RGB and the raw authored aspect are not frame indices.
    public static string SignalSprite(uint policy) => policy switch
    {
        1 => "hud_map_signal_amber.png",
        2 => "hud_map_signal_green.png",
        _ => "hud_map_signal_red.png"
    };

    /// <summary>UV corners in top-left, top-right, bottom-right, bottom-left
    /// order. Original vertex order is BR,BL,TL,TR with UV11,01,00,10.</summary>
    public static MapSymbolQuad OrientedQuad(Vector2 centre,Vector2 direction,float halfSize)
    {
        if(direction.LengthSquared<=0)return new(centre,centre,centre,centre);
        Vector2 d=direction.Normalized()*halfSize,n=new(-d.Y,d.X);
        return new(centre+d-n,centre+d+n,centre-d+n,centre-d-n);
    }
}

public readonly record struct MapSymbolQuad(Vector2 TopLeft,Vector2 TopRight,Vector2 BottomRight,Vector2 BottomLeft)
{
    /// <summary>The same four vertices define native drawing and its polygon
    /// hit region; neither a guessed centre radius nor transparent-ink mask.</summary>
    public bool Contains(Vector2 point)
    {
        bool positive=false,negative=false;
        Vector2[] vertices=[TopLeft,TopRight,BottomRight,BottomLeft];
        for(int i=0;i<4;i++)
        {
            Vector2 a=vertices[i],b=vertices[(i+1)%4];
            float cross=(b.X-a.X)*(point.Y-a.Y)-(b.Y-a.Y)*(point.X-a.X);
            positive|=cross>0;negative|=cross<0;
        }
        return positive!=negative;
    }
}
