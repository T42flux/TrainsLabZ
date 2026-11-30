using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>build97: Find Object and the Driver Help menu measured against the original screens
/// (Driver/Find-Object 19-39-01-540, Driver/Help 19-39-27-619). Dialog units: the 530.33 x 364 Find frame.</summary>
public sealed partial class TrainzLabWindow
{
    /// <summary>Driver Help: the original's three entries; Visit Auran website (port addition) stays last.</summary>
    private static readonly string[] DriverHelpLabels97={"View Trainz Help","Get help on...","View Session Instructions","Visit Auran website"};

    // Original metrics (3020 x 1440 capture, 1 unit = 1.8875 px).
    private const float FindNameDensity97=1.2715f,FindLabelDensity97=1.22f,FindListDensity97=1.17f,FindListXScale97=1f;
    private const float FindRowTop97=154.2f,FindRowPitch97=20.4f,FindKnobTop97=168.8f,FindKnobTravel97=69.2f;
    private const float FindArrow97=19.5f,FindTypePrevX97=128f,FindTypeNextX97=452.7f,FindTypeArrowY97=67.6f;
    private static readonly Vector4 FindListInk97=new(.68f,.71f,.73f,1),FindTypeInk97=new(.92f,.95f,.53f,1),
        FindSelection97=new(.30f,.59f,.98f,1),FindTrack97=new(.185f,.235f,.26f,1);

    /// <summary>The inset-panel dialog frame (as Save Driver Session) with the original title plate and Android title font.</summary>
    private void NativeInsetDialog97(float x,float y,float w,float h,string title,float scale,float plateWidth)
    {
        NativeInsetDialogFrame(x,y,w,h,scale);
        if(Art("hud_standard-dialog.png") is UiImage im)
            _ui!.ImageRegion(im,x+(w-plateWidth)/2,y+3*scale,plateWidth,17*scale,96,156,127,18,Vector4.One);
        _ui!.AndroidText(x+(w-_ui.AndroidTextWidth(title,scale))/2,y+3*scale,title,Vector4.One,scale);
    }

    private void LayoutFindObject(float w,float h)
    {
        _driverBackdropControls.AddRange(_shellControls);_shellControls.Clear();
        var(x,y,s)=FindBounds(w,h);
        void Button(string id,float px,float py,float bw,float bh,Action action,string? icon=null)
            =>DriverButton(id,"",x+px*s,y+py*s,bw*s,bh*s,action,icon);
        Button("hud-find-close",483.709f,3.179f,31.258f,31.258f,()=>_driverFindOpen=false);
        Button("hud-find-minimize",447.682f,1.589f,31.788f,31.788f,()=>_driverFindMinimized=!_driverFindMinimized);
        if(_driverFindMinimized)return;
        // The original cycles the type with the two half-dome arrows; tapping the field still opens the port's list.
        Button("hud-find-type-prev",FindTypePrevX97-2,62,15+2,28.6f,()=>{_driverFindTypeOpen93=false;CycleFindType(-1);});
        Button("hud-find-type-next",455,62,17,28.6f,()=>{_driverFindTypeOpen93=false;CycleFindType(1);});
        Button("hud-find-type",143,62,312,28.6f,()=>{_driverFindTypeOpen93=!_driverFindTypeOpen93;_driverFindTyping=false;});
        Button("hud-find-name",53.5f,124.5f,414.3f,24,()=>{_driverFindTyping=true;_driverFindSelectAll=true;});
        var rows=FindEntries();_driverFindPage=Math.Clamp(_driverFindPage,0,Math.Max(0,rows.Count-6));
        for(int i=0;i<6&&_driverFindPage+i<rows.Count;i++)
        {var row=rows[_driverFindPage+i];Button("hud-found-"+(_driverFindPage+i),54.5f,FindRowTop97+i*FindRowPitch97,390,FindRowPitch97,()=>SelectFindEntry(row));}
        Button("hud-find-prev",445,148.3f,20,20,()=>ScrollFind(-1),"hud_native_arrowup_off.png");
        Button("hud-find-next",445,258,20,20,()=>ScrollFind(1),"hud_native_arrowdown_off.png");
        Button("hud-find-scroll",445,168.3f,20,89.7f,()=>
            _driverFindPage=(int)MathF.Round(Math.Clamp((_shellActionPointer.Y-(y+(FindKnobTop97+10)*s))/(FindKnobTravel97*s),0,1)*Math.Max(0,rows.Count-6)));
        Button("hud-find-accept",418.543f,303.046f,35.497f,35.497f,AcceptFindObject);
        _shellControls[^1].Enabled=FindSelectionAvailable98(rows);
        Button("hud-find-cancel",466.755f,304.106f,35.497f,35.497f,()=>_driverFindOpen=false);
        ApplyNativeDialogFooterHits926(NativeDialogFooter926.AtFrame(new(x,y,530.33f*s,364*s),1.2715f*s,true),"hud-find-accept","hud-find-cancel");
        if(_driverFindTypeOpen93)
        {
            // The open list owns input, including the click-away region. Add it
            // last so it cannot click through to object rows or the footer.
            _shellControls.Clear();
            Button("hud-find-types-dismiss",0,0,530.33f,364,()=>_driverFindTypeOpen93=false);
            for(int i=0;i<FindTypes.Length;i++)
            {
                int choice=i;Button("hud-find-type-choice-"+i,143,90.6f+i*24,312,24,()=>
                {
                    SelectFindType98(FindTypes[choice]);
                    _driverFindTypeOpen93=false;
                });
            }
        }
    }

