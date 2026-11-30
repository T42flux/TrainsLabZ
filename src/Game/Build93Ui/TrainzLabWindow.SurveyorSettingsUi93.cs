#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Complete visible inventory pinned to original 19:36:43-526. A binding
    // must describe an actual backend value/range; no guessed slider ranges or
    // enabled-but-inert controls for unsupported editor behavior.
    private sealed record SurveyorSettingBinding93(Func<double> Read,Action<double> SetDraft,Action<bool> Finish,
        double Minimum,double Maximum,double Step,Func<double,string> Label);
    private readonly Dictionary<string,SurveyorSettingBinding93> _surveyorSettingBindings93=new();
    private static readonly (string Key,string Label,float Y,bool Slider)[] SurveyorSettingsRows93=
    [
        ("thumbsticks","Use thumbsticks for\nnavigation:",123,false),
        ("compass-speed","Compass speed:",159,true),
        ("fixed-track-height","Fixed track vertex height:",183,false),
        ("spline-rotation","Spline point rotation:",211,false),
        ("random-rotation","Randomly rotate new\nobjects:",239,false),
        ("context-information","Limit contextual\ninformation:",275,false),
        ("automatic-junctions","Automatic junction\nplacement:",311,false),
        ("last-used-assets","Default to last used assets:",347,false),
        ("show-compass","Show compass in 3D view:",375,false),
        ("reset-help","Reset help popups:",403,false),
        ("spline-detail","Spline editing detail:",431,true),
        ("autosave","Auto-save interval:",455,true)
    ];
    private SurveyorPreferences93? _surveyorUiPreferences93;
    private SurveyorPreferenceValues93? _surveyorUiPreferenceDraft93;
    private string _surveyorSettingsError93="";
    private (string Id, int Part, float Grip)? _surveyorSettingsSlider98;
    private const string SurveyorSettingsPrefix98="settings-surveyor93-";
    // Keep the existing UI/hit-target ID while using the factory backend's
    // canonical preference binding. A mismatched key left this row inert even
    // though its persisted preference and native Create/Connect consumer exist.
    private static string SurveyorSettingBindingKey93(string key)
        =>key=="automatic-junctions"?"automatic-junction-placement":key;

    partial void BeginSurveyorSettingsUi93()
    {
        try
        {
            var live=_surveyorDesktop90?.Preferences93;
            _surveyorUiPreferences93=live is { PersistenceError98:null }?live:
                SurveyorPreferences93.Load(Path.Combine(PlayerDataLayout98.Settings(_options.StateDir), "preferences93.json"));
            if(live is { PersistenceError98:not null })_surveyorDesktop90!.BindPreferences93(_surveyorUiPreferences93);
            _surveyorUiPreferenceDraft93=_surveyorUiPreferences93.BeginEdit();_surveyorSettingsError93="";
            _surveyorSettingBindings93["fixed-track-height"]=new(
                ()=>_surveyorUiPreferenceDraft93!.FixedTrackVertexHeight?1:0,
                value=>_surveyorUiPreferenceDraft93=_surveyorUiPreferenceDraft93! with{FixedTrackVertexHeight=value!=0},_=>{},0,1,1,value=>value!=0?"On":"Off");
            _surveyorSettingBindings93["random-rotation"]=new(
                ()=>_surveyorUiPreferenceDraft93!.RandomlyRotateNewObjects?1:0,
                value=>_surveyorUiPreferenceDraft93=_surveyorUiPreferenceDraft93! with{RandomlyRotateNewObjects=value!=0},_=>{},0,1,1,value=>value!=0?"On":"Off");
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException)
        {
            _surveyorUiPreferences93=null;_surveyorUiPreferenceDraft93=null;
            _surveyorSettingBindings93.Remove("fixed-track-height");_surveyorSettingBindings93.Remove("random-rotation");
            _surveyorSettingsError93=error.Message;
        }
    }
    partial void FinishSurveyorSettingsUi93(bool accept,ref bool success)
    {
        try
        {
            if(accept&&_surveyorUiPreferences93 is {} owner&&_surveyorUiPreferenceDraft93 is {} draft&&draft!=owner.Values)owner.Apply(draft);
            foreach(var binding in _surveyorSettingBindings93.Values)binding.Finish(accept);
            if(!accept&&_surveyorUiPreferences93 is {} previous)_surveyorUiPreferenceDraft93=previous.BeginEdit();
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
        {_settingsCommitError136="Surveyor settings: "+error.Message;success=false;}
    }
    partial void LayoutSurveyorSettingsUi93(float w,float h,ref bool handled)
    {
        handled=true;
        foreach(var row in SurveyorSettingsRows93)
        {
            var p=SettingsSourceTextPoint(w,h,610,row.Y+1);float d=p.Density;
            bool bound=_surveyorSettingBindings93.TryGetValue(SurveyorSettingBindingKey93(row.Key),out var binding);
            DriverButton(SurveyorSettingsPrefix98+row.Key,row.Label.Replace('\n',' '),
                p.X-(row.Slider?4*d:0),p.Y,(row.Slider?208:20)*d,20*d,()=>
            {
                if(binding is null)return;
                double value=row.Slider?SurveyorSliderDraftValue93(binding.Read(),binding.Minimum,binding.Maximum,binding.Step,(_shellActionPointer.X-p.X)/d):binding.Read()==0?1:0;
                if(!row.Slider&&binding.Step>0)value=binding.Minimum+Math.Round((value-binding.Minimum)/binding.Step)*binding.Step;
                binding.SetDraft(Math.Clamp(value,binding.Minimum,binding.Maximum));
            },enabled:bound,reason:bound?null:"This editor behavior is not yet bound in this source composition.");
        }
    }
    partial void DrawSurveyorSettingsUi93(float w,float h,ref bool handled)
    {
        handled=true;if(_ui is null)return;
        foreach(var row in SurveyorSettingsRows93)
        {
            bool bound=_surveyorSettingBindings93.TryGetValue(SurveyorSettingBindingKey93(row.Key),out var binding);
            var label=SettingsSourceTextPoint(w,h,418,row.Y);float d=label.Density;
            var lines=row.Label.Split('\n');for(int i=0;i<lines.Length;i++)_ui.AndroidText(label.X,label.Y+i*16*d,lines[i],bound?Vector4.One:new(.65f,.69f,.71f,1),d,1,1,0x101u);
            var p=SettingsSourceTextPoint(w,h,610,row.Y+1);
            if(!row.Slider)DriverImage(bound&&binding!.Read()!=0?"hud_settings_checkbox_on.png":"hud_settings_checkbox_off.png",p.X,p.Y,20*d,20*d,bound?Vector4.One:new(.6f,.6f,.6f,1));
            else
            {
                double value=bound?binding!.Read():0,span=bound?binding!.Maximum-binding.Minimum:0;
                float at=span>0?(float)Math.Clamp((value-binding!.Minimum)/span,0,1):0;
                DrawSurveyorSliderSkin93("settings-surveyor93-"+row.Key,p.X,p.Y,d,at,bound);
                if(bound)
                {
                    _ui.AndroidText(p.X+205*d,p.Y,binding!.Label(value),Vector4.One,d);
                }
            }
        }
        if(_surveyorSettingsError93.Length>0)
        {
            var p=SettingsSourceTextPoint(w,h,418,485);
            _ui.AndroidText(p.X,p.Y,"Surveyor settings: "+_surveyorSettingsError93,Vector4.One,p.Density*.7f);
        }
    }
    private static double SurveyorSliderDraftValue93(double current,double minimum,double maximum,double step,float local)
    {
        if(maximum<=minimum)return minimum;
        float normalized=(float)Math.Clamp((current-minimum)/(maximum-minimum),0,1);
        int part=SettingsSourceSliderPart(local,normalized);
        double next=part==0?current:part==-2?current-step:part==1?current+step:minimum+Math.Clamp(SettingsSourceSliderCoordinate(local),0,1)*(maximum-minimum);
        return QuantiseSurveyorSetting98(next,minimum,maximum,step);
    }
    private static double QuantiseSurveyorSetting98(double value,double minimum,double maximum,double step)
        => NativeSettingsSlider.Quantise((float)value,(float)minimum,(float)maximum,(float)step);
    private bool HandleSurveyorSettingsSliderPointer98(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(!_shellSettingsOpen||_settingsTab!=1)
        {
            _surveyorSettingsSlider98=null;
            return false;
        }
        if(pressed)
        {
            _surveyorSettingsSlider98=null;
            if(hit is not { Enabled:true }||!hit.Id.StartsWith(SurveyorSettingsPrefix98,StringComparison.Ordinal))
                return false;
            string key=hit.Id[SurveyorSettingsPrefix98.Length..];
            if(!SurveyorSettingsRows93.Any(row=>row.Slider&&row.Key==key)||
                !_surveyorSettingBindings93.TryGetValue(key,out var pressedBinding))return false;
            float density=hit.W/208;
            float local=(point.X-hit.X)/density-4;
            double value=pressedBinding.Read();
            float normalized=(float)((value-pressedBinding.Minimum)/(pressedBinding.Maximum-pressedBinding.Minimum));
            int part=SettingsSourceSliderPart(local,normalized);
            float grip=part==0?local-(16+168*normalized):0;
            _surveyorSettingsSlider98=(hit.Id,part,grip);
            _uiPressedControl=_uiPressActivatedControl=null;
            pressedBinding.SetDraft(SurveyorSliderDraftValue93(value,pressedBinding.Minimum,pressedBinding.Maximum,pressedBinding.Step,local));
        }
        if(_surveyorSettingsSlider98 is not { } capture)return false;
        if(!pressed&&capture.Part is not (-2 or 1))
        {
            var control=_shellControls.FirstOrDefault(candidate=>candidate.Id==capture.Id&&candidate.Enabled);
            string key=capture.Id[SurveyorSettingsPrefix98.Length..];
            if(control is null||!_surveyorSettingBindings93.TryGetValue(key,out var binding))
                _surveyorSettingsSlider98=null;
            else
            {
                float local=(point.X-control.X)/(control.W/208)-4-capture.Grip;
                double value=binding.Minimum+Math.Clamp(SettingsSourceSliderCoordinate(local),0,1)*(binding.Maximum-binding.Minimum);
                binding.SetDraft(QuantiseSurveyorSetting98(value,binding.Minimum,binding.Maximum,binding.Step));
            }
        }
        if(!down)_surveyorSettingsSlider98=null;
        _shellClickConsumed=true;
        return true;
    }
    private void DrawSurveyorSliderSkin93(string id,float x,float y,float d,float value,bool enabled)
    {
        // SAME original IScrollBar6fb3b4 resource packet as Sound/Video:
        //16px source sphere/arrows,20..180marks and clamped16..184thumb law.
        var control=_shellControls.FirstOrDefault(c=>c.Id==id);
        bool captured=_surveyorSettingsSlider98 is { } lease&&lease.Id==id;
        bool down=enabled&&(captured&&UiPointerDown||control is not null&&UiDown(control));
        int part=captured?_surveyorSettingsSlider98!.Value.Part:
            enabled&&control is not null&&ReferenceEquals(UiControlAt(UiPointer),control)?SettingsSourceSliderPart((UiPointer.X-x)/d,value):-3;
        var feedback=SettingsSourceSliderFeedback(part,down);Vector4 tint=enabled?Vector4.One:new(.6f,.6f,.6f,1);
        _ui!.Rect(x+4*d,y,192*d,16*d,new(.2f,.2f,.2f,.65f));
        for(int i=0;i<=10;i++){float grey=i/10f<value?1:.4f;_ui.Rect(x+(20+160*i/10f)*d,y,d,4*d,new(grey,grey,grey,1));}
        DriverImage(feedback.Less?"hud_settings_slider_arrowup_on_horizontal.png":"hud_settings_slider_arrowup_off_horizontal.png",x-4*d,y,16*d,16*d,tint);
        DriverImage(feedback.More?"hud_settings_slider_arrowdown_on_horizontal.png":"hud_settings_slider_arrowdown_off_horizontal.png",x+188*d,y,16*d,16*d,tint);
        DriverImage("hud_settings_slider_scrollbar.png",x+(SettingsSourceSliderThumbCentre(value)-8)*d,y,16*d,16*d,tint);
    }
}
#endif
