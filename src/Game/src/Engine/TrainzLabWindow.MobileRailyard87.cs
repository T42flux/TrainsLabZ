using System;
using System.Linq;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool MobileRailyardActive87=>OperatingSystem.IsAndroid()&&!_shellReferenceSize.HasValue;
    private (float X,float Y,float W,float H,float Row,float D,int Count) MobileRailyardGeometry87(float w,float h)
        =>MobileUiScale87.Railyard(w,h,ClientSize.X,ClientSize.Y);
    private (float X,float Y,float W,float H) RailyardVehicleCell87(int slot,float w,float h)
    {
        if(!MobileRailyardActive87)return NativeRailyardVehicleControls78.Cell(slot,w,h);
        float d=MobileRailyardGeometry87(w,h).D;
        return(w-(3-slot)*68*d-20*d,h-46*d,60*d,30*d);
    }
    private void LayoutMobileRailyard87(float w,float h)
    {
        var g=MobileRailyardGeometry87(w,h);float d=g.D;
        void Hit(string id,float x,float y,float width,float height,Action run)
        {
            bool sliding=RailyardSlidingControl93(id);
            AddControl(new(){Id=id,X=x+(sliding&&!_railyardCollapsed?RailyardPanelShift93(w):0),Y=y,W=width,H=height,HitOnly=true,
                Enabled=!sliding||!_railyardCollapseTarget93&&_railyardPanelFraction93<=0||id=="railyard-collapse",OnClick=run});
        }
        Hit("railyard-menu",10*d,6*d,118*d,25*d,CloseRailyard);
        Hit("railyard-help",w-47*d,5*d,26*d,26*d,()=>SetSourceHelpMode78(!_sourceHelpOpen78));
        Hit("railyard-back",31.25f*d,h-67.5f*d,146*d,45*d,CloseRailyard);
        LayoutSourceHelp78(w,h);
        if(_railyardPreview is null)return;
        if(!_railyardInfo)Hit("railyard-favorites",w-330*d,h-94*d,90*d,25*d,()=>{_railyardPreferences!.FavoritesOnly=!_railyardPreferences.FavoritesOnly;_railyardScroll=0;RefreshRailyardRows();SaveRailyardPreferences();});
        Hit("railyard-info",w-215*d,h-94*d,90*d,25*d,SwitchRailyardInformation93);
        string[] ids={"railyard-rotate-left","railyard-rotate-right","railyard-zoom-in","railyard-zoom-out"};
        var actions=new[]{RailyardCameraInput.RotateLeft,RailyardCameraInput.RotateRight,RailyardCameraInput.ZoomIn,RailyardCameraInput.ZoomOut};
        for(int i=0;i<4;i++){int k=i;Hit(ids[i],w/2-143*d+i*72*d,h-45*d,60*d,21*d,()=>_railyardPreview.Motion.Press(actions[k]));}
        LayoutRailyardVehicleControls78(w,h);
        void LayoutPanelArrow()
        {
            Hit("railyard-collapse",_railyardCollapsed?w-37.5f*d:g.X-1.25f*d,
                g.Y+g.H-(_railyardCollapsed?146f:131f)/2.4f*d,(_railyardCollapsed?71f:66f)/2.4f*d,
                53.75f*d,ToggleRailyardPanel93);
        }
        if(_railyardCollapsed)
        {
            if(!_railyardInfo)LayoutPanelArrow();
            return;
        }
        float right=g.X+g.W-28*d,top=g.Y+24*d,bottom=g.Y+g.H;
        if(_railyardInfo)
        {
            Hit("railyard-info-up",right,top,28*d,28*d,()=>StepRailyardInfo98(-1));
            Hit("railyard-info-down",right,bottom-28*d,28*d,28*d,()=>StepRailyardInfo98(1));return;
        }
        Hit("railyard-sort-name",g.X+g.W*.35f,g.Y,g.W*.18f,24*d,()=>SetRailyardSort(RailyardSort.Name));
        Hit("railyard-sort-favorite",g.X+g.W*.55f,g.Y,g.W*.06f,24*d,()=>SetRailyardSort(RailyardSort.Favorite));
        Hit("railyard-sort-origin",g.X+g.W*.70f,g.Y,g.W*.08f,24*d,()=>SetRailyardSort(RailyardSort.Origin));
        Hit("railyard-sort-company",g.X+g.W*.79f,g.Y,g.W*.13f,24*d,()=>SetRailyardSort(RailyardSort.Company));
        SetRailyardScrollOffset98(Math.Clamp(_railyardScroll,0,Math.Max(0,_railyardRows.Count-g.Count)));
        for(int i=0;i<g.Count&&i+_railyardScroll<_railyardRows.Count;i++)
        {
            var entry=_railyardRows[i+_railyardScroll];float y=top+i*g.Row;
            Hit("railyard-row-"+i,g.X,y,g.W-28*d,g.Row,()=>SelectRailyard(entry));
            Hit("railyard-favorite-"+i,g.X+g.W*.55f,y,32*d,g.Row,()=>ToggleRailyardFavorite(entry));
        }
        Hit("railyard-scroll-up",right,top,28*d,28*d,()=>_railyardScroll=Math.Max(0,_railyardScroll-1));
        Hit("railyard-scroll-down",right,bottom-28*d,28*d,28*d,()=>_railyardScroll=Math.Min(Math.Max(0,_railyardRows.Count-g.Count),_railyardScroll+1));
        // The visible arrow overlaps the list's left edge. It owns the tap there.
        LayoutPanelArrow();
    }
    private void DrawMobileRailyard87(float w,float h)
    {
        if(_ui is null)return;var g=MobileRailyardGeometry87(w,h);float d=g.D;
        g.X+=RailyardPanelShift93(w);
        UiControl? Control(string id)=>_shellControls.FirstOrDefault(c=>c.Id==id);
        void Image(string id,string file)
        {
            if(Control(id)is{}c)DriverImage(file,c.X,c.Y,c.W,c.H);
        }
        void Text(float x,float y,string text)=>_ui.AndroidText(x,y,text,Vector4.One,.825f*d);
        NativeAuthoredMenuBar(w,d);var menu=Control("railyard-menu");bool active=menu is not null&&(UiHover(menu)||UiDown(menu));
        NativeAuthoredMenuButton(d,active);DrawBrowserMenuLabel(w,active,d);
        DrawSourceHelpRadio78(Control("railyard-help"),w,h);
        Text(102*d,54*d,"RAILYARD");
        if(Control("railyard-back")is{}back){DriverImage("railyard_ry_exit_off.png",back.X,back.Y,47.5f*d,back.H);Text(back.X+53*d,back.Y+18*d,"Main Menu");}
        DrawRailyardHelp78(w,h);
        if(_railyardPreview is null){DrawSourceHelp78(w,h);return;}
        foreach(string id in new[]{"railyard-favorites","railyard-info"})if(Control(id)is{}c)
        {
            DriverImage("railyard_ry_blank_off.png",c.X,c.Y,c.W,c.H);
            if(RailyardPlateActive98(c))_ui.Rect(c.X,c.Y,c.W,c.H,new(1,1,1,.13f));
            string label=id=="railyard-info"?(_railyardInfo?"List":"Info"):"Favorites";
            float advance=_ui.AndroidTextWidth(label,.825f*d);Text(c.X+(c.W-advance)/2,c.Y+5*d,label);
        }
        string[] ids={"railyard-rotate-left","railyard-rotate-right","railyard-zoom-in","railyard-zoom-out"};
        string[] files={"railyard_rotate_clockwise_off.png","railyard_rotate_clockwise_off.png","railyard_zoom_in_off.png","railyard_zoom_out_off.png"};
        for(int i=0;i<4;i++)if(Control(ids[i])is{}c)
        {
            string file=UiDown(c)?files[i].Replace("_off","_on"):files[i];
            if(Art(file)is{}art)_ui.ImageRegion(art,c.X,c.Y-5*d,c.W,30*d,i==1?art.Width:0,0,i==1?-art.Width:art.Width,art.Height,Vector4.One);
        }
        DrawRailyardVehicleControls78(w,h);
        if(!_railyardCollapsed)
        {
            float top=g.Y+24*d,bottom=g.Y+g.H,right=g.X+g.W-28*d;
            _ui.Rect(g.X,g.Y,g.W,24*d,new(0,0,0,.7f));_ui.Rect(g.X,top,g.W,bottom-top,new(0,0,0,.5f));
            if(_railyardInfo&&_railyardPreview.Selected is{}info)
            {
                Text(g.X+g.W*.35f,g.Y+6*d,"Information...");
                // Same description/native wrapping owner; larger UI exposes fewer
                // rows. The existing info-scroll preference remains the owner.
                var lines=PrepareRailyardInfoLines98(info.InformationText98,3.3f);
                int visible=Math.Max(1,(int)((bottom-top)/(20*d)));
                _railyardInfoScroll=Math.Clamp(_railyardInfoScroll,0,Math.Max(0,lines.Count-visible));
                _ui.BeginClip(g.X,top,g.W-30*d,bottom-top);
                for(int i=0;i<visible&&i+_railyardInfoScroll<lines.Count;i++)Text(g.X+10*d,top+(i*20+5)*d,lines[i+_railyardInfoScroll].Replace("\r",""));
                _ui.EndClip();
            }
            else
            {
                Text(g.X+g.W*.44f,g.Y+6*d,"Name");Text(g.X+g.W*.55f,g.Y+6*d,"Fav");Text(g.X+g.W*.70f,g.Y+6*d,"Origin");Text(g.X+g.W*.79f,g.Y+6*d,"Company");
                _ui.BeginClip(g.X,top,g.W-28*d,bottom-top);
                if(_railyardRows.Count==0)Text(g.X+g.W*.35f,top+5*d,RailyardEmptyFavoritesLabel98);
                for(int i=0;i<g.Count&&i+_railyardScroll<_railyardRows.Count;i++)
                {
                    var entry=_railyardRows[i+_railyardScroll];float y=top+i*g.Row;
                    if(entry==_railyardPreview.Selected)_ui.RectGradientHorizontal(g.X,y,g.W-28*d,g.Row,new(1,0,0,0),new(1,0,0,1));
                    float nameWidth=_ui.AndroidTextWidth(entry.Name,.825f*d);
                    Text(g.X+g.W*.51f-nameWidth,y+5*d,entry.Name);
                    if(RailyardThumbnail(entry)is{}thumbnail)DriverImage(thumbnail,g.X+g.W*.515f,y+3*d,30*d,15*d);
                    bool hover=Control("railyard-row-"+i)is{}row&&UiHover(row)||Control("railyard-favorite-"+i)is{}fav&&UiHover(fav);
                    string state=hover?"down":_railyardPreferences!.Favorites.Contains(entry.Kuid)?"on":"off";
                    DriverImage("railyard_bookmark_"+state+".png",g.X+g.W*.55f+5*d,y+5*d,14.4f*d,14.4f*d);
                    Text(g.X+g.W*.70f,y+5*d,entry.Origin=="USA"?"US":entry.Origin);
                    Text(g.X+g.W*.79f,y+5*d,entry.Company.Split(' ',StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToLowerInvariant()??"");
                }
                _ui.EndClip();
            }
            string prefix=_railyardInfo?"railyard-info-":"railyard-scroll-";
            _ui.Rect(right,top,28*d,bottom-top,new(.2f,.23f,.24f,.65f));
            Image(prefix+"up","railyard_scroll_arrow.png");
            if(Control(prefix+"down")is{}down&&Art("railyard_scroll_arrow.png")is{}arrow)_ui.ImageRotated(arrow,down.X,down.Y,down.W,down.H,MathF.PI,Vector4.One);
            var thumb=RailyardThumbGeometry88(w,h);
            DriverImage("railyard_scroll_thumb.png",thumb.X,thumb.Y,thumb.W,thumb.H);
        }
        if(Control("railyard-collapse")is{}collapse&&Art("railyard_arrow_off.png")is{}image)
            _ui.ImageRegion(image,collapse.X,collapse.Y,collapse.W,collapse.H,_railyardCollapsed?0:image.Width,0,_railyardCollapsed?image.Width:-image.Width,image.Height,Vector4.One);
        DrawSourceHelp78(w,h);
        DrawRailyardPreferenceStatus98(h,d);
    }
}
