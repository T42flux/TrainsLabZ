using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>QuickDrive draft. Native weather enums/rates; additive port calendar.</summary>
public sealed class EnvironmentDraft92
{
    public static readonly string[] WeatherNames = { "Clear", "Cloudy", "Light rain", "Rain", "Storm", "Light snow", "Snow", "Heavy snow" };
    public static readonly string[] ModeNames = { "No change", "Slow-changing", "Fast-changing" };
    public int Kind, Mode, Minutes, Derail;
    public DateOnly Date;
    public double Rate;
    public bool WeatherChanged, CalendarChanged, RateChanged,DerailChanged;
    public EnvironmentDraft92(EnvironmentClock clock, NativeWorldSettings settings)
    {
        Kind=Math.Clamp(settings.WeatherKind,0,7);Mode=Math.Clamp(settings.WeatherMode,0,2);
        Minutes=(int)(clock.TimeOfDayHours*60)%1440;Date=clock.WorldDate;Rate=clock.Rate;
        Derail=Math.Clamp(settings.DerailLevel,0,2);
    }
    public void ShiftTime(int minutes) { Minutes=((Minutes+minutes)%1440+1440)%1440;CalendarChanged=true; }
    public void ShiftDate(int part,int delta)
    {
        int year=Date.Year,month=Date.Month,day=Date.Day;
        if(part==0) Date=Date.AddDays(Math.Clamp(delta,-Date.DayNumber,DateOnly.MaxValue.DayNumber-Date.DayNumber));
        else
        {
            if(part==1) month=Math.Clamp(month+delta,1,12);else year=Math.Clamp(year+delta,1,9999);
            Date=new(year,month,Math.Min(day,DateTime.DaysInMonth(year,month)));
        }
        CalendarChanged=true;
    }
}