    private void DrawFindObject(float w,float h)
    {
        if(_driverFindMinimized)return;
        var(x,y,s)=FindBounds(w,h);
        NativeInsetDialog97(x,y,530.33f*s,364*s,"Find Object",1.2715f*s,140.7f*s);
        DrawUiAtlasButton("hud-find-close",x+483.709f*s,y+3.179f*s,31.258f*s,100);
        DrawUiAtlasButton("hud-find-minimize",x+447.682f*s,y+1.589f*s,31.788f*s,125);
        var ui=_ui!;
        void Text(float px,float py,string text,Vector4 ink,float density,float xScale=1f)
            =>ui.AndroidText(x+px*s,y+py*s,text,ink,density*s,xScale,1,0x80u);
        Text(60.5f,67f,"Type :",Vector4.One,FindLabelDensity97);
        Text(61f,98.8f,"Objects :",Vector4.One,FindLabelDensity97);
        // Type: original half-dome arrows either side of the well (the up-arrow art turned on its side).
        NativeWell(x+143*s,y+62*s,312*s,28.6f*s,s);
        float typeWidth=ui.AndroidTextWidth(_driverFindType,FindListDensity97*s,0x80u);
        ui.AndroidText(x+299*s-typeWidth/2,y+(70.5f-1.5f*FindListDensity97)*s,_driverFindType,FindTypeInk97,FindListDensity97*s,1,1,0x80u);
        string ArrowFile(string id)=>_shellControls.FirstOrDefault(c=>c.Id==id) is {} c&&UiDown(c)?"hud_native_arrowup_on.png":"hud_native_arrowup_off.png";
        if(Art(ArrowFile("hud-find-type-prev")) is {} prev)
            ui.ImageRotated(prev,x+FindTypePrevX97*s,y+FindTypeArrowY97*s,FindArrow97*s,FindArrow97*s,-MathF.PI/2,Vector4.One);
        if(Art(ArrowFile("hud-find-type-next")) is {} next)
            ui.ImageRotated(next,x+FindTypeNextX97*s,y+FindTypeArrowY97*s,FindArrow97*s,FindArrow97*s,MathF.PI/2,Vector4.One);
        // Name field: its own well; the current name shows selected, as the original opens it.
        NativeWell(x+53.5f*s,y+124.5f*s,414.3f*s,27.5f*s,s); // its light bottom edge tucks under the list well, as the original
        float nameWidth=ui.AndroidTextWidth(_driverFindName,FindNameDensity97*s,0x80u);
        ui.BeginClip(x+56*s,y+125.5f*s,409*s,22.5f*s);
        if(_driverFindSelectAll&&_driverFindName.Length>0)
            ui.Rect(x+64.1f*s,y+131.9f*s,nameWidth+5.2f*s,15.9f*s,FindSelection97);
        ui.AndroidText(x+67.3f*s,y+(132.5f-1.5f*FindNameDensity97)*s,_driverFindName,Vector4.One,FindNameDensity97*s,1,1,0x80u);
        ui.EndClip();
        // Object list: separate well, grey Android list font, six rows.
        NativeWell(x+53.5f*s,y+150*s,414.3f*s,131.3f*s,s);
        var rows=FindEntries();
        ui.BeginClip(x+55*s,y+151*s,389*s,129*s);
        for(int i=0;i<6&&_driverFindPage+i<rows.Count;i++)
        {
            var row=rows[_driverFindPage+i];float top=FindRowTop97+i*FindRowPitch97;
            if(row.Key==_driverFindSelected)ui.Rect(x+55*s,y+top*s,389*s,FindRowPitch97*s,new(.33f,.53f,.62f,1));
            Text(67.3f,top+4.2f-1.5f*FindListDensity97,row.Name,FindListInk97,FindListDensity97,FindListXScale97);
        }
        ui.EndClip();
        ui.Rect(x+446*s,y+158.3f*s,19*s,109.7f*s,FindTrack97);
        void Arrow(string id,float py)
        {
            var control=_shellControls.FirstOrDefault(c=>c.Id==id);
            if(control is not null && UiSpriteFile(control) is {} file && Art(file) is {} arrow)
                ui.Image(arrow,x+445*s,y+py*s,20*s,20*s,Vector4.One);
        }
        Arrow("hud-find-prev",148.3f);Arrow("hud-find-next",258);
        var knob=FindScrollGeometry93(w,h);
        DriverImage("hud_native_scrollbar.png",knob.X,knob.Y,knob.W,knob.H);
        DrawNativeDialogFooter926(NativeDialogFooter926.AtFrame(new(x,y,530.33f*s,364*s),1.2715f*s,true),"hud-find-accept","hud-find-cancel");
        if(_driverFindTypeOpen93)
        {
            NativeMenu(x+143*s,y+90.6f*s,312*s,FindTypes.Length*24*s,s);
            for(int i=0;i<FindTypes.Length;i++)
            {
                if(FindTypes[i]==_driverFindType)ui.Rect(x+145*s,y+(90.6f+i*24)*s,308*s,24*s,new(.33f,.53f,.62f,1));
                Text(152,90.6f+i*24+5-1.5f*FindListDensity97,FindTypes[i],Vector4.One,FindListDensity97);
            }
        }
    }

