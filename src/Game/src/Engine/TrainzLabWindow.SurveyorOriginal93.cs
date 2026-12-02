#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

/// <summary>build93 Surveyor layout rebuild, window side: the original mobile
/// Surveyor menu bar (Main menu, Driver / Edit Session / Filter / Wireframe icons,
/// Undo / Redo, help), the original move/rotate pads (existing two-stick input
/// placed at the original positions) and the painter for the original panels.</summary>
public sealed partial class TrainzLabWindow
{
    private bool _svMenuOpen93;
    private float SurveyorOriginalDensity93(float width)=>2.4f*MobileUiMetricWidth87(width)/3020f;
    private bool SurveyorOriginalActive93=>_shellState==ShellStateKind.Surveyor&&_surveyorDesktop90 is{OriginalMode93:true}&&!_surveyorDiscard90;
    private static readonly (string Id,string Label)[] SurveyorMenuItems93=
    {
        // build96: the original mobile Surveyor Main menu (reference Surveyor-reference/Main-Menu), then the port's own pages.
        ("options","Options..."),("achievements","Achievements..."),("newroute","New Route"),("save","Save"),("saveas","Save As..."),("minimap","Mini Map"),
        ("find","Find Object..."),("editroute","Edit Route..."),("session","Edit Session..."),("environment","Edit Environment..."),
        // Build 98 (user, 28 Nov): the original menu ends with Exit Surveyor (IMG_20261020_203420); the port's own
        // Session tools, Placed trains and Debug Settings entries are removed.
        ("quit","Exit Surveyor"),
    };
    // Original pad centres/radius in original UI units (measured on the 3200x1440 reference, density 2.4).
    private static readonly Vector2 SurveyorMovePad93=new(80,160),SurveyorRotatePad93=new(80,256);
    private const float SurveyorPadRadius93=29;

