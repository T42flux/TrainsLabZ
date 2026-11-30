using System.Text.RegularExpressions;

namespace TrainzLab.Engine;

/// <summary>fix10 (5 Nov 2026): the original Cab-mode data panel under the SPEED/LIMIT/TIME box.
/// Source: the original DriverModule (kuid -16:10240, drivermodule.gs, touch interface):
/// <list type="bullet">
/// <item>SetTrainAllowsUserControl: physics model 2 (Cab) creates CreateCabinPanel, or CreateCabinSteamPanel when the
/// driven locomotive's GetEngineType is ENGINE_STEAM; DCC/no user control shows neither.</item>
/// <item>Touch layout: DriverCabinTouch.html, STYLE_HUD_FRAME 183x96 (FLOW, BRK PIPE, BRK CYL, MAIN RES, EQL RES) and
/// DriverCabinSteamTouch.html 183x150 (Brake Pipe, Brake Cyl, Main Res, Equalizer, Boiler, Water, Steam Chest,
/// Coal Level), placed at the speed panel's bottom; custom HUDs follow below it.</item>
/// <item>IdleCabinPanel/IdleCabinSteamPanel: GetPressureUnits = (p - 14.7*0.0000703) * multiplier, rounded, clamped at
/// 0; FLOW uses GetAbsolutePressureUnits (no base). Metric multiplier 1/(0.145*0.0000703) " kPa", imperial
/// 1/0.0000703 " psi". Water = (int)steam-boiler-liquid-percent "%", coal = (int)(coal-level*100) "%".</item>
/// <item>Visibility: m_vehicleControlsVisible, i.e. the session's show/hide "panel-cabin-controls".</item>
/// </list>
/// Labels come from the shipped original string table (assets/backend/driver-module-source83.json). Row and column
/// positions are measured from Driver/Warnings-Sanders-and-Wheelslip/Screenshot_2026-10-20-19-59-52-263 (3020-px game
/// area, density 2.4): panel 2581-3020 x 226-456, label ink x2615, value ink x2850, row ink tops 238/277/315/354/392.
/// Values refresh on the original 0.5 s idle tick, so the HUD allocates no strings per frame.</summary>
public sealed partial class TrainzLabWindow
{
    private const float CabStatsDieselH20261105=96f,CabStatsSteamH20261105=150f,CabStatsTop20261105=94f;
    private const float CabStatsRowTop20261105=4.75f,CabStatsRowPitch20261105=16.04f;
    private const float CabStatsDieselLabelX20261105=12.6f,CabStatsSteamLabelX20261105=10.1f,CabStatsValueX20261105=110.9f;
    private const float CabPressureUnit20261105=0.0000703f,CabPressureBase20261105=14.7f*0.0000703f;

    private (string Label,string Value)[] _cabStatsRows20261105=Array.Empty<(string,string)>();
    private bool _cabStatsSteam20261105;
    private double _cabStatsNext20261105=double.NaN;
    private object? _cabStatsCar20261105;
    private bool _cabStatsMetric20261105;
    private string[]? _cabStatsDieselLabels20261105,_cabStatsSteamLabels20261105;

    /// <summary>Last panel rows painted (label, value); empty when the panel is not shown. For the audit checks.</summary>
    internal IReadOnlyList<(string Label,string Value)> CabStatsRows20261105=>_cabStatsRows20261105;
    internal bool CabStatsSteam20261105=>_cabStatsSteam20261105;

    private string CabStatsLabel20261105(string key,string fallback)
    {
        string raw=CabReminderString20261104(key,fallback);
        string text=Regex.Replace(raw,"<[^>]*>","").Replace("&nbsp;"," ").Trim();
        return text.Length>0?text:fallback;
    }

    private string[] CabStatsLabels20261105(bool steam)
    {
        if(steam)return _cabStatsSteamLabels20261105??=new[]
        {
            CabStatsLabel20261105("html_drivercabinsteam_1","Brake Pipe:"),CabStatsLabel20261105("html_drivercabinsteam_3","Brake Cyl:"),
            CabStatsLabel20261105("html_drivercabinsteam_5","Main Res:"),CabStatsLabel20261105("html_drivercabinsteam_7","Equalizer:"),
            CabStatsLabel20261105("html_drivercabinsteam_11","Boiler:"),CabStatsLabel20261105("html_drivercabinsteam_17","Water:"),
            CabStatsLabel20261105("html_drivercabinsteam_19","Steam Chest:"),CabStatsLabel20261105("html_drivercabinsteam_21","Coal Level:"),
        };
        return _cabStatsDieselLabels20261105??=new[]
        {
            CabStatsLabel20261105("html_drivercabin_1","FLOW:"),CabStatsLabel20261105("html_drivercabin_3","BRK PIPE:"),
            CabStatsLabel20261105("html_drivercabin_5","BRK CYL:"),CabStatsLabel20261105("html_drivercabin_7","MAIN RES:"),
            CabStatsLabel20261105("html_drivercabin_9","EQL RES:"),
        };
    }

