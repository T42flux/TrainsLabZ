using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Original shared menu background3aaeb0 treats the authored texture as a
    // 1280x768 canvas, covers the actual native Display, then floors each
    // endpoint separately. Captured1258x600 emits(0,-78)..(1258,677), not a
    // viewport-sized stretch. Repeated unchanged ARM runs cover seven aspects.
    internal static (float X,float Y,float W,float H) BrowserBackgroundBounds78(int nativeWidth,int nativeHeight)
    {
        float width=nativeWidth,height=nativeHeight;
        float scale=MathF.Max(height/768f,width/1280f);
        float offsetX=(width-scale*1280f)*.5f/width,
            offsetY=(height-scale*768f)*.5f/height;
        float left=MathF.Floor(width*offsetX),top=MathF.Floor(height*offsetY),
            right=MathF.Floor(width*(1-offsetX)),bottom=MathF.Floor(height*(1-offsetY));
        return(left,top,right-left,bottom-top);
    }
    private void DrawBrowserBackground78(float w,float h)
    {
        // build97-fix13 (user): the Main menu keeps its original background art; Fix 12 r15 had painted a flat colour.
        if(_ui is null||Art("browser_game_menu_bg.jpg") is not {} background)return;
        var source=BrowserSourceSpace78(w,h);
        int width=_ui.RasterSize?.X??source.Width,height=_ui.RasterSize?.Y??source.Height;
        var rect=BrowserBackgroundBounds78(width,height);
        // Keep native rounding on the native canvas. UiBatch projects desktop
        // coordinates to this raster grid; its owner enlarges the whole frame
        // once. Other PC aspects use this source law as a responsive adapter.
        float sx=w/width,sy=h/height;
        _ui.Image(background,rect.X*sx,rect.Y*sy,rect.W*sx,rect.H*sy,Vector4.One);
    }
    private static readonly (string Image,string Label)[] SimulatorMenuSources78=
    {
        ("browser_simulator78_tutorials.png","TUTORIALS"),
        ("browser_simulator78_routes.png","ROUTES"),
        ("browser_simulator78_saved.png","SAVED SESSIONS"),
        ("browser_simulator78_railyard.png","RAILYARD"),
        ("browser_simulator78_extra.png","IMPORTED CONTENT"),
        ("hud_source_kuid_447264_1045_multiplayer-icon.png","LOCAL PLAYER"),
    };
    private readonly List<(string Image,string Label)> _simulatorSourceDraws78=new();
    internal IReadOnlyList<(string Image,string Label)> BrowserSimulatorSourceDraws78=>_simulatorSourceDraws78;

    private void DrawSimulatorMenuTile78(int index,float w,float h,Vector4 tint)
    {
        if(_ui is null)return;
        var tile=SimulatorMenuTileRect83(index,w,h);var source=SimulatorMenuSources78[index];
        var motion=_simulatorMenuMotion83?[index];
        float opacity=motion?.Opacity??1,frameOpacity=motion?.FrameOpacity??1;
        _simulatorMenuPaint83[index]=(tile.X,tile.Y,tile.W,tile.H,opacity,frameOpacity);
        Vector4 contentTint=new(tint.X,tint.Y,tint.Z,tint.W*opacity),
            frameTint=new(tint.X,tint.Y,tint.Z,tint.W*opacity*frameOpacity);
        if(opacity<=0)return;
        _simulatorSourceDraws78.Add(source);
        // The actual Simulator factory377b18 creates five GameplayMenu owners.
        // Their39ee64 browser attaches6220 background, HTML, then6220 sheen.
        // Actual39f5a0 uploads match these two existing PNGs byte for byte.
        if(Art("browser_menubutton_bg.png") is {} background)
            _ui.Image(background,tile.X,tile.Y,tile.W,tile.H,frameTint);

        // Native39f220/39f398 insets the settled icon HTML client by five
        // canonical640x480 units. The grid itself retains MenuTileRect's
        // measured adapter until the whole original layout producer is joined.
        float inset=motion?.ContentInset??5;
        float insetX=inset*w/640f,insetY=inset*h/480f;
        float x=tile.X+insetX,y=tile.Y+insetY,
            width=MathF.Max(0,tile.W-2*insetX),height=MathF.Max(0,tile.H-2*insetY);
        _ui.BeginClip(x,y,width,height);
        if(Art(source.Image) is {} image)_ui.Image(image,x,y,width,height,contentTint);
        // Each asset's genuine GetIconHTML stretches its opaque256-square
        // image to100%/100%, then overlays its centered b/i80%-row title.
        // Tutorial progress belongs to the user-deferred Tutorial provider.
        float density=2.4f*w/3020f; // Block titles remain fixed with their block, not global UI metrics.
        const uint flags=0x85u;
        float advance=_ui.AndroidTextWidth(source.Label,1,flags);
        // Tutorial's default border/cellpadding/cellspacing are1/1/1. The
        // original allocator reports title minimum77 for glyph advance73;
        // the other four explicitly zero these table attributes.
        float naturalWidth=advance+(index==0?4:0);
        float labelX=x+BrowserSourceCenteredText78(width/density,naturalWidth)*density;
        // Tutorial's original table omits cellpadding=0. Two fresh original
        // IBrowser runs put its title two native units below the other tables.
        float labelY=y+height*.8f+(index==0?2*density:0);
        _ui.AndroidText(labelX,labelY,source.Label,contentTint,density,1,1,flags);
        _ui.EndClip();
        if(Art("browser_menubutton_sheen.png") is {} sheen)
            _ui.Image(sheen,tile.X,tile.Y,tile.W,tile.H,frameTint);
    }
}
