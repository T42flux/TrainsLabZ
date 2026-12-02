"""Release a prior browser drag when the independent wheel changes its list position."""

edit("TrainzLabWindow.BrowserRows78.cs",
     '''        if(point.X<b.X||point.X>=b.X+b.W||point.Y<b.Y||point.Y>=b.Y+b.H)return;
        SetBrowserListScroll78(BrowserListScroll78(ShellUiW,ShellUiH)-delta*b.Pitch);''',
     '''        if(point.X<b.X||point.X>=b.X+b.W||point.Y<b.Y||point.Y>=b.Y+b.H)return;
        // An old drag anchor must not overwrite the scroll from this wheel sample.
        _browserListGesture78=null;
        SetBrowserListScroll78(BrowserListScroll78(ShellUiW,ShellUiH)-delta*b.Pitch);''')
