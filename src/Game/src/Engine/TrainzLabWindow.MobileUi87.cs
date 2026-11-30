using System;
using System.Linq;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Android resolution changes the output raster at launch, independently of UI geometry.
    private const float MobileLayoutScale98 = 1f;
    private (float X,float W)? _settingsSliderDrawable87;
    private float SettingsSliderPointer87(float logicalX,(float X,float Y,float W,float H) r)
        =>_settingsSliderDrawable87 is{}held
            ? (logicalX*_ui!.Scale-held.X)/held.W : (logicalX-r.X)/r.W;
    // Responsive chrome must derive its metric from the drawable baseline, not
    // the already-divided viewport, otherwise canvas scaling cancels itself.
    private float MobileUiMetricWidth87(float logicalWidth) => OperatingSystem.IsAndroid()
        ? MobileUiScale87.MetricWidth(logicalWidth,MobileLayoutScale98) : logicalWidth;
    private float MobileUiMetricHeight87(float logicalHeight)=>MobileUiMetricWidth87(logicalHeight);
    private (float X,float Y,float W,float H) MobileMenuTile87(int index,float w,float h)
    {
        // Same viewport-fraction block geometry at every preset: canvas scale
        // cancels the logical viewport division. Paint and hits share this rect.
        return MenuTileRect(index,w,h);
    }
    private (float X,float Y,float W,float H) SettingsSliderRect87(string id,float w,float h)
    {
        var r=SettingsSourceSliderRect(w,h);
        if(AdvancedSliders87.Contains(id))
        {
            r.Y+=(AdvancedSliderY87(id)-133)*SettingsNativePixelRatio*SettingsBounds(w,h).S;
            if(id=="set-distance87")r.X-=(586-418)*SettingsNativePixelRatio*SettingsBounds(w,h).S;
        }
        return r;
    }
    private float SettingsSliderValue87(string id) => id switch
    {
        "set-volume" => _shellSettings.SoundVolume,
        "set-fov87" or "set-fog87" or "set-distance87" => AdvancedSliderValue87(id),
        _ => _shellSettings.ResolutionScaling,
    };
    private float SettingsSliderStep87(string id)=>id switch
    {
        "set-volume"=>.1f,"set-fov87"=>1f/14,
        "set-fog87"=>.05f,"set-distance87"=>ShellSettings.MobileDisplayPolicy?500/(ShellSettings.MobileMaximumDrawDistance-ShellSettings.MobileMinimumDrawDistance):500/_settingsDistanceMax87,_=>.5f,
    };
}
