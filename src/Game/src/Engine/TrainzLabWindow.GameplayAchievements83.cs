namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private string? _achievementStore98;
    private string GameplayAchievementStorePath83=>_achievementStore98??=PlayerDataLayout98.Achievements(_options.StateDir);
    private readonly List<DetailsPaint78> _gameplayAwardPaint83=[];
    private bool GameplayAwardUiAllowed83=>_shellState is ShellStateKind.Driver or ShellStateKind.Paused&&
        !_shellSettingsOpen&&!DriverConfirmOpen&&!_driverSaveNameOpen;
    private GslAchievementBrowser83? GameplayAward83=>GameplayAwardUiAllowed83?
        _gslHost?.AchievementBrowsers83.LastOrDefault(b=>b.Visible&&b.Buttons is[5,0]&&!b.CloseEnabled):null;
    private bool GameplayAwardOwnsInput83=>GameplayAward83 is not null;
    private static SourceAchievementAward78 GameplayAwardPage83(GslAchievementBrowser83 page)=>
        new(page.Html,page.Rect,page.Images,page.CloseEnabled);
    private void LayoutGameplayAward83(float w,float h)
    {
        if(GameplayAward83 is not{}page)return;
        // The source award is modal; consume background input without changing
        // the source client rectangle or painting an invented dimming layer.
        AddControl(new UiControl{Id="gameplay-award83-background",X=0,Y=0,W=w,H=h,HitOnly=true});
        LayoutSourceAchievementAward78(GameplayAwardPage83(page),_gameplayAwardPaint83,
            "gameplay-award83-"+page.Id,()=>GameplayAwardEvent83(page.Id,"Browser-Button","ok"));
    }
    private void DrawGameplayAward83()
    {
        if(GameplayAward83 is{}page)
            DrawSourceAchievementAward78(GameplayAwardPage83(page),_gameplayAwardPaint83,"gameplay-award83-"+page.Id);
    }
    private void GameplayAwardEvent83(int id,string major,string minor)
    {
        if(GameplayAward83?.Id!=id||_gslHost is not{Available:true}host)return;
        try{host.SendAchievementBrowserEvent83(id,major,minor);}
        catch(Exception error)when(error is IOException or InvalidOperationException or TimeoutException or System.Text.Json.JsonException)
        {PlayerMessage(error.Message);}
        // The ordinary (or zero-elapsed paused) GSContext pump executes the
        // queued original handler. Pointer input never runs a source tick here.
    }
}