    private (float X,float Y,float W,float H,float Top,float Travel,int Max) FindScrollGeometry93(float w,float h)
    {
        var(x,y,s)=FindBounds(w,h);int max=Math.Max(0,FindEntries().Count-6);
        return(x+445*s,y+(FindKnobTop97+(max>0?FindKnobTravel97*_driverFindPage/max:0))*s,20*s,20*s,y+FindKnobTop97*s,FindKnobTravel97*s,max);
    }

    // ---- Achievements: the original title bar has a minimize button left of the close X ----
    private bool _achievementsMinimized97;
    private void DrawAchievementsMinimize97(float x,float y,float cw,float d)
    {
        if(Art("hud_standard-dialog.png") is not UiImage atlas)return;
        var control=_shellControls.FirstOrDefault(c=>c.Id=="achievements78-minimize");
        var feedback=control is null?new NativeUiButtonFeedback(true,0,false):UiButtonFeedback(control);
        _ui!.ImageRegion(atlas,x+cw-20.7f*d,y-44.5f*d,25*d,25*d,feedback.StandardColumn,125,25,25,Vector4.One);
        RecordUiButtonPaint(control,feedback,"hud_standard-dialog.png",feedback.StandardColumn,125);
    }
    /// <summary>Minimized Achievements: only the title bar with its two buttons stays (as Find Object).</summary>
    private void DrawAchievementsMinimized97(string title,float x,float y,float cw,float d)
    {
        NativeDialogFrame(x-36*d,y-47*d,cw+77*d,40*d,d);
        float titleWidth=_ui!.AndroidTextWidth(title,d)/d;
        if(Art("hud_standard-dialog.png") is UiImage atlas)
        {
            _ui.ImageRegion(atlas,x+(cw-(titleWidth+16)*d)/2,y-44*d,(titleWidth+16)*d,17*d,96,156,127,18,Vector4.One);
            var close=_shellControls.FirstOrDefault(c=>c.Id=="achievements78-close");
            var feedback=close is null?new NativeUiButtonFeedback(true,0,false):UiButtonFeedback(close);
            _ui.ImageRegion(atlas,x+cw+7*d,y-44*d,24*d,25*d,feedback.StandardColumn+3,101,24,25,Vector4.One);
        }
        _ui.AndroidText(x+(cw-titleWidth*d)/2,y-44*d,title,Vector4.One,d);
        DrawAchievementsMinimize97(x,y,cw,d);
    }
}