public sealed partial class TrainzLabWindow
{
    private EnvironmentDraft92? _environmentDraft92;
    private static readonly string[] QuickDriveTabs92 = { "Control Type", "Consists", "New train", "Drivers", "Commands", "Environment" }; // build97: original labels
    private static int QuickDriveVisualRow921(int tab)=>tab==0?0:tab==5?1:tab+1;
    private string? _environmentEditor921,_environmentSlider921;
    private bool DismissQuickDriveEnvironmentEditor98()
    {
        if (!_quickDriveOpen || _quickDriveMinimized || _quickDriveTab!=5 || _environmentEditor921 is null)
            return false;
        if(_environmentEditor921=="time")CloseEnvironmentTime98(false); // Build 98: the value popup's cancel
        _environmentEditor921=_environmentSlider921=null;
        return true;
    }
    private void BeginEnvironmentDraft92()
    { ResetQuickDriveDateInput98();_environmentEditor921=_environmentSlider921=null;if(_sim is {} sim)_environmentDraft92=new(_environment,sim.WorldSettings); }
    private void ApplyEnvironmentCalendar92()
    {
        if(_environmentDraft92 is not {} draft||_sim is null)return;
        _environment.SetDate(draft.Date);
        SetEnvironmentTimeOfDay(draft.Minutes/60d,"QuickDrive Environment");
        draft.CalendarChanged=false;_sessionDirty=true;
    }
    private void CommitEnvironmentDraft92()
    {
        if(_environmentDraft92 is not {} draft||_sim is not {} sim)return;
        if(draft.CalendarChanged)ApplyEnvironmentCalendar92();
        if(draft.WeatherChanged){sim.WorldSettings.SetWeather(draft.Kind,draft.Mode);_sessionDirty=true;}
        if(draft.RateChanged)
        {
            int index=Array.IndexOf(EnvironmentClock.NativeRateMultipliers,draft.Rate);
            if(index>=0){sim.WorldSettings.SetRate(index);_environment.Rate=draft.Rate;_sessionDirty=true;}
        }
        if(draft.DerailChanged&&!_compiledDerailModeLocked83){sim.WorldSettings.DerailLevel=draft.Derail;_sessionDirty=true;}
    }
    private int EnvironmentSliderValue921(string id)=>_environmentDraft92 is not {} d?0:id switch
    {"weather"=>d.Kind,"mode"=>d.Mode,"derail"=>d.Derail,_=>Math.Clamp(Array.IndexOf(EnvironmentClock.NativeRateMultipliers,d.Rate),0,3)};
    private static int EnvironmentSliderMaximum921(string id)=>id=="weather"?7:id=="rate"?3:2;
    private void SetEnvironmentSlider921(string id,int value)
    {
        if(_environmentDraft92 is not {} d)return;value=Math.Clamp(value,0,EnvironmentSliderMaximum921(id));
        switch(id)
        {
            case "weather":d.Kind=value;d.WeatherChanged=true;break;
            case "mode":d.Mode=value;d.WeatherChanged=true;break;
            case "rate":d.Rate=1<<value;d.RateChanged=true;break;
            case "derail":if(!_compiledDerailModeLocked83){d.Derail=value;d.DerailChanged=true;}break;
        }
    }
    // fix4: the other QuickDrive pages draw at 2.4 per original UI unit (lists, scrollbars, checkboxes); this page
    // used 1.6, so its sliders, arrows and knobs were two-thirds size and hard to hit on a phone.
    private const float EnvironmentSliderDensity92F4=2.4f;
    private void EnvironmentSliderFromPointer921(string id,Vector2 point)
    {
        var(x,_,s)=QuickDriveBounds(ShellUiW,ShellUiH);float density=EnvironmentSliderDensity92F4*s,left=x+460*s;
        float t=Math.Clamp((point.X-left-20*density)/(160*density),0,1);
        SetEnvironmentSlider921(id,(int)MathF.Round(t*EnvironmentSliderMaximum921(id)));
    }
    private bool HandleEnvironmentPointer921(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        bool active=_quickDriveOpen&&!_quickDriveMinimized&&_quickDriveTab==5&&!_quickDriveTipOpen&&
            !QuickDriveNestedOpen111&&!DriverConfirmOpen&&!_driverSaveNameOpen&&!_shellSettingsOpen&&_shellFocus&&_environmentEditor921 is null;
        if(!active||_pointerRouter.Cancelled){_environmentSlider921=null;return false;}
        if(pressed&&hit is{Enabled:true}&&hit.Id.StartsWith("env-track-"))
        {_environmentSlider921=hit.Id[10..];_uiPressedControl=_uiPressActivatedControl=null;}
        if(_environmentSlider921 is not {} id)return false;
        EnvironmentSliderFromPointer921(id,point);_shellClickConsumed=true;
        if(!down)_environmentSlider921=null;return true;
    }
    private void LayoutQuickDriveEnvironment92(float x,float y,float s)
    {
        if(_environmentDraft92 is null)BeginEnvironmentDraft92();
        if(_environmentDraft92 is not {} d)return;
        void Button(string id,string text,float px,float py,float width,float height,Action click,bool enabled=true)
        {
            DriverButton("env-"+id,text,x+px*s,y+py*s,width*s,height*s,click,enabled:enabled);
            _shellControls[^1].HitOnly=true;
        }
        if(_environmentEditor921=="time"){LayoutEnvironmentTime98(d);return;} // Build 98: original value popup
        if(_environmentEditor921 is {} editor)
        {
            // Native-theme picker overlay; no flat white +/- boxes on the page.
            _shellControls.RemoveAll(c=>c.Id.StartsWith("env-"));
            int count=editor=="time"?2:3;
            for(int i=0;i<count;i++)
            {
                int part=i;float xx=count==2?500+i*300:480+i*245;
                Button("picker-less-"+i,"",xx,662,78,80,()=>{if(editor=="time")d.ShiftTime(part==0?-60:-1);else d.ShiftDate(part,-1);});
                Button("picker-more-"+i,"",xx+166,662,78,80,()=>{if(editor=="time")d.ShiftTime(part==0?60:1);else d.ShiftDate(part,1);});
            }
            Button("picker-close","",1150,512,74,74,()=>_environmentEditor921=null);
            Button("picker-ok","",1100,780,84,84,()=>_environmentEditor921=null);return;
        }
        if(_qdDate96.CalendarOpen){LayoutQuickDriveDate96(x,y,s,d);return;} // build96: the open calendar takes the page's input
        foreach(var row in new[]{(Id:"weather",Y:210f),(Id:"mode",Y:360f),(Id:"rate",Y:830f),(Id:"derail",Y:980f)})
        {
            string id=row.Id;bool enabled=id!="derail"||!_compiledDerailModeLocked83;
            Button(id+"-less","",436,row.Y-36,66,72,()=>SetEnvironmentSlider921(id,EnvironmentSliderValue921(id)-1),enabled);
            Button(id+"-more","",898,row.Y-36,66,72,()=>SetEnvironmentSlider921(id,EnvironmentSliderValue921(id)+1),enabled);
            Button("track-"+id,"",502,row.Y-36,396,72,()=>EnvironmentSliderFromPointer921(id,_shellActionPointer),enabled);
        }
        Button("time","World time",460,484,240,80,()=>OpenEnvironmentTime98(d));
        Button("apply-time","Apply new time",740,480,470,88,ApplyEnvironmentCalendar92);
        LayoutQuickDriveDate96(x,y,s,d); // build96: Surveyor date control
        Button("season-less","",1176,626,76,56,()=>d.ShiftDate(1,-3));
        Button("season-more","",1176,686,76,56,()=>d.ShiftDate(1,3));
    }
    private void DrawQuickDriveEnvironment92(float x,float y,float s)
    {
        if(_environmentDraft92 is not {} d)return;
        void Text(float xx,float yy,string text)=>QuickDriveNativeText(x+xx*s,y+yy*s,text,ShellInk,s);
        Text(440,145,"Weather type:");Text(440,295,"Weather mode:");Text(440,445,"World time:");
        Text(440,595,"Date:");Text(440,765,"Game time rate:");Text(440,915,"Derailment mode:");
        foreach(var row in new[]{(Id:"weather",Y:210f),(Id:"mode",Y:360f),(Id:"rate",Y:830f),(Id:"derail",Y:980f)})
        {
            float density=EnvironmentSliderDensity92F4*s,left=x+460*s,cy=y+row.Y*s,t=(float)EnvironmentSliderValue921(row.Id)/EnvironmentSliderMaximum921(row.Id);
            _ui!.Rect(left+4*density,cy-8*density,192*density,16*density,new Vector4(.2f,.2f,.2f,.65f));
            UiControl? less=_shellControls.FirstOrDefault(c=>c.Id=="env-"+row.Id+"-less"),more=_shellControls.FirstOrDefault(c=>c.Id=="env-"+row.Id+"-more");
            bool downLess=less is not null&&(UiDown(less)||UiHover(less)),downMore=more is not null&&(UiDown(more)||UiHover(more));
            DriverImage(downLess?"hud_settings_slider_arrowup_on_horizontal.png":"hud_settings_slider_arrowup_off_horizontal.png",left-4*density,cy-8*density,16*density,16*density);
            DriverImage(downMore?"hud_settings_slider_arrowdown_on_horizontal.png":"hud_settings_slider_arrowdown_off_horizontal.png",left+188*density,cy-8*density,16*density,16*density);
            DriverImage("hud_settings_slider_scrollbar.png",left+(20+160*t-8)*density,cy-8*density,16*density,16*density);
            string value=row.Id switch{"weather"=>EnvironmentDraft92.WeatherNames[d.Kind],"mode"=>EnvironmentDraft92.ModeNames[d.Mode],"rate"=>d.Rate.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+"x",_=>d.Derail==0?"None":d.Derail==1?"Arcade":"Realistic"};
            Text(985,row.Y-18,value);
        }
        QuickDriveWell(x+460*s,y+484*s,240*s,80*s,s);Text(480,511,$"{d.Minutes/60:00}:{d.Minutes%60:00}");
        Text(760,511,"Apply new time");_ui!.Rect(x+760*s,y+549*s,_ui.AndroidTextWidth("Apply new time",2.4f*s),MathF.Max(1,2*s),ShellInk);
        string season=d.Date.Month is 12 or 1 or 2?"Winter":d.Date.Month<=5?"Spring":d.Date.Month<=8?"Summer":"Autumn";
        Text(985,671,season);
        // Build 98: the season arrows use their on art while hovered or held, as the slider arrows above do.
        UiControl? seasonLess=_shellControls.FirstOrDefault(c=>c.Id=="env-season-less"),seasonMore=_shellControls.FirstOrDefault(c=>c.Id=="env-season-more");
        bool seasonUp=seasonLess is not null&&(UiDown(seasonLess)||UiHover(seasonLess)),seasonDown=seasonMore is not null&&(UiDown(seasonMore)||UiHover(seasonMore));
        DriverImage(seasonUp?"hud_settings_slider_arrowup_on.png":"hud_settings_slider_arrowup_off.png",x+1188*s,y+630*s,52*s,52*s);
        DriverImage(seasonDown?"hud_settings_slider_arrowdown_on.png":"hud_settings_slider_arrowdown_off.png",x+1188*s,y+688*s,52*s,52*s);
        DrawQuickDriveDate96(x,y,s,d); // build96: Surveyor date control (calendar drawn over the rows below)
        if(_environmentEditor921=="time"){DrawEnvironmentTime98(d);return;} // Build 98: original value popup
        if(_environmentEditor921 is {} editor)
        {
            float px=x+460*s,py=y+510*s;NativeDialog(px,py,780*s,370*s,editor=="time"?"World time":"Date",1.4f*s);
            int count=editor=="time"?2:3;
            for(int i=0;i<count;i++)
            {
                float xx=count==2?500+i*300:480+i*245;string caption=editor=="time"?(i==0?"Hour":"Minute"):i==0?"Day":i==1?"Month":"Year";
                string value=editor=="time"?(i==0?d.Minutes/60:d.Minutes%60).ToString("00"):i==0?d.Date.Day.ToString("00"):i==1?d.Date.Month.ToString("00"):d.Date.Year.ToString("0000");
                Text(xx,612,caption);QuickDriveWell(x+(xx+82)*s,y+662*s,80*s,80*s,s);Text(xx+(i==2&&count==3?86:96),689,value);
                DriverImage("hud_settings_slider_arrowup_off_horizontal.png",x+(xx+7)*s,y+670*s,64*s,64*s);DriverImage("hud_settings_slider_arrowdown_off_horizontal.png",x+(xx+173)*s,y+670*s,64*s,64*s);
            }
            DrawUiAtlasButton("env-picker-close",x+1158*s,y+520*s,58*s,100);NativeStandardDialogButton("env-picker-ok",x+1108*s,y+788*s,68*s,64);
        }
    }
}
