namespace TrainzLab.Engine;

internal static class LoadingSteamAnimation93
{
    // Original loading_main_phone.html: animation anim.tga,12fps,9frames,
    // source rectangle384x192. This animation is decorative, never readiness.
    internal static int Frame(double seconds)=>!double.IsFinite(seconds)||seconds<=0?0:(int)Math.Floor((seconds%.75d)*12);
    internal static (float X,float Y,float W,float H) Rectangle(float width,float height)
    {
        // User10Nov: lower the train a little; retain its source size and timing.
        // build95 (user): down again, so the train runs just above the top of the loading text band (518).
        float d=height/600f;return((width-384*d)/2,306*d,384*d,192*d);
    }
}

public sealed partial class TrainzLabWindow
{
    private readonly UiImage?[] _loadingSteam93=new UiImage?[9];
    private double _loadingSteamStarted93;
    private void ResetSteamLoading93()=>_loadingSteamStarted93=_shellWall.Elapsed.TotalSeconds;
    private void LoadSteamLoading93()
    {
        string directory=Path.Combine(AppContext.BaseDirectory,"ui");
        for(int i=0;i<9;i++)_loadingSteam93[i]??=_ui!.Load(Path.Combine(directory,"loading_steam93_"+i+".png"));
    }
    private void DrawSteamLoading93(float width,float height)
    {
        if(width<=0||height<=0)return;
        var image=_loadingSteam93[LoadingSteamAnimation93.Frame(_shellWall.Elapsed.TotalSeconds-_loadingSteamStarted93)];
        if(image is null)return;
        var rect=LoadingSteamAnimation93.Rectangle(width,height);
        _ui!.Image(image,rect.X,rect.Y,rect.W,rect.H,OpenTK.Mathematics.Vector4.One);
    }
}