    private void LayoutSurveyorOriginalHost93(SurveyorEditorDesktop desktop,float width,float height)
    {
        float d=SurveyorOriginalDensity93(width);
        BindSurveyorDesktop96(desktop);
        if(desktop.TrackNames93 is null&&_scene is not null)
            desktop.TrackNames93=_scene.Assets.SplineAssets.ToDictionary(p=>p.Key,p=>string.IsNullOrWhiteSpace(p.Value.Username)&&p.Value.Meshes.Count>0?Path.GetFileNameWithoutExtension(p.Value.Meshes[0].File):p.Value.Username??"",StringComparer.Ordinal); // build97-fix10: unnamed (e.g. -1:100966) by its mesh
        desktop.ThumbnailAvailable94??=SurveyorThumbAvailable94;
        desktop.TrainIcon97f10??=SurveyorTrainIcon97f10; // build97-fix10: original Trains list icons
        void Host(string id,float x,float y,float w,float h,Action action,bool enabled=true)
            =>AddControl(new UiControl{Id="editor-host:"+id,Text="",X=x*d,Y=y*d,W=w*d,H=h*d,HitOnly=true,Enabled=enabled,OnClick=action});
        if(!desktop.OriginalMode93)
        {
            // Legacy port panel opened from the Main menu: one way back.
            AddControl(new UiControl{Id="editor-host:sv93-legacy-back",Text="Back to Surveyor",X=width-230,Y=height-60,W=210,H=42,OnClick=desktop.CloseLegacyPanel93});
            return;
        }
        // Menu bar band blocks world clicks; individual items sit above it.
        Host("sv93-bar",0,0,width/d,36,()=>{});
        Host("sv93-menu",10,6,118,25,()=>_svMenuOpen93=!_svMenuOpen93);
        Host("sv93-driver",145,6,24,24,StartDriverFromSurveyor96,_surveyorEditor90 is{HasFault:false,InStroke:false}&&!_svDriverPending96); // build96 F2: save, publish, drive
        Host("sv93-session",187,6,24,24,()=>{_svMenuOpen93=false;OpenSurveyorProfile98();});
        Host("sv93-filter",229,6,24,24,()=>{_svMenuOpen93=false;desktop.ToggleKeywordPane98();});
        Host("sv93-wire",280,6,24,24,()=>_wireframe=!_wireframe);
        Host("sv93-undo",330,4,70,28,()=>{try{desktop.Undo();}catch(Exception error)when(SurveyorInputFailure90(error)){_shellMessage="Undo refused: "+error.Message;}},_surveyorEditor90 is{CanUndo:true,InStroke:false});
        Host("sv93-redo",410,4,70,28,()=>{try{desktop.Redo();}catch(Exception error)when(SurveyorInputFailure90(error)){_shellMessage="Redo refused: "+error.Message;}},_surveyorEditor90 is{CanRedo:true,InStroke:false});
        Host("sv93-help",width/d-47,5,26,26,()=>OpenSurveyorDialog96("HelpDlg",null));
        // build97-fix4: the original shows this tab only for a minimized Environment window; it restores it.
        if(MinimizedSurveyorEnvironment97f4 is not null)
            Host("sv96-environment",width/d-47-150,5,140,26,()=>{_svMenuOpen93=false;RestoreSurveyorEnvironment97f4();});
        // Build 98: the minimized Mini Map's tab, left of the Environment tab.
        if(MinimizedSurveyorMiniMap98 is not null)
            Host("sv98-minimap",width/d-47-150-(MinimizedSurveyorEnvironment97f4 is not null?150:0),5,140,26,
                ()=>{_svMenuOpen93=false;RestoreSurveyorMiniMap98();});
        if(_svMenuOpen93)
        {
            for(int i=0;i<SurveyorMenuItems93.Length;i++)
            {
                var item=SurveyorMenuItems93[i];
                Host("sv93-menu:"+item.Id,10,SvMenuRowY97f10(i),160,SvMenuRow97f10,()=>{_svMenuOpen93=false;RunSurveyorMenu93(desktop,item.Id);}, // build97-fix10
                    item.Id!="save"||_surveyorEditor90 is{InStroke:false,HasFault:false});
            }
        }
    }
    private void RunSurveyorMenu93(SurveyorEditorDesktop desktop,string id)
    {
        switch(id)
        {
            case "save":SaveSurveyorCopy90();break;
            case "options":OpenNativeSettings();break;
            case "achievements":OpenSourceAchievements78();break;
            case "newroute":OpenSurveyorDialog96("NewMap",null);break;
            case "saveas":OpenSurveyorDialog96("SaveAs",null);break;
            case "minimap":OpenOrRestoreSurveyorMiniMap98();break; // Build 98: restores a minimized Mini Map
            case "find":OpenSurveyorDialog96("FindObject",null);break;
            case "editroute":OpenSurveyorDialog96("EditMap",null);break;
            case "environment":OpenOrRestoreSurveyorEnvironment97f4();break; // build97-fix4
            case "files":desktop.OpenLegacyPanel93("Files");break;
            case "session":OpenSurveyorProfile98();break;
            case "session-tools":desktop.OpenLegacyPanel93("Authoring");break;
            case "placed-trains":desktop.OpenLegacyPanel93("Trains");break;
            case "debug-settings":OpenPortSettings922();break;
            case "boards":desktop.OpenLegacyPanel93("Boards");break;
            case "layers":desktop.OpenLegacyPanel93("Layers");break;
            case "quit":RequestCloseSurveyor90();break;
        }
    }

