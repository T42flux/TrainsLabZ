using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool _surveyorNavigationHelp93;
    private bool _surveyorNavigationHelpOwnsModal93;
    private void OpenSurveyorNavigationHelp93()
    {
#if TRAINZLAB_SURVEYOR_90S1
        if(_surveyorDiscard90)return;
        if(_surveyorDesktop90 is {} editor){editor.FocusLost();editor.EndTextEntry90();editor.SetModal(true);_surveyorNavigationHelpOwnsModal93=true;}
#endif
        _surveyorNavigationHelp93=true;
    }
    private void CloseSurveyorNavigationHelp93()
    {
        _surveyorNavigationHelp93=false;
#if TRAINZLAB_SURVEYOR_90S1
        if(_surveyorNavigationHelpOwnsModal93&&!_surveyorDiscard90)_surveyorDesktop90?.SetModal(false);
#endif
        _surveyorNavigationHelpOwnsModal93=false;
    }
    private void LayoutSurveyorNavigationHelp93(float w,float h)
    {
        if(!_surveyorNavigationHelp93)return;
        float d=MathF.Min(w/1600,h/763),width=MathF.Min(w-24*d,860*d),height=MathF.Min(h-50*d,650*d);
        float x=(w-width)/2,y=(h-height)/2;
        _shellControls.Clear();
        // The existing Surveyor host routes editor-host controls ahead of
        // world editing; a full-screen HitOnly host prevents click-through.
        DriverButton("editor-host:navigation-help-block93","",0,0,w,h,()=>{});_shellControls[^1].HitOnly=true;
        DriverButton("editor-host:navigation-help-close93","Close",x+width-36*d,y+4*d,30*d,30*d,CloseSurveyorNavigationHelp93);
        DriverButton("editor-host:navigation-help-ok93","OK",0,0,1,1,CloseSurveyorNavigationHelp93);
        ApplyNativeDialogFooterHits926(NativeDialogFooter926.AtFrame(new(x,y,width,height),d,false),"editor-host:navigation-help-ok93");
    }
    private void DrawSurveyorNavigationHelp93(float w,float h)
    {
        if(!_surveyorNavigationHelp93||_ui is null)return;
        float d=MathF.Min(w/1600,h/763),width=MathF.Min(w-24*d,860*d),height=MathF.Min(h-50*d,650*d);
        float x=(w-width)/2,y=(h-height)/2;
        NativeDialog(x,y,width,height,"Session navigation markers",d);
        NativeStandardDialogButton("editor-host:navigation-help-close93",x+width-36*d,y+4*d,30*d,96);
        _ui.BeginClip(x+20*d,y+42*d,width-40*d,height-115*d);
        _ui.AndroidText(x+24*d,y+45*d,"In session editing, select an icon, source rule and actual target,",Vector4.One,d);
        _ui.AndroidText(x+24*d,y+65*d,"place its editing anchor beside that target, then save the session.",Vector4.One,d);
        _ui.AndroidText(x+24*d,y+89*d,"During play follow the active icon and its distance; obey signals and points.",Vector4.One,d);
        float pitch=MathF.Min(47*d,(height-230*d)/9);
        for(int i=0;i<Build93UiPresentation.NavigationHelp.Length;i++)
        {
            var item=Build93UiPresentation.NavigationHelp[i];float top=y+125*d+i*pitch;
            DriverImage("hud_"+item.Key+".png",x+24*d,top,32*d,32*d);
            _ui.AndroidText(x+68*d,top,item.Label,Vector4.One,d);
            _ui.AndroidText(x+230*d,top,item.Meaning,Vector4.One,.75f*d);
        }
        _ui.EndClip();
        DrawNativeDialogFooter926(NativeDialogFooter926.AtFrame(new(x,y,width,height),d,false),"editor-host:navigation-help-ok93");
    }
    // Gameplay/root project the real current destination; paint never invents
    // an objective, completes a rule or installs a world-space hit target.
    private void DrawObjectiveNavigation93(string kind,Vector2 screen,float distanceMetres,bool active)
    {
        if(!active||_ui is null||!float.IsFinite(screen.X)||!float.IsFinite(screen.Y)||
            !Build93UiPresentation.NavigationHelp.Any(i=>i.Key==kind))return;
        float size=32*DriverDp;
        DriverImage("hud_"+kind+".png",screen.X-size/2,screen.Y-size,size,size);
        string distance=DriverNavigationDistanceText98(distanceMetres,_shellSettings.MetricUnits);
        float width=_ui.AndroidTextWidth(distance,DriverDp*.7f);
        _ui.AndroidText(screen.X-width/2,screen.Y+3*DriverDp,distance,Vector4.One,DriverDp*.7f);
    }
}
