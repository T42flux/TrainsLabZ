using System;
using System.Linq;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private float _settingsDistanceMax87=10000;
    private const float MobileFrameRateRow98 = 310;
    private const float LowEndRowMobile97f10=176,LowEndRowDesktop97f10=508; // build97-fix10
    // fix6 (user 6 Nov): phones show no VSync check (always on) and no free fog slider; their fog follows the
    // 500-4000 m draw distance (ShellSettings.MobileFogForDistance). Desktop keeps all controls.
    private static readonly string[] AdvancedSliders87=ShellSettings.MobileDisplayPolicy
        ?new[]{"set-fov87","set-distance87"}:new[]{"set-fov87","set-fog87","set-distance87"};
    private const string MobileDistanceHelp927="Shorter draw distance is faster; fog follows it.";
    private static float MobileDistanceFraction927(float metres)=>(ShellSettings.MobileDrawDistance(metres)-ShellSettings.MobileMinimumDrawDistance)/
        (ShellSettings.MobileMaximumDrawDistance-ShellSettings.MobileMinimumDrawDistance);
    private float AdvancedSliderY87(string id)=>id switch
    {
        "set-fov87"=>236,"set-fog87"=>316,"set-distance87"=>384,_=>236,
    };
    private float AdvancedSliderValue87(string id)=>id switch
    {
        "set-fov87"=>(_shellSettings.FieldOfView-30)/70,
        "set-fog87"=>_shellSettings.FogDensityMultiplier/2,
        "set-distance87"=>ShellSettings.MobileDisplayPolicy?MobileDistanceFraction927(_shellSettings.RenderChunkDistanceMetres)
            :_shellSettings.RenderChunkDistanceMetres/_settingsDistanceMax87,
        _=>0,
    };
    private bool ApplyAdvancedSlider87(string id,float value)
    {
        switch(id)
        {
            case "set-fov87":_shellSettings.FieldOfView=NativeSettingsSlider.Quantise(30+70*value,30,100,5);break;
            case "set-fog87":_shellSettings.FogDensityMultiplier=NativeSettingsSlider.Quantise(2*value,0,2,.1f);break;
            case "set-distance87" when ShellSettings.MobileDisplayPolicy:
                _shellSettings.RenderChunkDistanceMetres=ShellSettings.MobileDrawDistance(NativeSettingsSlider.Quantise(
                    ShellSettings.MobileMinimumDrawDistance+(ShellSettings.MobileMaximumDrawDistance-ShellSettings.MobileMinimumDrawDistance)*value,
                    ShellSettings.MobileMinimumDrawDistance,ShellSettings.MobileMaximumDrawDistance,500));
                _shellSettings.FogDensityMultiplier=ShellSettings.MobileFogForDistance(_shellSettings.RenderChunkDistanceMetres);
                break;
            case "set-distance87":_shellSettings.RenderChunkDistanceMetres=NativeSettingsSlider.Quantise(_settingsDistanceMax87*value,0,_settingsDistanceMax87,500);break;
            default:return false;
        }
        ApplyShellSettings();return true;
    }
    private void LayoutNativeAdvanced87(float w,float h)
    {
        foreach(string id in AdvancedSliders87)
        {
            var r=SettingsSliderRect87(id,w,h);
            DriverButton(id,"",r.X,r.Y,r.W,r.H,()=>SetSettingsSliderValue(id,_shellActionPointer.X,true));
        }
        void Check(string id,string label,float y,string action)
        {
            var p=SettingsSourceTextPoint(w,h,418,y);
            DriverButton("settings-advanced-"+id,label,p.X,p.Y,430*p.Density,32*p.Density,()=>ChangeAdvancedSettings136(action));
        }
        if (!ShellSettings.MobileDisplayPolicy) Check("vsync", "VSync", 192, "vsync");
        else if (_settingsTab == 3)
        {
            var p = SettingsSourceTextPoint(w, h, 418, MobileFrameRateRow98);
            DriverButton("settings-mobile-frame-rate98", "Frame rate", p.X, p.Y, 430 * p.Density, 28 * p.Density, () =>
            {
                _shellSettings.MobileFrameRate98 = _shellSettings.MobileFrameRate98 switch { 0 => 30, 30 => 60, _ => 0 };
                ApplyShellSettings();
            });
        }
        Check("autopause","Pause on focus loss",272,"autopause");
        {   // build97-fix10: Low-end device mode (phones: the free VSync row; PC: below the detail rows)
            var p=SettingsSourceTextPoint(w,h,418,ShellSettings.MobileDisplayPolicy?LowEndRowMobile97f10:LowEndRowDesktop97f10);
            DriverButton("settings-advanced-lowend97f10","Low-end device mode",p.X,p.Y,
                (_settingsTab == 3 ? 257 : 430)*p.Density,32*p.Density,ToggleLowEnd97f10);
            if (_settingsTab == 3)
            {
                var shadows = SettingsSourceTextPoint(w,h,684,
                    ShellSettings.MobileDisplayPolicy ? LowEndRowMobile97f10 : LowEndRowDesktop97f10);
                DriverButton("settings-advanced-shadows","Shadows",shadows.X,shadows.Y,
                    168*shadows.Density,32*shadows.Density,() =>
                    {
                        _shellSettings.Shadows = !_shellSettings.Shadows;
                        ApplyShellSettings();
                    });
            }
        }
        LayoutDetail94(w,h);
        if(_settingsTab==5)LayoutDebugMenu95(w,h); // build97: Debug Settings page only
    }
    private void DrawNativeAdvanced87(float w,float h)
    {
        void Text(float x,float y,string text)
        {
            var p=SettingsSourceTextPoint(w,h,x,y);
            _ui!.AndroidText(p.X,p.Y,text,Vector4.One,p.Density,1,1,0x101u);_settingsTextDrawn.Add(text);
        }
        void Check(string text,float y,bool value)
        {
            Text(418,y+8,text);var p=SettingsSourceTextPoint(w,h,820,y);
            DriverImage(value?"hud_settings_checkbox_on.png":"hud_settings_checkbox_off.png",p.X,p.Y,32*p.Density,32*p.Density);
        }
        bool mobile=ShellSettings.MobileDisplayPolicy;
        if(!mobile)Check("VSync",192,_shellSettings.VSync);
        Check("Pause on focus loss",272,_shellSettings.AutoPauseOnFocusLoss);
        float lowEndY = mobile ? LowEndRowMobile97f10 : LowEndRowDesktop97f10;
        if (_settingsTab == 3)
        {
            Text(418,lowEndY+8,"Low-end device mode");
            var check = SettingsSourceTextPoint(w,h,636,lowEndY);
            DriverImage(_shellSettings.LowEndDevice97f10 ? "hud_settings_checkbox_on.png" :
                "hud_settings_checkbox_off.png",check.X,check.Y,32*check.Density,32*check.Density);
            Text(684,lowEndY+8,"Shadows");
            check = SettingsSourceTextPoint(w,h,820,lowEndY);
            DriverImage(_shellSettings.Shadows ? "hud_settings_checkbox_on.png" :
                "hud_settings_checkbox_off.png",check.X,check.Y,32*check.Density,32*check.Density);
        }
        else Check("Low-end device mode",lowEndY,_shellSettings.LowEndDevice97f10);
        Text(418,228,"Camera FOV: "+_shellSettings.FieldOfView.ToString("0"));
        if(mobile)
        {
            // User 6 Nov: no fog setting on phones at all; fog is set from the draw distance.
            float distance=ShellSettings.MobileDrawDistance(_shellSettings.RenderChunkDistanceMetres);
            if (_settingsTab == 3)
            {
                Text(418, MobileFrameRateRow98 + 4, "Frame rate");
                string rate = _shellSettings.MobileFrameRate98 == 0 ? "Auto" : _shellSettings.MobileFrameRate98 + " fps";
                Text(752, MobileFrameRateRow98 + 4, rate);
            }
            Text(418,356,"World draw distance");
            Text(652,376,distance.ToString("0")+" m");
        }
        else
        {
            Text(418,308,"Fog density: "+_shellSettings.FogDensityMultiplier.ToString("0.0"));
            Text(418,356,RenderCoverage87.SettingsLabel87);
            Text(652,376,_shellSettings.RenderChunkDistanceMetres==0?"0 (full world)":_shellSettings.RenderChunkDistanceMetres.ToString("0")+" m");
        }
        // Legacy RenderChunkCullingEnabled remains serialized, but has no
        // independent renderer consumer after coherent authored-board coverage.
        string line="";float helpY=414;
        var helpPoint=SettingsSourceTextPoint(w,h,418,helpY);
        foreach(string word in (mobile?MobileDistanceHelp927:RenderCoverage87.SettingsHelp87).Split(' '))
        {
            string next=line.Length==0?word:line+" "+word;
            if(line.Length>0&&_ui!.AndroidTextWidth(next,helpPoint.Density,0x101u)>430*helpPoint.Density)
            {Text(418,helpY,line);helpY+=16;line=word;}
            else line=next;
        }
        if(line.Length>0)Text(418,helpY,line);
        foreach(string id in AdvancedSliders87)
        {
            var r=SettingsSliderRect87(id,w,h);float d=r.W/200,cy=r.Y+r.H/2,value=Math.Clamp(SettingsSliderValue87(id),0,1);
            _ui!.Rect(r.X+4*d,cy-8*d,192*d,16*d,new(.2f,.2f,.2f,.65f));
            int ticks=id=="set-fov87"?14:mobile&&id=="set-distance87"?7:20;
            for(int i=0;i<=ticks;i++){float t=(float)i/ticks,g=t<value?1:.4f;_ui.Rect(r.X+(20+160*t)*d,cy-8*d,d,4*d,new(g,g,g,1));}
            var c=_shellControls.FirstOrDefault(c=>c.Id==id);
            bool held=_settingsSliderDrag==id;
            int part=held?_settingsSliderPart:c is not null&&ReferenceEquals(UiControlAt(UiPointer),c)?SettingsSourceSliderPart((UiPointer.X-r.X)/d,value):-3;
            var feedback=SettingsSourceSliderFeedback(part,held&&UiPointerDown);
            DriverImage(feedback.Less?"hud_settings_slider_arrowup_on_horizontal.png":"hud_settings_slider_arrowup_off_horizontal.png",r.X-4*d,cy-8*d,16*d,16*d);
            DriverImage(feedback.More?"hud_settings_slider_arrowdown_on_horizontal.png":"hud_settings_slider_arrowdown_off_horizontal.png",r.X+188*d,cy-8*d,16*d,16*d);
            DriverImage("hud_settings_slider_scrollbar.png",r.X+(SettingsSourceSliderThumbCentre(value)-8)*d,cy-8*d,16*d,16*d);
        }
        DrawDetail94(w,h);
        if(_settingsTab==5)DrawDebugMenu95(w,h); // build97
        if(_settingsAdvancedError136.Length>0)Text(418,520,_settingsAdvancedError136);
    }
}