    private void DrawSurveyorOriginal93(float w,float h)
    {
        if(_ui is null||_surveyorDesktop90 is not{}desktop)return;
        float d=SurveyorOriginalDensity93(w);
        Renderer.SurveyorGrid94=desktop.OriginalMode93&&desktop.TerrainGrid94;
        if(!desktop.OriginalMode93)
        {
            // Legacy panel title so the port panel is clearly a sub-page.
            _ui.Rect(0,0,w,36*d,new Vector4(.02f,.04f,.06f,.92f));
            _ui.AndroidText(12*d,9*d,"Surveyor - "+desktop.LegacyPanelTitle93,Vector4.One,d*.85f);
            return;
        }
        DrawJunctionOverlayHud();
        DrawSurveyorOverlays96(desktop,d); // build96: rulers, cameras, selections, curve radius (under the panels)
        if(desktop.KeywordPane98)EnsureSurveyorBookmarkArt98(); // Build 98: original bookmark art in the search pane
        foreach (var visual in desktop.OriginalVisuals93) DrawSurveyorVisual93(visual, desktop.UiDensity93);
        // Original menu bar.
        NativeAuthoredMenuBar(w,d);
        var menu=_shellControls.FirstOrDefault(c=>c.Id=="editor-host:sv93-menu");
        bool menuActive=!_svMenuOpen93&&menu is not null&&UiHover(menu); // Build 98: normal look while open (original)
        NativeAuthoredMenuButton(d,menuActive);
        DrawBrowserMenuLabel(w,menuActive,d);
        void Icon(string id,string off,string on,float x)
        {
            var c=_shellControls.FirstOrDefault(v=>v.Id=="editor-host:"+id);
            bool hover=c is not null&&c.Enabled&&(UiHover(c)||UiDown(c));
            DriverImage(hover&&Art(on) is not null?on:off,x*d,6*d,24*d,24*d,c is{Enabled:false}?new Vector4(.55f,.55f,.6f,1):null);
        }
        Icon("sv93-driver","hud_sv93_f2_off.png","hud_sv93_f2_on.png",145);
        Icon("sv93-session","hud_sv93_edit_sesh_off.png","hud_sv93_edit_sesh_on.png",187);
        var filter = _shellControls.FirstOrDefault(control => control.Id == "editor-host:sv93-filter");
        var filterState = filter is null ? default : UiButtonFeedback(filter, desktop.KeywordPane98);
        const string openFilter = "profile-rules/surveyor-filter-open.png";
        EnsureSurveyorRuleImage98(openFilter);
        string filterArt = filterState.Pressed || filterState.Selected ? openFilter :
            filterState.Hovered ? "hud_sv93_filter_icon2.png" : "hud_sv93_filter_icon1.png";
        DriverImage(filterArt,229*d,6*d,24*d,24*d);
        RecordUiButtonPaint(filter,filterState,filterArt);
        Icon("sv93-wire",_wireframe?"hud_sv93_wireframe_but_on.png":"hud_sv93_wireframe_but_off.png","hud_sv93_wireframe_but_on.png",280);
        bool canUndo=_surveyorEditor90 is{CanUndo:true,InStroke:false},canRedo=_surveyorEditor90 is{CanRedo:true,InStroke:false};
        Vector4 ink=Vector4.One,grey=new(.45f,.5f,.55f,1);
        _ui.AndroidText(336*d,9*d,"Undo",canUndo?ink:grey,d);
        if(Art(canUndo?"hud_sv93_undoredo_arrow_on.png":"hud_sv93_undoredo_arrow_off.png") is{}undoArrow)
            _ui.Image(undoArrow,376*d,6*d,24*d,24*d,canUndo?Vector4.One:new Vector4(1,1,1,.45f));
        if(Art(canRedo?"hud_sv93_undoredo_arrow_on.png":"hud_sv93_undoredo_arrow_off.png") is{}redoArrow)
            _ui.ImageRotated(redoArrow,412*d,6*d,24*d,24*d,MathF.PI,canRedo?Vector4.One:new Vector4(1,1,1,.45f));
        _ui.AndroidText(440*d,9*d,"Redo",canRedo?ink:grey,d);
        DriverImage("hud_native_help6261_frame0.png",w-47*d,5*d,26*d,26*d);
        DrawSurveyorEnvironmentButton96(w,d);
        DrawSurveyorMiniMapTab98(d); // Build 98: the minimized Mini Map's tab
        if(_svMenuOpen93)
        {
            float mh=SvMenuHeight97f10(SurveyorMenuItems93.Length); // build97-fix10: original dropdown metrics
            NativeMenu(10*d,36*d,160*d,mh*d,d); // Build 98: original dropdown width (IMG_20261020_203420)
            for(int i=0;i<SurveyorMenuItems93.Length;i++)
            {
                var c=_shellControls.FirstOrDefault(v=>v.Id=="editor-host:sv93-menu:"+SurveyorMenuItems93[i].Id);
                bool hover=c is not null&&c.Enabled&&UiHover(c);
                float ry97f10=SvMenuRowY97f10(i);
                if(hover)_ui.Rect(12*d,ry97f10*d,156*d,SvMenuRow97f10*d,new Vector4(.33f,.53f,.62f,1));
                _ui.AndroidText(22*d,(ry97f10+(SvMenuRow97f10-14f*.97f)/2)*d,SurveyorMenuItems93[i].Label,c is{Enabled:false}?grey:ink,d*.97f);
                if(SvMenuSeparatorAfter97f10(i))_ui.Rect(14*d,(ry97f10+SvMenuRow97f10+SvMenuGap97f10/2)*d,152*d,MathF.Max(1,d*.8f),new Vector4(.08f,.16f,.19f,1)); // build97-fix10: Driver dropdown separator
            }
        }
        if (!_surveyorDiscard90 && !SurveyorPanelCovered98 && desktop.HeldDialFeedback98 is { } dial)
            DrawSurveyorHeldDial98(dial.X, dial.Y, dial.Radians, desktop.UiDensity93);
        if(_surveyorDiscard90){DrawSurveyorOriginalPads93();DrawSurveyorExit98(w,h);}
        else if(_svDialog96 is not null)
        {
            DrawSurveyorOriginalPads93();
            DrawSurveyorAnalog98();
            DrawSurveyorDialog96(w,h);
            if (_svDialog96 is { Lighting97f11: not null } dialog &&
                _svDialogDrag96 is "knob:FRED" or "knob:FGRE" or "knob:FBLU" &&
                _svDialogHits96.TryGetValue(_svDialogDrag96, out var held))
            {
                float value = dialog.Values.GetValueOrDefault(_svDialogDrag96[5..], 0f);
                var rect = held.Box;
                DrawSurveyorHeldDial98(rect.X + rect.Z / 2, rect.Y + rect.W / 2,
                    MathF.PI + (.1f + value * (.9f - .1f)) * 6.28f, dialog.K);
            }
        }
    }

