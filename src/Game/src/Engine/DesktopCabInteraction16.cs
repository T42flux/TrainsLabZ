using System;
using System.Collections.Generic;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Intentional port pointer adapter for desktop/Android; not original native picking
/// or a recovered rate for malformed source data. Never alters render geometry.</summary>
public static class DesktopCabInteraction16
{
    // Keep the existing iOS hold; desktop and Android use the SAME port policy.
    public static bool Enabled=>EnabledForPlatform(OperatingSystem.IsAndroid(),OperatingSystem.IsIOS());
    public static bool EnabledForPlatform(bool isAndroid,bool isIos)=>isAndroid||!isIos;
    public const float ParkingBrakeFullTravelPixels=240f;

    public static CabControlRuntime.Control? EligibleTarget(CabControlRuntime.Control? shape,
        IReadOnlyDictionary<string,CabControlRuntime.Control> controls)
    {
        if(shape is null||!shape.Visible||shape.Locked||!shape.TestsCollisions||
            !controls.TryGetValue(shape.Name,out var current)||!ReferenceEquals(current,shape))return null;
        var target=shape;
        if(shape.CollisionParent is{}parent&&!controls.TryGetValue(parent,out target))return null;
        // A real authored proxy can point to a control whose own triangles have
        // test-collisions=0. Its actual parent identity/lock/visibility still win.
        return target is{Visible:true,Locked:false,PointerInteractive:true}?target:null;
    }

    public static bool IsParkingBrake(string? interior,CabControlSources.Control source)
        =>Enabled&&interior=="-10:221"&&source.Name=="parking_brake"&&source.Kind=="lever"&&
          string.Equals(source.Mesh,"park_brake.pm",StringComparison.OrdinalIgnoreCase);

    public static bool TryParkingPointerSpeed(string? interior,CabControlSources.Control source,
        float minimum,float maximum,out float speed,out string? diagnostic)
    {
        speed=0;diagnostic=null;
        if(!IsParkingBrake(interior,source)||!source.Configuration.TryGetProperty("mousespeed",out var token))return false;
        if(token.ValueKind==JsonValueKind.Array)
        {if(token.GetArrayLength()!=1)return false;token=token[0];}
        if(token.ValueKind!=JsonValueKind.String||token.GetString()!="ba"||
            !float.IsFinite(minimum)||!float.IsFinite(maximum)||maximum<=minimum)return false;
        // Existing drag operator multiplies by -.003. One full authored range
        // per240physical pixels is an explicit port choice, not native proof.
        speed=(maximum-minimum)/(ParkingBrakeFullTravelPixels*.003f);
        if(!float.IsFinite(speed)||speed<=0)return false;
        diagnostic="Authored mousespeed 'ba' is nonnumeric. port pointer adapter parking-brake fallback: full authored range /240 physical drag pixels; not an original rate.";
        return true;
    }

    public static bool ParkingBrakeRequest(CabControlRuntime.Control control,float value)
    {
        if(!float.IsFinite(value)||!float.IsFinite(control.Minimum)||!float.IsFinite(control.Maximum)||control.Maximum<=control.Minimum)
            throw new InvalidOperationException("Parking-brake input/range is not finite and increasing.");
        float normalized=Math.Clamp((value-control.Minimum)/(control.Maximum-control.Minimum),0f,1f);
        return normalized>=.5f;
    }
}