    /// <summary>Original GetPressureUnits / GetAbsolutePressureUnits.</summary>
    private static string CabPressureText20261105(float pressure,bool absolute,bool metric,string suffix)
    {
        float multiplier=metric?1f/(0.145f*CabPressureUnit20261105):1f/CabPressureUnit20261105;
        float scaled=((absolute?pressure:pressure-CabPressureBase20261105)*multiplier)+.5f;
        int value=float.IsFinite(scaled)?(int)Math.Clamp(scaled,0f,1e9f):0;
        return value.ToString(System.Globalization.CultureInfo.InvariantCulture)+suffix;
    }

    private void RefreshCabStats20261105(TrainVehicle car,bool steam,bool metric)
    {
        var world=_sim!;
        string suffix=metric?CabReminderString20261104("pressure_suffix_metric"," kPa"):CabReminderString20261104("pressure_suffix_imperial"," psi");
        float P(string key)=>world.GetNativeEngineParam(car,key) is {HasValue:true} v?v.Value:0f;
        string Pressure(string key,bool absolute=false)=>world.GetNativeEngineParam(car,key) is {HasValue:true} v
            ?CabPressureText20261105(v.Value,absolute,metric,suffix):"";
        var labels=CabStatsLabels20261105(steam);
        string[] values;
        if(steam)
        {
            int water=(int)P("steam-boiler-liquid-percent");
            // The phone DriverModule (401543:1130) caps the coal readout at 100%; a full firebox reads 1.01.
            int coal=Math.Min(100,(int)(P("coal-level")*100f));
            values=new[]
            {
                Pressure("brake-pipe-pressure"),Pressure("brake-cylinder-pressure"),Pressure("main-reservoir-pressure"),
                Pressure("equaliser-pressure"),Pressure("steam-boiler-pressure"),
                water.ToString(System.Globalization.CultureInfo.InvariantCulture)+"%",
                Pressure("steam-chest-pressure"),coal.ToString(System.Globalization.CultureInfo.InvariantCulture)+"%",
            };
        }
        else values=new[]
        {
            Pressure("flow",absolute:true),Pressure("brake-pipe-pressure"),Pressure("brake-cylinder-pressure"),
            Pressure("main-reservoir-pressure"),Pressure("equaliser-pressure"),
        };
        var rows=new (string,string)[labels.Length];
        for(int i=0;i<rows.Length;i++)rows[i]=(labels[i],i<values.Length?values[i]:"");
        _cabStatsRows20261105=rows;
    }

    /// <summary>Draws the panel and returns its height in density units (0 when not shown), so the custom HUD
    /// below it moves down exactly as the original UpdateHUDLayout stacks its Browsers.</summary>
    private float DrawCabStats20261105(float w,float h,float topShift=0f)
    {
        if(_sim is null||!CabHudActive||!SelectedDriverAllowsUserControl115||!CompiledHudPanelVisible83("panel-cabin-controls")||
            CabHudVehicle() is not {} car)
        {
            _cabStatsRows20261105=Array.Empty<(string,string)>();_cabStatsCar20261105=null;
            return 0f;
        }
        bool steam=_sim.GetNativeEngineType(car) is {HasValue:true} type&&type.Value==2f;
        bool metric=_shellSettings.MetricUnits;
        double now=_sim.FrameTime.Seconds;
        if(!ReferenceEquals(_cabStatsCar20261105,car)||steam!=_cabStatsSteam20261105||metric!=_cabStatsMetric20261105||
            double.IsNaN(_cabStatsNext20261105)||now>=_cabStatsNext20261105||now<_cabStatsNext20261105-1)
        {
            _cabStatsCar20261105=car;_cabStatsSteam20261105=steam;_cabStatsMetric20261105=metric;
            _cabStatsNext20261105=now+.5;
            RefreshCabStats20261105(car,steam,metric);
        }
        var (_,y0,scale)=DriverHudTransform(w,h);
        float density=2.4f*scale;
        float panelH=steam?CabStatsSteamH20261105:CabStatsDieselH20261105;
        float left=w-183f*density,top=y0+CabStatsTop20261105*density+topShift;
        DrawDriverHudPlate111((left,top,183f*density,panelH*density),density);
        float labelX=left+(steam?CabStatsSteamLabelX20261105:CabStatsDieselLabelX20261105)*density;
        float valueX=left+CabStatsValueX20261105*density;
        var rows=_cabStatsRows20261105;
        for(int i=0;i<rows.Length;i++)
        {
            float rowY=top+(CabStatsRowTop20261105+i*CabStatsRowPitch20261105)*density;
            DriverHudText(labelX,rowY,rows[i].Label,DriverHudWhite,density);
            if(rows[i].Value.Length>0)DriverHudText(valueX,rowY,rows[i].Value,DriverHudWhite,density);
        }
        return panelH;
    }
}