    private void DrawSurveyorHeldDial98(float centerX, float centerY, float angle, float density)
    {
        if (_ui is null || Art("hud_touch-interface.png") is not { } atlas) return;
        // ANG1 IDial 0x68c014 queues skin 30501:12021, slot 3. Its rotated
        // atlas slice spans a fixed 192 logical units around the held dial.
        float radius = 96f * density;
        var center = new Vector2(centerX, centerY);
        var right = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
        var down = new Vector2(-right.Y, right.X);
        _ui.ImageQuadUv97f10(atlas, center - right - down, center + right - down,
            center + right + down, center - right + down,
            160f / atlas.Width, 128f / atlas.Height, 256f / atlas.Width, 223f / atlas.Height, Vector4.One);
    }

    private void DrawSurveyorButton98(SurveyorOriginalVisual93 visual, float density)
    {
        var control = _shellControls.FirstOrDefault(candidate => candidate.Id == visual.Text);
        var state = control is null || SurveyorPanelCovered98
            ? new NativeUiButtonFeedback(visual.Enabled, 0, visual.On)
            : UiButtonFeedback(control, visual.On);
        float x = visual.X, y = visual.Y, w = visual.W, h = visual.H;
        if (visual.Kind == "sv98-text-button")
        {
            // Build 98: DlgSearchPanelMobile CLER/SAVF use texture 6291 (Surveyor/GUI/wide_but_off/on.tga).
            string wide98 = state.Highlighted ? "hud_sv93_wide_but_on.png" : "hud_sv93_wide_but_off.png";
            DriverImage(wide98,x,y,w,h);
            RecordUiButtonPaint(control, state, wide98);
            return;
        }
        if (visual.Kind == "sv98-filter-indicator")
        {
            string filterArt = state.Pressed || state.Selected ? "hud_sv93_list_filtered_down.png" :
                state.Hovered ? "hud_sv93_list_filtered_over.png" : "hud_sv93_list_filtered.png";
            DriverImage(filterArt, x, y, w, h);
            RecordUiButtonPaint(control, state, filterArt);
            return;
        }
        var art = visual.Image!;
        string[] frames98 = art.Split('|');
        var feedback = NativeUiRadioFeedback.Evaluate(state.Enabled, state.Selected, state.Pointer, true);
        // Build 98: an optional third frame is the pressed art (Surveyor/GUI/bookmark_but_down.tga).
        string frame = frames98.Length > 2 && state.Pressed ? frames98[2] : feedback.BaseFrame == 1 ? frames98[1] : frames98[0];
        var tint = new Vector4(feedback.Grey, feedback.Grey, feedback.Grey, 1);
        if (feedback.BaseAdditive && Art(frame) is { } disabled)
            _ui!.ImageAdditive(disabled, x, y, w, h, tint);
        else DriverImage(frame, x, y, w, h, tint);
        if (feedback.HoverFrame && Art("hud_sv93_buttonglow.png") is { } glow)
            _ui!.ImageAdditive(glow, x, y, w, h, Vector4.One);
        RecordUiButtonPaint(control, state, frame);
    }

