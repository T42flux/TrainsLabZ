namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool _browserTutorials121;

    // MobileTutorialsMenu searches installed tutorial sessions and opens their
    // real session KUID through LoadDriverSession. Reuse the existing desktop
    // Sessions consumer; the original TutorialMenu thumbnail grid is separate.
    private void OpenBrowserTutorials121()
    {
        _browserSaved=false;_browserPopup=false;_browserTutorials121=true;
        _shellSessions=_shellMenu!.Routes.SelectMany(r=>_shellMenu.Sessions(r.Id))
            .Where(s=>s.IsTutorial121).ToList();
        _browserSession=_shellSessions.FirstOrDefault();
        _shellRoute=_shellMenu.Routes.FirstOrDefault(r=>r.Id==_browserSession?.RouteId)
            ??_shellMenu.Routes.First();
        _browserListScroll78["tutorials"]=0;_browserListGesture78=null;
        SetShellState(ShellStateKind.Sessions,"open-tutorials");
        // Leaving Driver flushes the real achievement owner before this
        // read-only snapshot. Selecting or launching a tile grants nothing.
        RefreshTutorialCompletion93();
    }

    private void BackFromBrowserSessions121()
    {
        if(_browserTutorials121)
        {
            _browserTutorials121=false;
            SetShellState(ShellStateKind.MainMenu,"tutorials-back");
        }
        else
        {
            _browserSession = null;
            _browserSave = null;
            SetShellState(ShellStateKind.Routes, "back");
            RevealSelectedBrowserRoute78();
        }
    }
}