    private void DrawSurveyorVisual93(SurveyorOriginalVisual93 v,float d)
    {
        var ui=_ui!;var tint=v.Enabled?Vector4.One:new Vector4(.45f,.45f,.5f,1);
        Vector4 Colour(uint rgba)=>new(((rgba>>24)&255)/255f,((rgba>>16)&255)/255f,((rgba>>8)&255)/255f,(rgba&255)/255f);
        switch(v.Kind)
        {
            case "panel":
            {
                if(Art("hud_sv93_panel_128.png") is{}panel)ui.Image(panel,v.X,v.Y,v.W,v.H,Vector4.One);
                else ui.Rect(v.X,v.Y,v.W,v.H,new Vector4(.21f,.35f,.42f,1));
                DrawSurveyorPanelBorder98(v.X,v.Y,v.W,v.H,d); // Build 98: original border_*.tga at the edge
                break;
            }
            case "sv350-scroll-up":
            case "sv350-scroll-down":
                DrawSurveyorScrollArrow350(v.Text, v.X, v.Y, v.W, v.H, v.Kind == "sv350-scroll-up", SurveyorPanelCovered98);
                break;
            case "sv98-radio":
            case "sv98-filter-indicator":
            case "sv98-text-button":
                DrawSurveyorButton98(v, d);
                break;
            case "displacement-preview":
                if (_surveyorDesktop90?.CurrentDisplacement96?.Original98 is { } displacement)
                {
                    try
                    {
                        displacement.ReadIntensity(); // Authenticate the same pixels the stamp reads.
                        ui.Image(ui.Load(displacement.TexturePath), v.X, v.Y, v.W, v.H, Vector4.One);
                    }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException) { }
                }
                break;
            case "image" when v.Image is not null && v.Text.StartsWith("sv96-cycle-", StringComparison.Ordinal):
            {
                // Build 98: the selector arrows show their on art (Surveyor/GUI arrow_on.tga) while hovered or held.
                var arrow = SurveyorPanelCovered98 ? null : _shellControls.FirstOrDefault(c => c.Id == v.Text);
                bool lit = arrow is { Enabled: true } && (UiHover(arrow) || UiDown(arrow));
                DriverImage(lit ? v.Image.Replace("_off.png", "_on.png", StringComparison.Ordinal) : v.Image, v.X, v.Y, v.W, v.H, tint);
                break;
            }
            case "image":
                if (v.Image?.StartsWith("profile-rules/", StringComparison.Ordinal) == true)
                    EnsureSurveyorRuleImage98(v.Image);
                if(v.Image is not null&&(OriginalSurveyorDialAsset97f11(v.Image)??Art(v.Image)??SurveyorThumb94(v.Image)??SurveyorPreview96(v.Image)) is{}image)
                {
                    var c=Colour(v.Rgba);
                    ui.Image(image,v.X,v.Y,v.W,v.H,new Vector4(tint.X*c.X,tint.Y*c.Y,tint.Z*c.Z,c.W));
                }
                break;
            case "disabled-radio":
                // ANG1 IRadio::Draw (0x69b364) renders slot zero at RGB .2
                // and alpha 1 with source-alpha/one blending when disabled.
                if (v.Image is not null && Art(v.Image) is { } disabledRadio)
                    ui.ImageAdditive(disabledRadio, v.X, v.Y, v.W, v.H, new Vector4(.2f, .2f, .2f, 1f));
                break;
            case "dial-face":
            {
                var center = new Vector2(v.X + v.W / 2, v.Y + v.H / 2);
                float radius = MathF.Min(v.W, v.H) / 2;
                Disc97f10(center + new Vector2(0, d), radius, new Vector4(.07f, .10f, .12f, 1));
                Disc97f10(center, radius - d, new Vector4(.29f, .33f, .35f, 1));
                Disc97f10(center + new Vector2(0, d), radius - 3*d, new Vector4(.17f, .20f, .22f, 1));
                break;
            }
            case "rotimage":
                if(v.Image is not null&&(OriginalSurveyorDialAsset97f11(v.Image)??Art(v.Image)) is{}knob)ui.ImageRotated(knob,v.X,v.Y,v.W,v.H,v.Angle,tint);
                break;
            case "rect":ui.Rect(v.X,v.Y,v.W,v.H,Colour(v.Rgba));break;
            case "well98":NativeWell(v.X,v.Y,v.W,v.H,d);break; // Build 98: original background-well value field
            case "labelc98": // Build 98: original statics are centred and not clipped (Paint "direction" overflows its box)
            {
                if(v.Text.Length==0)break;
                float scale=v.Angle>0?v.Angle*d:MathF.Min(d*.95f,v.H/16f*.95f);
                var colour=v.Enabled?Colour(v.Rgba):new Vector4(.55f,.6f,.65f,1);
                float width=ui.AndroidTextWidth(v.Text,scale);
                ui.AndroidText(v.X+(v.W-width)/2,v.Y+(v.H-14*scale)/2,v.Text,colour,scale);
                break;
            }
            case "textfit98": // Build 98: port button labels shrink to fit their face instead of running over its rim
            {
                if(v.Text.Length==0)break;
                float scale=MathF.Min(d*.95f,v.H/16f*.95f);
                float width=ui.AndroidTextWidth(v.Text,scale);
                if(width>v.W&&width>0){scale*=v.W/width;width=ui.AndroidTextWidth(v.Text,scale);}
                var colour=v.Enabled?Colour(v.Rgba):new Vector4(.55f,.6f,.65f,1);
                ui.AndroidText(v.X+(v.W-width)/2,v.Y+(v.H-14*scale)/2,v.Text,colour,scale);
                break;
            }
            case "scroll-rail":ui.Rect(v.X,v.Y,v.W,v.H,new Vector4(.2f,.2f,.2f,.65f));break;
            case "list-clip":ui.BeginClip(v.X,v.Y,v.W,v.H);break;
            case "list-clip-end":ui.EndClip();break;
            case "text-ellipsis98": // Build 98: asset-list names end with "..." as on the original
                DrawSurveyorEllipsisText98(v,d);
                break;
            case "text":
            case "textc":
            {
                if(v.Text.Length==0)break;
                float scale=v.Angle>0?v.Angle*d:MathF.Min(d*.95f,v.H/16f*.95f); // build97-fix10: explicit text scale
                var colour=v.Enabled?Colour(v.Rgba):new Vector4(.55f,.6f,.65f,1);
                float width=ui.AndroidTextWidth(v.Text,scale);
                float x=v.Kind=="textc"?v.X+(v.W-width)/2:v.X;
                ui.BeginClip(v.X,v.Y,v.W,v.H);
                try{ui.AndroidText(x,v.Y+(v.H-14*scale)/2,v.Text,colour,scale);}finally{ui.EndClip();}
                break;
            }
        }
    }
    // Original pads: the existing two-stick move/look input at the original
    // positions with the original pad art.
    private (Vector2 Move,Vector2 Look,float Radius) SurveyorOriginalPadBounds93()
    {
        float d=SurveyorOriginalDensity93(ShellUiW);
        return(SurveyorMovePad93*d,SurveyorRotatePad93*d,SurveyorPadRadius93*d);
    }
    private void DrawSurveyorOriginalPads93()
    {
        if(_svMenuOpen93||_surveyorDesktop90 is{KeywordPane98:true})return; // the open Main menu dropdown covers the pad column; Build 98: so does the search pane
        var b=SurveyorOriginalPadBounds93();
        DriverImage("hud_sv93_pad_move.png",b.Move.X-b.Radius,b.Move.Y-b.Radius,b.Radius*2,b.Radius*2);
        DriverImage("hud_sv93_pad_rotate.png",b.Look.X-b.Radius,b.Look.Y-b.Radius,b.Radius*2,b.Radius*2);
    }
}
#endif
